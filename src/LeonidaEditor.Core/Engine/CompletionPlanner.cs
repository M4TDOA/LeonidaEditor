using System.Text.Json.Nodes;

namespace LeonidaEditor.Core.Engine;

/// <summary>
/// Turns the game's 100% checklist (GET /api/completion) into a completion edit. Only the lines the
/// engine writes the way a played save holds them are offered; lines that have to be played (the
/// story, optional tasks, gang clears) and the engine's experimental lines are left out.
/// </summary>
public static class CompletionPlanner
{
    private enum Kind { Robbery, Fence, Collectible, Feature, Compendium, Activity }

    private sealed record Pick(Kind Kind, string Part, string Value);

    private static readonly Dictionary<string, Pick> Lines = new(StringComparer.Ordinal)
    {
        ["bankjobs"] = new(Kind.Robbery, "robberies", "bankjobs"),
        ["paydayloans"] = new(Kind.Robbery, "robberies", "paydayloans"),
        ["smashngrabs"] = new(Kind.Robbery, "robberies", "smashngrabs"),
        ["stickups"] = new(Kind.Robbery, "robberies", "stickups"),
        ["vaults"] = new(Kind.Robbery, "robberies", "vaults"),
        ["narcotics"] = new(Kind.Fence, "fencing", "narcotics"),
        ["jewelry"] = new(Kind.Fence, "fencing", "jewelry"),
        ["markedbills"] = new(Kind.Fence, "fencing", "markedbills"),
        ["vehiclesfenced"] = new(Kind.Fence, "fencing", "vehicles"),
        ["cardsets"] = new(Kind.Collectible, "collectibles", "cards"),
        ["magazines"] = new(Kind.Collectible, "collectibles", "magazines"),
        ["styles"] = new(Kind.Collectible, "collectibles", "watches"),
        ["meditation"] = new(Kind.Feature, "activities", ""),
        ["hoops"] = new(Kind.Feature, "hoops", ""),
        ["vehicles"] = new(Kind.Feature, "vehicles", ""),
        ["challenges"] = new(Kind.Feature, "challenges", ""),
        ["animals"] = new(Kind.Compendium, "compendium", "animals"),
        ["weapons"] = new(Kind.Compendium, "compendium", "weapons"),
        ["races"] = new(Kind.Activity, "activities2", "races"),
        ["racechallenges"] = new(Kind.Activity, "activities2", "racechallenges"),
        ["shootingranges"] = new(Kind.Activity, "activities2", "shootingranges"),
        ["videogames"] = new(Kind.Activity, "activities2", "videogames"),
        ["pool"] = new(Kind.Activity, "activities2", "pool"),
        ["minigolf"] = new(Kind.Activity, "activities2", "minigolf"),
        ["drones"] = new(Kind.Activity, "activities2", "drones"),
    };

    /// <summary>Whether a checklist line can be completed from here on this save.</summary>
    public static bool CanComplete(JsonNode? completion, string key, bool done) =>
        !done && Lines.TryGetValue(key, out var pick) && completion?[pick.Part] is JsonObject && !Blocked(completion, pick);

    /// <summary>The edit for one checklist line, or null when it can't be completed here.</summary>
    public static JsonObject? ForLine(JsonNode? completion, string key)
    {
        if (!Lines.TryGetValue(key, out var pick) || completion?[pick.Part] is not JsonObject || Blocked(completion, pick))
        {
            return null;
        }
        var edit = new JsonObject();
        Add(edit, pick);
        return Wrap(edit);
    }

    /// <summary>Every line that can be completed, with the map discoveries and gym memberships still open.
    /// With <paramref name="only"/> (the lines the engine's preview showed going up), just those lines.
    /// Null when there's nothing left to do.</summary>
    public static JsonObject? Everything(JsonNode? completion, out int lines, IReadOnlySet<string>? only = null)
    {
        lines = 0;
        var edit = new JsonObject();
        foreach (var key in Candidates(completion))
        {
            if (only is null || only.Contains(key))
            {
                Add(edit, Lines[key]);
                lines++;
            }
        }
        if (completion?["discovery"]?["possible"] is JsonArray { Count: > 0 })
        {
            edit["discovery"] = new JsonObject { ["categories"] = "all" };
        }
        if (EngineState.ReadInt(completion?["gyms"]?["possible"]) > 0)
        {
            edit["gyms"] = new JsonObject { ["gyms"] = "all" };
        }
        return edit.Count == 0 ? null : Wrap(edit);
    }

