using System.Text;
using Google.Apis.Json;
using Google.Apis.Util.Store;

namespace BackupGuard.Core.Security;

/// <summary>
/// Armazena o token OAuth do Google criptografado com DPAPI, em vez do token.json em texto puro.
/// </summary>
public sealed class DpapiDataStore(string directory) : IDataStore
{
    private string PathFor<T>(string key) =>
        Path.Combine(directory, $"{typeof(T).Name}-{key}.bin".Replace(Path.DirectorySeparatorChar, '_'));

    public Task StoreAsync<T>(string key, T value)
    {
        Directory.CreateDirectory(directory);
        var json = NewtonsoftJsonSerializer.Instance.Serialize(value);
        // O token é renovado periodicamente: gravação resistente a queda de energia.
        SafeFile.Write(PathFor<T>(key), Dpapi.Protect(Encoding.UTF8.GetBytes(json)));
        return Task.CompletedTask;
    }

    public Task DeleteAsync<T>(string key)
    {
        File.Delete(PathFor<T>(key));
        File.Delete(PathFor<T>(key) + ".bak");
        return Task.CompletedTask;
    }

    public Task<T> GetAsync<T>(string key)
    {
        var path = PathFor<T>(key);
        if (!File.Exists(path))
            return Task.FromResult<T>(default!);
        return Task.FromResult(SafeFile.Read(path,
            bytes => NewtonsoftJsonSerializer.Instance.Deserialize<T>(Encoding.UTF8.GetString(Dpapi.Unprotect(bytes)))));
    }

    public Task ClearAsync()
    {
        if (Directory.Exists(directory))
            foreach (var file in Directory.GetFiles(directory, "*.bin*"))
                File.Delete(file);
        return Task.CompletedTask;
    }
}
