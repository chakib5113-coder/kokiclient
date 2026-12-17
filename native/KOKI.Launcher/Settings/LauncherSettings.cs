using System.IO;
using System.Text.Json;

namespace KOKI.Launcher;

public sealed class LauncherSettings
{
    public string Theme { get; set; } = "Dark";
    public string Accent { get; set; } = "Orange";
    public bool RememberLastProfile { get; set; } = true;
}

public static class LauncherSettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static LauncherSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<LauncherSettings>(File.ReadAllText(path), Options)
                    ?? new LauncherSettings();
        }
        catch
        {
            try
            {
                if (File.Exists(path))
                    File.Copy(path, path + ".backup", overwrite: true);
            }
            catch { }
        }
        return new LauncherSettings();
    }

    public static void Save(string path, LauncherSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
        File.Move(temp, path, overwrite: true);
    }
}
