using System.Globalization;
using System.Text;
using System.Text.Json;
using Companion.Launcher.Core;
using Companion.Launcher.Input;

/// <summary>
/// The kit's Controller page for this game, and the buttons that bring back the default keys. The game reads the pad from
/// config.ini: [GamepadMap] Controls has the twelve SNES buttons, and one more line there puts a hotkey on a button or on
/// two held together (ParseGamepadArray in the toolkit's config.c). These have none until the player picks one. They come
/// on top of the fixed Select + R and the two pairs on the Input page.
/// </summary>
public sealed partial class GameAdapter : IControllerAwareGame, IGameTools
{
    private const string Shortcuts = "Shortcuts, besides the Select pairs";
    private static readonly (string Id, string Label, string Command)[] PadShortcuts = new[]
    {
        ("ebbr.pad.turbo", "Fast-forward (hold)", "Turbo"),
        ("ebbr.pad.rewind", "Rewind", "Rewind"),
        ("ebbr.pad.settings", "Settings", "SettingsMenu"),
        ("ebbr.pad.states", "Save-state menu", "SaveStateMenu"),
        ("ebbr.pad.save", "Save slot 1", "Save"),
        ("ebbr.pad.load", "Load slot 1", "Load"),
        ("ebbr.pad.pause", "Pause", "PauseDimmed"),
        ("ebbr.pad.fullscreen", "Fullscreen", "Fullscreen"),
        ("ebbr.pad.screenshot", "Screenshot", "Screenshot"),
    }.Where(shortcut => HostPlatform.Offers(shortcut.Item1)).ToArray();
    private static readonly IReadOnlyList<string> SnesIds = SnesRecompGamepadMap.SnesActionIds();

    public IReadOnlyList<InputActionDefinition> InputActions { get; } = SnesRecompGamepadMap.SnesActions()
        .Concat(PadShortcuts.Select(shortcut => new InputActionDefinition(shortcut.Id, shortcut.Label, Shortcuts, Array.Empty<PadBinding>(), AllowChord: true, MaximumBindings: 1))).ToArray();
    /// <summary>One map and one stick deadzone for the one player; nothing per controller, no rumble.</summary>
    public ControllerRuntimeFeatures RuntimeFeatures => new(StickShaping: true, PerDeviceProfiles: false);
    public IEnumerable<string> Sdl3SearchDirectories => new[] { RecompLauncherHome.Programs(GameFolder) };

    /// <summary>
    /// The launcher's own copy of the buttons, for both editions. It also holds what the game has no line for, such as the
    /// drawing. The game's file decides: the copy follows it here, so buttons edited by hand in config.ini are shown.
    /// </summary>
    public string ControllerConfigurationPath(ProfileDescriptor profile)
    {
        var path = Path.Combine(DataRoot, GameId, "controllers.json");
        try
        {
            var store = new ControllerConfigurationStore(path);
            var (saved, revision) = store.Read();
            if (saved is null) return path;
            var now = FromGame(ReadConfig());
            var mine = saved.DefaultProfile;
            if (InputActions.All(action => First(mine, action.Id) == First(now, action.Id)) && Percent(mine) == Percent(now)) return path;
            foreach (var action in InputActions) mine.Bindings[action.Id] = now.Bindings[action.Id];
            saved.Profiles[saved.Profiles.IndexOf(mine)] = mine with { LeftStick = mine.LeftStick with { InnerDeadzone = now.LeftStick.InnerDeadzone } };
            store.Write(saved, revision);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or FormatException or DecoderFallbackException or SettingsConflictException) { }
        return path;
    }

    /// <summary>The first look matches what the game does now.</summary>
    public ControllerConfiguration? ImportExisting(ProfileDescriptor profile)
    {
        try { return new() { Profiles = { FromGame(ReadConfig()) } }; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or DecoderFallbackException) { return null; }
    }

    private IniDocument ReadConfig()
    {
        var (bytes, _) = new NativeFileStore(Path.Combine(GameFolder, NativeConfig.FileName)).Read();
        return IniDocument.FromBytes(bytes ?? NativeConfig.StartingConfig());
    }

    private static PadBinding? First(ControllerProfile profile, string id) => profile.BindingsFor(id).FirstOrDefault();
    private static int Percent(ControllerProfile profile) => (int)Math.Round(Math.Clamp(profile.LeftStick.InnerDeadzone, 0, 0.9) * 100);

