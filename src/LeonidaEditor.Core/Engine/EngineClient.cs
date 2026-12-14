using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace LeonidaEditor.Core.Engine;

/// <summary>
/// Talks to the engine's local JSON API (docs/API.md in the engine repo).
/// No proxy, no redirects, no cookies: the token header is the only credential.
/// </summary>
public sealed class EngineClient : IDisposable
{
    public const string TokenHeader = "X-SaveGarage-Token";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;

#pragma warning disable CA2000 // ownership passes to the HttpClient (disposeHandler: true)
    public EngineClient(Uri baseAddress, string token)
        : this(baseAddress, token, CreateHandler())
    {
    }

    private static SocketsHttpHandler CreateHandler() => new()
    {
        UseProxy = false,
        AllowAutoRedirect = false,
        UseCookies = false,
        AutomaticDecompression = DecompressionMethods.None,
        ConnectTimeout = TimeSpan.FromSeconds(3),
    };
#pragma warning restore CA2000

    internal EngineClient(Uri baseAddress, string token, HttpMessageHandler handler)
    {
        ArgumentNullException.ThrowIfNull(baseAddress);
        if (!baseAddress.IsLoopback || baseAddress.Scheme != Uri.UriSchemeHttp)
        {
            throw new ArgumentException("The engine must be on this computer (http on loopback).", nameof(baseAddress));
        }

        _http = new HttpClient(handler, disposeHandler: true)
        {
            BaseAddress = baseAddress,
            Timeout = TimeSpan.FromSeconds(30),
        };
        _http.DefaultRequestHeaders.Add(TokenHeader, token);
        _http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        // The engine checks Host against its own address.
        _http.DefaultRequestHeaders.Host = $"{baseAddress.Host}:{baseAddress.Port}";
    }

    public Uri BaseAddress => _http.BaseAddress!;

    public Task<EngineState> GetStateAsync(CancellationToken cancellationToken = default) => GetStateAsync(false, cancellationToken);

    /// <summary>The engine's state. With <paramref name="verifyBackup"/>, the engine also checks the backup of
    /// the downloaded saves (state.backupReady), which the PS5 send-back needs before anything is deleted.</summary>
    public async Task<EngineState> GetStateAsync(bool verifyBackup, CancellationToken cancellationToken = default)
    {
        using var response = await _http.GetAsync(verifyBackup ? "api/state?verifyBackup=1" : "api/state", cancellationToken).ConfigureAwait(false);
        await ThrowIfErrorAsync(response, cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        var node = (string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text) as JsonObject)
                   ?? throw new EngineException("bad_answer", "The engine sent an empty state.");
        return new EngineState(node) { Text = text };
    }

    /// <summary>GET one of the engine's api/ paths (with its query) and return the JSON answer.</summary>
    public async Task<JsonNode?> GetAsync(string pathAndQuery, CancellationToken cancellationToken = default)
    {
        ValidatePath(pathAndQuery);
        using var response = await _http.GetAsync(pathAndQuery, cancellationToken).ConfigureAwait(false);
        await ThrowIfErrorAsync(response, cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);
    }

    // Per-save feature data. These read the save as downloaded; pending edits are in the slot's Applied.
    public Task<JsonNode?> GetSlotDetailAsync(string file, CancellationToken ct = default) => GetAsync("api/slot?file=" + Uri.EscapeDataString(file), ct);
    public Task<JsonNode?> GetWorldAsync(string file, CancellationToken ct = default) => GetAsync("api/world?file=" + Uri.EscapeDataString(file), ct);
    public Task<JsonNode?> GetGarageAsync(string file, CancellationToken ct = default) => GetAsync("api/garage?file=" + Uri.EscapeDataString(file), ct);
    public Task<JsonNode?> GetItemsAsync(string file, CancellationToken ct = default) => GetAsync("api/items?file=" + Uri.EscapeDataString(file), ct);
    public Task<JsonNode?> GetItemCatalogAsync(string file, CancellationToken ct = default) => GetAsync("api/items/catalog?file=" + Uri.EscapeDataString(file), ct);
    public Task<JsonNode?> GetModCatalogueAsync(string model, CancellationToken ct = default) => GetAsync("api/garage/mods?model=" + Uri.EscapeDataString(model), ct);
    public Task<JsonNode?> GetCompletionAsync(string file, CancellationToken ct = default) => GetAsync("api/completion?file=" + Uri.EscapeDataString(file), ct);

