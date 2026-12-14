using System.IO;
using LeonidaEditor.Core;
using LeonidaEditor.Core.Engine;
using LeonidaEditor.Core.Security;

namespace LeonidaEditor.Services;

/// <summary>The running engine for this app session: its client and the editor's navigation rules.</summary>
public sealed class EngineSession : IAsyncDisposable
{
    private EngineHost? _host;

    public EngineClient? Client { get; private set; }


    public int Port => _host?.Port ?? 0;

    public string Token => _host?.Token ?? string.Empty;

    public event EventHandler<int>? EngineExited;

    public static string AppVersion =>
        typeof(EngineSession).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "0.0.0";

    public async Task StartAsync(CancellationToken cancellationToken = default)
    {
        var layout = EngineLayout.Find(AppContext.BaseDirectory)
#if DEBUG
            // F5 from Visual Studio: use the engine and Python staged by build/build.ps1.
            ?? EngineLayout.Find(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "out", "LeonidaEditor")))
#endif
            ?? throw new EngineStartException(
                "The editing engine is missing from this install. Reinstall Leonida Editor, or run build\\build.ps1 if you built it yourself.");

        var logFile = Path.Combine(AppPaths.Logs, "engine.log");
        _host = new EngineHost(layout, AppPaths.EngineData, logFile, AppVersion);
        _host.Exited += (_, code) => EngineExited?.Invoke(this, code);
        Client = await _host.StartAsync(TimeSpan.FromSeconds(45), cancellationToken).ConfigureAwait(false);

        // Leonida Editor ships the engine itself; the engine must not replace its own files.
        try
        {
            await Client.SetAutoUpdateAsync(false, cancellationToken).ConfigureAwait(false);
        }
        catch (EngineException)
        {
            // an older or newer engine may not have this setting: not fatal
        }
    }

    public async ValueTask DisposeAsync()
    {
        Client?.Dispose();
        Client = null;
        if (_host is not null)
        {
            await _host.DisposeAsync().ConfigureAwait(false);
            _host = null;
        }
    }
}
