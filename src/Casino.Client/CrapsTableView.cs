using System;
using System.Collections.Generic;
using System.IO;
using Casino.Shared;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Casino.Client;

// Projected 3D geometry keeps the dice in the existing overlay canvas: no extra camera,
// native physics hooks, asset bundles, scene lighting, or changes to the raid world.
internal sealed class CrapsTableView : IDisposable
{
    private readonly RectTransform _table, _trayShadow;
    private readonly Die[] _dice;
    private readonly TextMeshProUGUI _puck, _bet, _total;
    private static readonly Color Gold = new(.67f, .60f, .41f);
    private static readonly Color Felt = new(.15f, .17f, .095f);

    internal CrapsTableView(Transform parent)
    {
        _trayShadow = Box("TrayShadow", parent, 0, 78, 1140, 690, new Color(0, 0, 0, .5f), Color.clear, 28, 0);
        _table = Box("CrapsTable", parent, 0, 95, 1120, 660, new Color(.12f, .10f, .075f), Gold, 18, 2);
        Box("Recess", _table, 0, 0, 1074, 616, new Color(.025f, .028f, .018f), Color.black, 12, 5);
        Box("Felt", _table, 0, 0, 1032, 574, Felt, new Color(.26f,.25f,.16f), 5, 1);
        var grain = Box("FeltTexture", _table, 0, 0, 1028, 570, Color.white, Color.clear, 1, 0);
        grain.GetComponent<Image>().sprite = Grain();
        var path = Path.Combine(Host.AssetFolder, "art", "craps-tray.png");
        if (File.Exists(path))
        {
            var art = Box("TrayArtwork", _table, 0, 0, 1120, 660, Color.white, Color.clear, 1, 0);
            var image = art.GetComponent<Image>();
            image.sprite = LoadTray(path);
            image.type = Image.Type.Simple;
        }
        _bet = Text("Bet", _table, "", 0, -213, 17, 700, 25, Gold);
        _puck = Text("PointLabel", _table, "COME-OUT", 367, 246, 25, 260, 40, Gold);
        _total = Text("Total", _table, "", 0, -169, 20, 700, 30, Gold);
        _dice = new[] { new Die(_table, "LeftDie", new Vector2(-115, 0), -13), new Die(_table, "RightDie", new Vector2(110, -4), 14) };
        Rest(1, 1, false);
    }

    internal void SetPoint(int point, long wager, string wallet, bool active)
    {
        _puck.text = active ? "POINT: " + point : "COME-OUT";
        _bet.text = active ? "BET HELD  " + wager.ToString("N0") + " " + wallet.ToUpperInvariant() : "";
    }
    internal void Begin(long wager, string wallet)
    {
        _bet.text = wager.ToString("N0") + " " + wallet.ToUpperInvariant();
        _total.text = "";
    }
    internal void PhysicalFrame(PhysicalDiceRoll roll, float time)
    {
        float frame = Mathf.Clamp(time / PhysicalDiceRoll.Step, 0, roll.Positions.Count - 1);
        int a = (int)frame, b = Math.Min(a + 1, roll.Positions.Count - 1);
        for (int i = 0; i < 2; i++)
            _dice[i].Physical(Vector3.Lerp(roll.Positions[a][i], roll.Positions[b][i], frame - a),
                Quaternion.Slerp(roll.Rotations[a][i], roll.Rotations[b][i], frame - a));
        // Draw the closer die last; both shadows remain underneath both dice.
        int near = _dice[0].Depth > _dice[1].Depth ? 0 : 1;
        _dice[1 - near].BringToFront();
        _dice[near].BringToFront();
    }
    internal void PhysicalResult(int first, int second) => _total.text = first + "  +  " + second + "    =    " + (first + second);
    internal void Rest(int first, int second, bool hasResult = true)
    {
        if (!hasResult) { first = 3; second = 4; }
        first = Math.Clamp(first, 1, 6); second = Math.Clamp(second, 1, 6);
        _dice[0].Rest(first); _dice[1].Rest(second);
        _dice[0].BringToFront(); _dice[1].BringToFront();
        _total.text = hasResult ? first + "  +  " + second + "    =    " + (first + second) : "";
    }
    public void Dispose() { foreach (var d in _dice) d.Dispose(); }
    internal void SetVisible(bool visible)
    {
        _table.gameObject.SetActive(visible);
        _trayShadow.gameObject.SetActive(visible);
    }