    /// <summary>
    /// Applies a change to a save. The engine rebuilds the save from the original
    /// every time, so the change is merged into every edit already applied
    /// (<paramref name="applied"/>, the slot's Applied) and all of them are sent.
    /// Returns the job id; follow it with <see cref="WaitForJobAsync"/>.
    /// </summary>
    public async Task<int?> ApplyEditsAsync(string slot, string? selectionId, JsonObject? applied, JsonObject change, CancellationToken ct = default)
    {
        var body = SaveEdits.Merge(applied, change);
        body["slot"] = slot;
        body["selectionId"] = selectionId;
        var answer = await PostAsync("api/patch", body, ct).ConfigureAwait(false);
        return EngineState.ReadInt(answer?["job"]);
    }

    /// <summary>Replaces a save's waiting edits with exactly <paramref name="edits"/> (no merge). With nothing
    /// left, the save is put back to how it was downloaded.</summary>
    public async Task<int?> SetEditsAsync(string slot, string? selectionId, JsonObject? edits, CancellationToken ct = default)
    {
        if (edits is null)
        {
            var restored = await RestoreSlotAsync(slot, selectionId, ct).ConfigureAwait(false);
            return EngineState.ReadInt(restored?["job"]);
        }
        var body = (JsonObject)edits.DeepClone();
        body["slot"] = slot;
        body["selectionId"] = selectionId;
        var answer = await PostAsync("api/patch", body, ct).ConfigureAwait(false);
        return EngineState.ReadInt(answer?["job"]);
    }

