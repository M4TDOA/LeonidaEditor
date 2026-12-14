using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using LeonidaEditor.Core.Security;

namespace LeonidaEditor.Core.Engine;

/// <summary>
/// Starts the Save Garage engine as a child process that only this app can
/// talk to: loopback address, a port chosen at random, and a token made for
/// this run. The engine ends when Leonida Editor ends (stdin lifeline plus a job
/// object on Windows).
/// </summary>
public sealed class EngineHost : IAsyncDisposable
{
    /// <summary>Python settings that could load code from elsewhere are not passed on.</summary>
    private static readonly string[] StrippedVariables =
    [
        "PYTHONPATH", "PYTHONHOME", "PYTHONSTARTUP", "PYTHONUSERBASE", "PYTHONINSPECT",
        "PYTHONBREAKPOINT", "PYTHONEXECUTABLE", "PYTHONSAFEPATH", "PYTHONDEBUG",
        "SAVEGARAGE_ALLOW", "SAVEGARAGE_HOST", "SAVEGARAGE_DEV_WORKER_KEY", "SAVEGARAGE_UPDATE_SERVER",
        "SAVEGARAGE_INPROC",
    ];

    private readonly EngineLayout _layout;
    private readonly string _dataDirectory;
    private readonly string _logFile;
    private readonly string _shellVersion;
    private Process? _process;
#pragma warning disable CA1859 // JobObject is Windows-only; kept behind IDisposable so this builds everywhere
    private IDisposable? _job;
#pragma warning restore CA1859
    private StreamWriter? _log;

    public EngineHost(EngineLayout layout, string dataDirectory, string logFile, string shellVersion)
    {
        _layout = layout ?? throw new ArgumentNullException(nameof(layout));
        _dataDirectory = dataDirectory;
        _logFile = logFile;
        _shellVersion = shellVersion;
        Token = SessionToken.Create();
    }

    public int Port { get; private set; }

    public string Token { get; }

    public Uri BaseAddress => new($"http://127.0.0.1:{Port}/");

    public bool IsRunning => _process is { HasExited: false };

    public event EventHandler<int>? Exited;

    public async Task<EngineClient> StartAsync(TimeSpan readyTimeout, CancellationToken cancellationToken = default)
    {
        if (_process is not null)
        {
            throw new InvalidOperationException("The engine is already started.");
        }

        Port = PickFreeLoopbackPort();
        var start = BuildStartInfo();

        Directory.CreateDirectory(Path.GetDirectoryName(_logFile)!);
        _log = new StreamWriter(new FileStream(_logFile, FileMode.Append, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
        await _log.WriteLineAsync($"{DateTimeOffset.Now:O} starting engine on port {Port}").ConfigureAwait(false);

        var process = new Process { StartInfo = start, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) => WriteLog(e.Data);
        process.ErrorDataReceived += (_, e) => WriteLog(e.Data);
        process.Exited += (_, _) => Exited?.Invoke(this, SafeExitCode(process));

        if (!process.Start())
        {
            throw new EngineStartException("The engine process did not start.");
        }
        _process = process;

        if (OperatingSystem.IsWindows())
        {
            var job = new JobObject();
            job.Add(process);
            _job = job;
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        var client = new EngineClient(BaseAddress, Token);
        await WaitUntilReadyAsync(client, readyTimeout, cancellationToken).ConfigureAwait(false);
        return client;
    }

    internal ProcessStartInfo BuildStartInfo()
    {
        // The bundled python.exe from the app's own folder, arguments passed as a list
        // (no shell, nothing parsed from user input).
        var start = new ProcessStartInfo
        {
            FileName = _layout.PythonExe, // nosemgrep: csharp_injection_rule-CommandInjection
            WorkingDirectory = _layout.EngineRoot,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,     // the lifeline: closed when this app goes away
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };

        // -E: ignore PYTHON* variables. -s: no user site-packages. -u: unbuffered log.
        // Not -I: the engine imports modules that sit next to main.py.
        start.ArgumentList.Add("-E");
        start.ArgumentList.Add("-s");
        start.ArgumentList.Add("-u");
        start.ArgumentList.Add(_layout.MainScript);

        foreach (var name in StrippedVariables)
        {
            start.Environment.Remove(name);
        }

        start.Environment["SAVEGARAGE_DESKTOP"] = "1";
        start.Environment["SAVEGARAGE_NO_BROWSER"] = "1";
        start.Environment["SAVEGARAGE_PORT"] = Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        start.Environment["SAVEGARAGE_TOKEN"] = Token;
        start.Environment["SAVEGARAGE_SHELL"] = "leonida-editor/" + _shellVersion;
        start.Environment["SAVEGARAGE_LIFELINE"] = "stdin";
        start.Environment["SAVEGARAGE_DATA"] = _dataDirectory;
        start.Environment["PYTHONDONTWRITEBYTECODE"] = "1";
        start.Environment["PYTHONIOENCODING"] = "utf-8";
        return start;
    }

    private async Task WaitUntilReadyAsync(EngineClient client, TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        while (true)
        {
            if (_process is { HasExited: true } exited)
            {
                throw new EngineStartException(
                    $"The engine stopped while starting (exit code {SafeExitCode(exited)}). Details are in {_logFile}.");
            }
            try
            {
                await client.GetStateAsync(deadline.Token).ConfigureAwait(false);
                return;
            }
            catch (Exception e) when (e is HttpRequestException or EngineException or TaskCanceledException
                                       && !deadline.IsCancellationRequested)
            {
                await Task.Delay(250, deadline.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                throw new EngineStartException($"The engine did not answer within {timeout.TotalSeconds:0} seconds.");
            }
        }
    }

    internal static int PickFreeLoopbackPort()
    {
        // Ask the OS for a free port, then hand it to the engine. Port 7283 (the
        // engine's default) is avoided so the official app can run alongside.
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private void WriteLog(string? line)
    {
        if (line is null || _log is null)
        {
            return;
        }
        // The token is never printed by the engine, but scrub it in case.
        lock (_log)
        {
            _log.WriteLine(line.Replace(Token, "<token>", StringComparison.Ordinal));
        }
    }

    private static int SafeExitCode(Process process)
    {
        try
        {
            return process.ExitCode;
        }
        catch (InvalidOperationException)
        {
            return -1;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_process is { } process)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.StandardInput.Close();   // the engine stops its helpers and exits
                    using var wait = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    try
                    {
                        await process.WaitForExitAsync(wait.Token).ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        process.Kill(entireProcessTree: true);
                    }
                }
            }
            catch (InvalidOperationException)
            {
                // already gone
            }
            process.Dispose();
            _process = null;
        }

        _job?.Dispose();     // ends anything still left in the job
        _job = null;
        if (_log is not null)
        {
            await _log.DisposeAsync().ConfigureAwait(false);
            _log = null;
        }
    }
}

public sealed class EngineStartException(string message) : Exception(message);
