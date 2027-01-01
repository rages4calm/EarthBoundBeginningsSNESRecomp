using System.Text.Json;
using Companion.Launcher.Core;
using Companion.Launcher.Updates;

/// <summary>
/// The port on the Companion Launcher, for both editions (Edition.cs). It has only what is needed to play: the edition and
/// its game file, picture, sound, speed and rewind settings, keys and controller buttons, saves, and credits. No mods,
/// cheats, music packs or achievements. config.ini and keybinds.ini are shared; the ROM file, saves and backups are each
/// edition's own.
/// </summary>
public sealed partial class GameAdapter : JsonGameAdapterBase, IGameSaves, IGameVersion, IGameCredits, IOptionAvailability, IUpdatableGame
{
    public const string GameId = "earthbound-beginnings-ebbr", RomId = "rom.path";
    // Our own colours: nothing here comes from EBBR's logo or art.
    private static readonly LauncherTheme Theme = new("#111A22", "#1C2934", "#F0B45A", "#F3F1EA", "#A9B5BD") { Kicker = HostPlatform.Mobile ? "Unofficial Android port" : "Unofficial PC port" };

    private string remembered;

    public string GameFolder { get; }
    public string DisplayVersion { get; } = typeof(GameAdapter).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "";
    public GameCredits Credits => EbbrCredits.Page;

    /// <param name="dataRoot">Where the launcher keeps its own files. Default: COMPANION_DATA_ROOT, else the shared Companion folder.</param>
    /// <param name="gameFolder">The game folder to use instead of the one this launcher sits in.</param>
    public GameAdapter(string? dataRoot = null, string? gameFolder = null)
        : this((FindGameFolder(gameFolder), Path.GetFullPath(dataRoot ?? Environment.GetEnvironmentVariable("COMPANION_DATA_ROOT") ?? CompanionDataPaths.DesktopRoot()))) { }

    private GameAdapter((string Folder, string Root) start) : base(Define(start.Folder), Editions(start.Root, start.Folder), start.Root)
    {
        GameFolder = start.Folder;
        remembered = Profiles[0].Id;
    }

    private static GameDefinition Define(string folder)
    {
        var options = new List<OptionDefinition>
        {
            HostPlatform.Worded(OptionDefinition.FilePath(RomId, "Game", "Your game file", "", PathPicker.File("SNES games", "sfc", "smc"),
                "It is only read, never changed.")),
        };
        options.AddRange(NativeConfig.Options(folder));
        return new(GameId, "EarthBound Beginnings", "The EBBR team's remake, and Redux by ShadowOne333. Pick an edition " + HostPlatform.Top + ".", options, Branding: Theme)
        {
            SectionIntros = new Dictionary<string, string>
            {
                ["Game"] = "Pick the edition " + HostPlatform.Top + ". Each needs its own file, and each keeps its own saves.",
                [NativeConfig.SpeedPage] = HostPlatform.Mobile ? "While you play, fast-forward has its own button, and rewind is in the menu behind the three dots." : "The keys for these are on the Hotkeys page, and a controller button for each can be set on the Controller page.",
                [NativeConfig.KeyboardPage] = "The keys that play the game. Click one, then press the new key. Delete clears it.",
                [NativeConfig.HotkeysPage] = "Click a key, then press the new key or combination. Delete clears it.",
                [NativeConfig.InputPage] = "The save-state menu always opens with Select + R. For buttons of your own, see the Controller page.",
            },
        };
    }

    // ---- updates: GitHub releases of this repository. What the player has in the folder (saves, config.ini, keybinds.ini, rom.cfg,
    // screenshots) goes along to the new version by itself, because no release ships such a file.

    /// <summary>None on Android, where the app asks for no internet access: the kit then has no Updates page.</summary>
    public UpdateSource UpdateSource { get; } = HostPlatform.Mobile ? null! : new("rages4calm", "EarthBoundBeginningsSNESRecomp",
        new Dictionary<string, string> { ["windows-x64"] = "earthbound-beginnings-{version}-windows-x64.zip", ["linux-x64"] = "earthbound-beginnings-{version}-linux-x64.zip" },
        HostPlatform.Program("EarthBound Beginnings Launcher"))
    {
        // For the tests: a list of releases at another address.
        FeedOverride = Environment.GetEnvironmentVariable("EBBR_UPDATE_FEED") is { Length: > 0 } feed ? new Uri(feed) : null,
    };
    public string UpdateDataDirectory => Path.Combine(DataRoot, GameId);

    /// <summary>A game that is open would go on saving in the old folder. Throwing undoes the update.</summary>
    public void MigrateInstall(UpdateMigrationContext context)
    {
        if (GameProcess.IsRunning(context.PreviousInstall)) throw new UpdateException("Close the game first, then update.");
    }

