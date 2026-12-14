using System.Text.Json.Nodes;

namespace LeonidaEditor.Core.Engine;

/// <summary>
/// The engine applies a patch to the <em>original</em> save every time, so a
/// patch must carry every edit made to that save so far. This merges one new
/// change into the edits already applied (state.slots[].applied), so editing
/// money and then teleporting keeps both.
/// </summary>
public static class SaveEdits
{
    /// <summary>Lists of single-value edits, matched by the row they change.</summary>
    private static readonly string[] RowLists = ["money", "ammo", "stats"];

    /// <summary>Lists that grow: each new entry is added after the ones already there.</summary>
    private static readonly string[][] AppendPaths = [["garage", "add"]];

    /// <summary>Choices that replace the earlier one whole (a new teleport isn't combined with the old one).</summary>
    private static readonly string[][] ReplacePaths = [["world", "teleport"], ["world", "time"]];

    /// <summary>Per-car lists: an entry for a car already in the list replaces it (one plate, one service per car).</summary>
    private static readonly string[][] KeyedPaths = [["garage", "plates"], ["garage", "upgrades"], ["garage", "condition"], ["garage", "mods"], ["garage", "finishes"]];

    public static JsonObject Merge(JsonObject? applied, JsonObject change)
    {
        ArgumentNullException.ThrowIfNull(change);
        var result = applied?.DeepClone() as JsonObject ?? [];

        foreach (var (key, value) in change)
        {
            if (Array.IndexOf(RowLists, key) >= 0)
            {
                result[key] = MergeRows(result[key] as JsonArray, value as JsonArray);
            }
            else
            {
                result[key] = MergeNode(result[key], value?.DeepClone(), [key]);
            }
        }

        foreach (var key in RowLists)
        {
            result[key] ??= new JsonArray();
        }
        return result;
    }

    /// <summary>Money, ammo and stat edits: one per row (inv, idx); a newer edit of the same row replaces the older
    /// one but keeps its <c>value</c>, the original the engine checks against.</summary>
    private static JsonArray MergeRows(JsonArray? existing, JsonArray? incoming)
    {
        var rows = new List<JsonObject>();
        foreach (var row in (existing ?? []).OfType<JsonObject>())
        {
            rows.Add((JsonObject)row.DeepClone());
        }

        foreach (var row in (incoming ?? []).OfType<JsonObject>())
        {
            var copy = (JsonObject)row.DeepClone();
            var match = rows.FindIndex(r => SameRow(r, copy));
            if (match < 0)
            {
                rows.Add(copy);
                continue;
            }
            copy["value"] = rows[match]["value"]?.DeepClone();
            if (JsonNode.DeepEquals(copy["value"], copy["newValue"]))
            {
                rows.RemoveAt(match);        // set back to the original: no edit left
            }
            else
            {
                rows[match] = copy;
            }
        }

        var array = new JsonArray();
        foreach (var row in rows)
        {
            array.Add(row);
        }
        return array;
    }

    private static bool SameRow(JsonObject a, JsonObject b) =>
        a.ContainsKey("inv") && a.ContainsKey("idx")
            ? JsonNode.DeepEquals(a["inv"], b["inv"]) && JsonNode.DeepEquals(a["idx"], b["idx"])
            : JsonNode.DeepEquals(a["base"], b["base"]) && JsonNode.DeepEquals(a["qual"], b["qual"]) && JsonNode.DeepEquals(a["owner"], b["owner"]);

    private static JsonNode? MergeNode(JsonNode? existing, JsonNode? incoming, string[] path)
    {
        if (ReplacePaths.Any(p => p.SequenceEqual(path)))
        {
            return incoming;
        }

        // "all" covers any list of ids, and a list added to "all" stays "all".
        if (IsAll(incoming) || IsAll(existing) && incoming is JsonArray)
        {
            return JsonValue.Create("all");
        }

        if (existing is JsonObject left && incoming is JsonObject right)
        {
            foreach (var (key, value) in right)
            {
                left[key] = MergeNode(left[key]?.DeepClone(), value?.DeepClone(), [.. path, key]);
            }
            return left.DeepClone();
        }

        if (KeyedPaths.Any(p => p.SequenceEqual(path)) && incoming is JsonArray news)
        {
            var merged = new JsonArray();
            var replaced = news.OfType<JsonObject>().Select(n => n["key"]).ToList();
            foreach (var old in (existing as JsonArray ?? []).OfType<JsonObject>())
            {
                if (!replaced.Any(k => JsonNode.DeepEquals(k, old["key"])))
                {
                    merged.Add(old.DeepClone());
                }
            }
            foreach (var n in news)
            {
                merged.Add(n?.DeepClone());
            }
            return merged;
        }

        if (existing is JsonArray a && incoming is JsonArray b)
        {
            var appended = AppendPaths.Any(p => p.SequenceEqual(path));
            var merged = new JsonArray();
            foreach (var item in a)
            {
                merged.Add(item?.DeepClone());
            }
            foreach (var item in b)
            {
                if (appended || !merged.Any(m => JsonNode.DeepEquals(m, item)))
                {
                    merged.Add(item?.DeepClone());
                }
            }
            return merged;
        }

        // A scalar, or a new kind of value: the newer choice wins (a teleport, a time of day).
        return incoming;
    }

    private static bool IsAll(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<string>(out var s) && s == "all";
}
