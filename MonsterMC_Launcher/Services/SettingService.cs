using System.IO;
using MonsterMC.Models;
using Newtonsoft.Json;

namespace MonsterMC.Services;

public class LauncherSettings
{
    public string JavaPath { get; set; } = string.Empty;
    public string GameDirectory { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".monstermc");
    public int DefaultRamMb { get; set; } = 4096;
    public bool KeepLauncherOpen { get; set; } = false;
    public bool AutoUpdate { get; set; } = true;
    public string Language { get; set; } = "tr";
    public string Theme { get; set; } = "dark";
    public bool DiscordRpc { get; set; } = true;
    public string SelectedProfile { get; set; } = "Varsayılan";

    public List<LaunchProfile> Profiles { get; set; } =
    [
        new LaunchProfile { Name = "Vanilla", MinecraftVersion = "1.20.4", ModLoader = "Vanilla", IconEmoji = "🌿", IsDefault = false },
        new LaunchProfile { Name = "Fabric",  MinecraftVersion = "1.20.4", ModLoader = "Fabric",  ModLoaderVersion = "0.15.7", IconEmoji = "🧵", IsDefault = true  },
        new LaunchProfile { Name = "Forge",   MinecraftVersion = "1.20.1", ModLoader = "Forge",   ModLoaderVersion = "47.2.0", IconEmoji = "⚒️", IsDefault = false },
    ];
}

public static class SettingsService
{
    private static readonly string DataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MonsterMC");
    private static readonly string SettingsFile = Path.Combine(DataDir, "settings.json");

    public static LauncherSettings Current { get; private set; } = new();

    public static void Initialize()
    {
        Directory.CreateDirectory(DataDir);
        Load();
    }

    public static void Load()
    {
        try
        {
            if (File.Exists(SettingsFile))
                Current = JsonConvert.DeserializeObject<LauncherSettings>(
                    File.ReadAllText(SettingsFile)) ?? new();
        }
        catch { Current = new LauncherSettings(); }
    }

    public static void Save() =>
        File.WriteAllText(SettingsFile,
            JsonConvert.SerializeObject(Current, Formatting.Indented));
}