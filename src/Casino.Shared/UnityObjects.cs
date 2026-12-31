using System;
using UnityEngine;
using Il2CppInterop.Runtime;
namespace Casino.Shared;
internal static class UnityObjects
{
    internal static GameObject Create(string name, params Type[] components)
    {
        if (components.Length == 0) return new GameObject(name);
        return new GameObject(name, Array.ConvertAll(components, t => Il2CppType.From(t)));
    }
}
