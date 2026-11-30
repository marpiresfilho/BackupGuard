using BackupGuard.Core.Config;
using BackupGuard.Core.State;

namespace BackupGuard.Tests;

/// <summary>
/// Queda de energia no meio de uma gravação pode deixar o arquivo cheio de zeros. O serviço
/// precisa subir mesmo assim (caso real: servidor reiniciou durante o backup e o serviço não voltou).
/// </summary>
public sealed class PowerLossTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "bg-power-" + Guid.NewGuid().ToString("N"));
    private readonly AppPaths _paths;

    public PowerLossTests()
    {
        _paths = new AppPaths(_root);
        _paths.EnsureDirectories();
    }

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static void Corrupt(string path) => File.WriteAllBytes(path, new byte[512]);

    [Fact]
    public void State_recovers_previous_version_from_backup()
    {
        var store = new StateStore(_paths);
        store.Update(s => s.DriveRootFolderId = "primeiro");
        store.Update(s => s.DriveRootFolderId = "segundo"); // o anterior vai para .bak
        Corrupt(_paths.StateFile);

        var reloaded = new StateStore(_paths);

        Assert.Equal("primeiro", reloaded.Read(s => s.DriveRootFolderId));
        Assert.Single(Directory.GetFiles(_root, "state.json.corrompido-*"));
    }

    [Fact]
    public void State_starts_fresh_when_nothing_is_readable()
    {
        Corrupt(_paths.StateFile);

        var reloaded = new StateStore(_paths);

        Assert.Null(reloaded.Read(s => s.DriveRootFolderId));
        Assert.False(File.Exists(_paths.StateFile));
        Assert.Single(Directory.GetFiles(_root, "state.json.corrompido-*"));
    }

    [Fact]
    public void Config_recovers_previous_version_from_backup()
    {
        var store = new ConfigStore(_paths);
        store.Save(new AppConfig { MachineName = "antes" });
        store.Save(new AppConfig { MachineName = "depois" });
        Corrupt(_paths.ConfigFile);

        Assert.Equal("antes", store.LoadUnvalidated().MachineName);
        Assert.Equal("antes", store.LoadUnvalidated().MachineName); // o .bak foi restaurado no lugar
    }

    [Fact]
    public void History_skips_line_cut_by_power_loss()
    {
        var history = new BackupHistory(_paths);
        history.Append(new HistoryEntry(DateTimeOffset.UtcNow, "t", "a.cbk", true, 10, 5, "a.7z", "id", 1, null));
        File.AppendAllText(_paths.HistoryFile, "{\"timestampUtc\":\"2026-11-24T21:" + "\0\0\0\n");

        Assert.Single(history.ReadLast(10));
    }
}