    private static RectTransform Box(string name, Transform parent, float x, float y, float w, float h, Color fill, Color border, int radius, int borderWidth)
    {
        var r = CasinoLobby.NewBox(name, parent, Color.white); r.anchoredPosition = new Vector2(x, y); r.sizeDelta = new Vector2(w, h);
        var image = r.GetComponent<Image>(); image.sprite = Textures.RoundedBox(Math.Max(1, radius), fill, border, borderWidth); image.type = Image.Type.Sliced;
        image.raycastTarget = false; return r;
    }
    private static TextMeshProUGUI Text(string name, Transform parent, string text, float x, float y, float size, float w, float h, Color color)
    {
        var label = CasinoLobby.NewText(name, parent, text, size); label.rectTransform.anchoredPosition = new Vector2(x, y);
        label.rectTransform.sizeDelta = new Vector2(w, h); label.color = color; return label;
    }
    private static Sprite _grain, _tray;
    private static Sprite LoadTray(string path)
    {
        if (_tray != null) return _tray;
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path)))
            throw new InvalidOperationException("Could not load craps tray artwork.");
        _tray = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(.5f, .5f));
        return _tray;
    }
    private static Sprite Grain()
    {
        if (_grain != null) return _grain;
        const int w = 384, h = 128;
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false); var pixels = new Color[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            float noise = ((x * 73 + y * 117 + x * y * 13) % 31) / 31f;
            pixels[y * w + x] = new Color(.48f, .65f, .49f, .025f + noise * .035f);
        }
        texture.SetPixels(pixels); texture.Apply(); _grain = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(.5f, .5f)); return _grain;
    }

    private sealed class Die : IDisposable
    {
        private readonly RectTransform _root, _shadow;
        private readonly CanvasRenderer _renderer;
        private readonly Mesh _mesh;
        private readonly Vector2 _home;
        private readonly float _tilt;
        private readonly DiceSurfaceMesh _surface = DiceSurfaceMesh.Instance;
        private readonly System.Numerics.Vector3[] _cameraVertices;
        private readonly Vector3[] _vertices;
        private readonly Color[] _colors;
        private readonly Vector2[] _uv;
        private readonly float[] _triangleDepth;
        private readonly List<int> _visibleTriangles = new();
        private readonly List<int> _triangles = new();
        internal float Depth { get; private set; }
        internal Die(Transform parent, string name, Vector2 home, float tilt)
        {
            _home = home; _tilt = tilt;
            _shadow = Box(name + "Shadow", parent, home.x, home.y - 35, 144, 90, Color.white, Color.clear, 1, 0);
            _shadow.GetComponent<Image>().sprite = SoftShadow();
            _shadow.GetComponent<Image>().type = Image.Type.Simple;
            var go = UnityObjects.Create(name, typeof(RectTransform), typeof(CanvasRenderer)); go.transform.SetParent(parent, false);
            _root = go.GetComponent<RectTransform>(); _root.anchorMin = _root.anchorMax = new Vector2(.5f, .5f);
            _root.pivot = new Vector2(.5f, .5f); _root.sizeDelta = new Vector2(200, 200); _root.anchoredPosition = home;
            _renderer = go.GetComponent<CanvasRenderer>(); _renderer.materialCount = 1;
            _renderer.SetMaterial(Graphic.defaultGraphicMaterial, 0); _renderer.SetTexture(IvoryTexture()); _renderer.SetColor(Color.white);
            _mesh = new Mesh(); _mesh.MarkDynamic();
            _cameraVertices = new System.Numerics.Vector3[_surface.Positions.Length];
            _vertices = new Vector3[_surface.Positions.Length];
            _colors = new Color[_surface.Positions.Length];
            _uv = new Vector2[_surface.Positions.Length];
            for (int i = 0; i < _uv.Length; i++)
                _uv[i] = new Vector2(_surface.TextureCoordinates[i].X, _surface.TextureCoordinates[i].Y);
            _triangleDepth = new float[_surface.Triangles.Length / 3];
        }
        internal void Physical(Vector3 position, Quaternion rotation)
        {
            float height = Mathf.Max(0, position.y - 1);
            var center = DiceProjection.World(position.x, position.y, position.z);
            var ground = DiceProjection.World(position.x, 0, position.z);
            _root.anchoredPosition = new Vector2(center.X, center.Y);
            _shadow.anchoredPosition = new Vector2(ground.X + 8, ground.Y - 10);
            Depth = DiceProjection.Depth(position.y, position.z);
            _shadow.localScale = Vector3.one * (1 + height * .07f);
            _shadow.GetComponent<Image>().color = new Color(1, 1, 1, 1 / (1 + height * .3f));
            Draw(Quaternion.Euler(DiceProjection.TiltDegrees, 0, 0) * rotation);
        }
        internal void BringToFront() => _root.SetAsLastSibling();
        internal void Rest(int value)
        {
            var p = DiceProjection.RestingPosition(_home.x, _home.y);
            var r = DiceProjection.RestingRotation(value, _tilt * 1.4f);
            Physical(new Vector3(p.X, p.Y, p.Z), new Quaternion(r.X, r.Y, r.Z, r.W));
        }
        private void Draw(Quaternion rotation)
        {
            var r = new System.Numerics.Quaternion(rotation.x, rotation.y, rotation.z, rotation.w);
            for (int i = 0; i < _surface.Positions.Length; i++)
            {
                var p = System.Numerics.Vector3.Transform(_surface.Positions[i], r);
                var normal = System.Numerics.Vector3.Transform(_surface.Normals[i], r);
                var color = DiceSurfaceMesh.Shade(_surface.Colors[i], normal);
                _cameraVertices[i] = p;
                var screen = DiceProjection.Camera(p.X, p.Y);
                _vertices[i] = new Vector3(screen.X, screen.Y, 0);
                _colors[i] = new Color(color.X, color.Y, color.Z, 1);
            }
            _visibleTriangles.Clear(); _triangles.Clear();
            for (int t = 0; t < _surface.Triangles.Length; t += 3)
            {
                var a = _cameraVertices[_surface.Triangles[t]];
                var b = _cameraVertices[_surface.Triangles[t + 1]];
                var c = _cameraVertices[_surface.Triangles[t + 2]];
                if (System.Numerics.Vector3.Cross(b - a, c - a).Z <= .000001f) continue;
                _triangleDepth[t / 3] = (a.Z + b.Z + c.Z) / 3;
                _visibleTriangles.Add(t / 3);
            }
            _visibleTriangles.Sort((a, b) => _triangleDepth[a].CompareTo(_triangleDepth[b]));
            foreach (int triangle in _visibleTriangles)
            {
                int t = triangle * 3;
                _triangles.Add(_surface.Triangles[t]);
                _triangles.Add(_surface.Triangles[t + 1]);
                _triangles.Add(_surface.Triangles[t + 2]);
            }
            _mesh.vertices = _vertices; _mesh.colors = _colors; _mesh.uv = _uv;
            _mesh.triangles = _triangles.ToArray();
            _mesh.RecalculateBounds(); _renderer.SetMesh(_mesh);
        }
        private static Sprite _softShadow;
        private static Texture2D _ivoryTexture;
        private static Texture2D IvoryTexture()
        {
            if (_ivoryTexture != null) return _ivoryTexture;
            const int size = DiceIvoryFinish.Size;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            var pixels = new Color[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                var c = DiceIvoryFinish.Pixels[i];
                pixels[i] = new Color(c.X, c.Y, c.Z, 1);
            }
            texture.SetPixels(pixels); texture.Apply(); _ivoryTexture = texture;
            return _ivoryTexture;
        }
        private static Sprite SoftShadow()
        {
            if (_softShadow != null) return _softShadow;
            const int w = 128, h = 64;
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
            {
                float dx = (x + .5f) / w * 2 - 1, dy = (y + .5f) / h * 2 - 1;
                float r = dx * dx + dy * dy;
                float fade = Mathf.Clamp01((1 - r) * 4);
                pixels[y * w + x] = new Color(0, 0, 0, (.24f * Mathf.Exp(-r * 4) + .18f * Mathf.Exp(-r * 13)) * fade);
            }
            texture.SetPixels(pixels); texture.Apply();
            _softShadow = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(.5f, .5f));
            return _softShadow;
        }
        public void Dispose() { if (_mesh != null) UnityEngine.Object.Destroy(_mesh); }
    }
}
