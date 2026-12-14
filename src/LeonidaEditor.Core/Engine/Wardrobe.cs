using System.Text.Json.Nodes;

namespace LeonidaEditor.Core.Engine;

public sealed record PlayerCharacter(string Key, string Name);

/// <summary>A garment or accessory the engine can add. <see cref="Experimental"/>: only seen in edited saves,
/// so the game may drop it. <see cref="Note"/>: a story, edition or watch caveat, in plain words.</summary>
public sealed record WardrobeItem(string Id, string Name, string Category, bool Lucia, bool Jason, bool Experimental, string? Note);

public sealed record WardrobeInfo(
    IReadOnlyList<PlayerCharacter> Characters,
    IReadOnlyList<WardrobeItem> Items,
    IReadOnlyDictionary<string, IReadOnlySet<string>> Have,
    IReadOnlyDictionary<string, IReadOnlyList<WardrobeItem>> Removable);

/// <summary>Reads GET /api/items (what each character has) and GET /api/items/catalog (what can be added).</summary>
public static class WardrobeReader
{
    /// <summary>The catalogue categories the Wardrobe shows, in this order, with their names. Gear, weapons,
    /// hair and tattoos have their own pages.</summary>
    public static readonly IReadOnlyList<(string Key, string Name)> Categories =
    [
        ("tops", "Tops"), ("bottoms", "Bottoms"), ("shoes", "Shoes"), ("hats", "Hats"), ("glasses", "Glasses"),
        ("jewellery", "Jewellery"), ("underwear", "Underwear"), ("bags", "Bags"), ("piercings", "Piercings"),
        ("cosmetics", "Make-up and nails"), ("phone", "Phone"),
    ];

    public static WardrobeInfo Read(JsonNode? items, JsonNode? catalog)
    {
        var characters = WeaponsReader.Items(items?["characters"])
            .Select(c => new PlayerCharacter(EngineState.ReadString(c["key"]) ?? "", EngineState.ReadString(c["name"]) ?? ""))
            .Where(c => c.Key is "lucia" or "jason")
            .ToList();
        var have = WeaponsReader.Items(items?["characters"]).ToDictionary(
            c => EngineState.ReadString(c["key"]) ?? "",
            c => (IReadOnlySet<string>)((c["have"] as JsonArray)?.Select(EngineState.ReadString).OfType<string>().ToHashSet() ?? []),
            StringComparer.Ordinal);

        var labels = catalog?["labels"] as JsonObject;
        var wanted = Categories.ToDictionary(c => c.Key, c => c.Name, StringComparer.Ordinal);
        var all = WeaponsReader.Items(catalog?["items"])
            .Select(i => ToItem(i, labels, wanted))
            .OfType<WardrobeItem>()
            .OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var byId = WeaponsReader.Items(catalog?["items"]).ToDictionary(i => EngineState.ReadString(i["id"]) ?? "", i => i, StringComparer.Ordinal);
        var removable = new Dictionary<string, IReadOnlyList<WardrobeItem>>(StringComparer.Ordinal);
        foreach (var c in characters)
        {
            removable[c.Key] = ((items?["removableClothing"]?[c.Key]?["items"] as JsonArray) ?? [])
                .Select(EngineState.ReadString).OfType<string>()
                .Select(id => byId.TryGetValue(id, out var i) ? ToItem(i, labels, null) : null)
                .OfType<WardrobeItem>()
                .OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }
        return new WardrobeInfo(characters, all, have, removable);
    }

    private static WardrobeItem? ToItem(JsonNode i, JsonObject? labels, Dictionary<string, string>? wanted)
    {
        var id = EngineState.ReadString(i["id"]);
        var cat = EngineState.ReadString(i["cat"]) ?? "";
        if (id is null || (wanted is not null && !wanted.ContainsKey(cat)))
        {
            return null;
        }
        var name = EngineState.ReadString(i["t"]) ?? EngineState.ReadString((labels?[id] as JsonArray)?.FirstOrDefault());
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;                    // an item the game has no name for isn't something to pick from a list
        }
        var who = EngineState.ReadString(i["c"]) ?? "";
        var tags = (i["tg"] as JsonArray)?.Select(EngineState.ReadString).OfType<string>().ToHashSet() ?? [];
        string? note = tags.Contains("story") ? "Story item: adding it before its mission may clash"
            : tags.Contains("edition") ? "Edition or bonus item"
            : tags.Contains("watch") ? "Luxury watch: owning it first may stop a gang hideout counting it"
            : null;
        var category = wanted is not null && wanted.TryGetValue(cat, out var n) ? n
            : Categories.FirstOrDefault(c => c.Key == cat).Name ?? "Other";
        return new WardrobeItem(id, name, category, who.Contains('L', StringComparison.Ordinal), who.Contains('J', StringComparison.Ordinal),
            !tags.Contains("game"), note);
    }
}

