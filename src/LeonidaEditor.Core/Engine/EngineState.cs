using System.Globalization;
using System.Text.Json.Nodes;

namespace LeonidaEditor.Core.Engine;

/// <summary>
/// A read-only view of GET /api/state. The engine adds fields often, so this
/// reads what the native screens need and ignores the rest instead of
/// failing on a shape it doesn't know.
/// </summary>
public sealed class EngineState(JsonObject raw)
{
    private IReadOnlyList<SaveSlot>? _slots;
    private JobInfo? _job;
    private bool _jobRead;

    public JsonObject Raw { get; } = raw;

    /// <summary>The answer's text as the engine sent it, when known: two polls with the same text are the same state.</summary>
    public string? Text { get; init; }

    public string Version => ReadString(Raw["version"]) ?? "?";

    // ---- PS5
    public ConsoleInfo? Console => Raw["console"] is JsonObject c
        ? new ConsoleInfo(ReadString(c["host"]) ?? "", ReadString(c["name"]) ?? "PS5", ReadString(c["firmware"]), ReadBool(c["sameSubnet"]) ?? true)
        : null;

    public bool Paired => ReadBool(Raw["paired"]) ?? false;
    public bool HasSession => ReadBool(Raw["hasSession"]) ?? false;
    public bool ReadyToUpload => ReadBool(Raw["readyToUpload"]) ?? false;

    /// <summary>True once the engine has checked the backup of the downloaded saves (only asked with verifyBackup).</summary>
    public bool? BackupReady => ReadBool(Raw["backupReady"]);

    /// <summary>How many edited saves still have to be packed (encrypted) before sending; null while unknown.</summary>
    public int? SendPrepPending => Raw["sendPrep"] is JsonObject p ? ReadInt(p["pending"]) ?? 0 : null;
    public string? SelectionId => ReadString(Raw["selectionId"]);
    public bool LocalEdit => ReadBool(Raw["localEdit"]) ?? false;
    public bool XboxSessionOpen => Raw["xboxCloudSession"] is JsonValue or JsonObject;
    public bool GarlicSignedIn => ReadBool(Raw["garlic"]?["signedIn"]) ?? false;
    public string? GarlicUser => ReadString(Raw["garlic"]?["username"]);
    public string? GarlicSignInCode => ReadString(Raw["garlic"]?["signin"]?["code"]);
    public string? GarlicSignInLink => ReadString(Raw["garlic"]?["signin"]?["link"]);
    public string? GarlicSignInStatus => ReadString(Raw["garlic"]?["signin"]?["status"]);

    public JobInfo? Job
    {
        get
        {
            if (!_jobRead)
            {
                _job = ReadJob();
                _jobRead = true;
            }
            return _job;
        }
    }

    private JobInfo? ReadJob() => Raw["job"] is JsonObject j
        ? new JobInfo(
            ReadInt(j["id"]),
            ReadString(j["kind"]) ?? "",
            ReadString(j["status"]) ?? "",
            ReadString(j["stage"]),
            ReadInt(j["progress"]?["files"]),
            ReadInt(j["progress"]?["total"]),
            ReadString(j["error"]?["code"]) ?? (j["error"] is JsonValue ? ReadString(j["error"]) : null),
            ReadString(j["error"]?["detail"]))
        : null;

    /// <summary>While a download waits at stage choose_account: the PS5 accounts (and GTA VI copies) that have a save.</summary>
    public IReadOnlyList<Ps5Account> AccountChoices =>
        Raw["job"]?["stage"] is JsonValue s && s.GetValue<string>() == "choose_account" && Raw["job"]?["accounts"] is JsonArray list
            ? list.OfType<JsonObject>()
                .Select(a => new Ps5Account(ReadString(a["id"]) ?? "", ReadString(a["name"]) ?? "PS5 account", ReadString(a["title"]), ReadString(a["region"])))
                .Where(a => a.Id.Length > 0)
                .ToList()
            : [];

    public bool JobRunning => Job is { Status: "running" or "queued" or "waiting" };

    /// <summary>A job with an error code, or one that ended as failed or cancelled.</summary>
    public static bool JobFailed(JobInfo job) => job.ErrorCode is not null || job.Status is "failed" or "error" or "cancelled";

    /// <summary>The saves, read once: a state never changes after it's read, and screens ask for these often.</summary>
    public IReadOnlyList<SaveSlot> Slots => _slots ??=
        Raw["slots"] is JsonArray slots
            ? slots.OfType<JsonObject>().Select(SaveSlot.From).ToList()
            : [];

