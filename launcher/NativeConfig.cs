using System.Globalization;
using System.Text.Json;
using Companion.Launcher.Core;

/// <summary>
/// The settings the launcher shares with both editions: keys of config.ini beside the game (read by the toolkit's
/// runner/src/desktop/config.c, and [Widescreen], [Scrolling] and [Redux] by the port itself), and keybinds.ini (runner/src/keybinds.c). Only
/// changed keys are written; everything else in the files stays as it is. To add a row, add a line to <see cref="Fields"/>.
/// The controller's buttons are in GameAdapter.Controller.cs.
/// </summary>
public static class NativeConfig
{
    public const string FileName = "config.ini", KeybindsName = "keybinds.ini";
    public const string SpeedPage = "Speed and rewind", KeyboardPage = "Keyboard", HotkeysPage = "Hotkeys", InputPage = "Input";
    public const string WideId = "wide.enabled", ShapeId = "wide.shape", ShaderId = "video.shader", SmoothId = "video.smooth_walking", NoSlowdownId = "video.no_slowdown", FixBarsId = "video.redux_fix_bars";
    public const string TurboKeyId = "key.turbo", TurboSpeedId = "game.turbo_speed", RewindId = "game.rewind", RewindLengthId = "game.rewind_length", RewindKeyId = "key.rewind";
    public const string SettingsGestureId = "input.settings_gesture", RewindGestureId = "input.rewind_gesture";

    /// <param name="Open">The game accepts more values than the row lists: one found in the file is listed too, not misreported.</param>
    /// <param name="Slot">For a comma list (Load and Save): which entry of it this row is.</param>
    /// <param name="Absent">What the game does when the file has no such line, where that is not the row's own default.</param>
    private sealed record Field(string Section, string Key, OptionDefinition Option, bool Open = false, int? Slot = null, string? Absent = null);

    private static Field Bool(string section, string key, string id, string page, string label, bool fallback, string help) =>
        new(section, key, new(id, page, label, OptionKind.Boolean, OptionValue.From(fallback), help));
    private static Field Int(string section, string key, string id, string page, string label, int fallback, int min, int max, string help) =>
        new(section, key, new(id, page, label, OptionKind.Integer, OptionValue.From(fallback), help, min, max));
    private static Field Choice(string section, string key, string id, string page, string label, string fallback, string help, params (string Value, string Label)[] choices) =>
        new(section, key, new(id, page, label, OptionKind.Choice, OptionValue.From(fallback), help, Choices: choices.Select(choice => new ChoiceItem(choice.Value, choice.Label)).ToArray()));
    private static Field Hotkey(string key, string id, string label, string fallback, string help) =>
        new("KeyMap", key, OptionDefinition.KeyBinding(id, HotkeysPage, label, fallback, help, chords: true));
    private static Field Slot(string key, string id, string label, int slot, string fallback, string help) =>
        Hotkey(key, $"{id}{slot}", $"{label} {slot}", fallback, help) with { Slot = slot - 1 };
    private static Field PadKey(string button, string label, string fallback) =>
        new(Player, button, OptionDefinition.KeyBinding("pad." + button, KeyboardPage, label, fallback, $"The key for the SNES {label} button."));

    /// <summary>keybinds.ini's section for the one player this game has.</summary>
    private const string Player = "player1";

