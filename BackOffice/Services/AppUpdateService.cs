using Microsoft.Extensions.Configuration;
using Serilog;
using Velopack;
using Velopack.Sources;

namespace BackOffice.Services;

public sealed class AppUpdateService
{
    private const string DefaultRepoUrl = "https://github.com/asifdzaki93/BackOffice";
    private readonly ILogger _log = Log.ForContext<AppUpdateService>();
    private readonly string _repoUrl;
    private readonly string? _token;
    private UpdateManager? _manager;
    private UpdateInfo? _pendingUpdate;
    private CancellationTokenSource? _loopCts;
    private bool _loopStarted;

    public string CurrentVersion => InfoHelper.GetVersion().ToString();
    public string StatusText { get; private set; } = "Siap memeriksa pembaruan";
    public string AvailableVersion { get; private set; } = string.Empty;
    public bool IsUpdateReady { get; private set; }
    public bool IsChecking { get; private set; }

    public event EventHandler? StatusChanged;

    public AppUpdateService()
    {
        string repo = DefaultRepoUrl;
        string? token = null;
        try
        {
            var cfg = new ConfigurationBuilder()
                .SetBasePath(AppContext.BaseDirectory)
                .AddJsonFile("appsettings.json", optional: true)
                .Build();
            var cfgRepo = cfg["Update:RepoUrl"];
            if (!string.IsNullOrWhiteSpace(cfgRepo)) repo = cfgRepo.Trim();
            var cfgToken = cfg["Update:Token"];
            if (!string.IsNullOrWhiteSpace(cfgToken)) token = cfgToken.Trim();
        }
        catch { /* ignore config errors */ }

        _repoUrl = repo;
        _token = token;
        StatusText = $"v{CurrentVersion} · Siap memeriksa pembaruan";
    }

    public void StartBackgroundLoop()
    {
        if (_loopStarted) return;
        _loopStarted = true;
        _loopCts = new CancellationTokenSource();
        var ct = _loopCts.Token;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(8), ct);
                await CheckAndDownloadSilentlyAsync(manual: false);
                using var timer = new PeriodicTimer(TimeSpan.FromHours(4));
                while (await timer.WaitForNextTickAsync(ct))
                {
                    await CheckAndDownloadSilentlyAsync(manual: false);
                }
            }
            catch (OperationCanceledException) { /* shutdown normal */ }
            catch (Exception ex)
            {
                _log.Warning(ex, "Background update loop error");
            }
        }, ct);
    }

    public void StopBackgroundLoop()
    {
        try { _loopCts?.Cancel(); } catch { }
        _loopCts?.Dispose();
        _loopCts = null;
        _loopStarted = false;
    }

    public async Task CheckAndDownloadSilentlyAsync(bool manual = false)
    {
        if (IsChecking) return;
        IsChecking = true;
        RaiseStatus();
        try
        {
            var source = new GithubSource(_repoUrl, _token, false);
            _manager = new UpdateManager(source);
            if (!_manager.IsInstalled)
            {
                StatusText = $"v{CurrentVersion} (Mode portable / dev — install via Setup.exe untuk auto-update)";
                return;
            }

            if (manual)
            {
                StatusText = "Memeriksa pembaruan terbaru...";
                RaiseStatus();
            }

            var update = await _manager.CheckForUpdatesAsync();
            if (update is null)
            {
                StatusText = $"Versi terbaru (v{CurrentVersion})";
                return;
            }

            var newVer = update.TargetFullRelease.Version.ToString();
            AvailableVersion = newVer;
            StatusText = $"Mengunduh pembaruan v{newVer} di latar belakang...";
            RaiseStatus();

            await _manager.DownloadUpdatesAsync(update);
            _pendingUpdate = update;
            IsUpdateReady = true;
            StatusText = $"v{newVer} siap — otomatis terpasang saat aplikasi ditutup";
            _manager.WaitExitThenApplyUpdates(update);
            _log.Information("Update v{Version} downloaded and scheduled on exit.", newVer);
        }
        catch (Exception ex)
        {
            _log.Warning(ex, "Update check failed");
            if (manual)
                StatusText = $"Gagal memeriksa update: {ex.Message}";
        }
        finally
        {
            IsChecking = false;
            RaiseStatus();
        }
    }

    public void ApplyNowAndRestart()
    {
        if (_manager is not null && _pendingUpdate is not null && IsUpdateReady)
        {
            _manager.ApplyUpdatesAndRestart(_pendingUpdate);
        }
    }

    private void RaiseStatus() => StatusChanged?.Invoke(this, EventArgs.Empty);
}

