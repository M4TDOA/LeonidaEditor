using System.Text.Json.Nodes;

namespace LeonidaEditor.Core.Engine;

/// <summary>Options for sending saves back to a PS5. All off by default.</summary>
/// <param name="Ipv4">Send over IPv4, for a PS5 that never opens the data connection over IPv6.</param>
/// <param name="MainIpv6">Point the PS5 at this PC's main IPv6 address instead of its link-local one (some PS5 Pro).</param>
/// <param name="Overwrite">Experimental: try replacing the save without deleting it on the PS5 first.</param>
public sealed record SendOptions(bool Ipv4 = false, bool MainIpv6 = false, bool Overwrite = false);

public enum SendGate
{
    /// <summary>No edited save to send.</summary>
    NothingToSend,
    /// <summary>The edited save is being packed on this PC.</summary>
    Packing,
    /// <summary>The edited save still has to be packed. Nothing on the PS5 is touched yet.</summary>
    NeedsPacking,
    /// <summary>Packing failed: keep the save on the PS5 and try again.</summary>
    PackFailed,
    /// <summary>The backup of the downloaded save isn't confirmed yet.</summary>
    CheckingBackup,
    /// <summary>GarlicSaves can't give the PS5 its transfer keys right now.</summary>
    KeysBusy,
    /// <summary>Everything is ready: only now may the player delete the save on the PS5.</summary>
    Ready,
}

/// <summary>
/// The safety order of the PS5 send-back. The save on the PS5 is deleted only once the edited save is
/// packed on this PC, its backup is confirmed and GarlicSaves can hand out transfer keys. A send that
/// fails after that still leaves the packed save and the backup here, so it can be sent again.
/// </summary>
public static class SendBack
{
    public static SendGate Evaluate(EngineState state, JsonNode? keyCheck)
    {
        ArgumentNullException.ThrowIfNull(state);
        var job = state.Job;
        if (job is { Kind: "send-prep" } && state.JobRunning)
        {
            return SendGate.Packing;
        }
        if (!state.ReadyToUpload)
        {
            return SendGate.NothingToSend;
        }
        if (state.SendPrepPending is not 0)
        {
            return job is { Kind: "send-prep" } && EngineState.JobFailed(job) && job.ErrorCode != "cancelled"
                ? SendGate.PackFailed
                : SendGate.NeedsPacking;
        }
        if (state.BackupReady != true)
        {
            return SendGate.CheckingBackup;
        }
        if (keyCheck is null || EngineState.ReadBool(keyCheck["ready"]) != true)
        {
            return SendGate.KeysBusy;
        }
        return SendGate.Ready;
    }

    public static string KeysText(JsonNode? keyCheck) => EngineState.ReadString(keyCheck?["why"]) switch
    {
        null when keyCheck is null => "Checking GarlicSaves\u2026",
        "limited" => "GarlicSaves has reached its limit for now. Try again " + Minutes(keyCheck) + ".",
        "unreachable" or "worker" => "GarlicSaves can't be reached right now. Keep the save on your PS5 and try again in a few minutes.",
        "paused" or "busy" => "GarlicSaves is busy. Keep the save on your PS5 and try again " + Minutes(keyCheck) + ".",
        _ => "GarlicSaves isn't ready to send right now. Keep the save on your PS5 and try again in a few minutes.",
    };

    private static string Minutes(JsonNode? keyCheck) =>
        EngineState.ReadInt(keyCheck?["seconds"]) is { } s and > 0 ? $"in about {Math.Max(1, (s + 59) / 60)} min" : "in a few minutes";
}
