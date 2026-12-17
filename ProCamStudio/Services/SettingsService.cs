using System.IO;
using System.Text.Json;
using ProCamStudio.Models;

namespace ProCamStudio.Services;

public static class SettingsService
{
    private static readonly string ConfigDir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ProCamStudio");

    private static readonly string ConfigFile = Path.Combine(ConfigDir, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(ConfigFile))
            {
                string json = File.ReadAllText(ConfigFile);
                var settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                if (settings is not null)
                {
                    if (string.IsNullOrWhiteSpace(settings.Capture.OutputDirectory))
                    {
                        settings.Capture.OutputDirectory = Path.Combine(
                            Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ProCamStudio");
                    }
                    return settings;
                }
            }
        }
        catch
        {
            // Fall back to defaults on corrupted config
        }

        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(ConfigDir);
            string json = JsonSerializer.Serialize(settings, JsonOptions);
            File.WriteAllText(ConfigFile, json);
        }
        catch
        {
            // Ignore write errors
        }
    }
}
