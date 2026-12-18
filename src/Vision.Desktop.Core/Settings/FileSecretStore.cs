namespace Vision.Desktop.Core.Settings;

public class FileSecretStore(Func<byte[], byte[]>? protect = null, Func<byte[], byte[]>? unprotect = null) : ISecretStore
{
    private static string Folder => Path.Combine(AppPaths.UserData, "secrets");

    public byte[]? Read(string name)
    {
        try
        {
            var file = PathFor(name);
            if (!File.Exists(file)) return null;
            var data = File.ReadAllBytes(file);
            return unprotect is null ? data : unprotect(data);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    public bool Write(string name, byte[] value)
    {
        try
        {
            CreateFolder();
            var file = PathFor(name);
            var temporary = file + ".tmp";
            File.WriteAllBytes(temporary, protect is null ? value : protect(value));
            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(temporary, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            File.Move(temporary, file, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        {
            return false;
        }
    }

    public void Delete(string name)
    {
        try
        {
            File.Delete(PathFor(name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void CreateFolder()
    {
        var folder = Directory.CreateDirectory(Folder);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(folder.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private static string PathFor(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return Path.Combine(Folder, name + ".bin");
    }
}