    private static readonly Field[] Fields =
    {
        Bool("Graphics", "Fullscreen", "video.fullscreen", "Display", "Start in fullscreen", false,
            "Alt+Enter switches while you play."),
        Int("Graphics", "WindowScale", "video.scale", "Display", "Window size", 3, 1, 8,
            "How many times the console's own picture size. Ctrl+Up and Ctrl+Down change it while you play."),
        Bool("Widescreen", "Enabled", WideId, "Display", "Widescreen", false,
            "Shows more of the map at the sides instead of black bars. Off is the original picture."),
        Choice("Widescreen", "Shape", ShapeId, "Display", "Widescreen shape", "fit",
            "How wide the picture gets.",
            ("fit", "Fit the screen"), ("16:9", "16:9"), ("21:9", "21:9"), ("32:9", "32:9")),
        Bool("Scrolling", "Smooth", SmoothId, "Display", "Smooth walking", true,
            "Takes out the original game's uneven scroll while you walk. Walking speed stays the same."),
        Bool("Scrolling", "NoSlowdown", NoSlowdownId, "Display", "No slowdown", true,
            "Takes out the original game's slowdown while you walk in busy places. Battles and scenes keep their timing."),
        Bool("Redux", "FixBars", FixBarsId, "Display", "Fix Redux's black bars", true,
            "In eight scenes Redux leaves its black bars on the screen or flashes them at the end. This puts them right."),
        Choice("Graphics", "Shader", ShaderId, "Display", "Shader", "",
            "A look for the picture, such as an old TV or smoother pixels.",
            ("", "None")) with { Open = true },
        Bool("Graphics", "IntegerScaling", "video.integer", "Display", "Whole-number scaling", false,
            "Enlarges the picture by whole steps only, so every pixel is the same size. Leaves a larger border."),
        Choice("Graphics", "VSync", "video.vsync", "Display", "Vertical sync", "1",
            "Stops tearing. Adaptive lets a late frame tear rather than stutter, where the graphics driver supports it.",
            ("1", "On"), ("0", "Off"), ("adaptive", "Adaptive")),

        Bool("Sound", "EnableAudio", "audio.enabled", "Sound", "Sound", true, "Off plays the game silently."),
        Int("Sound", "Volume", "audio.volume", "Sound", "Volume (%)", 100, 0, 100, "Keypad + and - change it while you play."),

        Choice("General", "TurboSpeed", TurboSpeedId, SpeedPage, "Fast-forward speed", "0",
            "A slower computer may not reach the higher speeds.",
            ("0", "As fast as possible"), ("2", "2x"), ("3", "3x"), ("4", "4x"), ("6", "6x"), ("8", "8x")) with { Open = true },
        Bool("Rewind", "Enabled", RewindId, SpeedPage, "Rewind", false,
            "Keeps the last few seconds so you can step back. Uses more memory."),
        Choice("Rewind", "Depth", RewindLengthId, SpeedPage, "Rewind length", "60",
            "How far back you can go. Longer uses more memory.",
            ("60", "6 seconds"), ("120", "12 seconds"), ("240", "24 seconds")) with { Open = true },

        PadKey("up", "Up", "Up"), PadKey("down", "Down", "Down"), PadKey("left", "Left", "Left"), PadKey("right", "Right", "Right"),
        PadKey("a", "A", "X"), PadKey("b", "B", "Z"), PadKey("x", "X", "S"), PadKey("y", "Y", "A"),
        PadKey("l", "L", "C"), PadKey("r", "R", "V"), PadKey("start", "Start", "Return"), PadKey("select", "Select", "Right Shift"),

        Hotkey("SettingsMenu", "key.settings", "Settings", "Escape", "Opens the settings, on top of the paused game."),
        Hotkey("Turbo", TurboKeyId, "Fast-forward", "Tab", "Hold it to run the game faster."),
        Hotkey("Rewind", RewindKeyId, "Rewind", "F8", "Opens the rewind strip, to step back a few seconds."),
        Hotkey("SaveStateMenu", "key.states", "Save-state menu", "F7", "Shows every slot, with a picture of each state."),
        Slot("Save", "key.save", "Save slot", 1, "Shift+F1", "Saves a state to slot 1."), Slot("Save", "key.save", "Save slot", 2, "Shift+F2", "Saves a state to slot 2."),
        Slot("Save", "key.save", "Save slot", 3, "Shift+F3", "Saves a state to slot 3."), Slot("Save", "key.save", "Save slot", 4, "Shift+F4", "Saves a state to slot 4."),
        Slot("Load", "key.load", "Load slot", 1, "F1", "Loads the state in slot 1."), Slot("Load", "key.load", "Load slot", 2, "F2", "Loads the state in slot 2."),
        Slot("Load", "key.load", "Load slot", 3, "F3", "Loads the state in slot 3."), Slot("Load", "key.load", "Load slot", 4, "F4", "Loads the state in slot 4."),
        Hotkey("PauseDimmed", "key.pause_dimmed", "Pause, dimmed", "P", "Pauses with the picture dimmed. Press again to carry on."),
        Hotkey("Pause", "key.pause", "Pause", "Shift+P", "Pauses without dimming."),
        Hotkey("Reset", "key.reset", "Reset", "Ctrl+R", "Like the console's Reset button. Unsaved progress is lost."),
        Hotkey("Fullscreen", "key.fullscreen", "Fullscreen", "Alt+Return", "Switches between a window and fullscreen."),
        Hotkey("WindowBigger", "key.bigger", "Bigger window", "Ctrl+Up", "One size bigger.") with { Absent = KeyNames.None },
        Hotkey("WindowSmaller", "key.smaller", "Smaller window", "Ctrl+Down", "One size smaller.") with { Absent = KeyNames.None },
        Hotkey("VolumeUp", "key.volume_up", "Volume up", "Keypad +", "5% louder."),
        Hotkey("VolumeDown", "key.volume_down", "Volume down", "Keypad -", "5% quieter."),
        Hotkey("Screenshot", "key.screenshot", "Screenshot", "PrintScreen", "Saves a picture in the screenshots folder beside the game."),

        Bool("GamepadMap", "EnableGamepad1", "input.pad", InputPage, "Play with a controller", true,
            "Off ignores controllers. Their buttons are on the Controller page."),
        Choice("Controller", "SourceP1", "input.keyboard", InputPage, "Play with the keyboard", "1",
            "Off stops the Keyboard page's keys from playing. Hotkeys still work.",
            ("1", "On"), ("2", "Off")),
        Choice("Controller", "SettingsGesture", SettingsGestureId, InputPage, "Settings from the controller", "Select+L",
            "Hold these together to open the settings. L3 and R3 are the sticks, pressed in.",
            ("Select+L", "Select + L"), ("Select+L3", "Select + L3"), ("L3+R3", "L3 + R3"), ("none", "None")) with { Open = true },
        Choice("Controller", "RewindGesture", RewindGestureId, InputPage, "Rewind from the controller", "Select+R3",
            "Hold these together to open the rewind strip, when Rewind is on.",
            ("Select+R3", "Select + R3"), ("Select+L3", "Select + L3"), ("L3+R3", "L3 + R3"), ("none", "None")) with { Open = true },
    };

