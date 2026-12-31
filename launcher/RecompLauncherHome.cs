using Companion.Launcher.Core;

/// <summary>
/// A copy that RecompLauncher installed. An update there replaces the program files, so everything the player has (both
/// editions' saves, config.ini, keybinds.ini, the remembered ROMs, screenshots) is in the data folder it names in
/// RECOMPLAUNCHER_DATA. The "game folder" of this launcher is then that data folder, the game is told the same with
/// --data-dir, and only what a release ships (the programs, SDL3.dll, assets) is read beside the launcher.
/// In every other copy both are one folder and nothing here does anything.
/// </summary>
public static class RecompLauncherHome
{
    /// <summary>The ROM the player already chose in RecompLauncher (--rom).</summary>
    public static string? Rom { get; set; }
    /// <summary>The folder with the program files; the tests set it.</summary>
    public static string Install { get; set; } = AppContext.BaseDirectory;

    /// <summary>RecompLauncher's data folder, or null for every other copy.</summary>
    public static string? Data => RecompLauncherEnvironment.DataDirectory();

    private static bool IsData(string folder) => Data is { } data
        && string.Equals(Path.GetFullPath(folder).TrimEnd('\\', '/'), data.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    /// <summary>Where the files a release ships are, for the player's folder <paramref name="folder"/>.</summary>
    public static string Programs(string folder) => IsData(folder) ? Install : folder;

    /// <summary>What the game has to be told so that it uses the same folder as this launcher.</summary>
    public static string[] Arguments(string folder) => IsData(folder) ? new[] { "--data-dir", folder } : Array.Empty<string>();

    /// <summary>RecompLauncher's own menu uses the controller too, so the game must not listen while that is in front.</summary>
    public static IReadOnlyDictionary<string, string>? Environment =>
        Data is null ? null : new Dictionary<string, string> { ["SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS"] = "0" };

    /// <summary>The file chosen in RecompLauncher, unless it is the other edition's. A wrong file is offered too, so that the Play page can say what it is.</summary>
    public static string? RomFor(Edition edition) =>
        Data is not null && Rom is { } rom && RomCheck.Check(rom, edition).Kind is not (RomCheck.Kind.Missing or RomCheck.Kind.OtherEdition) ? Path.GetFullPath(rom) : null;
}