/// <summary>A choice the engine offers: an id and its name.</summary>
public sealed record LookOption(string Id, string Name);

/// <summary>One barber choice for a character: style, colour, brows, lashes, beard or beard colour.</summary>
public sealed record BarberKind(string Kind, string Label, string? Current, IReadOnlyList<LookOption> Options);

public sealed record Tattoo(string Id, string Name, string Who, bool Experimental);

public sealed record LookPreset(string Id, string Name, string? About);

public sealed record LooksInfo(
    IReadOnlyList<PlayerCharacter> Characters,
    IReadOnlyDictionary<string, IReadOnlyList<BarberKind>> Barber,
    IReadOnlyDictionary<string, string?> BarberProblem,
    IReadOnlyList<Tattoo> Tattoos,
    IReadOnlyDictionary<string, IReadOnlySet<string>> TattoosHave,
    IReadOnlyDictionary<string, IReadOnlyList<LookPreset>> Presets);

/// <summary>Reads the barber, tattoo and character-look parts of GET /api/items.</summary>
public static class LooksReader
{
    private static readonly Dictionary<string, string> KindNames = new(StringComparer.Ordinal)
    {
        ["style"] = "Hairstyle", ["colour"] = "Hair colour", ["brows"] = "Eyebrows", ["lashes"] = "Eyelashes",
        ["beard"] = "Beard", ["beardColour"] = "Beard colour",
    };

    public static LooksInfo Read(JsonNode? items)
    {
        var characters = new List<PlayerCharacter> { new("lucia", "Lucia"), new("jason", "Jason") };
        var barber = new Dictionary<string, IReadOnlyList<BarberKind>>(StringComparer.Ordinal);
        var problem = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var c in WeaponsReader.Items(items?["barber"]?["characters"]))
        {
            var who = EngineState.ReadString(c["key"]) ?? "";
            problem[who] = EngineState.ReadString(c["problem"]);
            var offer = items?["barber"]?["offer"]?[who] as JsonObject ?? [];
            barber[who] = offer
                .Where(k => KindNames.ContainsKey(k.Key))
                .Select(k => new BarberKind(
                    k.Key,
                    KindNames[k.Key],
                    EngineState.ReadString(c["current"]?[k.Key]?["id"]),
                    WeaponsReader.Items(k.Value)
                        .Select(o => new LookOption(EngineState.ReadString(o["id"]) ?? "", EngineState.ReadString(o["name"]) ?? ""))
                        .Where(o => o.Id.Length > 0 && o.Name.Length > 0)
                        .ToList()))
                .Where(k => k.Options.Count > 0)
                .ToList();
        }
        var tattoos = WeaponsReader.Items(items?["tattoos"]?["offer"])
            .Where(t => EngineState.ReadBool(t["retired"]) != true)
            .Select(t => new Tattoo(EngineState.ReadString(t["id"]) ?? "", EngineState.ReadString(t["name"]) ?? "",
                EngineState.ReadString(t["who"]) ?? "", EngineState.ReadString(t["way"]) != "game"))
            .Where(t => t.Id.Length > 0 && t.Name.Length > 0)
            .OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        var tattoosHave = characters.ToDictionary(
            c => c.Key,
            c => (IReadOnlySet<string>)((items?["tattoos"]?["characters"]?[c.Key]?["have"] as JsonObject)?.Select(p => p.Key).ToHashSet() ?? []),
            StringComparer.Ordinal);
        var presets = characters.ToDictionary(
            c => c.Key,
            c => (IReadOnlyList<LookPreset>)WeaponsReader.Items(items?["charLooks"]?["presets"]?[c.Key])
                .Select(p => new LookPreset(EngineState.ReadString(p["id"]) ?? "", EngineState.ReadString(p["name"]) ?? "", EngineState.ReadString(p["about"])))
                .Where(p => p.Id.Length > 0 && p.Name.Length > 0)
                .ToList(),
            StringComparer.Ordinal);
        return new LooksInfo(characters, barber, problem, tattoos, tattoosHave, presets);
    }
}
