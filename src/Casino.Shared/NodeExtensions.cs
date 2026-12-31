using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace Casino.Json;
internal static class NodeExtensions
{
    public static T ToObject<T>(this JsonNode node) => node == null ? default : node.Deserialize<T>();
    public static T Value<T>(this JsonNode node, string key) => node?[key] is JsonNode value ? value.Deserialize<T>() : default;
    public static IEnumerable<(string Name, JsonNode Value)> Properties(this JsonObject obj)
    {
        foreach (var pair in obj) yield return (pair.Key, pair.Value);
    }
}