    /// <summary>Polls the state until the job is no longer running; returns how it ended.</summary>
    public async Task<JobInfo?> WaitForJobAsync(int? jobId, TimeSpan timeout, CancellationToken ct = default)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(timeout);
        while (true)
        {
            var state = await GetStateAsync(deadline.Token).ConfigureAwait(false);
            var job = state.Job;
            if (job is null || (jobId is not null && job.Id != jobId) || !state.JobRunning)
            {
                return job;
            }
            await Task.Delay(400, deadline.Token).ConfigureAwait(false);
        }
    }

    /// <summary>POST a JSON body (or none) and return the engine's JSON answer.</summary>
    public async Task<JsonNode?> PostAsync(string path, object? body = null, CancellationToken cancellationToken = default)
    {
        ValidatePath(path);
        // Serialized up front so the request carries a Content-Length: the engine
        // refuses a body without one (bad_request). JsonContent would stream it chunked.
        using var content = new StringContent(SerializeBody(body), System.Text.Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync(path, content, cancellationToken).ConfigureAwait(false);
        await ThrowIfErrorAsync(response, cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
        return string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);
    }

    // The calls the native screens use.
    public Task<JsonNode?> DiscoverPs5Async(CancellationToken ct = default) => PostAsync("api/discover", null, ct);
    public Task<JsonNode?> SelectConsoleAsync(string host, CancellationToken ct = default) => PostAsync("api/console", new { host }, ct);
    public Task<JsonNode?> SelectLastConsoleAsync(CancellationToken ct = default) => PostAsync("api/console/last", null, ct);
    public Task<JsonNode?> PairAsync(CancellationToken ct = default) => PostAsync("api/pair", null, ct);
    public Task<JsonNode?> DownloadAsync(CancellationToken ct = default) => PostAsync("api/download", null, ct);
    public Task<JsonNode?> SendPrepAsync(CancellationToken ct = default) => PostAsync("api/send-prep", null, ct);
    public Task<JsonNode?> UploadAsync(CancellationToken ct = default) => UploadAsync(new SendOptions(), ct);

    /// <summary>Sends the edited saves to the PS5. Options that are off are left out of the request.</summary>
    public Task<JsonNode?> UploadAsync(SendOptions options, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(options);
        var body = new JsonObject();
        if (options.Ipv4)
        {
            body["ipv4"] = true;
        }
        if (options.MainIpv6)
        {
            body["globalIpv6"] = true;
        }
        if (options.Overwrite)
        {
            body["overwrite"] = true;
        }
        return PostAsync("api/upload", body, ct);
    }

    /// <summary>Whether GarlicSaves can give the PS5 its transfer keys right now: {"ready": bool, "why": ..., "seconds": ...}.</summary>
    /// <summary>The 100% checklist as it would be after these edits. Nothing is written.</summary>
    public Task<JsonNode?> PreviewAsync(JsonObject body, CancellationToken ct = default) => PostAsync("api/preview", body, ct);

    public Task<JsonNode?> KeyCheckAsync(CancellationToken ct = default) => GetAsync("api/key-check", ct);

    /// <summary>Puts every save back the way it was downloaded (every edit undone).</summary>
    public Task<JsonNode?> RestoreAllAsync(string? selectionId, CancellationToken ct = default) =>
        PostAsync("api/restore", new { selectionId }, ct);
    public Task<JsonNode?> ChooseAccountAsync(Ps5Account account, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(account);
        var body = new JsonObject { ["owner"] = account.Id };
        if (account.Title is { Length: > 0 } title)
        {
            body["title"] = title;
        }
        return PostAsync("api/choose-account", body, ct);
    }

    public Task<JsonNode?> CancelAsync(CancellationToken ct = default) => PostAsync("api/cancel", null, ct);
    public Task<JsonNode?> RestoreSlotAsync(string slot, string? selectionId, CancellationToken ct = default) =>
        PostAsync("api/restore", new { slot, selectionId }, ct);
    public Task<JsonNode?> SignInGarlicAsync(CancellationToken ct = default) => PostAsync("api/signin", null, ct);
    public Task<JsonNode?> CancelSignInGarlicAsync(CancellationToken ct = default) => PostAsync("api/signin/cancel", null, ct);
    public Task<JsonNode?> SetAutoUpdateAsync(bool on, CancellationToken ct = default) => PostAsync("api/update/settings", new { auto = on }, ct);

    /// <summary>
    /// Saves money and ammo edits for one save. The engine refuses the edit with
    /// selection_changed unless selectionId names the download that is open now.
    /// </summary>
    public Task<JsonNode?> PatchAsync(string slot, string? selectionId, IEnumerable<ValueEdit> money, IEnumerable<ValueEdit> ammo, CancellationToken ct = default) =>
        PostAsync("api/patch", new { slot, selectionId, money = money.ToArray(), ammo = ammo.ToArray() }, ct);

    public Task<JsonNode?> XboxOpenAppAsync(CancellationToken ct = default) => PostAsync("api/xbox-cloud/app", null, ct);
    public Task<JsonNode?> XboxSignInAsync(CancellationToken ct = default) => PostAsync("api/xbox-cloud/signin", null, ct);
    public Task<JsonNode?> XboxConfirmAsync(string titleId, CancellationToken ct = default) => PostAsync("api/xbox-cloud/confirm", new { titleId }, ct);
    public Task<JsonNode?> XboxDownloadAsync(CancellationToken ct = default) => PostAsync("api/xbox-cloud/download", null, ct);
    public Task<JsonNode?> XboxOpenEditorAsync(CancellationToken ct = default) => PostAsync("api/xbox-cloud/editor", new { fetchKeys = true }, ct);
    public Task<JsonNode?> XboxUploadAsync(CancellationToken ct = default) => PostAsync("api/xbox-cloud/upload", new { confirmed = true }, ct);
    public Task<JsonNode?> XboxRestoreAsync(CancellationToken ct = default) => PostAsync("api/xbox-cloud/restore", new { confirmed = true }, ct);
    public Task<JsonNode?> XboxOpenFolderAsync(string which, CancellationToken ct = default) => PostAsync("api/xbox-cloud/folder", new { which }, ct);

    internal static string SerializeBody(object? body) =>
        body is null ? "{}" : JsonSerializer.Serialize(body, body.GetType(), Json);

    internal static void ValidatePath(string path)
    {
        if (string.IsNullOrEmpty(path) || !path.StartsWith("api/", StringComparison.Ordinal)
            || path.Contains("..", StringComparison.Ordinal) || path.Contains("//", StringComparison.Ordinal)
            || path.Contains('\\'))
        {
            throw new ArgumentException("Only the engine's own api/ paths can be called.", nameof(path));
        }
    }

    private static async Task ThrowIfErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        string code = response.StatusCode == HttpStatusCode.Forbidden ? "forbidden" : "http_" + (int)response.StatusCode;
        string? detail = null;
        try
        {
            var text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (JsonNode.Parse(text) is JsonObject error)
            {
                code = (string?)error["error"] ?? code;
                detail = error["detail"]?.ToString();
            }
        }
        catch (JsonException)
        {
            // not JSON: keep the HTTP code
        }
        throw new EngineException(code, detail);
    }

    public void Dispose() => _http.Dispose();
}

/// <summary>One value change: the value the save holds now and the one to write.</summary>
public sealed record ValueEdit(int Inv, int Idx, long Value, long NewValue);

public sealed class EngineException(string code, string? detail)
    : Exception(ErrorText.Describe(code, detail))
{
    public string Code { get; } = code;
    public string? Detail { get; } = detail;
}