    // ---- the chosen edition. The kit opens on the first profile, so the last one played comes first.

    private static string EditionFile(string root) => Path.Combine(root, GameId, "edition.txt");

    private static IReadOnlyList<ProfileDescriptor> Editions(string root, string folder)
    {
        var last = "";
        try { if (File.Exists(EditionFile(root))) last = File.ReadAllText(EditionFile(root)).Trim(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        if (last.Length == 0) last = Edition.All.FirstOrDefault(edition => RecompLauncherHome.RomFor(edition) is not null)?.Profile.Id ?? "";
        // A file for the other edition, chosen in RecompLauncher, counts for more than an edition that has no file to play.
        else if (Edition.All.FirstOrDefault(edition => edition.Profile.Id == last) is { } played && IsReady(RecompLauncherHome.RomFor(played.Other), played.Other))
        {
            try
            {
                var stored = new JsonSettingsStore(Path.Combine(Identity.ProfileDirectory(root, GameId, played.Profile), "settings.json")).Read();
                if (!IsReady(ChosenRom(stored, played, folder), played)) last = played.Other.Profile.Id;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or JsonException) { }   // the launcher says so itself when it opens
        }
        return Edition.All.Select(edition => edition.Profile).OrderBy(profile => profile.Id == last ? 0 : 1).ToArray();
    }

    private void Remember(ProfileDescriptor profile)
    {
        if (profile.Id == remembered) return;
        remembered = profile.Id;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(EditionFile(DataRoot))!);
            File.WriteAllText(EditionFile(DataRoot), profile.Id);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }   // it opens on the other one next time
    }

    // ---- the game folder

    /// <summary>The requested folder, else the launcher's own folder or one above it that holds the game.</summary>
    public static string FindGameFolder(string? requested)
    {
        if (!string.IsNullOrWhiteSpace(requested)) return Path.GetFullPath(requested);
        if (RecompLauncherHome.Data is { } data) return data;
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
            if (HoldsGame(directory.FullName)) return directory.FullName;
        return Path.GetFullPath(AppContext.BaseDirectory);
    }

    /// <summary>Whether either edition is there.</summary>
    public static bool HoldsGame(string folder) => Edition.All.Any(edition => edition.IsIn(RecompLauncherHome.Programs(folder)));

    /// <summary>A game file kept in the game's folder comes along with an update. Once the old folder is gone, the copy here is meant.</summary>
    private static string Here(string path, string folder)
    {
        if (path.Length == 0 || !Path.IsPathFullyQualified(path) || File.Exists(path)) return path;
        var copy = Path.Combine(folder, Path.GetFileName(path));
        return File.Exists(copy) ? copy : path;
    }

    /// <summary>The file this edition was last played with, if it is still there and has the right size.</summary>
    private static string SuggestedRom(Edition edition, string folder)
    {
        try
        {
            var file = Path.Combine(folder, edition.RomCache);
            if (File.Exists(file) && new FileInfo(file).Length < 8192
                && File.ReadAllLines(file).Select(line => line.Trim().Trim('"')).FirstOrDefault(line => line.Length > 0) is { } line
                && Here(line, folder) is var path && Path.IsPathFullyQualified(path) && File.Exists(path) && new FileInfo(path).Length - edition.Size is 0 or 512) return path;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException) { }
        return RecompLauncherHome.RomFor(edition) ?? "";
    }

    private static bool IsReady(string? rom, Edition edition) => rom is not null && RomCheck.Check(rom, edition).Kind == RomCheck.Kind.Ready;

    /// <summary>
    /// The file chosen in this launcher. In RecompLauncher the player picks the file there, also after moving it or patching
    /// it again, so that one is used when the file chosen here is gone or is not the right one.
    /// </summary>
    private static string ChosenRom(SettingsSnapshot stored, Edition edition, string folder)
    {
        var chosen = stored.Values.TryGetValue(RomId, out var rom) && rom.ValueKind == JsonValueKind.String ? Here(rom.GetString()!, folder) : null;
        var given = RecompLauncherHome.RomFor(edition);
        if (chosen is null || !File.Exists(chosen) && given is not null) chosen = SuggestedRom(edition, folder);
        return IsReady(given, edition) && !IsReady(chosen, edition) ? given! : chosen;
    }

    // ---- settings

