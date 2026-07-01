using Microsoft.Extensions.Options;

namespace KnowledgeBase.API.Services;

/// <summary>
/// Singleton that holds the FileSystemWatcher.
/// Debounces rapid changes (e.g. file saves that trigger multiple events).
/// </summary>
public class FileWatcherService : IDisposable
{
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly KnowledgeBaseOptions _opts;
    private readonly ILogger<FileWatcherService> _logger;

    // Debounce: track pending files and delay processing
    private readonly Dictionary<string, CancellationTokenSource> _pending = new();
    private readonly object _lock = new();
    private readonly TimeSpan _debounce = TimeSpan.FromSeconds(2);

    public event Func<string, Task>? OnFileChanged;
    public event Func<string, Task>? OnFileDeleted;

    public FileWatcherService(
        IOptions<KnowledgeBaseOptions> options,
        ILogger<FileWatcherService> logger)
    {
        _opts   = options.Value;
        _logger = logger;
    }

    public void Start()
    {
        foreach (var path in _opts.WatchedFolderPaths)
        {
            if (!Directory.Exists(path))
            {
                _logger.LogWarning("Watched folder not found, watcher not started: {Path}", path);
                continue;
            }

            var watcher = new FileSystemWatcher(path)
            {
                NotifyFilter          = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                IncludeSubdirectories = true,
                EnableRaisingEvents   = true,
                Filter                = "*.*"
            };

            watcher.Created += OnChanged;
            watcher.Changed += OnChanged;
            watcher.Deleted += OnDeleted;
            watcher.Renamed += OnRenamed;
            watcher.Error   += OnError;

            _watchers.Add(watcher);
            _logger.LogInformation("File watcher started on: {Path}", path);
        }
    }

    public void Stop()
    {
        foreach (var watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }
        _watchers.Clear();
    }

    // -------------------------------------------------------------------------
    // Event handlers
    // -------------------------------------------------------------------------

    private void OnChanged(object sender, FileSystemEventArgs e)
    {
        if (!IsSupported(e.FullPath)) return;
        ScheduleReindex(e.FullPath);
    }

    private void OnDeleted(object sender, FileSystemEventArgs e)
    {
        if (!IsSupported(e.FullPath)) return;
        _logger.LogInformation("File deleted: {File}", e.Name);
        _ = OnFileDeleted?.Invoke(e.FullPath);
    }

    private void OnRenamed(object sender, RenamedEventArgs e)
    {
        // Old name deleted, new name indexed
        if (IsSupported(e.OldFullPath))
            _ = OnFileDeleted?.Invoke(e.OldFullPath);
        if (IsSupported(e.FullPath))
            ScheduleReindex(e.FullPath);
    }

    private void OnError(object sender, ErrorEventArgs e) =>
        _logger.LogError(e.GetException(), "FileSystemWatcher error");

    // -------------------------------------------------------------------------
    // Debounce logic — wait 2s after last event before triggering
    // -------------------------------------------------------------------------
    private void ScheduleReindex(string filePath)
    {
        lock (_lock)
        {
            if (_pending.TryGetValue(filePath, out var existing))
            {
                existing.Cancel();
                existing.Dispose();
            }

            var cts = new CancellationTokenSource();
            _pending[filePath] = cts;

            _ = Task.Delay(_debounce, cts.Token).ContinueWith(t =>
            {
                if (t.IsCanceled) return;
                lock (_lock) { _pending.Remove(filePath); }
                _logger.LogInformation("File changed (debounced): {File}", Path.GetFileName(filePath));
                _ = OnFileChanged?.Invoke(filePath);
            });
        }
    }

    private bool IsSupported(string filePath) =>
        _opts.SupportedExtensions.Contains(
            Path.GetExtension(filePath).ToLowerInvariant());

    public void Dispose() => Stop();
}

/// <summary>
/// Hosted service that starts the watcher and wires up indexing on startup.
/// </summary>
public class FileWatcherHostedService(
    FileWatcherService watcher,
    IServiceScopeFactory scopeFactory,
    ILogger<FileWatcherHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken ct)
    {
        // Wire up change events
        watcher.OnFileChanged += async filePath =>
        {
            using var scope = scopeFactory.CreateScope();
            var indexer = scope.ServiceProvider.GetRequiredService<DocumentIndexService>();
            try { await indexer.IndexFileAsync(filePath); }
            catch (Exception ex) { logger.LogError(ex, "Failed to index changed file: {File}", filePath); }
        };

        watcher.Start();

        // Full re-index on startup (catches any changes while app was down)
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(5), ct); // let app warm up first
            using var scope = scopeFactory.CreateScope();
            var indexer = scope.ServiceProvider.GetRequiredService<DocumentIndexService>();
            await indexer.IndexFolderAsync(ct);
        }, ct);
    }

    public Task StopAsync(CancellationToken ct)
    {
        watcher.Stop();
        return Task.CompletedTask;
    }
}