    private static string[] Entries(IniDocument document, string command) => NativeConfig.StripComment(document.Get("GamepadMap", command) ?? "").Split(',', StringSplitOptions.TrimEntries);

    /// <summary>One entry of a [GamepadMap] line. What the page cannot show (three buttons together, an unknown name) is none.</summary>
    private static PadBinding? Binding(string entry)
    {
        try { return entry.Length == 0 ? null : PadBinding.Parse(SnesRecompGamepadMap.ParseBinding(entry).ToString()); }
        catch (FormatException) { return null; }
    }

    private ControllerProfile FromGame(IniDocument document)
    {
        var profile = ControllerConfiguration.CreateDefault(InputActions).DefaultProfile;
        void Put(string id, PadBinding? binding) => profile.Bindings[id] = binding is null ? new() : new() { binding.ToString() };
        // Without the line the game uses the same twelve buttons as the page's defaults.
        if (document.Get("GamepadMap", "Controls") is not null)
        {
            var entries = Entries(document, "Controls");
            for (var i = 0; i < SnesIds.Count; i++) Put(SnesIds[i], i < entries.Length ? Binding(entries[i]) : null);
        }
        foreach (var (id, _, command) in PadShortcuts) Put(id, Binding(Entries(document, command)[0]));
        return profile with { LeftStick = profile.LeftStick with { InnerDeadzone = Deadzone(document) } };
    }

    /// <summary>[Controller] DeadzoneP1 (a percentage) wins over [GamepadMap] GamepadDeadzone (0 to 32767), as in config.c.</summary>
    private static double Deadzone(IniDocument document)
    {
        int? Number(string section, string key) => int.TryParse(NativeConfig.StripComment(document.Get(section, key) ?? ""), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number) ? number : null;
        if (Number("Controller", "DeadzoneP1") is >= 0 and <= 100 and var percent) return Math.Min(percent / 100.0, 0.9);
        // 10000 is a very old default, which the game reads as its new one.
        return Number("GamepadMap", "GamepadDeadzone") is { } raw and not 10000 ? Math.Clamp(Math.Round(raw / 32767.0, 2), 0, 0.9) : 0.1;
    }

    /// <summary>Writes the buttons that differ from what config.ini has. Everything else in the file stays.</summary>
    public void ExportToRuntime(ProfileDescriptor profile, ControllerConfiguration configuration)
    {
        CheckWritable();
        var wanted = configuration.DefaultProfile;
        var store = new NativeFileStore(Path.Combine(GameFolder, NativeConfig.FileName));
        var (bytes, revision) = store.Read();
        var document = IniDocument.FromBytes(bytes ?? NativeConfig.StartingConfig());
        CheckButtons(wanted, document);
        var now = FromGame(document);
        bool Differs(string id) => First(wanted, id) != First(now, id);
        void Set(string command, int entry, string id)
        {
            var raw = document.Get("GamepadMap", command);
            var line = raw is null ? command == "Controls" ? SnesRecompGamepadMap.DefaultControls : "" : NativeConfig.StripComment(raw);
            var comment = raw is not null && raw.IndexOf('#') is var cut and >= 0 ? " " + raw[cut..] : "";
            // The port's own file says Lb and Rb.
            document.Set("GamepadMap", command, NativeConfig.WithEntry(line, entry, First(wanted, id) is { } binding ? SnesRecompGamepadMap.Format(binding, shoulderAsLb: true) : KeyNames.None) + comment);
        }
        var edited = false;
        for (var i = 0; i < SnesIds.Count; i++) if (Differs(SnesIds[i])) { Set("Controls", i, SnesIds[i]); edited = true; }
        // Save and Load are lists with an entry a slot; the page has slot 1.
        foreach (var (id, _, command) in PadShortcuts) if (Differs(id)) { Set(command, 0, id); edited = true; }
        if (Percent(wanted) != Percent(now))
        {
            document.Set("Controller", "DeadzoneP1", Percent(wanted).ToString(CultureInfo.InvariantCulture));
            edited = true;
        }
        if (edited) store.Write(document.ToBytes(), revision);
    }