    /// <summary>Every row, in page order. The folder decides the list of shaders.</summary>
    public static IReadOnlyList<OptionDefinition> Options(string folder)
    {
        IniDocument? document = null;
        try { (document, _) = new NativeFileStore(Path.Combine(folder, FileName)).ReadIni(); }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException) { }
        return Fields.Select(field =>
        {
            var option = field.Option;
            if (option.Id == ShaderId) option = option with { Choices = option.Choices!.Concat(Shaders(folder)).ToArray() };
            if (field.Open && document?.Get(field.Section, field.Key) is { } raw && StripComment(raw) is { Length: > 0 } text && Accepts(option.Id, text)
                && !option.Choices!.Any(choice => choice.Value.Equals(text, StringComparison.OrdinalIgnoreCase)))
                option = option with { Choices = option.Choices!.Append(new ChoiceItem(text, text + " (set in config.ini)")).ToArray() };
            return option;
        }).ToArray();
    }

    /// <summary>Which unlisted values the game itself takes.</summary>
    private static bool Accepts(string id, string text) => id is ShaderId || id is SettingsGestureId or RewindGestureId && GestureButtons(text) is not null || int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
        && (id == TurboSpeedId ? number is >= 2 and <= 16 : number > 0);

    /// <summary>The presets beside the game, assets/shaders/*.glslp, stored as the relative path the game expects.</summary>
    private static IEnumerable<ChoiceItem> Shaders(string folder)
    {
        try
        {
            var shaders = Path.Combine(folder, "assets", "shaders");
            return !Directory.Exists(shaders) ? Array.Empty<ChoiceItem>() : Directory.GetFiles(shaders, "*.glslp").Select(file => Path.GetFileName(file)!)
                .Where(name => !name.Contains('#')).OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .Select(name => new ChoiceItem("assets/shaders/" + name, ShaderName(Path.GetFileNameWithoutExtension(name)))).ToArray();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return Array.Empty<ChoiceItem>(); }
    }

    private static string ShaderName(string file) => file switch
    {
        "crt-soft" => "CRT Soft", "lcd-grid" => "LCD Grid", "sharp" => "Sharp", "warm-composite" => "Warm Composite", _ => file,
    };

    /// <summary>
    /// Rows that do nothing with the player's other choices, and why. The launcher greys them out; the values stay.
    /// </summary>
    public static OptionAvailability Availability(string folder, IReadOnlyDictionary<string, JsonElement> values)
    {
        var answer = new OptionAvailability();
        if (!values[WideId].GetBoolean()) answer.Disable(ShapeId, "Only used with Widescreen on.");
        if (values[ShaderId].GetString() is { Length: > 0 }) answer.Disable(SmoothId, "Does nothing while a shader is chosen.");
        if (!UsesOpenGl(folder)) answer.Disable(ShaderId, "Shaders need the OpenGL renderer. config.ini names another one: set Renderer = auto under [Graphics].");
        else if (!Directory.Exists(Path.Combine(folder, "assets", "shaders"))) answer.Note(ShaderId, "The assets/shaders folder is missing. Unpack the whole download again.");
        if (!values[RewindId].GetBoolean())
        {
            answer.Disable(RewindLengthId, "Only used with Rewind on.");
            answer.Disable(RewindGestureId, "Only used with Rewind on (Speed and rewind page).");
        }
        foreach (var (id, notes) in KeyNotes(folder, values)) answer.Note(id, string.Join("\n", notes));
        return answer;
    }

    private static string TextOf(IReadOnlyDictionary<string, JsonElement> values, Field field) => values[field.Option.Id].GetString()!;

    /// <summary>What to say under a key: the same key on the other page (the launcher itself warns about its own page), and what the row cannot show.</summary>
    private static Dictionary<string, List<string>> KeyNotes(string folder, IReadOnlyDictionary<string, JsonElement> values)
    {
        var notes = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        void Say(string id, string note) => (notes.TryGetValue(id, out var list) ? list : notes[id] = new()).Add(note);
        var keys = Fields.Where(field => field.Option.Kind == OptionKind.Key).ToArray();
        foreach (var field in keys)
        {
            var others = keys.Where(other => other.Option.Section != field.Option.Section && KeyNames.Same(TextOf(values, field), TextOf(values, other))).ToArray();
            if (others.Length > 0) Say(field.Option.Id, $"Also used by {string.Join(" and ", others.Select(other => other.Option.Label))} on the {others[0].Option.Section} page.");
        }
        if (!values[RewindId].GetBoolean()) Say(RewindKeyId, "Does nothing until Rewind is on (Speed and rewind page).");
        try
        {
            var files = Open(folder);
            foreach (var field in keys)
            {
                if (files.For(field)?.Get(field.Section, field.Key) is not { } raw) continue;
                var entries = Entries(field, raw);
                var here = field.Slot ?? 0;
                if (here < entries.Length && entries[here].Length > 0 && ReadKey(field, entries[here]) is null) Say(field.Option.Id, $"{FileOf(field)} says {entries[here]}, which cannot be shown here.");
                if (field.Section != Player && field.Slot is null && entries.Skip(1).Where(entry => entry.Length > 0 && KeyNames.Normalize(entry) != KeyNames.None).ToArray() is { Length: > 0 } more)
                    Say(field.Option.Id, $"Also on {string.Join(" and ", more)}, set in {FileName}.");
            }
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException) { }
        return notes;
    }

    /// <summary>What is wrong with a key that the launcher can record but the game cannot read.</summary>
    public static IEnumerable<string> Problems(IReadOnlyDictionary<string, JsonElement> values)
    {
        foreach (var field in Fields.Where(field => field.Section == "KeyMap"))
        {
            var key = TextOf(values, field);
            // In config.ini # starts a comment and a comma separates keys.
            if (key[^1] is ',' or '#') yield return $"{field.Option.Label}: the game cannot use {key} as a hotkey. Pick another key.";
            // config.c takes these two for a very old default and puts the keypad's keys back.
            if ((field.Key, key) is ("VolumeUp", "Shift+=") or ("VolumeDown", "Shift+-")) yield return $"{field.Option.Label}: the game cannot use {key} for this. Pick another key.";
        }
    }

    /// <summary>The buttons of a [Controller] gesture as the host names them (PadGestureParse in host_main.c); null when it would not take it.</summary>
    public static string[]? GestureButtons(string gesture)
    {
        var names = gesture.ToLowerInvariant().Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(name => name == "back" ? "select" : name).Distinct().ToArray();
        if (names is ["none"]) return Array.Empty<string>();
        return names.Length >= 2 && names.All(name => name is "l3" or "r3" or "select" or "start" or "up" or "down" or "left" or "right" or "a" or "b" or "x" or "y" or "l" or "r") ? names : null;
    }

    /// <summary>The default keys of one page, for its button.</summary>
    public static IReadOnlyDictionary<string, JsonElement> DefaultKeys(string page) =>
        Fields.Where(field => field.Option.Kind == OptionKind.Key && field.Option.Section == page).ToDictionary(field => field.Option.Id, field => field.Option.DefaultValue);

    /// <summary>The game uses OpenGL unless config.ini asks for something else (PortAfterConfig in src/port.c).</summary>
    private static bool UsesOpenGl(string folder)
    {
        try
        {
            var (document, _) = new NativeFileStore(Path.Combine(folder, FileName)).ReadIni();
            string Word(string key) => StripComment(document?.Get("Graphics", key) ?? "").ToLowerInvariant();
            return Word("Renderer") is "auto" or "opengl" || Word("Renderer").Length == 0 && Word("OutputMethod") != "sdl-software";
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException) { return true; }
    }

    /// <summary>The complete file the game itself would write on its first run (kPortDefaultConfig in src/port.c).</summary>
    public static byte[] StartingConfig()
    {
        using var stream = typeof(NativeConfig).Assembly.GetManifestResourceStream("config.default.ini") ?? throw new InvalidOperationException("The launcher is missing its default settings.");
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    /// <summary>
    /// Up to 0.1.1 the game wrote "Turbo = None" and "Rewind = None", because it had neither. Such a file has no [Rewind]
    /// section. The game gives it the keys once (GiveOldFilesTheKeys in src/port.c), and takes a [Rewind] section as the
    /// sign that it is done. So does the launcher, or a player who opens it first after an update would have no keys.
    /// </summary>
    private static void GiveOldFileTheKeys(IniDocument document)
    {
        if (document.Sections.Contains("Rewind", StringComparer.OrdinalIgnoreCase)) return;
        foreach (var field in Fields.Where(field => field.Option.Id is TurboKeyId or RewindKeyId))
            if (document.Get(field.Section, field.Key) is { } key && KeyNames.Normalize(StripComment(key)) == KeyNames.None)
                document.Set(field.Section, field.Key, field.Option.DefaultValue.GetString()!);
        document.Set("Rewind", "Enabled", "0");
        document.Set("Rewind", "Depth", "60");
        document.Set("Rewind", "Interval", "6");
    }

    private sealed record Files(IniDocument? Config, IniDocument? Keys, string Revision)
    {
        public IniDocument? For(Field field) => field.Section == Player ? Keys : Config;
    }

    private static Files Open(string folder)
    {
        var (config, configRevision) = new NativeFileStore(Path.Combine(folder, FileName)).ReadIni();
        var (keys, keysRevision) = new NativeFileStore(Path.Combine(folder, KeybindsName)).ReadIni();
        if (config is not null) GiveOldFileTheKeys(config);   // in memory only
        return new(config, keys, configRevision + "+" + keysRevision);
    }

    private static string FileOf(Field field) => field.Section == Player ? KeybindsName : FileName;

    /// <summary>A key line's entries. keybinds.ini has one key a line and no comments; in [KeyMap] a line is a comma list.</summary>
    private static string[] Entries(Field field, string raw) => field.Section == Player ? new[] { raw.Trim() } : StripComment(raw).Split(',', StringSplitOptions.TrimEntries);

    /// <summary>The key's name here, or null when the launcher has none for it.</summary>
    private static string? ReadKey(Field field, string text) => field.Section != Player ? KeyNames.Normalize(text) : KeyNames.Normalize(text.ToLowerInvariant() switch
    {
        // The short names keybinds.c also takes.
        "lshift" => "Left Shift", "rshift" => "Right Shift", "lctrl" => "Left Ctrl", "rctrl" => "Right Ctrl", "backslash" => "\\", _ => text,
    }, chords: false);

    public static (Dictionary<string, JsonElement> Values, string Revision) Read(string folder, IEnumerable<OptionDefinition> options)
    {
        var files = Open(folder);
        var known = options.ToDictionary(option => option.Id);
        var values = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        var absent = new List<Field>();
        foreach (var field in Fields)
        {
            var option = known[field.Option.Id];
            var document = files.For(field);
            var raw = document?.Get(field.Section, field.Key);
            if (option.Kind == OptionKind.Key)
            {
                if (raw is null && document is not null && field.Section != Player) absent.Add(field);
                // A key the game does not know is no key.
                values[option.Id] = raw is null ? option.DefaultValue.Clone()
                    : OptionValue.From(Entries(field, raw) is var entries && (field.Slot ?? 0) < entries.Length && ReadKey(field, entries[field.Slot ?? 0]) is { } key ? key : KeyNames.None);
            }
            else values[option.Id] = raw is not null && Parse(option, StripComment(raw)) is { } value ? value : option.DefaultValue.Clone();
        }
        // A line that is not there: the game uses its own key for it, unless the file gives that key to something else.
        foreach (var field in absent)
        {
            var own = field.Absent ?? field.Option.DefaultValue.GetString()!;
            var taken = Fields.Any(other => other.Section == "KeyMap" && !absent.Contains(other) && KeyNames.Same(TextOf(values, other), own));
            values[field.Option.Id] = OptionValue.From(taken ? KeyNames.None : own);
        }
        return (values, files.Revision);
    }

    /// <summary>Writes the values that differ from <paramref name="before"/>.</summary>
    public static void Write(string folder, IReadOnlyDictionary<string, JsonElement> before, IReadOnlyDictionary<string, JsonElement> after)
    {
        var changed = Changed(before, after).ToList();
        WriteFile(Path.Combine(folder, KeybindsName), changed.Where(field => field.Section == Player).ToList(), after, StartingKeybinds);
        WriteFile(Path.Combine(folder, FileName), changed.Where(field => field.Section != Player).ToList(), after, StartingConfig, GiveOldFileTheKeys);
    }

    private static void WriteFile(string path, IReadOnlyList<Field> changed, IReadOnlyDictionary<string, JsonElement> after, Func<byte[]> fresh, Action<IniDocument>? prepare = null)
    {
        if (changed.Count == 0) return;
        var store = new NativeFileStore(path);
        var (bytes, revision) = store.Read();
        var document = IniDocument.FromBytes(bytes ?? fresh());
        prepare?.Invoke(document);
        foreach (var field in changed)
        {
            var old = document.Get(field.Section, field.Key);
            var text = Text(after[field.Option.Id]);
            if (field.Section == Player) { document.Set(field.Section, field.Key, text); continue; }
            var comment = old is not null && old.IndexOf('#') is var cut and >= 0 ? " " + old[cut..] : "";
            if (field.Option.Kind == OptionKind.Key) text = WithEntry(old is null ? field.Slot is null ? "" : SlotDefaults(field.Key, after) : StripComment(old), field.Slot ?? 0, text);
            else if (field.Option.Kind == OptionKind.Boolean && StripComment(old ?? "").ToLowerInvariant() is "true" or "false") text = text == "1" ? "true" : "false";
            document.Set(field.Section, field.Key, (text + comment).Trim());
        }
        store.Write(document.ToBytes(), revision);
    }

    /// <summary>A comma list with one entry replaced. The others stay as they are written.</summary>
    public static string WithEntry(string list, int index, string value)
    {
        var entries = list.Split(',').ToList();
        while (entries.Count <= index) entries.Add(KeyNames.None);
        var old = entries[index];
        entries[index] = old[..(old.Length - old.TrimStart().Length)] + value;
        return string.Join(",", entries);
    }

    /// <summary>A Load or Save line that is not there yet needs all four slots, or the other three would lose their keys.</summary>
    private static string SlotDefaults(string key, IReadOnlyDictionary<string, JsonElement> after) =>
        string.Join(",", Fields.Where(field => field.Key == key && field.Slot is not null).Select(field => TextOf(after, field)));

    /// <summary>What the game writes on its first start (write_defaults in keybinds.c). It adds nothing to a file it finds, but uses these for what is missing.</summary>
    private static byte[] StartingKeybinds() => System.Text.Encoding.UTF8.GetBytes("# SNES Controller Keybinds\n# Use \"None\" to leave a button unbound.\n\n[" + Player + "]\n"
        + string.Concat(Fields.Where(field => field.Section == Player).Select(field => $"{field.Key,-7} = {field.Option.DefaultValue.GetString()}\n")));

    public static bool Differs(IReadOnlyDictionary<string, JsonElement> before, IReadOnlyDictionary<string, JsonElement> after) => Changed(before, after).Any();

    private static IEnumerable<Field> Changed(IReadOnlyDictionary<string, JsonElement> before, IReadOnlyDictionary<string, JsonElement> after) =>
        Fields.Where(field => after[field.Option.Id].GetRawText() != before[field.Option.Id].GetRawText());

    private static string Text(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.True => "1",
        JsonValueKind.False => "0",
        JsonValueKind.Number => value.GetInt32().ToString(CultureInfo.InvariantCulture),
        _ => value.GetString()!,
    };

    private static JsonElement? Parse(OptionDefinition option, string text)
    {
        var lower = text.ToLowerInvariant();
        switch (option.Kind)
        {
            case OptionKind.Boolean:
                return lower is "1" or "true" or "yes" or "on" ? OptionValue.From(true) : lower is "0" or "false" or "no" or "off" ? OptionValue.From(false) : null;
            case OptionKind.Integer:
                return int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
                    ? OptionValue.From(Math.Clamp(number, option.Minimum ?? int.MinValue, option.Maximum ?? int.MaxValue)) : null;
            default:
                if (option.Id == "video.vsync") lower = lower switch { "true" or "yes" or "on" => "1", "false" or "no" or "off" => "0", "2" => "adaptive", _ => lower };
                if (option.Id == "input.keyboard" && lower == "0") lower = "2";
                return option.Choices!.FirstOrDefault(choice => choice.Value.Equals(lower, StringComparison.OrdinalIgnoreCase)) is { } found ? OptionValue.From(found.Value) : null;
        }
    }

    public static string StripComment(string value) => (value.IndexOf('#') is var cut and >= 0 ? value[..cut] : value).Trim();
}
