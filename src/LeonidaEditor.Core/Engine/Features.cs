using System.Globalization;
using System.Text.Json.Nodes;

namespace LeonidaEditor.Core.Engine;

// Readers for the engine's per-save feature data (GET /api/slot, /api/world,
// /api/garage, /api/completion). Each reads what the native screens show and
// ignores the rest. A part the save can't show comes back empty with its reason.
// These read the save as downloaded; edits waiting to be sent are in `applied`.

public sealed record Character(string Key, string Name)
{
    public static string NameOf(string key) => key switch { "lucia" => "Lucia", "jason" => "Jason", _ => key };
}

// ---------------------------------------------------------------- weapons

public sealed record GunOffer(string Id, string Label, string Kind, bool Thrown);

public sealed record AmmoOffer(string Id, string Label, long Full);

public sealed record Consumable(string Id, string Label, long Value, long Max)
{
    public bool IsFull => Value >= Max;
}

public sealed record CharacterWeapons(
    string Key,
    string Name,
    string? Problem,
    IReadOnlyList<GunOffer> Guns,
    int GunsOwned,
    IReadOnlyList<AmmoOffer> MissingAmmo,
    IReadOnlyList<Consumable> Consumables);

public static class WeaponsReader
{
    /// <summary>From GET /api/slot: guns that can be added (verified ones only), missing ammo types, consumables.</summary>
    public static IReadOnlyList<CharacterWeapons> Read(JsonNode? slot)
    {
        var result = new List<CharacterWeapons>();
        foreach (var key in new[] { "lucia", "jason" })
        {
            var guns = Find(slot?["guns"]?["characters"], key);
            var ammo = Find(slot?["missingAmmo"]?["characters"], key);
            var cons = Find(slot?["consumables"]?["characters"], key);
            if (guns is null && ammo is null && cons is null)
            {
                continue;
            }

            result.Add(new CharacterWeapons(
                key,
                Character.NameOf(key),
                EngineState.ReadString(guns?["problem"]) ?? EngineState.ReadString(slot?["errors"]?["guns"]),
                Items(guns?["offered"]).Select(g => new GunOffer(
                    EngineState.ReadString(g["id"]) ?? "",
                    Label(g),
                    EngineState.ReadString(g["kind"]) is { Length: > 0 } k ? k : Title(EngineState.ReadString(g["type"])),
                    EngineState.ReadBool(g["thrown"]) ?? false)).Where(g => g.Id.Length > 0).ToList(),
                guns?["owned"] is JsonArray owned ? owned.Count : 0,
                Items(ammo?["missing"]).Select(a => new AmmoOffer(
                    EngineState.ReadString(a["id"]) ?? "", Label(a), EngineState.ReadLong(a["full"]) ?? 0)).ToList(),
                Items(cons?["consumables"]).Select(c => new Consumable(
                    EngineState.ReadString(c["id"]) ?? "", Label(c),
                    EngineState.ReadLong(c["value"]) ?? 0, EngineState.ReadLong(c["max"]) ?? 0)).ToList()));
        }
        return result;
    }

    internal static JsonObject? Find(JsonNode? characters, string key) =>
        (characters as JsonArray)?.OfType<JsonObject>().FirstOrDefault(c => EngineState.ReadString(c["key"]) == key);

    internal static IEnumerable<JsonObject> Items(JsonNode? list) => (list as JsonArray)?.OfType<JsonObject>() ?? [];

    internal static string Label(JsonObject o) =>
        EngineState.ReadString(o["label"]) is { Length: > 0 } l ? l : EngineState.ReadString(o["name"]) ?? "?";

    internal static string Title(string? s) =>
        string.IsNullOrEmpty(s) ? "" : char.ToUpper(s[0], CultureInfo.InvariantCulture) + s[1..].Replace('_', ' ');
}

// ---------------------------------------------------------------- garage

public sealed record CarModel(string Model, string Label, string Class, bool Owned)
{
    /// <summary>Added with the police look (its lights, livery and siren).</summary>
    public bool Police { get; init; }

    /// <summary>A police variant's key, sent with <see cref="Police"/>.</summary>
    public string? Variant { get; init; }