    /// <summary>Refuses, before anything is written, a button the game would ignore and a pair that already does something.</summary>
    private void CheckButtons(ControllerProfile profile, IniDocument document)
    {
        var pairs = Pairs(profile, document);
        foreach (var action in InputActions)
        {
            if (First(profile, action.Id) is not { } binding) continue;
            foreach (var control in new[] { binding.Control, binding.Modifier ?? binding.Control })
                if (!SnesRecompGamepadMap.Supports(control))
                    throw new InvalidOperationException($"{action.Label} cannot use {PhysicalControls.PositionName(control)}. Pick a face button, the D-pad, a shoulder button, a trigger, a stick pressed in, Select, Start or Guide.");
            if (binding.Modifier is { } held && pairs.FirstOrDefault(pair => pair.Buttons.SetEquals(new[] { held, binding.Control })) is { Name: { } taken })
                throw new InvalidOperationException($"{action.Label} cannot use that pair: it already opens {taken}. The Input page has these pairs.");
        }
    }

    /// <summary>The pairs the game watches itself, on this pad. Their names are SNES buttons, so they follow the Controller page.</summary>
    private static IReadOnlyList<(string Name, HashSet<PhysicalControl> Buttons)> Pairs(ControllerProfile profile, IniDocument document)
    {
        string Gesture(string key, string fallback) => NativeConfig.StripComment(document.Get("Controller", key) ?? "") is { Length: > 0 } text && NativeConfig.GestureButtons(text) is not null ? text : fallback;
        return new[] { ("the save-state menu", "Select+R"), ("the settings", Gesture("SettingsGesture", "Select+L")), ("rewind", Gesture("RewindGesture", "Select+R3")) }
            .Select(pair => (pair.Item1, OnPad(pair.Item2, profile))).Where(pair => pair.Item2.Count > 1).ToArray();
    }

    private static HashSet<PhysicalControl> OnPad(string gesture, ControllerProfile profile) => NativeConfig.GestureButtons(gesture)!
        .Select(name => name switch { "l3" => PhysicalControl.LeftStickPress, "r3" => PhysicalControl.RightStickPress, _ => First(profile, "snes." + name)?.Control }).OfType<PhysicalControl>().ToHashSet();

    /// <summary>On the Input page, a pair that something else uses cannot be chosen.</summary>
    private void CheckGestures(OptionAvailability answer, IReadOnlyDictionary<string, JsonElement> values)
    {
        ControllerProfile profile;
        try { profile = FromGame(ReadConfig()); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or DecoderFallbackException) { return; }
        foreach (var (id, other, name) in new[] { (NativeConfig.SettingsGestureId, NativeConfig.RewindGestureId, "rewind"), (NativeConfig.RewindGestureId, NativeConfig.SettingsGestureId, "the settings") })
            foreach (var choice in Definition.Options.Single(option => option.Id == id).Choices!)
            {
                if (OnPad(choice.Value, profile) is not { Count: > 1 } buttons) continue;
                var user = OnPad(values[other].GetString()!, profile).SetEquals(buttons) ? name
                    : PadShortcuts.FirstOrDefault(shortcut => First(profile, shortcut.Id) is { Modifier: { } held } binding && buttons.SetEquals(new[] { held, binding.Control })).Label;
                if (user is not null) answer.DisableChoice(id, choice.Value, "used by " + user);
            }
    }

    // ---- back to the default keys. The Controller page has its own button for this.

    /// <summary>For the tests, which answer themselves. A player is asked by the system's own window (HostPlatform.Ask).</summary>
    public Func<string, bool>? Confirm { get; set; }

    public IReadOnlyList<LauncherTool> Tools => HostPlatform.Mobile ? MobileTools : new[] { DefaultKeys(NativeConfig.KeyboardPage), DefaultKeys(NativeConfig.HotkeysPage) };

    private LauncherTool DefaultKeys(string page) => new("defaults." + page.ToLowerInvariant(), "Back to the default keys", "Puts every key on this page back.", async context =>
    {
        var question = $"Put every key on the {page} page back to its default? This cannot be undone.";
        if (!(Confirm?.Invoke(question) ?? await HostPlatform.Ask(context.Owner, "Default keys", question))) return LauncherToolResult.Success("Nothing changed.");
        var now = ReadSettings(context.Profile);
        var values = new Dictionary<string, JsonElement>(now.Values);
        foreach (var (id, value) in NativeConfig.DefaultKeys(page)) values[id] = value.Clone();
        ApplySettings(context.Profile, values, now.Revision);
        return LauncherToolResult.Success("The default keys are back.");
    }, Section: page);
}
