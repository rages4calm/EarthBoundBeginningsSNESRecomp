using System.Text;
using Companion.Launcher.Core;

/// <summary>
/// The Android part (android/MainActivity.cs sets the functions). A phone has one full-screen window, no keyboard and no
/// program files, so rows for those are not there. Their values stay in the game's files as they are.
/// </summary>
public static partial class HostPlatform
{
    public static bool Mobile { get; } =
#if PHONE_TEST
        true;   // launcher/tests/phone: what Android shows, on a computer
#else
        OperatingSystem.IsAndroid();
#endif
    /// <summary>Where the list of editions is.</summary>
    public static string Top => Mobile ? "at the top" : "at the top right";
    /// <summary>In place of a program's path: which edition the app is to start.</summary>
    public static string Route(Edition edition) => "game:" + edition.Profile.Id;
    /// <summary>The file that says the app has laid out its data files in the game folder.</summary>
    public const string Marker = ".installed";

    /// <summary>Whether one of the game's own processes is alive.</summary>
    public static Func<bool>? PackageGameRunning { get; set; }
    /// <summary>Opens the player's saves in Android's Files app; false where the device has none.</summary>
    public static Func<bool>? ShowFiles { get; set; }
    /// <summary>Hands a text to the system's share menu, where the player picks who gets it.</summary>
    public static Func<string, bool>? ShareReport { get; set; }
    /// <summary>The device, and how the last runs ended according to Android.</summary>
    public static Func<string>? DescribeDevice { get; set; }

    private static readonly HashSet<string> DesktopOnly = new() { "video.fullscreen", "video.scale", "video.vsync", "input.keyboard", "ebbr.pad.fullscreen", "ebbr.pad.screenshot" };
    public static bool Offers(string id, string section = "") => !Mobile || !DesktopOnly.Contains(id) && section is not (NativeConfig.KeyboardPage or NativeConfig.HotkeysPage);

    /// <summary>A row's help where the one for computers would be wrong on a phone.</summary>
    public static OptionDefinition Worded(OptionDefinition option) => !Mobile ? option : option.Id switch
    {
        GameAdapter.RomId => option with { Help = "The app makes its own copy to play from. Your file is not changed." },
        NativeConfig.TurboSpeedId => option with { Help = "Your device may not reach the higher speeds." },
        "audio.volume" => option with { Help = "Your phone's volume buttons work too." },
        _ => option,
    };

    // ---- the last error, for a report that only the player can send

    private const string ErrorFile = "launcher-error.txt", GameLog = "last-game.log";

    /// <summary>Keeps an unexpected error of the launcher. Never throws.</summary>
    public static void WriteError(string gameFolder, Exception? error)
    {
        try
        {
            var logs = Directory.CreateDirectory(Path.Combine(gameFolder, "logs")).FullName;
            File.WriteAllText(Path.Combine(logs, ErrorFile), $"{DateTimeOffset.Now:u}\n{error}\n");
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>
    /// Why the game started at <paramref name="started"/> (UTC) ended before its first frame; null when it got further. Android
    /// passes no exit code on, so its own log says it: each step is a "[host ...]" line, with FAILED where it gives up.
    /// </summary>
    public static string? WhyNotStarted(string gameFolder, DateTime started)
    {
        try
        {
            var log = new FileInfo(Path.Combine(gameFolder, "logs", GameLog));
            if (!log.Exists || log.LastWriteTimeUtc < started.AddSeconds(-2)) return "The game closed before it could start. Problem report on the Game page has the details.";
            var steps = File.ReadLines(log.FullName).Where(line => line.StartsWith("[host ", StringComparison.Ordinal)).Select(line => line[(line.IndexOf(']') + 1)..].Trim()).ToList();
            if (steps.Contains("entering main loop")) return null;
            return "The game could not start. " + (steps.Count == 0 ? "" : (steps[^1].Contains("FAILED") ? "" : "Its last step: ") + steps[^1] + ". ") + "Problem report on the Game page has the details.";
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException) { return null; }
    }

    public static string Report(string gameFolder, string version)
    {
        var text = new StringBuilder($"EarthBound Beginnings, unofficial Android port {version}\n{DescribeDevice?.Invoke()}\n");
        foreach (var name in new[] { ErrorFile, GameLog })
            try
            {
                var file = Path.Combine(gameFolder, "logs", name);
                if (!File.Exists(file)) continue;
                var all = File.ReadAllText(file);
                text.Append($"\n--- {name} ---\n{(all.Length > 6000 ? all[^6000..] : all)}\n");
            }
            catch (Exception problem) when (problem is IOException or UnauthorizedAccessException) { }
        return text.ToString();
    }
}

public sealed partial class GameAdapter
{
    private IReadOnlyList<LauncherTool> MobileTools => new[]
    {
        new LauncherTool("files", "Saves in the Files app", "Opens your saves and their backups in Android's Files app, to copy them out or bring one along.",
            _ => Task.FromResult(HostPlatform.ShowFiles?.Invoke() == true ? LauncherToolResult.Success("") : LauncherToolResult.Failure("This device has no Files app that can show them.")),
            RequiresCleanDraft: false, Section: "Game") { After = RomId },
        new LauncherTool("report", "Problem report", "Opens the share menu with the last error, the end of the game's log, the version and the device model. You choose where it goes. Nothing is sent by itself.",
            _ => Task.FromResult(HostPlatform.ShareReport?.Invoke(HostPlatform.Report(GameFolder, DisplayVersion)) == true ? LauncherToolResult.Success("") : LauncherToolResult.Failure("Nothing on this device can share text.")),
            RequiresCleanDraft: false, Section: "Game") { After = RomId },
    };
}