    /// <summary>An unmarked police build (the record on the model's police spec), not a police look.</summary>
    public bool PoliceSpec { get; init; }

    /// <summary>The engine only adds it with experimental on (aircraft, boats and other vehicles the story
    /// never lets you garage).</summary>
    public bool Experimental { get; init; }
}

/// <summary>A paint finish the engine can put on a car (experimental).</summary>
public sealed record PaintFinish(string Item, string Name);

/// <summary>A garage you own, and whether the engine can take it out of the save (experimental).</summary>
public sealed record OwnedProperty(string Id, string Label, bool Removable, string? Why);

/// <summary>One mod slot of a model: its parts as (hex, name), and whether it can be left empty.</summary>
public sealed record ModSlot(string Slot, string Label, IReadOnlyList<(string Part, string Name)> Options, bool Nullable);

public static class ModCatalogReader
{
    /// <summary>From GET /api/garage/mods?model=X: that model's slots, with the parts named. Slots with a single
    /// choice and nothing to change are left out.</summary>
    public static IReadOnlyList<ModSlot> Read(JsonNode? catalogue, string model)
    {
        var names = catalogue?["names"] as JsonObject;
        return WeaponsReader.Items(catalogue?["models"]?[model])
            .Select(s => new ModSlot(
                EngineState.ReadString(s["slot"]) ?? "",
                EngineState.ReadString(s["label"]) ?? "",
                (s["options"] as JsonArray ?? [])
                    .Select(EngineState.ReadString).OfType<string>()
                    .Select(p => (p, EngineState.ReadString(names?[p]) is { Length: > 0 } n ? n : "Part " + p))
                    .ToList(),
                EngineState.ReadBool(s["nullable"]) == true))
            .Where(s => s.Slot.Length > 0 && (s.Options.Count > 1 || (s.Options.Count == 1 && s.Nullable)))
            .ToList();
    }
}

public sealed record GarageInfo(string? Problem, int FreeSpots, int MaxVehicles, IReadOnlyList<CarModel> Cars, IReadOnlyList<string> Classes)
{
    /// <summary>The vehicles already in the save.</summary>
    public IReadOnlyList<OwnedCar> Owned { get; init; } = [];

    /// <summary>Upgrades the engine can fit (turbo, transmission, nitrous), as (id, label).</summary>
    public IReadOnlyList<(string Id, string Label)> Upgrades { get; init; } = [];

    /// <summary>Characters a plate may use.</summary>
    public string PlateChars { get; init; } = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

    public int PlateLength { get; init; } = 8;

    /// <summary>Police and emergency vehicles, added with their police look.</summary>
    public IReadOnlyList<CarModel> Police { get; init; } = [];

    /// <summary>Aircraft, boats, military and the other vehicles the story never lets you garage (experimental).</summary>
    public IReadOnlyList<CarModel> Special { get; init; } = [];

    public IReadOnlyList<PaintFinish> Finishes { get; init; } = [];

    public IReadOnlyList<OwnedProperty> Properties { get; init; } = [];
}

/// <summary>
/// A vehicle in the save, with what the engine says can be changed on it. Each
/// <c>Can…</c> flag comes from the engine (plateEdit, upgradeEdit, conditionEdit,
/// trackerEdit), so the app never offers an edit the engine would refuse.
/// </summary>
public sealed record OwnedCar(
    string Key,
    string Label,
    string Where,
    string? Owner,
    string? Plate,
    bool CanPlate,
    bool CanUpgrade,
    IReadOnlyList<string> Fitted,
    bool CanService,
    bool NeedsService,
    bool CanUntrack,
    bool Tracked)
{
    public string Model { get; init; } = "";

    /// <summary>The engine can change its visible parts (experimental).</summary>
    public bool CanMod { get; init; }

    /// <summary>The engine can change its paint finish (experimental).</summary>
    public bool CanPaint { get; init; }

    public string? Finish { get; init; }
    public string? FinishName { get; init; }

    /// <summary>The part in each mod slot now (null: empty).</summary>
    public IReadOnlyDictionary<string, string?> Parts { get; init; } = new Dictionary<string, string?>();
}

