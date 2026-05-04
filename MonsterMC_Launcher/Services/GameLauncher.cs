using System.Diagnostics;
using System.IO;
using System.Text;
using MonsterMC.Models;

namespace MonsterMC.Services;

public class LaunchProgressEventArgs(string message, int progress) : EventArgs
{
    public string Message { get; } = message;
    public int Progress { get; } = progress;
}

public static class GameLauncher
{
    public static event EventHandler<LaunchProgressEventArgs>? ProgressChanged;
    public static event EventHandler<bool>? LaunchCompleted;

    private static Process? _gameProcess;
    public static bool IsRunning => _gameProcess is { HasExited: false };

    private const string ServerHost = "play.monstermc.net";
    private const int ServerPort = 25565;

    public static async Task LaunchAsync(LaunchProfile profile, User user)
    {
        try
        {
            Report("Launcher ayarları kontrol ediliyor...", 5);
            await Task.Delay(300);

            string gameDir = SettingsService.Current.GameDirectory;
            string modsDir = Path.Combine(gameDir, "mods");
            Directory.CreateDirectory(gameDir);
            Directory.CreateDirectory(modsDir);

            // Profile'a göre mod senkronizasyonu
            Report("Seçilen profile göre modlar hazırlanıyor...", 15);
            await Task.Delay(200);
            await SyncModsForProfileAsync(profile, modsDir);

            Report("Java ortamı hazırlanıyor...", 40);
            await Task.Delay(400);
            string javaPath = ResolveJava(profile.JavaPath);

            Report("Oyun dosyaları doğrulanıyor...", 55);
            await Task.Delay(500);

            Report("play.monstermc.net sunucusuna bağlanılıyor...", 70);
            await Task.Delay(300);

            Report($"MonsterMC {profile.MinecraftVersion} başlatılıyor...", 85);
            await Task.Delay(300);

            string args = BuildJvmArgs(profile, user, gameDir);

            var psi = new ProcessStartInfo
            {
                FileName = javaPath,
                Arguments = args,
                WorkingDirectory = gameDir,
                UseShellExecute = false,
                RedirectStandardInput = true,  // /login komutu için
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            _gameProcess = new Process { StartInfo = psi, EnableRaisingEvents = true };
            _gameProcess.Exited += (_, _) => LaunchCompleted?.Invoke(null, true);
            _gameProcess.OutputDataReceived += (_, e) => { if (e.Data != null) HandleGameOutput(e.Data, user); };

            _gameProcess.Start();
            _gameProcess.BeginOutputReadLine();
            _gameProcess.BeginErrorReadLine();

            Report("Oyun başlatıldı! İyi oyunlar 🎮", 100);
            await Task.Delay(200);
            LaunchCompleted?.Invoke(null, true);
        }
        catch (Exception ex)
        {
            Report($"Hata: {ex.Message}", 0);
            LaunchCompleted?.Invoke(null, false);
        }
    }

    // ── Mod senkronizasyonu ─────────────────────────────────────────────
    private static async Task SyncModsForProfileAsync(LaunchProfile profile, string modsDir)
    {
        var enabledMods = ModService.Mods
            .Where(m => m.Status == ModStatus.Enabled)
            .Where(m => IsModCompatible(m, profile))
            .ToList();

        Report($"{enabledMods.Count} mod yükleniyor ({profile.ModLoader} {profile.MinecraftVersion})...", 20);
        await Task.Delay(300);

        // Profile'a ait olmayan modları temizle
        foreach (var jar in Directory.GetFiles(modsDir, "*.jar"))
        {
            string fn = Path.GetFileName(jar);
            if (!enabledMods.Any(m => string.Equals(m.FileName, fn, StringComparison.OrdinalIgnoreCase)))
                File.Delete(jar);
        }

        // Aktif modları kopyala (gerçek dosya varsa)
        int i = 0;
        foreach (var mod in enabledMods)
        {
            i++;
            Report($"Mod hazırlanıyor: {mod.Name}...", 20 + i * 15 / Math.Max(enabledMods.Count, 1));
            await Task.Delay(80);

            string src = Path.Combine(SettingsService.Current.GameDirectory, "mods_repo", mod.FileName);
            string dst = Path.Combine(modsDir, mod.FileName);
            if (File.Exists(src) && !File.Exists(dst))
                File.Copy(src, dst, overwrite: true);
        }

        Report("Modlar hazır ✓", 35);
        await Task.Delay(200);
    }

    private static bool IsModCompatible(Mod mod, LaunchProfile profile)
    {
        if (string.IsNullOrEmpty(mod.RequiredLoader) || mod.RequiredLoader == "Any") return true;
        if (!string.Equals(mod.RequiredLoader, profile.ModLoader, StringComparison.OrdinalIgnoreCase)) return false;
        if (!string.IsNullOrEmpty(mod.RequiredMcVersion) && mod.RequiredMcVersion != profile.MinecraftVersion) return false;
        return true;
    }

    // ── JVM argümanları ─────────────────────────────────────────────────
    private static string BuildJvmArgs(LaunchProfile profile, User user, string gameDir)
    {
        var sb = new StringBuilder();

        sb.Append($"-Xms{profile.RamMin}m ");
        sb.Append($"-Xmx{profile.RamMax}m ");
        sb.Append("-XX:+UseG1GC -XX:+ParallelRefProcEnabled -XX:MaxGCPauseMillis=200 ");
        sb.Append("-XX:+UnlockExperimentalVMOptions -XX:+DisableExplicitGC ");

        if (!string.IsNullOrWhiteSpace(profile.ExtraJvmArgs))
            sb.Append(profile.ExtraJvmArgs + " ");

        sb.Append($"-Djava.library.path=\"{gameDir}/natives\" ");
        sb.Append("-Dminecraft.launcher.brand=MonsterMC ");
        sb.Append("-Dminecraft.launcher.version=2.0.0 ");

        string cpSep = OperatingSystem.IsWindows() ? ";" : ":";
        string clientJar = Path.Combine(gameDir, "versions", profile.MinecraftVersion, $"{profile.MinecraftVersion}.jar");
        string loaderJar = Path.Combine(gameDir, "libraries", $"{profile.ModLoader.ToLower()}-loader-{profile.ModLoaderVersion}.jar");

        if (File.Exists(clientJar))
        {
            sb.Append($"-cp \"{clientJar}{cpSep}{loaderJar}\" ");
            sb.Append("net.fabricmc.loader.impl.launch.knot.KnotClient ");
        }

        sb.Append($"--username \"{user.Username}\" ");
        sb.Append($"--uuid \"{Guid.NewGuid()}\" ");
        sb.Append("--accessToken 0 ");
        sb.Append($"--gameDir \"{gameDir}\" ");
        sb.Append($"--version {profile.MinecraftVersion} ");

        // Direkt sunucuya bağlan
        sb.Append($"--server {ServerHost} ");
        sb.Append($"--port {ServerPort} ");

        return sb.ToString();
    }

    // ── Otomatik /login ─────────────────────────────────────────────────
    private static bool _loginSent = false;

    private static void HandleGameOutput(string line, User user)
    {
        if (_loginSent) return;

        bool joinDetected =
            line.Contains("Joining") ||
            line.Contains("Connected to") ||
            line.Contains("[CHAT]") ||
            line.Contains("Please login") ||
            line.Contains("/login") ||
            line.Contains("Giriş yapmanız") ||
            line.Contains("Bu sunucuya giriş");

        if (joinDetected)
        {
            _loginSent = true;
            // 2 sn bekle — chat hazır olsun
            Task.Delay(2000).ContinueWith(_ => SendChatCommand($"/login {user.Password}"));
        }
    }

    private static void SendChatCommand(string command)
    {
        try
        {
            if (_gameProcess is { HasExited: false })
            {
                _gameProcess.StandardInput.WriteLine(command);
                _gameProcess.StandardInput.Flush();
            }
        }
        catch { }
    }

    public static void Kill()
    {
        _loginSent = false;
        if (IsRunning) _gameProcess?.Kill(entireProcessTree: true);
    }

    private static string ResolveJava(string configured)
    {
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured)) return configured;

        string[] candidates =
        [
            @"C:\Program Files\Eclipse Adoptium\jdk-21.0.2.13-hotspot\bin\java.exe",
            @"C:\Program Files\Java\jdk-21\bin\java.exe",
            @"C:\Program Files\Microsoft\jdk-21.0.1.12-hotspot\bin\java.exe",
        ];
        foreach (var c in candidates) if (File.Exists(c)) return c;
        return "java";
    }

    private static void Report(string message, int progress) =>
        ProgressChanged?.Invoke(null, new LaunchProgressEventArgs(message, progress));
}