    /// <summary>The kit calls this for the edition in use: at the start, after each change, and when the player picks another.</summary>
    public override SettingsSnapshot ReadSettings(ProfileDescriptor profile)
    {
        var stored = base.ReadSettings(profile);
        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        values[RomId] = OptionValue.From(ChosenRom(stored, Edition.Of(profile), GameFolder));
        var (native, revision) = NativeConfig.Read(GameFolder, Definition.Options.Where(option => option.Id != RomId));
        foreach (var pair in native) values[pair.Key] = pair.Value;
        // On Android the kit also reads both editions once at the start, so there the one last played or changed counts.
        if (!HostPlatform.Mobile) Remember(profile);
        return new(values, stored.Revision + "|" + revision);
    }

    public override IReadOnlyList<string> ValidateCustom(ProfileDescriptor profile, IReadOnlyDictionary<string, JsonElement> values) => NativeConfig.Problems(values).ToArray();

    public override void ApplySettings(ProfileDescriptor profile, IReadOnlyDictionary<string, JsonElement> values, string expectedRevision)
    {
        var errors = OptionValidation.Validate(Definition, values).Concat(ValidateCustom(profile, values)).ToArray();
        if (errors.Length > 0) throw new SettingsValidationException(errors);
        var current = ReadSettings(profile);
        if (current.Revision != expectedRevision) throw new SettingsConflictException();
        Remember(profile);
        if (NativeConfig.Differs(current.Values, values))
        {
            CheckWritable();
            NativeConfig.Write(GameFolder, current.Values, values);
        }
        if (values[RomId].GetRawText() == current.Values[RomId].GetRawText()) return;
        var stored = base.ReadSettings(profile);
        stored.Values[RomId] = values[RomId].Clone();
        Store(profile).Write(stored.Values, stored.Revision);
    }

    private void CheckWritable()
    {
        if (!HoldsGame(GameFolder)) throw new InvalidOperationException(NoGame);
        if (GameProcess.IsRunning(RecompLauncherHome.Programs(GameFolder)))
            throw new InvalidOperationException("Close the game before changing its settings here. It saves its own settings when it closes, which would undo these.");
    }

    /// <summary>Rows with nothing to do are greyed out, and the game file's row says what was chosen.</summary>
    public OptionAvailability CheckOptions(ProfileDescriptor profile, IReadOnlyDictionary<string, JsonElement> values)
    {
        var answer = NativeConfig.Availability(GameFolder, values);
        CheckGestures(answer, values);
        var rom = RomCheck.Check(values[RomId].GetString() ?? "", Edition.Of(profile));
        return answer.Note(RomId, (rom.Summary + "\n" + rom.Detail).Trim());
    }

    // ---- playing

    private static readonly string NoGame = HostPlatform.Mobile ? "The app's own files are missing. Install the app again." : "The game is not in this launcher's folder. Unpack the whole download again.";

    public override Readiness CheckReady(ProfileDescriptor profile, IReadOnlyDictionary<string, JsonElement> values)
    {
        var edition = Edition.Of(profile);
        if (!HoldsGame(GameFolder)) return new(false, NoGame);
        if (!edition.IsIn(RecompLauncherHome.Programs(GameFolder)))
            return new(false, $"The {edition.Name} program is not in this folder. Unpack the whole download again, or pick {edition.Other.Name} at the top right.");
        var rom = RomCheck.Check(values[RomId].GetString() ?? "", edition);
        return rom.Kind == RomCheck.Kind.Ready ? new(true, rom.Summary) : new(false, rom.Summary) { Choose = new[] { RomId } };
    }

    public override LaunchPlan BuildLaunchPlan(ProfileDescriptor profile, IReadOnlyDictionary<string, JsonElement> values, bool resume)
    {
        if (resume) throw new NotSupportedException("This game has no resume.");
        var ready = CheckReady(profile, values);
        if (!ready.Ready) throw new InvalidOperationException(ready.Summary);
        string rom;
        try { rom = RomCheck.Playable(values[RomId].GetString()!, Path.Combine(DataRoot, GameId)); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            throw new InvalidOperationException("Your game file could not be prepared: " + error.Message);
        }
        if (HostPlatform.Mobile)
        {
            Remember(profile);
            return new(HostPlatform.Route(Edition.Of(profile)), GameFolder, new[] { "--rom", rom });
        }
        var programs = RecompLauncherHome.Programs(GameFolder);
        return new(Path.Combine(programs, Edition.Of(profile).ExeName), programs,
            new[] { "--rom", rom }.Concat(RecompLauncherHome.Arguments(GameFolder)).ToArray(), RecompLauncherHome.Environment);
    }

    /// <summary>The edition's cartridge save and save states, beside the game.</summary>
    public IReadOnlyList<string> SaveSources(ProfileDescriptor profile) => new[] { Path.Combine(GameFolder, Edition.Of(profile).SaveFolder) };
    public string BackupDirectory(ProfileDescriptor profile) => Path.Combine(DataRoot, GameId, Edition.Of(profile).BackupFolder);
}