    public UpdateInfo? Update => Raw["update"] is JsonObject u
        ? new UpdateInfo(ReadString(u["current"]), ReadString(u["latest"]), ReadString(u["notes"]))
        : null;

    // ---- Xbox
    public XboxCloudInfo? Xbox => Raw["xboxCloud"] is JsonObject x ? XboxCloudInfo.From(x) : null;

    public static string? ReadString(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    public static bool? ReadBool(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<bool>(out var b) ? b : null;

    public static long? ReadLong(JsonNode? node)
    {
        if (node is not JsonValue v)
        {
            return null;
        }
        if (v.TryGetValue<long>(out var l))
        {
            return l;
        }
        if (v.TryGetValue<double>(out var d) && !double.IsNaN(d) && d is >= long.MinValue and <= long.MaxValue)
        {
            return (long)d;
        }
        return null;
    }

    public static int? ReadInt(JsonNode? node) => ReadLong(node) is { } l && l is >= int.MinValue and <= int.MaxValue ? (int)l : null;

    public static double? ReadDouble(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<double>(out var d) ? d : null;
}

public sealed record ConsoleInfo(string Host, string Name, string? Firmware, bool SameSubnet)
{
    /// <summary>"14230000" → "14.23".</summary>
    public string FirmwareText =>
        Firmware is { Length: >= 4 } f && f.All(char.IsAsciiDigit)
            ? $"{int.Parse(f[..2], CultureInfo.InvariantCulture)}.{f.Substring(2, 2)}"
            : Firmware ?? "unknown";
}

public sealed record Ps5Account(string Id, string Name, string? Title, string? Region);

public sealed record JobInfo(int? Id, string Kind, string Status, string? Stage, int? Files, int? Total, string? ErrorCode, string? ErrorDetail)
{
    public double? Fraction => Files is { } f && Total is > 0 ? Math.Clamp((double)f / Total.Value, 0, 1) : null;
}

public sealed record UpdateInfo(string? Current, string? Latest, string? Notes);

public sealed record SaveSlot(
    string File,
    string Subtitle,
    bool Modified,
    string? SavedAt,
    string? Decrypt,
    IReadOnlyList<MoneyItem> Money,
    IReadOnlyList<AmmoItem> Ammo)
{
    /// <summary>Every edit applied to this save so far (what /api/patch last received), or null.</summary>
    public JsonObject? Applied { get; init; }

    /// <summary>What those edits change, in the engine's words ("Vehicle added: Akane ...").</summary>
    public IReadOnlyList<string> Changes { get; init; } = [];

    /// <summary>The value a money or ammo row will have once the save is sent: the edit's newValue, else the save's.</summary>
    public long PendingValue(int inv, int idx, long saved, string list)
    {
        var row = (Applied?[list] as JsonArray)?.OfType<JsonObject>()
            .FirstOrDefault(r => EngineState.ReadInt(r["inv"]) == inv && EngineState.ReadInt(r["idx"]) == idx);
        return EngineState.ReadLong(row?["newValue"]) ?? saved;
    }

    public bool IsAutosave => File.Contains("sdmemory", StringComparison.OrdinalIgnoreCase)
                              || File.EndsWith("SARC0015", StringComparison.OrdinalIgnoreCase);

    public bool CanEdit => Decrypt is null;

    internal static SaveSlot From(JsonObject s) => new(
        EngineState.ReadString(s["file"]) ?? "",
        EngineState.ReadString(s["subtitle"]) ?? "",
        EngineState.ReadBool(s["modified"]) ?? false,
        EngineState.ReadString(s["editedAt"]) ?? EngineState.ReadString(s["savedAt"]),
        EngineState.ReadString(s["decrypt"]),
        s["items"] is JsonArray items ? items.OfType<JsonObject>().Select(MoneyItem.From).ToList() : [],
        s["ammo"] is JsonArray ammo ? ammo.OfType<JsonObject>().Select(AmmoItem.From).ToList() : [])
    {
        Applied = s["applied"] as JsonObject,
        Changes = s["changes"] is JsonArray changes
            ? changes.OfType<JsonObject>().Select(DescribeChange).Where(c => c.Length > 0).ToList()
            : [],
    };

    private static string DescribeChange(JsonObject c)
    {
        var label = EngineState.ReadString(c["label"]);
        var from = c["from"]?.ToString();
        var to = c["to"]?.ToString();
        if (label is null)
        {
            label = MoneyItem.LabelFor(EngineState.ReadString(c["kind"]) ?? "", -1);
        }
        return to is null or "added" or "done" or "" ? label : $"{label}: {from} → {to}";
    }
}

public sealed record MoneyItem(int Inv, int Idx, string Kind, long Value, long Max)
{
    /// <summary>Inventory 0 is Lucia's, 1 is Jason's (engine/money.py).</summary>
    public string Owner => Inv switch { 0 => "Lucia", 1 => "Jason", _ => $"Character {Inv + 1}" };

    public string Label => LabelFor(Kind, Inv);

    internal static string LabelFor(string kind, int inv) => kind switch
    {
        "bank" => "Bank",
        "savings" => "Family Savings",
        "cash" => inv switch { 0 => "Lucia's cash", 1 => "Jason's cash", _ => "Cash" },
        "stash" => "Bed stash",
        "pending" => "BuckMe pending",
        _ => CultureInfo.InvariantCulture.TextInfo.ToTitleCase(kind),
    };

    /// <summary>Rows without a limit ("other") aren't money the editor may change.</summary>
    public bool Editable => Max > 0 && Kind != "other";

    internal static MoneyItem From(JsonObject m) => new(
        EngineState.ReadInt(m["inv"]) ?? 0,
        EngineState.ReadInt(m["idx"]) ?? 0,
        EngineState.ReadString(m["kind"]) ?? "money",
        EngineState.ReadLong(m["value"]) ?? 0,
        EngineState.ReadLong(m["max"]) ?? 0);
}

public sealed record AmmoItem(int Inv, int Idx, string Label, long Value, long Full)
{
    public string Owner => Inv switch { 0 => "Lucia", 1 => "Jason", _ => $"Character {Inv + 1}" };

    internal static AmmoItem From(JsonObject a) => new(
        EngineState.ReadInt(a["inv"]) ?? 0,
        EngineState.ReadInt(a["idx"]) ?? 0,
        EngineState.ReadString(a["label"]) ?? EngineState.ReadString(a["type"]) ?? "Ammo",
        EngineState.ReadLong(a["value"]) ?? 0,
        EngineState.ReadLong(a["full"]) ?? EngineState.ReadLong(a["max"]) ?? 0);
}

public sealed record XboxCloudInfo(
    bool Supported,
    string? Gamertag,
    IReadOnlyList<XboxGame> Games,
    bool Connected,
    string? Batch,
    bool EditorActive,
    int Pending,
    string? TransferStatus,
    bool CanRestore,
    IReadOnlyList<XboxSave> Saves)
{
    internal static XboxCloudInfo From(JsonObject x) => new(
        EngineState.ReadBool(x["supported"]) ?? false,
        EngineState.ReadString(x["identity"]?["gamertag"]),
        x["games"] is JsonArray g
            ? g.OfType<JsonObject>().Select(o => new XboxGame(EngineState.ReadString(o["id"]) ?? "", EngineState.ReadString(o["name"]) ?? "")).ToList()
            : [],
        EngineState.ReadBool(x["connected"]) ?? false,
        EngineState.ReadString(x["batch"]),
        EngineState.ReadBool(x["editorActive"]) ?? false,
        EngineState.ReadInt(x["pending"]) ?? 0,
        EngineState.ReadString(x["transfer"]?["status"]),
        EngineState.ReadBool(x["canRestore"]) ?? false,
        x["saves"] is JsonArray s
            ? s.OfType<JsonObject>().Select(o => new XboxSave(
                EngineState.ReadString(o["slot"]) ?? EngineState.ReadString(o["container"]) ?? "",
                EngineState.ReadString(o["title"]) ?? "",
                EngineState.ReadDouble(o["percent"]),
                EngineState.ReadString(o["savedAt"]))).ToList()
            : []);
}

public sealed record XboxGame(string Id, string Name);

public sealed record XboxSave(string Slot, string Title, double? Percent, string? SavedAt)
{
    public string PercentText => Percent is { } p ? p.ToString("0.#", CultureInfo.CurrentCulture) + "%" : "";

    public string SavedText =>
        DateTimeOffset.TryParse(SavedAt, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var when)
            ? when.ToLocalTime().ToString("g", CultureInfo.CurrentCulture)
            : SavedAt ?? "";
}