public static class GarageReader
{
    /// <summary>
    /// From GET /api/garage. Offers the road cars the game has garaged in its own
    /// saves (tag garage_seen), leaving out paid edition cars and any model the
    /// engine warns can crash the game. Police, military, aircraft and boats stay
    /// in the engine, where they're marked experimental.
    /// </summary>
    public static GarageInfo Read(JsonNode? garage)
    {
        var cars = WeaponsReader.Items(garage?["catalogue"])
            .Where(c => EngineState.ReadString(c["tag"]) == "garage_seen"
                        && c["edition"] is null
                        && c["editionCar"] is null
                        && EngineState.ReadBool(c["crashWarn"]) != true
                        && EngineState.ReadBool(c["crashWarnSpec"]) != true)
            .Select(c => new CarModel(
                EngineState.ReadString(c["model"]) ?? "",
                WeaponsReader.Label(c),
                EngineState.ReadString(c["class"]) ?? "Other",
                EngineState.ReadBool(c["owned"]) ?? false))
            .Where(c => c.Model.Length > 0)
            .OrderBy(c => c.Label, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        var free = WeaponsReader.Items(garage?["spots"]).Count(s => EngineState.ReadBool(s["free"]) == true
                                                                    && EngineState.ReadBool(s["experimental"]) != true);
        var supported = (garage?["upgrades"]?["supported"] as JsonArray)?.Select(EngineState.ReadString).OfType<string>().ToHashSet() ?? [];
        var upgrades = WeaponsReader.Items(garage?["upgrades"]?["items"])
            .Select(u => (Id: EngineState.ReadString(u["id"]) ?? "", Label: EngineState.ReadString(u["label"]) ?? ""))
            .Where(u => supported.Contains(u.Id) && u.Label.Length > 0)
            .ToList();

        var owned = WeaponsReader.Items(garage?["vehicles"])
            .Where(v => EngineState.ReadString(v["key"]) is { Length: > 0 })
            .Select(v =>
            {
                var condition = v["condition"];
                var needsService = EngineState.ReadBool(condition?["damaged"]) == true
                                   || EngineState.ReadDouble(condition?["fuel"]) < 0.99
                                   || EngineState.ReadDouble(condition?["dirt"]) > 0.01;
                return new OwnedCar(
                    EngineState.ReadString(v["key"])!,
                    WeaponsReader.Label(v),
                    WhereText(v),
                    EngineState.ReadString(v["owner"]),
                    EngineState.ReadString(v["plate"]),
                    EngineState.ReadBool(v["plateEdit"]) == true,
                    EngineState.ReadBool(v["upgradeEdit"]) == true,
                    (v["upgrades"] as JsonArray)?.Select(EngineState.ReadString).OfType<string>().ToList() ?? [],
                    EngineState.ReadBool(v["conditionEdit"]) == true,
                    needsService,
                    EngineState.ReadBool(v["trackerEdit"]) == true,
                    EngineState.ReadBool(v["tracked"]) == true)
                {
                    Model = EngineState.ReadString(v["model"]) ?? "",
                    CanMod = EngineState.ReadBool(v["modEdit"]) == true,
                    CanPaint = EngineState.ReadBool(v["paintFinish"]?["edit"]) == true,
                    Finish = EngineState.ReadString(v["paintFinish"]?["item"]),
                    FinishName = EngineState.ReadString(v["paintFinish"]?["name"]),
                    Parts = (v["mods"]?["slots"] as JsonObject ?? [])
                        .ToDictionary(p => p.Key, p => EngineState.ReadString(p.Value?["part"])),
                };
            })
            .OrderBy(c => c.Label, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

        return new GarageInfo(
            EngineState.ReadString(garage?["problem"]),
            free,
            EngineState.ReadInt(garage?["maxVehicles"]) ?? 40,
            cars,
            cars.Select(c => c.Class).Distinct().Order(StringComparer.CurrentCultureIgnoreCase).ToList())
        {
            Owned = owned,
            Upgrades = upgrades,
            PlateChars = EngineState.ReadString(garage?["plates"]?["chars"]) ?? "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789",
            PlateLength = EngineState.ReadInt(garage?["plates"]?["length"]) ?? 8,
            Police = WeaponsReader.Items(garage?["policeLooks"])
                .Select(p => new CarModel(EngineState.ReadString(p["model"]) ?? "", EngineState.ReadString(p["label"]) ?? "", "Police and emergency", false)
                {
                    Police = EngineState.ReadBool(p["policeSpec"]) != true,
                    PoliceSpec = EngineState.ReadBool(p["policeSpec"]) == true,
                    Variant = EngineState.ReadString(p["variant"]),
                    Experimental = EngineState.ReadBool(p["experimental"]) == true,
                })
                .Where(p => p.Model.Length > 0 && p.Label.Length > 0)
                .OrderBy(p => p.Label, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            Special = WeaponsReader.Items(garage?["catalogue"])
                .Where(c => EngineState.ReadString(c["tag"]) == "garage_unseen"
                            && EngineState.ReadBool(c["crashWarn"]) != true
                            && EngineState.ReadString(c["class"]) is not ("Trailers" or "Trains" or "Unclassified"))
                .Select(c => new CarModel(EngineState.ReadString(c["model"]) ?? "", WeaponsReader.Label(c), EngineState.ReadString(c["class"]) ?? "Other",
                    EngineState.ReadBool(c["owned"]) ?? false) { Experimental = true })
                .Where(c => c.Model.Length > 0)
                .OrderBy(c => c.Label, StringComparer.CurrentCultureIgnoreCase)
                .ToList(),
            Finishes = WeaponsReader.Items(garage?["paintFinishes"]?["items"])
                .Select(f => new PaintFinish(EngineState.ReadString(f["item"]) ?? "", EngineState.ReadString(f["name"]) ?? ""))
                .Where(f => f.Item.Length > 0 && f.Name.Length > 0)
                .ToList(),
            Properties = WeaponsReader.Items(garage?["properties"])
                .Where(p => EngineState.ReadBool(p["owned"]) == true)
                .Select(p => new OwnedProperty(
                    EngineState.ReadString(p["id"]) ?? "",
                    EngineState.ReadString(p["name"]) is { Length: > 0 } n ? n : EngineState.ReadString(p["label"]) ?? "",
                    EngineState.ReadBool(p["removal"]?["removable"]) == true,
                    EngineState.ReadString(p["removal"]?["detail"])))
                .Where(p => p.Id.Length > 0)
                .ToList(),
        };
    }

    private static string WhereText(JsonNode v) => EngineState.ReadString(v["where"]) switch
    {
        "storage" => "In storage",
        "exclusive" => "Story vehicle",
        "parked" or "garage" => "Parked in a garage",
        "street" => "Out on the street",
        { } other => char.ToUpperInvariant(other[0]) + other[1..],
        null => "",
    };

    /// <summary>Makes a plate the way the engine takes it: upper case, only the allowed characters, at most
    /// <paramref name="length"/> long (spaces kept). Returns null when nothing usable is left.</summary>
    public static string? CleanPlate(string? text, string chars, int length)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }
        var kept = new string(text.ToUpperInvariant().Where(c => c == ' ' || chars.Contains(c)).ToArray()).Trim();
        if (kept.Length == 0)
        {
            return null;
        }
        return kept.Length > length ? kept[..length].TrimEnd() : kept;
    }
}

// ---------------------------------------------------------------- teleport

public sealed record TeleportSpot(string Id, string Label, string Area, bool IsSaveSpot);

public sealed record TeleportInfo(string? Problem, string? Character, string? Area, string? Nearest, IReadOnlyList<TeleportSpot> Spots, IReadOnlyList<string> Areas);

public static class TeleportReader
{
    public static TeleportInfo Read(JsonNode? world)
    {
        var t = world?["teleport"];
        var spots = WeaponsReader.Items(t?["spots"])
            .Select(s => new TeleportSpot(
                EngineState.ReadString(s["id"]) ?? "",
                WeaponsReader.Label(s),
                EngineState.ReadString(s["area"]) ?? "",
                EngineState.ReadString(s["kind"]) == "save"))
            .Where(s => s.Id.Length > 0)
            .OrderBy(s => s.Area, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(s => s.IsSaveSpot)
            .ThenBy(s => s.Label, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
        return new TeleportInfo(
            EngineState.ReadString(t?["problem"]) ?? EngineState.ReadString(world?["errors"]?["teleport"]),
            EngineState.ReadString(t?["character"]),
            EngineState.ReadString(t?["area"]),
            t?["nearest"] is JsonObject n ? WeaponsReader.Label(n) : null,
            spots,
            spots.Select(s => s.Area).Where(a => a.Length > 0).Distinct().Order(StringComparer.CurrentCultureIgnoreCase).ToList());
    }
}

// ---------------------------------------------------------------- player

public sealed record PhoneInfo(int ContactsMissing, int NewsUnread, bool CanMarkNewsRead);

public static class PhoneReader
{
    /// <summary>From GET /api/world: contacts the engine can put on the phones (add and restore), and unread news.</summary>
    public static PhoneInfo Read(JsonNode? world) => new(
        WeaponsReader.Items(world?["contacts"]?["add"]).Count() + WeaponsReader.Items(world?["contacts"]?["restore"]).Count(),
        EngineState.ReadInt(world?["news"]?["unread"]) ?? 0,
        EngineState.ReadBool(world?["news"]?["canMarkRead"]) == true);

    /// <summary>The contact ids to send: {"add": [...], "restore": [...]}, as the engine offered them.</summary>
    public static JsonObject AllContacts(JsonNode? world)
    {
        static JsonArray Ids(JsonNode? list)
        {
            var a = new JsonArray();
            foreach (var id in WeaponsReader.Items(list).Select(x => EngineState.ReadString(x["id"])).OfType<string>())
            {
                a.Add(id);
            }
            return a;
        }
        return new JsonObject { ["add"] = Ids(world?["contacts"]?["add"]), ["restore"] = Ids(world?["contacts"]?["restore"]) };
    }
}

public sealed record CharacterStats(string Key, string Name, long Meter, long SkillsLowest, string VestState, bool LevelsMaxed, bool CapacitiesMaxed);

public sealed record PlayerInfo(
    int? Hour,
    int? Minute,
    double? Health,
    double? HealthMax,
    int MapMissing,
    int MapTotal,
    int RadioLocked,
    bool VaultLocked,
    IReadOnlyList<CharacterStats> Characters,
    string? Problem);

public static class PlayerReader
{
    public static PlayerInfo Read(JsonNode? world)
    {
        var characters = new List<CharacterStats>();
        foreach (var c in WeaponsReader.Items(world?["player"]?["characters"]))
        {
            var key = EngineState.ReadString(c["key"]) ?? "";
            var levels = WeaponsReader.Find(world?["levels"]?["characters"], key);
            var growth = WeaponsReader.Find(world?["growth"]?["characters"], key);
            var skills = (c["skills"] as JsonArray)?.Select(EngineState.ReadLong).Where(v => v is not null).Select(v => v!.Value).ToList() ?? [];
            characters.Add(new CharacterStats(
                key,
                Character.NameOf(key),
                EngineState.ReadLong(c["meter"]) ?? 0,
                skills.Count > 0 ? skills.Min() : 0,
                EngineState.ReadString(c["vest"]?["state"]) ?? "unknown",
                (levels?["levels"] as JsonObject)?.All(l => EngineState.ReadLong(l.Value?["value"]) >= EngineState.ReadLong(l.Value?["max"])) ?? true,
                (growth?["capacities"] as JsonObject)?.All(g => EngineState.ReadLong(g.Value?["value"]) >= 100) ?? true));
        }

        return new PlayerInfo(
            EngineState.ReadInt(world?["clock"]?["hour"]),
            EngineState.ReadInt(world?["clock"]?["minute"]),
            EngineState.ReadDouble(world?["health"]),
            EngineState.ReadDouble(world?["healthMax"]),
            world?["fog"]?["missing"] is JsonArray missing ? missing.Count : EngineState.ReadInt(world?["fog"]?["missing"]) ?? 0,
            EngineState.ReadInt(world?["fog"]?["mapTotal"]) ?? 0,
            EngineState.ReadInt(world?["radio"]?["lockedMusic"]) ?? 0,
            world?["radio"]?["vault"] is JsonObject v && EngineState.ReadBool(v["unlocked"]) == false && EngineState.ReadBool(v["canUnlock"]) == true,
            characters,
            EngineState.ReadString(world?["player"]?["problem"]));
    }
}

// ---------------------------------------------------------------- cheats and progress

public sealed record CheatInfo(string Id, string Name, string Effect, string Condition, IReadOnlyList<string> Buttons, bool Unlocked)
{
    public string ButtonText => string.Join("  ", Buttons.Select(b => b switch
    {
        "UP" => "↑", "DOWN" => "↓", "LEFT" => "←", "RIGHT" => "→", _ => b,
    }));

    /// <summary>For screen readers: "up, right, down, left".</summary>
    public string ButtonWords => string.Join(", ", Buttons.Select(b => b.ToLowerInvariant()));
}

public sealed record CheatsInfo(string? Problem, int Unlocked, int Total, bool StoryFlagSet, IReadOnlyList<CheatInfo> Cheats);

public sealed record ChecklistLine(string Label, string Section, double Percent, string ValueText, bool Done)
{
    public string Key { get; init; } = "";
}

public sealed record ProgressInfo(double? Overall, IReadOnlyList<ChecklistLine> Lines, string? Problem);

public static class CompletionReader
{
    public static CheatsInfo ReadCheats(JsonNode? completion)
    {
        var c = completion?["cheats"];
        var list = WeaponsReader.Items(c?["cheats"])
            .Select(x => new CheatInfo(
                EngineState.ReadString(x["id"]) ?? "",
                EngineState.ReadString(x["name"]) ?? "Cheat",
                EngineState.ReadString(x["effect"]) ?? "",
                EngineState.ReadString(x["condition"]) ?? "",
                (x["buttons"] as JsonArray)?.Select(EngineState.ReadString).OfType<string>().ToList() ?? [],
                EngineState.ReadBool(x["unlocked"]) ?? false))
            .Where(x => x.Id.Length > 0)
            .ToList();
        return new CheatsInfo(
            EngineState.ReadString(c?["problem"]) ?? EngineState.ReadString(completion?["errors"]?["cheats"]),
            list.Count(x => x.Unlocked),
            list.Count,
            EngineState.ReadBool(c?["storyFlag"]?["set"]) ?? false,
            list);
    }

    public static ProgressInfo ReadProgress(JsonNode? completion)
    {
        var cl = completion?["checklist"];
        var lines = WeaponsReader.Items(cl?["lines"]).Select(l =>
        {
            var percent = EngineState.ReadDouble(l["percent"]) ?? 0;
            var value = EngineState.ReadDouble(l["shown"]) ?? EngineState.ReadDouble(l["value"]);
            var of = EngineState.ReadDouble(l["of"]);
            var text = EngineState.ReadString(l["unit"]) == "count" && of is { } total
                ? $"{value?.ToString("0", CultureInfo.CurrentCulture)} of {total.ToString("0", CultureInfo.CurrentCulture)}"
                : $"{percent.ToString("0.#", CultureInfo.CurrentCulture)}%";
            return new ChecklistLine(
                Sentence(EngineState.ReadString(l["label"]) ?? ""),
                Sentence(EngineState.ReadString(l["section"]) ?? ""),
                Math.Clamp(percent, 0, 100),
                text,
                EngineState.ReadBool(l["done"]) ?? false)
            {
                Key = EngineState.ReadString(l["key"]) ?? "",
            };
        }).ToList();
        return new ProgressInfo(
            EngineState.ReadDouble(cl?["overall"]?["stored"]) ?? EngineState.ReadDouble(cl?["overall"]?["computed"]),
            lines,
            EngineState.ReadString(completion?["errors"]?["checklist"]));
    }

    /// <summary>The game's labels are upper case ("STORY COMPLETION"); shown in sentence case.</summary>
    internal static string Sentence(string text) =>
        text.Length == 0 || text.Any(char.IsLower)
            ? text
            : char.ToUpper(text[0], CultureInfo.InvariantCulture) + text[1..].ToLower(CultureInfo.CurrentCulture);
}
