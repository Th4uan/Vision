namespace Vision.Desktop.Core.Settings;

public interface ISecretStore
{
    byte[]? Read(string name);

    bool Write(string name, byte[] value);

    void Delete(string name);
}