    /// <summary>The checklist lines not done yet that this planner knows how to complete.</summary>
    public static IEnumerable<string> Candidates(JsonNode? completion) =>
        WeaponsReader.Items(completion?["checklist"]?["lines"])
            .Select(l => (Key: EngineState.ReadString(l["key"]) ?? "",
                          Done: EngineState.ReadBool(l["done"]) == true || EngineState.ReadDouble(l["percent"]) >= 100))
            .Where(l => CanComplete(completion, l.Key, l.Done))
            .Select(l => l.Key);

    /// <summary>The body for POST /api/preview: every candidate line at once, to see which really move.</summary>
    public static JsonObject PreviewBody(JsonNode? completion, string file) => new()
    {
        ["file"] = file,
        ["completion"] = Everything(completion, out _)?["completion"]?.DeepClone() ?? new JsonObject(),
    };

    /// <summary>The checklist lines whose figure the preview shows going up: the ones an edit really changes.
    /// Lines the save can't take yet (things held in gang hideouts, places already all found) stay where they are.</summary>
    public static IReadOnlySet<string> Improved(JsonNode? completion, JsonNode? preview)
    {
        var before = WeaponsReader.Items(completion?["checklist"]?["lines"])
            .ToDictionary(l => EngineState.ReadString(l["key"]) ?? "", Figure, StringComparer.Ordinal);
        var up = new HashSet<string>(StringComparer.Ordinal);
        if (EngineState.ReadBool(preview?["ok"]) != true)
        {
            return up;
        }
        foreach (var l in WeaponsReader.Items(preview?["lines"]))
        {
            var key = EngineState.ReadString(l["key"]) ?? "";
            if (before.TryGetValue(key, out var was) && Figure(l) > was + 1e-9)
            {
                up.Add(key);
            }
        }
        return up;
    }

    private static double Figure(JsonNode l) =>
        EngineState.ReadDouble(l["value"]) ?? EngineState.ReadDouble(l["percent"]) ?? (EngineState.ReadBool(l["done"]) == true ? 1e9 : 0);

    private static JsonObject Wrap(JsonObject edit) => new() { ["completion"] = edit };

    private static bool Blocked(JsonNode completion, Pick pick) =>
        pick.Kind == Kind.Collectible
        && WeaponsReader.Items(completion["collectibles"]?["categories"])
            .Any(c => EngineState.ReadString(c["key"]) == pick.Value && EngineState.ReadString(c["blocked"]) is { Length: > 0 });

    private static void Add(JsonObject edit, Pick pick)
    {
        switch (pick.Kind)
        {
            case Kind.Robbery:
                AddTo(edit, pick.Part, "lines", pick.Value)["vaults"] = "large";
                break;
            case Kind.Fence:
                AddTo(edit, pick.Part, "lines", pick.Value)["character"] = "lucia";
                break;
            case Kind.Collectible:
                var c = AddTo(edit, pick.Part, "categories", pick.Value);
                c["card_items"] = "skip";
                c["watch_items"] = "skip";
                break;
            case Kind.Compendium:
                AddTo(edit, pick.Part, "groups", pick.Value);
                break;
            case Kind.Activity:
                AddTo(edit, pick.Part, "lines", pick.Value);
                break;
            case Kind.Feature:
                edit[pick.Part] = pick.Part switch
                {
                    "activities" => new JsonObject { ["spots"] = "all", ["character"] = "lucia" },
                    "hoops" => new JsonObject { ["hoops"] = "all", ["scored"] = true, ["county_counters"] = "update" },
                    "vehicles" => new JsonObject { ["count"] = "min" },
                    _ => new JsonObject { ["categories"] = "all" },
                };
                break;
        }
    }

    private static JsonObject AddTo(JsonObject edit, string part, string list, string value)
    {
        if (edit[part] is not JsonObject obj)
        {
            obj = new JsonObject();
            edit[part] = obj;
        }
        if (obj[list] is not JsonArray items)
        {
            items = [];
            obj[list] = items;
        }
        if (!items.Any(i => EngineState.ReadString(i) == value))
        {
            items.Add(value);
        }
        return obj;
    }
}
