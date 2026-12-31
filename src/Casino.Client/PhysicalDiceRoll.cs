extern alias physics;
using PhysicMaterial = physics::UnityEngine.PhysicsMaterial;
using PhysicMaterialCombine = physics::UnityEngine.PhysicsMaterialCombine;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Casino.Client;

// Isolated, manually stepped scene: never advances or adds colliders to the raid.
internal sealed class PhysicalDiceRoll
{
    internal readonly List<Vector3[]> Positions = new();
    internal readonly List<Quaternion[]> Rotations = new();
    internal readonly List<(float Time, float Strength)> Impacts = new();
    internal int First, Second;
    internal const float Step = 1f / 120f;
    internal const float ExtraGravity = 3f;
    internal float Duration => (Positions.Count - 1) * Step;
    internal PhysicalDiceRoll(int seed)
    {
        var scene = SceneManager.CreateScene("CasinoDice" + Guid.NewGuid().ToString("N"),
            new CreateSceneParameters(LocalPhysicsMode.Physics3D));
        var material = new PhysicMaterial { bounciness = .14f, dynamicFriction = .68f, staticFriction = .78f,
            bounceCombine = PhysicMaterialCombine.Average, frictionCombine = PhysicMaterialCombine.Average };
        try
        {
            var physics = scene.GetPhysicsScene();
            GameObject Box(string name, Vector3 position, Vector3 size)
            {
                var go = new GameObject(name); SceneManager.MoveGameObjectToScene(go, scene);
                go.transform.position = position;
                var collider = go.AddComponent<BoxCollider>(); collider.size = size; collider.material = material;
                return go;
            }
            Box("Felt", new Vector3(0, -.5f, 0), new Vector3(22, 1, 12));
            Box("LeftRail", new Vector3(-11, 3, 0), new Vector3(1, 8, 12));
            Box("RightRail", new Vector3(11, 3, 0), new Vector3(1, 8, 12));
            Box("BackRail", new Vector3(0, 3, 6), new Vector3(22, 8, 1));
            Box("FrontRail", new Vector3(0, 3, -6), new Vector3(22, 8, 1));
            var random = new System.Random(seed);
            float Range(float low, float high) => low + (float)random.NextDouble() * (high - low);
            var bodies = new Rigidbody[2];
            for (int i = 0; i < 2; i++)
            {
                var go = Box("Die" + i, new Vector3(-7 + i * 3, 2.1f + i * .25f, -1.7f + i * 3.4f), Vector3.one * 2);
                go.transform.rotation = Quaternion.Euler(Range(0, 360), Range(0, 360), Range(0, 360));
                var body = go.AddComponent<Rigidbody>(); bodies[i] = body;
                body.mass = 1; body.drag = .25f; body.angularDrag = .55f;
                body.maxAngularVelocity = 35; body.solverIterations = 12; body.solverVelocityIterations = 8;
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.velocity = new Vector3(Range(8, 11), Range(-.3f, .4f), Range(-1.3f, 1.3f));
                body.angularVelocity = new Vector3(Range(-9,9), Range(-9,9), Range(-9,9));
            }
            void Capture()
            {
                Positions.Add(new[] { bodies[0].position, bodies[1].position });
                Rotations.Add(new[] { bodies[0].rotation, bodies[1].rotation });
            }
            Capture(); int quiet = 0;
            var previous = new Vector3[2];
            var lastImpact = new[] { -1f, -1f };
            for (int frame = 0; frame < 1440; frame++)
            {
                for (int i = 0; i < 2; i++)
                {
                    previous[i] = bodies[i].velocity;
                    // Extra local gravity gives the short, dense drop of table dice.
                    // Never change global gravity or apply a force to sleeping dice.
                    if (!bodies[i].IsSleeping()) bodies[i].AddForce(Vector3.down * ExtraGravity, ForceMode.Acceleration);
                }
                physics.Simulate(Step); Capture();
                for (int i = 0; i < 2; i++)
                {
                    float impulse = (bodies[i].velocity - previous[i] - (Physics.gravity + Vector3.down * ExtraGravity) * Step).magnitude;
                    float time = (frame + 1) * Step;
                    if (impulse > .8f && time - lastImpact[i] > .045f)
                    {
                        Impacts.Add((time, Mathf.Clamp01(impulse / 12)));
                        lastImpact[i] = time;
                    }
                }
                bool settled = true;
                foreach (var body in bodies)
                    settled &= body.velocity.sqrMagnitude < .0025f && body.angularVelocity.sqrMagnitude < .0025f;
                quiet = settled ? quiet + 1 : 0;
                if (quiet >= 48)
                {
                    bool flat = true;
                    foreach (var body in bodies)
                    {
                        try { Face(body.rotation); }
                        catch (InvalidOperationException)
                        {
                            flat = false;
                            body.AddTorque(new Vector3(Range(-1, 1), 0, Range(-1, 1)) * 2, ForceMode.Impulse);
                            body.WakeUp();
                        }
                    }
                    if (flat) break;
                    quiet = 0;
                }
            }
            foreach (var body in bodies)
                if (body.velocity.sqrMagnitude >= .0025f || body.angularVelocity.sqrMagnitude >= .0025f)
                    throw new InvalidOperationException("Dice did not settle. Resume the same roll to retry.");
            First = Face(bodies[0].rotation); Second = Face(bodies[1].rotation);
        }
        finally { SceneManager.UnloadSceneAsync(scene); UnityEngine.Object.Destroy(material); }
    }
    private static int Face(Quaternion rotation)
    {
        Vector3[] normals = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down };
        int[] values = { 1, 6, 3, 4, 2, 5 };
        float best = -1; int value = 0;
        for (int i = 0; i < 6; i++)
        {
            float dot = Vector3.Dot(rotation * normals[i], Vector3.up);
            if (dot > best) { best = dot; value = values[i]; }
        }
        if (best < .98f) throw new InvalidOperationException("A die is cocked. Resume the same roll to retry.");
        return value;
    }
}

