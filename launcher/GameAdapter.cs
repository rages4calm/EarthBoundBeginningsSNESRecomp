using System.Text;
using System.Text.Json;
using Companion.Launcher.Core;

/// <summary>
/// The EBBR port on the Companion Launcher. It has only what is needed to play: choose the game file, display and sound
/// settings, saves, and credits. No mods, music packs, languages, achievements or extras.
/// </summary>
public sealed class GameAdapter : JsonGameAdapterBase, IGameSaves, IGameVersion, IGameCredits
{
    public const string GameId = "earthbound-beginnings-ebbr", RomId = "rom.path";
    public static readonly ProfileDescriptor Original = new("original", "EBBR 1.2", "ebbr-1.2");
    // Our own colours: nothing here comes from EBBR's logo or art.
    private static readonly LauncherTheme Theme = new("#111A22", "#1C2934", "#F0B45A", "#F3F1EA", "#A9B5BD") { Kicker = "Unofficial PC port" };

    public string GameFolder { get; }
    public string DisplayVersion { get; } = typeof(GameAdapter).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "";
    public GameCredits Credits => EbbrCredits.Page;

    /// <param name="dataRoot">Where the launcher keeps its own files. Default: COMPANION_DATA_ROOT, else the shared Companion folder.</param>
    /// <param name="gameFolder">The game folder to use instead of the one this launcher sits in.</param>
    public GameAdapter(string? dataRoot = null, string? gameFolder = null)
        : this((FindGameFolder(gameFolder), Path.GetFullPath(dataRoot ?? Environment.GetEnvironmentVariable("COMPANION_DATA_ROOT") ?? CompanionDataPaths.DesktopRoot()))) { }

    private GameAdapter((string Folder, string Root) start) : base(Define(start.Folder), new[] { Original }, start.Root) => GameFolder = start.Folder;

    private static GameDefinition Define(string folder)
    {
        var options = new List<OptionDefinition>
        {
            OptionDefinition.FilePath(RomId, "Game", "Your game file", SuggestedRom(folder), PathPicker.File("SNES games", "sfc", "smc"),
                "Your own EarthBound (USA) ROM with the EBBR 1.2 patch applied. Never copied or changed."),
        };
        options.AddRange(NativeConfig.Options);
        return new(GameId, "EarthBound Beginnings", "The EBBR team's remake, version 1.2", options, Branding: Theme);
    }

    /// <summary>The requested folder, else the launcher's own folder or one above it that holds the game.</summary>
    public static string FindGameFolder(string? requested)
    {
        if (!string.IsNullOrWhiteSpace(requested)) return Path.GetFullPath(requested);
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (HoldsGame(directory.FullName)) return directory.FullName;
        return Path.GetFullPath(AppContext.BaseDirectory);
    }

    public static bool HoldsGame(string folder) => File.Exists(Path.Combine(folder, GameProcess.ExeName));

    /// <summary>The file the game was last played with (rom.cfg), if it is still there.</summary>
    private static string SuggestedRom(string folder)
    {
        try
        {
            var file = Path.Combine(folder, "rom.cfg");
            if (File.Exists(file) && new FileInfo(file).Length < 8192
                && File.ReadAllLines(file).Select(line => line.Trim().Trim('"')).FirstOrDefault(line => line.Length > 0) is { } path
                && Path.IsPathFullyQualified(path) && File.Exists(path)) return path;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        return "";
    }

    public override SettingsSnapshot ReadSettings(ProfileDescriptor profile)
    {
        var stored = base.ReadSettings(profile);
        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        values[RomId] = stored.Values.TryGetValue(RomId, out var rom) ? rom.Clone() : Definition.Options.First(option => option.Id == RomId).DefaultValue.Clone();
        var (native, revision) = NativeConfig.Read(GameFolder);
        foreach (var pair in native) values[pair.Key] = pair.Value;
        return new(values, stored.Revision + "|" + revision);
    }

    public override void ApplySettings(ProfileDescriptor profile, IReadOnlyDictionary<string, JsonElement> values, string expectedRevision)
    {
        var errors = OptionValidation.Validate(Definition, values).ToArray();
        if (errors.Length > 0) throw new SettingsValidationException(errors);
        var current = ReadSettings(profile);
        if (current.Revision != expectedRevision) throw new SettingsConflictException();
        if (NativeConfig.Differs(current.Values, values))
        {
            if (!HoldsGame(GameFolder)) throw new InvalidOperationException(NoGame);
            if (GameProcess.IsRunning(GameFolder))
                throw new InvalidOperationException("Close the game before changing its settings here. It saves its own settings when it closes, which would undo these.");
            NativeConfig.Write(GameFolder, current.Values, values);
        }
        if (values[RomId].GetRawText() == current.Values[RomId].GetRawText()) return;
        var stored = base.ReadSettings(profile);
        stored.Values[RomId] = values[RomId].Clone();
        Store(profile).Write(stored.Values, stored.Revision);
    }

    private string NoGame => "The game program (" + GameProcess.ExeName + ") is not in this launcher's folder. Unpack the whole download again.";

    public override Readiness CheckReady(ProfileDescriptor profile, IReadOnlyDictionary<string, JsonElement> values)
    {
        if (!HoldsGame(GameFolder)) return new(false, NoGame);
        var rom = RomCheck.Check(values[RomId].GetString() ?? "");
        return rom.Kind == RomCheck.Kind.Ebbr12 ? new(true, rom.Message) : new(false, rom.Message) { Choose = new[] { RomId } };
    }

    public override LaunchPlan BuildLaunchPlan(ProfileDescriptor profile, IReadOnlyDictionary<string, JsonElement> values, bool resume)
    {
        if (resume) throw new NotSupportedException("This game has no resume.");
        var ready = CheckReady(profile, values);
        if (!ready.Ready) throw new InvalidOperationException(ready.Summary);
        return new(Path.Combine(GameFolder, GameProcess.ExeName), GameFolder, new[] { "--rom", values[RomId].GetString()! });
    }

    /// <summary>The cartridge save and the save states, beside the game.</summary>
    public IReadOnlyList<string> SaveSources(ProfileDescriptor profile) => new[] { Path.Combine(GameFolder, "saves") };
    public string BackupDirectory(ProfileDescriptor profile) => Path.Combine(DataRoot, GameId, "save-backups");
}
