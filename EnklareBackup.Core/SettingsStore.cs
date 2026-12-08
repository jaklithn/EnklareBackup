using System.Text.Json;
using System.Text.Json.Serialization;

namespace EnklareBackup.Core;

public static class SettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static BackupSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            return new BackupSettings();
        }

        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<BackupSettings>(json, Options) ?? new BackupSettings();
    }

    public static void Save(string path, BackupSettings settings)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        File.WriteAllText(path, JsonSerializer.Serialize(settings, Options));
    }
}
