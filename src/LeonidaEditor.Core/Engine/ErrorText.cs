namespace LeonidaEditor.Core.Engine;

/// <summary>
/// Plain-language messages for the engine's error codes: what happened and
/// what to do next. Unknown codes fall back to the engine's own detail.
/// </summary>
public static class ErrorText
{
    private static readonly Dictionary<string, string> Messages = new(StringComparer.Ordinal)
    {
        ["forbidden"] = "The engine refused the request. Restart Leonida Editor to start a new session.",
        ["busy"] = "Another task is still running. Wait for it to finish, or cancel it first.",
        ["not_signed_in"] = "Sign in to GarlicSaves first. It decrypts and re-encrypts PS5 saves.",
        ["nothing_to_upload"] = "There are no saved edits to send back yet.",
        ["key_service_busy"] = "GarlicSaves is busy. Try sending again in a few minutes.",
        ["garlic_unavailable"] = "GarlicSaves can't be reached right now. Check your internet connection and try again.",
        ["bad_slot"] = "That save isn't part of the open download. Download your saves again.",
        ["selection_changed"] = "A different download is open now. Reopen the save you meant to change.",
        ["save_autosave_too_big"] = "This edit would make the Autosave too large for the game. Try a smaller change.",
        ["port_in_use"] = "Another program is using the PS5 transfer ports (TCP 1004-1005, UDP 1006). Close it and try again.",
        ["no_console"] = "Choose your PS5 first: Leonida Editor needs to know which console to send to.",
        ["no_pending_download"] = "There's no download waiting to be decrypted.",
        ["xbox_windows_required"] = "Xbox cloud saves need Windows with the Xbox app installed.",
        ["xbox_confirm_needed"] = "Confirm the send before Leonida Editor writes to your Xbox cloud storage.",
        ["xbox_game_missing"] = "GTA VI wasn't found on this Xbox account. Check you're signed in to the right account in the Xbox app.",
        ["xbox_no_download"] = "Download your Xbox saves first.",
        ["bad_plate"] = "That plate can't be used. Use letters and numbers, like ABC 123.",
        ["plate_characters"] = "Plates can only use the letters A to Z, the numbers 0 to 9 and a space.",
        ["plate_too_long"] = "That plate is too long. Use up to 8 letters and numbers, like ABC 123.",
        ["vehicle_active"] = "That vehicle is out in the game right now, so it can't be removed. Park it in a garage, save, then download again.",
        ["not_parked"] = "That change only works on a car parked in one of your garages. Park it, save, then download again.",
        ["experimental_only"] = "That change is still experimental in the engine and can't be made from here.",
        ["unknown_contact"] = "One of the contacts isn't known to the engine. Download your saves again.",
        ["contact_not_offered"] = "One of the contacts can't be added to this save. Download your saves again.",
        ["xbox_keys_missing"] = "The Xbox save keys aren't available yet. Open the saves in the editor once, then try again.",
    };

    public static string Describe(string code, string? detail)
    {
        if (Messages.TryGetValue(code, out var message)
            || code.StartsWith("save_", StringComparison.Ordinal) && Messages.TryGetValue(code[5..], out message))
        {
            return message;   // a patch job reports a feature's refusal as save_<code>
        }
        if (!string.IsNullOrWhiteSpace(detail))
        {
            return detail.Trim();
        }
        return $"The engine reported an error ({code}).";
    }

    /// <summary>Words for the engine's job stages, shown under the progress bar.</summary>
    public static string Stage(string? stage) => stage switch
    {
        null or "" => "",
        "need_power" or "waiting_console" or "pair_waiting_console" =>
            "On the PS5, open Settings > System > System Software > Data Transfer.",
        "console_connected" or "paired" => "Connected to the PS5",
        "pairing" or "pair_reading" => "Pairing with the PS5",
        "downloading" or "transferring" or "waiting_receipts" => "Copying saves",
        "decrypting" or "enc_decrypting" => "Decrypting with GarlicSaves",
        "key_queue_wait" or "line_wait" => "Waiting in the GarlicSaves queue",
        "key_rate_wait" => "GarlicSaves asked to wait. Retrying shortly.",
        "uploaded" or "ready" => "Done",
        "local_saved" => "Edits saved on this PC",
        "patching" => "Writing your edits",
        "encrypting" => "Encrypting with GarlicSaves",
        "importing" => "Preparing the save",
        "preparing" => "Getting the PS5 ready",
        "send_ready" => "Ready to send",
        "uploading" or "sending" => "Sending to the PS5",
        "ready_to_upload" => "Edits saved. Ready to send back.",
        "key_gate" => "Waiting for GarlicSaves",
        "choose_account" => "Choose which PS5 account to use on the PS5 page.",
        "xbox_signing_in" => "Checking your Xbox account",
        "xbox_account_ready" => "Xbox account found",
        "xbox_connecting" => "Connecting to Xbox cloud storage",
        _ => char.ToUpperInvariant(stage[0]) + stage[1..].Replace('_', ' '),
    };
}
