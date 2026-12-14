using System.Text.Json.Nodes;

namespace LeonidaEditor.Core.Engine;

/// <summary>A part of the waiting edits that can be removed on its own: the top-level keys it covers.</summary>
public sealed record EditGroup(string Label, IReadOnlyList<string> Keys, int Count);

/// <summary>
/// Groups a save's waiting edits (the slot's "applied" object) by area, so the user can review them and
/// drop one area without losing the rest. The engine always applies the full set of edits to the
/// original save, so removing a group means sending the remaining set again.
/// </summary>
public static class EditGroups
{
    private static readonly (string Label, string[] Keys)[] Areas =
    [
        ("Money and ammo", ["money", "ammo", "stats", "missingAmmo"]),
        ("Weapons and items", ["guns", "consumables", "items", "meter", "vest", "removeItems"]),
        ("Vehicles and garages", ["garage"]),
        ("World, phone and player", ["world"]),
        ("Cheats", ["cheats"]),
        ("Progress", ["completion"]),
        ("Looks and wardrobe", ["removeClothing", "tattoos", "barber", "charLooks", "nails", "storyHair"]),
    ];

    /// <summary>Keys that are settings sent along with edits, not edits themselves.</summary>
    private static readonly HashSet<string> NotEdits = new(StringComparer.Ordinal) { "slot", "selectionId", "experimental", "file" };

    public static IReadOnlyList<EditGroup> Read(JsonObject? applied)
    {
        if (applied is null)
        {
            return [];
        }
        var present = applied.Where(p => !NotEdits.Contains(p.Key) && HasContent(p.Value)).Select(p => p.Key).ToList();
        var groups = new List<EditGroup>();
        foreach (var (label, keys) in Areas)
        {
            var mine = keys.Where(present.Contains).ToList();
            if (mine.Count > 0)
            {
                groups.Add(new EditGroup(label, mine, mine.Sum(k => Count(applied[k]))));
            }
        }
        var known = Areas.SelectMany(a => a.Keys).ToHashSet(StringComparer.Ordinal);
        foreach (var other in present.Where(k => !known.Contains(k)))
        {
            groups.Add(new EditGroup("Other changes (" + other + ")", [other], Count(applied[other])));
        }
        return groups;
    }

    /// <summary>The waiting edits without this group; null when nothing would be left.</summary>
    public static JsonObject? Without(JsonObject applied, EditGroup group)
    {
        ArgumentNullException.ThrowIfNull(applied);
        ArgumentNullException.ThrowIfNull(group);
        var rest = new JsonObject();
        foreach (var (key, value) in applied)
        {
            if (!group.Keys.Contains(key) && !NotEdits.Contains(key))
            {
                rest[key] = value?.DeepClone();
            }
        }
        return rest.Any(p => HasContent(p.Value)) ? rest : null;
    }

    private static bool HasContent(JsonNode? n) => n switch
    {
        null => false,
        JsonArray a => a.Count > 0,
        JsonObject o => o.Any(p => p.Key != "experimental" && HasContent(p.Value)),
        _ => true,
    };

    /// <summary>Roughly how many separate changes a part holds (list entries, or keys of an object).</summary>
    private static int Count(JsonNode? n) => n switch
    {
        JsonArray a => a.Count,
        JsonObject o => o.Where(p => p.Key != "experimental").Sum(p => Math.Max(1, p.Value is JsonArray a2 ? a2.Count : 1)),
        null => 0,
        _ => 1,
    };
}
