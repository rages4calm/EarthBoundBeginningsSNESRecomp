using Avalonia;
using Companion.Launcher.Avalonia;
using Companion.Launcher.Core;

/// <summary>The launcher on Linux: the same adapter as on Windows, on the kit's Avalonia window.</summary>
internal static class Program
{
    /// <summary>--game FOLDER opens on another copy of the game; otherwise the folder this launcher sits in. --rom FILE is what
    /// the player chose in RecompLauncher (recomplauncher.json). --play starts the game without the window, for Steam.</summary>
    [STAThread]
    private static int Main(string[] args)
    {
        string? game = null;
        var rest = new List<string>();
        for (var i = 0; i < args.Length; i++)
            if (args[i] == "--game" && i + 1 < args.Length) game = args[++i];
            else if (args[i] == "--rom" && i + 1 < args.Length) RecompLauncherHome.Rom = args[++i];
            else rest.Add(args[i]);
        args = rest.ToArray();
        if (DirectPlay.IsRequested(args) && DirectPlay.Run(new LauncherController(new GameAdapter(gameFolder: game)), Console.Error) is { } exitCode) return exitCode;
        HostPlatform.Ask = AskWindow.Show;
        CompanionApp.AdapterFactory = () => new GameAdapter(gameFolder: game);
        return AppBuilder.Configure<CompanionApp>().UsePlatformDetect().WithInterFont().StartWithClassicDesktopLifetime(args);
    }
}
