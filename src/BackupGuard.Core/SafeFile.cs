namespace BackupGuard.Core;

/// <summary>
/// Gravação resistente a queda de energia: grava num temporário, força a ida ao disco e troca,
/// guardando a versão anterior em .bak. A leitura recupera o .bak se o arquivo estiver estragado.
/// </summary>
public static class SafeFile
{
    public static void Write(string path, ReadOnlySpan<byte> data)
    {
        var tmp = path + ".tmp";
        using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
            stream.Write(data);
            stream.Flush(flushToDisk: true);
        }
        if (File.Exists(path))
            File.Replace(tmp, path, path + ".bak", ignoreMetadataErrors: true);
        else
            File.Move(tmp, path);
    }

    /// <summary>
    /// Lê e interpreta o arquivo; se <paramref name="parse"/> falhar, usa a versão anterior (.bak),
    /// restaura-a no lugar e guarda o arquivo estragado ao lado para análise.
    /// </summary>
    public static T Read<T>(string path, Func<byte[], T> parse)
    {
        try
        {
            return parse(File.ReadAllBytes(path));
        }
        catch (Exception ex) when (ex is not IOException and not UnauthorizedAccessException && File.Exists(path + ".bak"))
        {
            var value = parse(File.ReadAllBytes(path + ".bak"));
            File.Copy(path, $"{path}.corrompido-{DateTime.Now:yyyyMMdd-HHmmss}", overwrite: true);
            File.Copy(path + ".bak", path, overwrite: true);
            return value;
        }
    }
}
