using System.Security.Cryptography;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Companion.Launcher.Core;
using Companion.Launcher.Input;
using Companion.Launcher.Windows;

internal static partial class Tests
{
    private static int passed;
    private static void Check(bool ok, string what)
    {
        if (!ok) throw new Exception("FAILED: " + what);
        passed++;
        Console.WriteLine("ok  " + what);
    }

    private static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "..", ".."));

    [STAThread]
    private static int Main()
    {
        var work = Path.Combine(Path.GetTempPath(), "ebbr-launcher-tests-" + Guid.NewGuid().ToString("N"));
        var game = Path.Combine(work, "game");
        Directory.CreateDirectory(game);
        try
        {
            foreach (var edition in Edition.All) File.WriteAllText(Path.Combine(game, edition.ExeName), "stand-in");
            NoReleases = Feed(Path.Combine(work, "no-releases.json"));
            Environment.SetEnvironmentVariable("EBBR_UPDATE_FEED", NoReleases);      // no launcher in here may ask GitHub
            Settings(work, game);
            Keys(work, game);
            Buttons(work, game);
            Editions(work, game);
            Roms(work, game);
            Pages(work, game);
            Updates(work);
            InRecompLauncher(work, game);
            SitePages();
            Console.WriteLine(passed + " checks passed");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally { Directory.Delete(work, true); }
    }

    /// <summary>A copy RecompLauncher installed: the player's files in the folder it names, the programs beside the launcher.</summary>
    private static void InRecompLauncher(string work, string game)
    {
        var data = Directory.CreateDirectory(Path.Combine(work, "rl", "recompdata")).FullName;
        var install = Path.Combine(work, "rl");
        foreach (var edition in Edition.All) File.WriteAllText(Path.Combine(install, edition.ExeName), "stand-in");
        PutShaders(install);
        var before = Directory.GetFiles(install, "*", SearchOption.AllDirectories).Length;
        var redux = Path.GetFullPath(Environment.GetEnvironmentVariable("EBBR_REDUX_ROM") is { Length: > 0 } rom ? rom : Path.Combine(Root(), "EarthBound Beginnings Redux (USA).sfc"));
        Check(RecompLauncherHome.Data is null && RecompLauncherHome.Programs(game) == game && RecompLauncherHome.Arguments(game).Length == 0 && RecompLauncherHome.Environment is null, "outside RecompLauncher nothing changes");
        try
        {
            Environment.SetEnvironmentVariable("RECOMPLAUNCHER", "1");
            Environment.SetEnvironmentVariable("RECOMPLAUNCHER_DATA", data);
            RecompLauncherHome.Install = install;
            RecompLauncherHome.Rom = redux;
            var adapter = new GameAdapter(Path.Combine(data, "launcher"));
            Check(adapter.GameFolder == data, "the player's files are in the folder RecompLauncher names");
            Check(adapter.Definition.Options.Single(option => option.Id == NativeConfig.ShaderId).Choices!.Count > 3, "the shaders beside the launcher are offered");
            Check(adapter.SaveSources(Edition.Ebbr.Profile).Concat(adapter.SaveSources(Edition.Redux.Profile)).SequenceEqual(new[] { Path.Combine(data, "saves"), Path.Combine(data, "saves-redux") }), "both editions' saves are there");
            var current = adapter.ReadSettings(Edition.Redux.Profile);
            adapter.ApplySettings(Edition.Redux.Profile, With(current.Values, ("audio.volume", 40)), current.Revision);
            Check(File.Exists(Path.Combine(data, "config.ini")) && Directory.GetFiles(install, "*", SearchOption.AllDirectories).Count(file => !file.StartsWith(data)) == before, "a setting is written there and nothing beside the program");
            var text = File.ReadAllText(Path.Combine(Root(), "recomplauncher.json"));
            using var manifest = JsonDocument.Parse(text);
            var start = manifest.RootElement.GetProperty("start");
            Check(start.GetProperty("args").EnumerateArray().Select(arg => arg.GetString()).SequenceEqual(new[] { "--rom", "{input:game}" }) && start.GetProperty("opens").GetString() == "launcher", "recomplauncher.json opens the launcher with the player's file");
            Check(manifest.RootElement.GetProperty("saves").EnumerateArray().Select(save => save.GetString()).SequenceEqual(Edition.All.Select(edition => "{data}/" + edition.SaveFolder)), "and names both save folders");
            if (!File.Exists(redux)) { Console.WriteLine("--  no Redux ROM: the rest of this part is skipped"); return; }
            Check(adapter.Profiles[0].Id == Edition.Redux.Profile.Id && current.Values[GameAdapter.RomId].GetString() == redux, "the edition of the chosen file comes first, with that file");
            Check(adapter.ReadSettings(Edition.Ebbr.Profile).Values[GameAdapter.RomId].GetString() == "", "the other edition does not get it");
            var plan = adapter.BuildLaunchPlan(Edition.Redux.Profile, adapter.ReadSettings(Edition.Redux.Profile).Values, false);
            Check(plan.Arguments.SequenceEqual(new[] { "--rom", redux, "--data-dir", data }) && plan.Executable == Path.Combine(install, Edition.Redux.ExeName), "the game gets the file and the same folder");

            // A player who first chose a wrong file here, then patched again and gave RecompLauncher the right one.
            var wrong = Path.Combine(work, "not-patched.sfc");
            using (var stream = File.Create(wrong)) stream.SetLength(RomCheck.UnpatchedSize);
            var again = new GameAdapter(Path.Combine(work, "rl-again"));
            current = again.ReadSettings(Edition.Redux.Profile);
            again.ApplySettings(Edition.Redux.Profile, With(current.Values, (GameAdapter.RomId, wrong)), current.Revision);
            again = new GameAdapter(Path.Combine(work, "rl-again"));
            Check(again.CheckReady(Edition.Redux.Profile, again.ReadSettings(Edition.Redux.Profile).Values).Ready, "the right file from RecompLauncher replaces a wrong one chosen here earlier");
            // The same, but the wrong file was chosen while the other edition was picked: it opens on the file's own edition.
            again = new GameAdapter(Path.Combine(work, "rl-other"));
            current = again.ReadSettings(Edition.Ebbr.Profile);
            again.ApplySettings(Edition.Ebbr.Profile, With(current.Values, (GameAdapter.RomId, wrong)), current.Revision);
            again = new GameAdapter(Path.Combine(work, "rl-other"));
            Check(again.Profiles[0].Id == Edition.Redux.Profile.Id, "and the launcher opens on the edition that file belongs to");
        }
        finally
        {
            Environment.SetEnvironmentVariable("RECOMPLAUNCHER", null);
            Environment.SetEnvironmentVariable("RECOMPLAUNCHER_DATA", null);
            RecompLauncherHome.Install = AppContext.BaseDirectory;
            RecompLauncherHome.Rom = null;
        }
    }

    private static Dictionary<string, JsonElement> With(IReadOnlyDictionary<string, JsonElement> values, params (string Id, object Value)[] changes)
    {
        var copy = new Dictionary<string, JsonElement>(values);
        foreach (var (id, value) in changes) copy[id] = OptionValue.From(value);
        return copy;
    }

    private static string PutShaders(string game)
    {
        var shaders = Directory.CreateDirectory(Path.Combine(game, "assets", "shaders")).FullName;
        foreach (var preset in Directory.GetFiles(Path.Combine(Root(), "snesrecomp", "runner", "assets", "shaders"), "*.glslp")) File.Copy(preset, Path.Combine(shaders, Path.GetFileName(preset)), true);
        return shaders;
    }

    private static void Settings(string work, string game)
    {
        var source = File.ReadAllText(Path.Combine(Root(), "src", "port.c")).ReplaceLineEndings("\n");
        var start = source.IndexOf("kPortDefaultConfig[] =", StringComparison.Ordinal);
        var body = source[start..source.IndexOf(";\n", source.IndexOf("ControlsP2", start, StringComparison.Ordinal), StringComparison.Ordinal)];
        var text = string.Concat(Regex.Matches(body, "\"((?:[^\"\\\\]|\\\\.)*)\"").Select(match => match.Groups[1].Value)).Replace("\\n", "\n");
        Check(Encoding.UTF8.GetString(NativeConfig.StartingConfig()).ReplaceLineEndings("\n") == text, "the starting config.ini is the game's own");

        PutShaders(game);
        var ini = Path.Combine(game, "config.ini");
        GameAdapter Open() => new(Path.Combine(work, "data"), game);
        var adapter = Open();
        var before = adapter.ReadSettings(Edition.Ebbr.Profile);
        Check(!before.Values[NativeConfig.WideId].GetBoolean() && before.Values[NativeConfig.ShapeId].GetString() == "fit" && before.Values[NativeConfig.ShaderId].GetString() == ""
            && !before.Values[NativeConfig.RewindId].GetBoolean() && before.Values[NativeConfig.TurboKeyId].GetString() == "Tab" && before.Values[NativeConfig.RewindKeyId].GetString() == "F8"
            && before.Values[NativeConfig.TurboSpeedId].GetString() == "0", "widescreen, shader and rewind start off; Tab and F8 are the keys");
        adapter.ApplySettings(Edition.Ebbr.Profile, With(before.Values, ("audio.volume", 40), ("video.integer", true)), before.Revision);
        var file = File.ReadAllText(ini);
        Check(file.Contains("Volume = 40") && file.Contains("SaveStateMenu = F7") && file.Contains("Turbo = Tab") && file.Contains("[Widescreen]\nEnabled = 0"), "a changed setting is written into a complete config.ini");
        var after = adapter.ReadSettings(Edition.Ebbr.Profile);
        Check(after.Values["audio.volume"].GetInt32() == 40 && after.Values["video.integer"].GetBoolean() && !after.Values["video.fullscreen"].GetBoolean(), "and read back");
        Check(adapter.Definition.Options.Select(option => option.Section).Distinct().SequenceEqual(new[] { "Game", "Display", "Sound", "Speed and rewind", "Keyboard", "Hotkeys", "Input" }), "no pages for extras");

        // Every new row, with the words config.c and the port read, and nothing else in the file touched.
        File.WriteAllText(ini, "# mine\n[Graphics]\nWindowScale = 5 # big\nVSync = 1\nUnknown = kept\n\n[KeyMap]\nTurbo = Tab\nRewind = F8\n[Rewind]\nInterval = 6\n[Widescreen]\nOther = kept\n");
        before = adapter.ReadSettings(Edition.Ebbr.Profile);
        adapter.ApplySettings(Edition.Ebbr.Profile, With(before.Values, ("video.scale", 4), (NativeConfig.WideId, true), (NativeConfig.ShapeId, "21:9"), (NativeConfig.ShaderId, "assets/shaders/crt-soft.glslp"),
            (NativeConfig.TurboKeyId, "Shift+T"), (NativeConfig.TurboSpeedId, "4"), (NativeConfig.RewindId, true), (NativeConfig.RewindLengthId, "120"), (NativeConfig.RewindKeyId, "F9")), before.Revision);
        var document = IniDocument.Parse(File.ReadAllText(ini));
        var wrote = new[] { ("Widescreen", "Enabled", "1"), ("Widescreen", "Shape", "21:9"), ("Graphics", "Shader", "assets/shaders/crt-soft.glslp"), ("KeyMap", "Turbo", "Shift+T"),
            ("General", "TurboSpeed", "4"), ("Rewind", "Enabled", "1"), ("Rewind", "Depth", "120"), ("KeyMap", "Rewind", "F9"), ("Graphics", "WindowScale", "4 # big") };
        Check(wrote.All(key => document.Get(key.Item1, key.Item2) == key.Item3), "each new setting is written under the game's own key");
        Check(document.ToString().StartsWith("# mine\n") && document.Get("Graphics", "Unknown") == "kept" && document.Get("Widescreen", "Other") == "kept" && document.Get("Rewind", "Interval") == "6", "everything else in the file stays");
        var config = File.ReadAllText(Path.Combine(Root(), "snesrecomp", "runner", "src", "desktop", "config.c"));
        Check(new[] { "S(Turbo)", "S(Rewind)", "\"[Rewind]\"", "key, \"Enabled\"", "key, \"Depth\"", "key, \"TurboSpeed\"", "key, \"Shader\"" }.All(config.Contains), "the toolkit's config.c still reads those keys");
        var read = adapter.ReadSettings(Edition.Redux.Profile).Values;
        Check(read[NativeConfig.ShapeId].GetString() == "21:9" && read[NativeConfig.RewindLengthId].GetString() == "120", "both editions share them");

        before = adapter.ReadSettings(Edition.Ebbr.Profile);
        adapter.ApplySettings(Edition.Ebbr.Profile, With(before.Values, (NativeConfig.ShaderId, "")), before.Revision);
        Check(IniDocument.Parse(File.ReadAllText(ini)).Get("Graphics", "Shader") == "", "None empties the shader");

        // Smooth walking: on from the start, also with a file from before it was there, and of no use with a shader.
        before = adapter.ReadSettings(Edition.Ebbr.Profile);
        Check(!File.ReadAllText(ini).Contains("[Scrolling]") && before.Values[NativeConfig.SmoothId].GetBoolean(), "smooth walking is on, also with an older config.ini");
        adapter.ApplySettings(Edition.Ebbr.Profile, With(before.Values, (NativeConfig.SmoothId, false)), before.Revision);
        before = adapter.ReadSettings(Edition.Redux.Profile);
        Check(IniDocument.Parse(File.ReadAllText(ini)).Get("Scrolling", "Smooth") == "0" && !before.Values[NativeConfig.SmoothId].GetBoolean(), "switching it off is written for both editions");
        adapter.ApplySettings(Edition.Redux.Profile, With(before.Values, (NativeConfig.SmoothId, true)), before.Revision);
        Check(IniDocument.Parse(File.ReadAllText(ini)).Get("Scrolling", "Smooth") == "1", "and on again");
        Check(!adapter.CheckOptions(Edition.Ebbr.Profile, before.Values).Options.ContainsKey(NativeConfig.SmoothId)
            && adapter.CheckOptions(Edition.Ebbr.Profile, With(before.Values, (NativeConfig.ShaderId, "assets/shaders/crt-soft.glslp"))).Options.ContainsKey(NativeConfig.SmoothId), "it is greyed out only while a shader is chosen");
        Check(Source("src", "smooth.c").Contains(".section = \"Scrolling\", .key = \"Smooth\""), "the game reads that key");
        Check(before.Values[NativeConfig.NoSlowdownId].GetBoolean() && !adapter.CheckOptions(Edition.Ebbr.Profile, With(before.Values, (NativeConfig.ShaderId, "assets/shaders/crt-soft.glslp"))).Options.ContainsKey(NativeConfig.NoSlowdownId)
            && Source("src", "smooth.c").Contains(".section = \"Scrolling\", .key = \"NoSlowdown\""), "no slowdown is on, also with a shader, and the game reads its key");

        // A file from 0.1.1, opened in the launcher before the new game has run.
        const string old = "[KeyMap]\nTurbo = None\nRewind = None\n";
        File.WriteAllText(ini, old);
        before = adapter.ReadSettings(Edition.Ebbr.Profile);
        Check(before.Values[NativeConfig.TurboKeyId].GetString() == "Tab" && File.ReadAllText(ini) == old, "a file from 0.1.1 shows the new keys and is not written by looking");
        adapter.ApplySettings(Edition.Ebbr.Profile, With(before.Values, (NativeConfig.RewindId, true)), before.Revision);
        document = IniDocument.Parse(File.ReadAllText(ini));
        Check(document.Get("KeyMap", "Turbo") == "Tab" && document.Get("KeyMap", "Rewind") == "F8" && document.Get("Rewind", "Enabled") == "1", "and gets them with the first change");
        before = adapter.ReadSettings(Edition.Ebbr.Profile);
        adapter.ApplySettings(Edition.Ebbr.Profile, With(before.Values, (NativeConfig.TurboKeyId, "None")), before.Revision);
        Check(adapter.ReadSettings(Edition.Ebbr.Profile).Values[NativeConfig.TurboKeyId].GetString() == "None", "a key the player clears stays cleared");

        var off = adapter.CheckOptions(Edition.Ebbr.Profile, With(before.Values, (NativeConfig.WideId, false), (NativeConfig.RewindId, false), (NativeConfig.TurboKeyId, "None")));
        Check(off.Options.Keys.Order().SequenceEqual(new[] { NativeConfig.RewindLengthId, NativeConfig.RewindGestureId, NativeConfig.ShapeId }.Order()), "rows with nothing to do are greyed out");
        Check(off.Notes[NativeConfig.RewindKeyId].Contains("until Rewind is on"), "the rewind key says what it waits for");
        File.WriteAllText(ini, "[General]\nTurboSpeed = 16\n[Graphics]\nRenderer = vulkan\nShader = my/own.glslp\n[Rewind]\nEnabled = 0\n");
        adapter = Open();
        read = adapter.ReadSettings(Edition.Ebbr.Profile).Values;
        Check(read[NativeConfig.TurboSpeedId].GetString() == "16" && read[NativeConfig.ShaderId].GetString() == "my/own.glslp", "values set by hand are shown as they are");
        Check(adapter.CheckOptions(Edition.Ebbr.Profile, read).Options.ContainsKey(NativeConfig.ShaderId), "a shader needs OpenGL, and says so");
        Check(adapter.Definition.Options.Single(option => option.Id == NativeConfig.ShaderId).Choices!.Select(choice => choice.Label).Take(9)
            .SequenceEqual(new[] { "None", "CRT Soft", "HQ2x", "HQ3x", "HQ4x", "LCD Grid", "Sharp", "Warm Composite", "xBRZ" }), "None and the toolkit's shaders are offered");
        File.Delete(ini);
    }

    /// <summary>One string of C source after a marker, for comparing defaults with the game's own.</summary>
    private static string Source(params string[] path) => File.ReadAllText(Path.Combine(path.Prepend(Root()).ToArray())).ReplaceLineEndings("\n");

    private static void Keys(string work, string game)
    {
        string ini = Path.Combine(game, "config.ini"), binds = Path.Combine(game, "keybinds.ini");
        var adapter = new GameAdapter(Path.Combine(work, "data-keys"), game);
        var profile = Edition.Ebbr.Profile;
        IReadOnlyDictionary<string, JsonElement> Now() => adapter.ReadSettings(profile).Values;
        void Set(params (string, object)[] changes) { var now = adapter.ReadSettings(profile); adapter.ApplySettings(profile, With(now.Values, changes), now.Revision); }
        string Refused(params (string, object)[] changes) { try { Set(changes); } catch (Exception error) { return error.Message; } return ""; }

        // Nothing there yet: every row shows the game's own key.
        var rows = adapter.Definition.Options.Where(option => option.Kind == OptionKind.Key).ToArray();
        Check(rows.Length == 12 + 21 && rows.All(row => Now()[row.Id].GetString() == row.DefaultValue.GetString()), "a new player sees the default keys");
        File.WriteAllBytes(ini, NativeConfig.StartingConfig());
        var wrong = rows.Where(row => Now()[row.Id].GetString() != row.DefaultValue.GetString()).Select(row => row.Id).ToArray();
        Check(wrong.Length == 0, "and they are the keys of the game's own config.ini " + string.Join(" ", wrong));
        File.WriteAllText(ini, "[General]\n");
        Check(Now()["key.bigger"].GetString() == "None" && Now()["key.settings"].GetString() == "Escape" && Now()["key.screenshot"].GetString() == "PrintScreen" && Now()["key.load3"].GetString() == "F3", "a line that is not there shows what the game does without it");
        File.WriteAllText(ini, "[KeyMap]\nKeyMapVersion = 2\nReset = F7\n");
        Check(Now()["key.states"].GetString() == "None" && Now()["key.reset"].GetString() == "F7", "a default key the file gives to something else is not shown twice");

        // Hotkeys: one line each, and one entry of the two lists. The rest stays byte for byte.
        const string before = "\uFEFF# mine\r\n[KeyMap]\r\nKeyMapVersion = 2\r\nTurbo = Tab, F6 # both\r\nRewind = F8\r\nReset = Ctrl+r\r\nLoad =      F1,     F2,     F3,     F4,  F5\r\n;Save = old\r\nDisplayPerf = None\r\n[Rewind]\r\nEnabled = 0\r\n\r\n[Other]\r\nReset = kept\r\n";
        File.WriteAllText(ini, before, new UTF8Encoding(false));
        Check(adapter.CheckOptions(profile, Now()).Notes[NativeConfig.TurboKeyId].Contains("Also on F6"), "a second key set by hand is mentioned");
        Set(("key.turbo", "Space"), ("key.reset", "None"), ("key.load2", "Ctrl+L"));
        Check(File.ReadAllText(ini, Encoding.UTF8).TrimStart('\uFEFF') == before.TrimStart('\uFEFF').Replace("Turbo = Tab, F6", "Turbo = Space, F6").Replace("Reset = Ctrl+r", "Reset = None").Replace("Load =      F1,     F2,", "Load = F1,     Ctrl+L,")
            && File.ReadAllBytes(ini)[0] == 0xEF, "only the changed lines change in the file, byte for byte");
        Set(("key.save3", "Ctrl+S"));
        Check(IniDocument.Parse(File.ReadAllText(ini)).Get("KeyMap", "Save") == "Shift+F1,Shift+F2,Ctrl+S,Shift+F4" && Now()["key.save1"].GetString() == "Shift+F1", "a new Save line keeps the other slots' keys");
        Check(adapter.ReadSettings(Edition.Redux.Profile).Values["key.save3"].GetString() == "Ctrl+S", "both editions share the hotkeys");
        Check(!File.Exists(binds), "hotkeys leave keybinds.ini alone");

        var same = File.ReadAllText(ini);
        Check(Refused(("key.reset", ",")).Contains("Reset: the game cannot use") && Refused(("key.pause", "Shift+#")).Length > 0 && Refused(("key.volume_up", "Shift+=")).Contains("Volume up") && File.ReadAllText(ini) == same, "a key the game cannot read is refused, and nothing is written");

        // keybinds.ini, as the game writes it.
        const string keys = "# SNES Controller Keybinds\n\n[player1]\na       = X\nb       = lshift\nx       = Mouse1\ny       = A\nl       = C\nr       = V\nstart   = Return\nselect  = Right Shift\nup      = Up\ndown    = Down\nleft    = Left\nright   = Right\n\n[player2]\na       = X\n";
        File.WriteAllText(binds, keys);
        Check(Now()["pad.b"].GetString() == "Left Shift" && Now()["pad.x"].GetString() == "None" && adapter.CheckOptions(profile, Now()).Notes["pad.x"].Contains("Mouse1"), "the game's short key names are read, and a mouse button is mentioned");
        same = File.ReadAllText(ini);
        Set(("pad.a", "K"), ("pad.start", "None"));
        Check(File.ReadAllText(binds) == keys.Replace("[player1]\na       = X", "[player1]\na       = K").Replace("start   = Return", "start   = None") && File.ReadAllText(ini) == same, "a playing key changes one line of keybinds.ini and nothing else");
        Check(adapter.ReadSettings(Edition.Redux.Profile).Values["pad.a"].GetString() == "K", "both editions share them");
        Set(("pad.a", "P"), ("key.pause_dimmed", "P"));
        var notes = adapter.CheckOptions(profile, Now()).Notes;
        Check(notes["pad.a"].Contains("Pause, dimmed on the Hotkeys page") && notes["key.pause_dimmed"].Contains("A on the Keyboard page"), "one key on both pages is pointed out on both");

        // Back to the defaults, a page at a time.
        LauncherToolResult Back(string page) => adapter.Tools.Single(tool => tool.Section == page).RunForResultAsync(new LauncherToolContext(profile, Now(), null!, new Progress<OperationProgress>(), default)).GetAwaiter().GetResult()!;
        adapter.Confirm = _ => false;
        same = File.ReadAllText(ini) + File.ReadAllText(binds);
        Back("Keyboard"); Back("Hotkeys");
        Check(File.ReadAllText(ini) + File.ReadAllText(binds) == same, "Cancel keeps the keys");
        adapter.Confirm = _ => true;
        Check(Back("Keyboard").Succeeded && rows.Where(row => row.Section == "Keyboard").All(row => Now()[row.Id].GetString() == row.DefaultValue.GetString()) && Now()["key.save3"].GetString() == "Ctrl+S", "the Keyboard page's button brings back its keys only");
        Check(Back("Hotkeys").Succeeded && rows.All(row => Now()[row.Id].GetString() == row.DefaultValue.GetString()), "and the Hotkeys page's button the rest");
        Check(File.ReadAllText(ini).Contains("[Other]\r\nReset = kept") && File.ReadAllText(ini).Contains("DisplayPerf = None") && File.ReadAllText(binds).Contains("[player2]\na       = X"), "what else was in the files stays");
        File.Delete(binds);
        Set(("pad.y", "J"));
        var made = IniDocument.Parse(File.ReadAllText(binds));
        Check(made.Get("player1", "y") == "J" && made.Get("player1", "select") == "Right Shift" && rows.Count(row => row.Section == "Keyboard" && made.Get("player1", row.Id[4..]) is not null) == 12, "without a keybinds.ini a whole one is made");

        // Keys changed on the game's own Controls page (tests/check_controls_page.py leaves its files).
        if (Environment.GetEnvironmentVariable("EBBR_PAGE_FILES") is { Length: > 0 } page)
        {
            File.Copy(Path.Combine(page, "config.ini"), ini, true); File.Copy(Path.Combine(page, "keybinds.ini"), binds, true);
            var expected = new Dictionary<string, string> { ["pad.b"] = "G", ["key.turbo"] = "Shift+T", ["key.save1"] = "F9", ["key.load1"] = "None", ["key.screenshot"] = "F8", ["key.rewind"] = "None", ["key.pause_dimmed"] = "O", ["pad.up"] = "I", ["pad.down"] = "K", ["pad.left"] = "J", ["pad.right"] = "L", ["pad.start"] = "M" };
            var off = rows.Where(row => Now()[row.Id].GetString() != (expected.TryGetValue(row.Id, out var key) ? key : row.DefaultValue.GetString())).Select(row => row.Id + "=" + Now()[row.Id].GetString()).ToArray();
            Check(off.Length == 0, "every key changed in the game shows in the launcher, and no other key moved " + string.Join(" ", off));
        }
        else Console.WriteLine("--  not checked: the game's Controls page (EBBR_PAGE_FILES)");

        // The names the game reads.
        var config = Source("snesrecomp", "runner", "src", "desktop", "config.c");
        var names = new[] { "SettingsMenu", "Turbo", "Rewind", "SaveStateMenu", "PauseDimmed", "Pause", "Reset", "Fullscreen", "WindowBigger", "WindowSmaller", "VolumeUp", "VolumeDown", "Screenshot" };
        var gone = names.Where(name => !config.Contains($"S({name})")).Concat(new[] { "Load", "Save" }.Where(name => !Regex.IsMatch(config, $"[({{\" ]{name}\\b"))).ToArray();
        Check(gone.Length == 0, "config.c still knows every hotkey " + string.Join(" ", gone));
        File.Delete(ini); File.Delete(binds);
    }

    private static void Buttons(string work, string game)
    {
        var ini = Path.Combine(game, "config.ini");
        var adapter = new GameAdapter(Path.Combine(work, "data-pad"), game);
        var profile = Edition.Ebbr.Profile;
        const string head = "[GamepadMap]\nEnableGamepad1 = true\n# Up, Down, Left, Right, Select, Start, A, B, X, Y, L, R\n";
        const string line = "Controls =   DpadUp, DpadDown, DpadLeft, DpadRight, Back, Start, B, A, Y, X, Lb, Rb # mine\n";
        const string tail = "ControlsP2 = DpadUp, DpadDown\n\n[Controller]\nGuidP1 = 0300\n";
        File.WriteAllText(ini, head + line + tail);
        var pad = adapter.ImportExisting(profile)!;
        string? One(string id) => pad.DefaultProfile.BindingsFor(id).FirstOrDefault()?.ToString();
        void Bind(string id, string? binding) => pad.DefaultProfile.Bindings[id] = binding is null ? new() : new() { PadBinding.Parse(binding).ToString() };
        string Refused() { try { adapter.ExportToRuntime(profile, pad); } catch (InvalidOperationException error) { return error.Message; } return ""; }

        var fresh = ControllerConfiguration.CreateDefault(adapter.InputActions).DefaultProfile;
        Check(adapter.InputActions.Count == 21 && adapter.InputActions.All(action => One(action.Id) == fresh.BindingsFor(action.Id).FirstOrDefault()?.ToString()), "the game's own buttons are the page's defaults, and the shortcuts start empty");
        adapter.ExportToRuntime(profile, pad);
        Check(File.ReadAllText(ini) == head + line + tail, "saving without a change writes nothing");

        string a = One("snes.a")!, b = One("snes.b")!, select = One("snes.select")!, right = One("snes.r")!;
        Bind("snes.a", b); Bind("snes.b", a); Bind("snes.x", null);
        adapter.ExportToRuntime(profile, pad);
        Check(File.ReadAllText(ini) == head + line.Replace("=   DpadUp", "= DpadUp").Replace("B, A, Y, X", "A, B, None, X") + tail, "changed buttons change their own entries, and no other line");
        Bind("ebbr.pad.turbo", new PadBinding(PhysicalControl.RightTrigger).ToString()); Bind("ebbr.pad.save", select + "+" + a);
        adapter.ExportToRuntime(profile, pad);
        var document = IniDocument.Parse(File.ReadAllText(ini));
        Check(document.Get("GamepadMap", "Turbo") == "R2" && document.Get("GamepadMap", "Save") == "Back+B" && document.Get("GamepadMap", "ControlsP2") == "DpadUp, DpadDown" && document.Get("Controller", "GuidP1") == "0300", "a shortcut takes a button, or two held together, in the game's names");
        pad = adapter.ImportExisting(profile)!;
        Check(One("ebbr.pad.turbo") == new PadBinding(PhysicalControl.RightTrigger).ToString() && One("ebbr.pad.save") == select + "+" + a && One("snes.x") is null, "and they are read back");

        var same = File.ReadAllText(ini);
        Bind("ebbr.pad.load", select + "+" + right);
        Check(Refused().Contains("save-state menu") && File.ReadAllText(ini) == same, "Select + R stays the save-state menu's");
        Bind("ebbr.pad.load", null); Bind("snes.y", new PadBinding(PhysicalControl.LeftStickUp).ToString());
        Check(Refused().Contains("cannot use") && File.ReadAllText(ini) == same, "a stick direction, which the game cannot take, is refused");

        // The launcher's copy follows a file edited by hand.
        var copy = adapter.ControllerConfigurationPath(profile);
        new ControllerConfigurationStore(copy).Write(adapter.ImportExisting(profile)!, new ControllerConfigurationStore(copy).Read().Revision);
        File.WriteAllText(ini, same.Replace("Turbo = R2", "Turbo = L2").Replace("Turbo=R2", "Turbo=L2").Replace("[Controller]\n", "[Controller]\nDeadzoneP1 = 25\n"));
        pad = new ControllerConfigurationStore(adapter.ControllerConfigurationPath(profile)).Read().Item1!;
        Check(One("ebbr.pad.turbo") == new PadBinding(PhysicalControl.LeftTrigger).ToString() && Math.Abs(pad.DefaultProfile.LeftStick.InnerDeadzone - 0.25) < 0.001, "buttons and deadzone edited in config.ini show in the launcher");
        Check(adapter.ControllerConfigurationPath(Edition.Redux.Profile) == copy, "both editions share the buttons");

        // Pause, Fullscreen and Screenshot can have a button too, as on the game's own Controls page. It writes an empty line
        // for a button taken away, and "none" for a pair that another button replaced.
        var earlier = File.ReadAllText(ini);
        File.WriteAllText(ini, "[GamepadMap]\nControls = DpadUp, DpadDown, DpadLeft, DpadRight, Back, Start, A, B, Y, X, Lb, Rb\nTurbo = \nSettingsMenu = Start+L3\nPauseDimmed = Guide\nFullscreen = Back+Y\nScreenshot = L2\nSave = Back+L3, Back+R3\n[Controller]\nSettingsGesture = none\n");
        pad = adapter.ImportExisting(profile)!;
        Check(One("snes.a") == b && One("snes.b") == a && One("ebbr.pad.turbo") is null && One("ebbr.pad.pause") == new PadBinding(PhysicalControl.Guide).ToString() && One("ebbr.pad.fullscreen")!.StartsWith(select + "+")
            && One("ebbr.pad.screenshot") == new PadBinding(PhysicalControl.LeftTrigger).ToString() && One("ebbr.pad.settings")!.Contains('+') && adapter.ReadSettings(profile).Values[NativeConfig.SettingsGestureId].GetString() == "none", "buttons changed in the game show in the launcher");
        var page = File.ReadAllText(ini);
        adapter.ExportToRuntime(profile, pad);
        Check(File.ReadAllText(ini) == page, "and stay as the game wrote them");
        File.WriteAllText(ini, earlier);

        // The Input page.
        var now = adapter.ReadSettings(profile);
        Check(now.Values["input.pad"].GetBoolean() && now.Values["input.keyboard"].GetString() == "1" && now.Values[NativeConfig.SettingsGestureId].GetString() == "Select+L" && now.Values[NativeConfig.RewindGestureId].GetString() == "Select+R3", "the Input page shows the game's own pairs");
        adapter.ApplySettings(profile, With(now.Values, ("input.pad", false), ("input.keyboard", "2"), (NativeConfig.SettingsGestureId, "L3+R3")), now.Revision);
        document = IniDocument.Parse(File.ReadAllText(ini));
        Check(document.Get("GamepadMap", "EnableGamepad1") == "false" && document.Get("Controller", "SourceP1") == "2" && document.Get("Controller", "SettingsGesture") == "L3+R3" && document.Get("GamepadMap", "Turbo") == "L2", "and writes them");
        var choices = adapter.CheckOptions(profile, With(adapter.ReadSettings(profile).Values, (NativeConfig.RewindId, true)));
        Check(choices.Choices.ContainsKey((NativeConfig.RewindGestureId, "L3+R3")), "one pair cannot open two things");
        var host = Source("snesrecomp", "runner", "src", "desktop", "config.c");
        Check(new[] { "SourceP1", "SettingsGesture", "RewindGesture", "EnableGamepad1", "DeadzoneP" }.All(host.Contains), "config.c still reads those names");
        File.Delete(ini);
    }

    private static void Editions(string work, string game)
    {
        // What 0.1.1 left behind: one settings file with the ROM path.
        var data = Path.Combine(work, "data-editions");
        var saved = Path.Combine(data, "earthbound-beginnings-ebbr", "ebbr-1.2", "original", "unseeded", "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(saved)!);
        const string json = "{\n  \"rom.path\": \"C:\\\\Games\\\\my ebbr.sfc\"\n}";
        File.WriteAllText(saved, json);
        LauncherController Open() => new(new GameAdapter(data, game));
        string Rom(LauncherController from) => from.Snapshot.Values[GameAdapter.RomId].GetString()!;
        var controller = Open();
        Check(controller.Profile == Edition.Ebbr.Profile && Rom(controller) == @"C:\Games\my ebbr.sfc", "an existing player's EBBR file carries over");
        controller.SelectProfile("redux");
        Check(Rom(controller) == "", "Redux asks for its own file");
        controller.Commit(GameAdapter.RomId, OptionValue.From(@"C:\Games\my redux.sfc"));
        controller = Open();
        Check(controller.Profile == Edition.Redux.Profile && Rom(controller) == @"C:\Games\my redux.sfc", "the launcher opens on the edition used last");
        controller.SelectProfile("original");
        Check(Rom(controller) == @"C:\Games\my ebbr.sfc" && File.ReadAllText(saved) == json && Open().Profile == Edition.Ebbr.Profile, "each edition keeps its own file, and the old settings file is untouched");

        var adapter = (GameAdapter)controller.Adapter;
        Check(adapter.SaveSources(Edition.Ebbr.Profile).Single() == Path.Combine(game, "saves") && !adapter.SaveSources(Edition.Redux.Profile).Intersect(adapter.SaveSources(Edition.Ebbr.Profile)).Any()
            && adapter.BackupDirectory(Edition.Ebbr.Profile) == Path.Combine(data, GameAdapter.GameId, "save-backups") && adapter.BackupDirectory(Edition.Redux.Profile) != adapter.BackupDirectory(Edition.Ebbr.Profile), "saves and backups are kept apart, EBBR's where they were");
        var values = controller.Snapshot.Values;
        File.Delete(Path.Combine(game, Edition.Redux.ExeName));
        var missing = adapter.CheckReady(Edition.Redux.Profile, values);
        Check(!missing.Ready && missing.Summary.StartsWith("The Redux program is not in this folder.") && missing.Summary.Contains("pick EBBR 1.2") && missing.Choose.Count == 0, "a missing Redux program is explained");
        Check(!adapter.CheckReady(Edition.Ebbr.Profile, values).Summary.Contains("program"), "and EBBR 1.2 is not affected");
        File.WriteAllText(Path.Combine(game, Edition.Redux.ExeName), "stand-in");
        File.Delete(Path.Combine(game, Edition.Ebbr.ExeName));
        Check(GameAdapter.HoldsGame(game) && adapter.CheckReady(Edition.Ebbr.Profile, values).Summary.Contains("pick Redux"), "the same the other way round");
        File.WriteAllText(Path.Combine(game, Edition.Ebbr.ExeName), "stand-in");
        foreach (var (edition, identity) in new[] { (Edition.Ebbr, "rom_identity.txt"), (Edition.Redux, "rom_identity_redux.txt") })
        {
            var path = Path.Combine(Root(), identity);
            if (!File.Exists(path)) { Console.WriteLine("--  not checked: " + identity + " is not there"); continue; }
            var text = File.ReadAllText(path);
            Check(text.Contains(edition.Sha256) && Regex.IsMatch(text, "rom_size\\s*=\\s*" + edition.Size), edition.Name + "'s checksum and size are " + identity + "'s");
        }
    }

    private static void Roms(string work, string game)
    {
        RomCheck.Result Ebbr(string path) => RomCheck.Check(path, Edition.Ebbr);
        RomCheck.Result Redux(string path) => RomCheck.Check(path, Edition.Redux);
        Check(Ebbr("").Kind == RomCheck.Kind.Missing && Ebbr("").Summary.Contains("EBBR 1.2 patch") && Redux("").Detail.Contains("ShadowOne333's newest Redux patch"), "no file: asks for the edition's own");
        string Make(string name, long size) { var path = Path.Combine(work, name); File.WriteAllBytes(path, new byte[size]); return path; }
        Check(Ebbr(Make("patch.bps", 100)).Summary.StartsWith("This is a patch"), "the patch file is explained");
        Check(Ebbr(Make("small.sfc", 100)).Kind == RomCheck.Kind.Other && Redux(Path.Combine(work, "small.sfc")).Detail.Contains("6,291,456"), "a wrong size is refused");
        Check(Ebbr(Make("other.sfc", Edition.Ebbr.Size)).Detail.Contains("another version") && Redux(Make("other2.sfc", Edition.Redux.Size + 512)).Detail.Contains("512-byte header"), "another version is refused");

        string? Own(string name, string what)
        {
            if (Environment.GetEnvironmentVariable(name) is { Length: > 0 } path) return path;
            Console.WriteLine($"--  not checked: {what} ({name})");
            return null;
        }
        string Headered(string path, string name)
        {
            var copy = Path.Combine(work, name);
            File.WriteAllBytes(copy, new byte[512].Concat(File.ReadAllBytes(path)).ToArray());   // deleted with the work folder
            return copy;
        }
        if (Own("EBBR_CLEAN_ROM", "the unpatched ROM") is { } clean)
        {
            Check(Ebbr(clean).Kind == RomCheck.Kind.Unpatched && Redux(clean).Kind == RomCheck.Kind.Unpatched, "the unpatched ROM is recognised by both");
            var headered = Ebbr(Headered(clean, "clean-headered.sfc"));
            Check(headered.Kind == RomCheck.Kind.Unpatched && headered.Summary.Contains("512-byte header") && headered.Detail.Contains("remove that first"), "and with a header, which the patch does not take");
        }
        if (Environment.GetEnvironmentVariable("EBBR_OLD_REDUX_ROM") is { Length: > 0 } older)
        {
            Check(Redux(older).Kind == RomCheck.Kind.Other && Redux(older).Summary.StartsWith("This is an older Redux.") && Redux(older).Summary.Length <= 115, "an older Redux is recognised: patch again");
            Check(Ebbr(older).Kind == RomCheck.Kind.OtherEdition, "and for EBBR 1.2 it is the other edition");
        }
        else Console.WriteLine("--  not checked: an older Redux (EBBR_OLD_REDUX_ROM)");
        // EBBR 1.2 as the patch of January 2027 makes it, and others with the same pieces in another order (separated by ;).
        if (Own("EBBR_REARRANGED_ROMS", "EBBR 1.2 in another order") is { } rearranged)
            foreach (var other in rearranged.Split(';'))
            {
                var before = File.ReadAllBytes(other);
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var found = Ebbr(other);
                Check(found.Kind == RomCheck.Kind.Ready && found.Summary == "EBBR 1.2 verified. Ready to play." && Redux(other).Kind == RomCheck.Kind.OtherEdition, $"{Path.GetFileName(other)}: EBBR 1.2 in another order is ready ({clock.ElapsedMilliseconds} ms)");
                var root = Path.Combine(work, "order-" + Path.GetFileNameWithoutExtension(other));
                var controller = new LauncherController(new GameAdapter(root, game));
                controller.SelectProfile(Edition.Ebbr.Profile.Id);
                controller.Commit(GameAdapter.RomId, OptionValue.From(other));
                var copy = controller.BuildLaunchPlan(false).Arguments[1];
                Check(copy.StartsWith(root) && Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(copy))).ToLowerInvariant() == Edition.Ebbr.Sha256, "the game gets a copy that is the July 2026 one to the last bit");
                var made = File.GetLastWriteTimeUtc(copy);
                Check(controller.BuildLaunchPlan(false).Arguments[1] == copy && File.GetLastWriteTimeUtc(copy) == made, "it is made once");
                File.WriteAllBytes(copy, new byte[100]);
                controller.BuildLaunchPlan(false);
                Check(new FileInfo(copy).Length == Edition.Ebbr.Size && File.ReadAllBytes(other).SequenceEqual(before), "a damaged copy is made again, and the player's file is as it was");
                Check(Ebbr(Headered(other, "order-headered.sfc")).Kind == RomCheck.Kind.Ready, "with a header too");
            }
        if (Own("EBBR_CHANGED_ROM", "an EBBR with a changed text") is { } changed)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Check(Ebbr(changed).Kind == RomCheck.Kind.Other && Ebbr(changed).Summary.StartsWith("This is a newer EBBR") && Ebbr(changed).Summary.Length <= 115, $"an EBBR that really changed is not played, and says so ({clock.ElapsedMilliseconds} ms)");
        }
        foreach (var (edition, name) in new[] { (Edition.Ebbr, "EBBR_ROM"), (Edition.Redux, "EBBR_REDUX_ROM") })
        {
            if (Own(name, "the real " + edition.Name + " file") is not { } rom) continue;
            var controller = new LauncherController(new GameAdapter(Path.Combine(work, "data"), game));
            controller.SelectProfile(edition.Profile.Id);
            controller.Commit(GameAdapter.RomId, OptionValue.From(""));
            Check(!controller.GetReadiness().Ready, edition.Name + " waits for its file");
            controller.Commit(GameAdapter.RomId, OptionValue.From(rom));
            Check(controller.GetReadiness().Ready, "its own file makes it ready to play");
            var plan = controller.BuildLaunchPlan(false);
            Check(plan.Executable == Path.Combine(game, edition.ExeName) && plan.Arguments.SequenceEqual(new[] { "--rom", rom }) && plan.WorkingDirectory == game, "Play starts its program with that file");
            var wrong = RomCheck.Check(rom, edition.Other);
            Check(wrong.Kind == RomCheck.Kind.OtherEdition && wrong.Summary.StartsWith($"This file is {edition.Name}, not {edition.Other.Name}."), edition.Other.Name + " says which edition it is");
            var headered = RomCheck.Check(Headered(rom, edition.Profile.Id + "-headered.sfc"), edition);
            Check(headered.Kind == RomCheck.Kind.Ready && headered.Detail.Contains("512-byte header"), "a copy with a header plays, and says so");
            File.WriteAllText(Path.Combine(game, edition.RomCache), rom);
            var fresh = new GameAdapter(Path.Combine(work, "data-fresh"), game);
            Check(fresh.ReadSettings(edition.Profile).Values[GameAdapter.RomId].GetString() == rom && fresh.ReadSettings(edition.Other.Profile).Values[GameAdapter.RomId].GetString() != rom, "the file it last played with is suggested, to it alone");
            File.Delete(Path.Combine(game, edition.RomCache));
        }
    }

    private static void Pages(string work, string game)
    {
        var opened = new List<Uri>();
        var controller = new LauncherController(new GameAdapter(Path.Combine(work, "data-ui"), game));
        using var form = new LauncherForm(controller, null, new SimulatedControllerBackend()) { OpenWebPage = opened.Add };
        // Off every screen and never activated: the page is really laid out, but nothing appears.
        form.StartPosition = FormStartPosition.Manual;
        form.Opacity = 0;
        form.ShowInTaskbar = false;
        form.Location = new System.Drawing.Point(-20000, -20000);
        form.Show();
        T Find<T>(string name) where T : Control => form.Controls.Find(name, true).OfType<T>().First();
        IEnumerable<Control> All(Control root) => root.Controls.Cast<Control>().SelectMany(child => All(child).Prepend(child));
        var tab = All(form).OfType<Button>().Single(button => button.Text == "Credits");
        Check(tab.Visible, "the launcher has a Credits tab");
        tab.PerformClick();
        var shown = All(form).OfType<Label>().Select(label => label.Text).ToHashSet();
        var page = EbbrCredits.Page;
        var missing = page.Groups.SelectMany(group => group.Entries.SelectMany(entry => new[] { entry.Name, entry.Role }).Append(group.Title).Append(group.Note)).Where(text => text is not null && !shown.Contains(text)).ToArray();
        Check(missing.Length == 0, "every name, role and heading is on it" + string.Join("|", missing));
        Check(shown.Contains("EarthBound Beginnings Redux") && page.Intro.Contains("unofficial, for both editions") && page.Intro.Contains("did not make, approve or endorse it"), "Redux is credited, and the port is called unofficial for both");
        Find<Button>("credits.link:0").PerformClick();
        Find<Button>("credits.link:1").PerformClick();
        Check(opened.SequenceEqual(new[] { EbbrCredits.Site, EbbrCredits.CreditsPage }), "both links open EBBR's site");
        var cut = All(form).OfType<Label>().Where(label => label.AutoEllipsis && label.Parent is TableLayoutPanel { Name: { } name } && name.StartsWith("credits."))
            .Where(label => TextRenderer.MeasureText(label.Text, label.Font, new System.Drawing.Size(label.Width, 0), TextFormatFlags.WordBreak).Height > label.Height + 2
                || TextRenderer.MeasureText(label.Text, label.Font).Width > label.Width && label.Height < label.Font.Height * 2).Select(label => label.Text).ToArray();
        Check(cut.Length == 0, "nothing is cut off" + string.Join("|", cut));
        // The edition is picked in the kit's own list at the top right, and the page follows.
        var picker = All(form).OfType<ComboBox>().Single(box => box.AccessibleName == "Game profile");
        void Go(string name) => All(form).OfType<Button>().First(button => button.Text == name).PerformClick();
        Go("Play");
        Check(picker.Items.Count == 2, "the launcher offers two editions");
        picker.SelectedIndex = 1;
        Application.DoEvents();
        Check(All(form).OfType<Label>().Any(label => label.Text.Contains("with the Redux patch applied")), "picking Redux asks for the Redux file");
        // The Play page's top part has a fixed height: a long message would push the button out of it.
        foreach (var file in new[] { "", "patch.bps", "small.sfc", "other.sfc" }.Select(name => name.Length == 0 ? "" : Path.Combine(work, name))
            .Concat(new[] { "EBBR_ROM", "EBBR_CLEAN_ROM" }.Select(Environment.GetEnvironmentVariable).OfType<string>()))
        {
            controller.Commit(GameAdapter.RomId, OptionValue.From(file));
            Go("Play");
            Application.DoEvents();
            Control button = Find<Button>("play.primary-choose");
            var place = button.RectangleToScreen(button.ClientRectangle);
            var whole = true;
            for (var at = button.Parent; at is not null and not ScrollableControl { AutoScroll: true }; at = at.Parent) whole &= at.RectangleToScreen(at.ClientRectangle).Contains(place);
            Check(whole, $"the button is whole with {(file.Length == 0 ? "no file" : Path.GetFileName(file))}");
        }
        controller.Commit(GameAdapter.RomId, OptionValue.From(""));
        picker.SelectedIndex = 0;
        if (Environment.GetEnvironmentVariable("EBBR_SHOTS") is { Length: > 0 } shots)
        {
            Directory.CreateDirectory(shots);
            // The title eases in: give it time.
            void Shot(string name) { for (var i = 0; i < (name.StartsWith("play") ? 60 : 1); i++) { Application.DoEvents(); Thread.Sleep(20); } using var picture = new System.Drawing.Bitmap(form.Width, form.Height); form.DrawToBitmap(picture, new(System.Drawing.Point.Empty, form.Size)); picture.Save(Path.Combine(shots, name + ".png")); }
            void Down(int by) { foreach (var panel in All(form).OfType<ScrollableControl>().Where(panel => panel.AutoScroll && panel.VerticalScroll.Visible)) panel.AutoScrollPosition = new(0, by); }
            Go("Credits");
            for (var i = 0; i < 6; i++) { Down(i * 520); Shot("credits-" + i); }
            var own = new[] { "EBBR_ROM", "EBBR_REDUX_ROM" }.Select(Environment.GetEnvironmentVariable).ToArray();
            foreach (var edition in Edition.All)
            {
                picker.SelectedIndex = Edition.All.ToList().IndexOf(edition);
                Go("Play"); Shot("play-" + edition.Profile.Id + "-new");
                // The right file, then the other edition's.
                foreach (var (rom, state) in new[] { (own[picker.SelectedIndex], "ready"), (own[1 - picker.SelectedIndex], "wrong") })
                {
                    if (rom is null) continue;
                    controller.Commit(GameAdapter.RomId, OptionValue.From(rom));
                    Go("Play"); Shot("play-" + edition.Profile.Id + "-" + state);
                    Go("Game"); Shot("game-" + edition.Profile.Id + "-" + state);
                }
            }
            foreach (var name in new[] { "Display", "Speed and rewind" })
            {
                Go(name); Shot(name.ToLowerInvariant().Replace(' ', '-'));
                Down(600); Shot(name.ToLowerInvariant().Replace(' ', '-') + "-end");
            }
            foreach (var name in new[] { "Keyboard", "Hotkeys", "Input", "Controller" })
            {
                Go(name);
                for (var i = 0; i < 4; i++) { Down(i * 520); Shot(name.ToLowerInvariant() + "-" + i); }
            }
            controller.Commit("key.reset", OptionValue.From("F7"));
            controller.Commit("pad.a", OptionValue.From("P"));
            Go("Hotkeys"); for (var i = 0; i < 3; i++) { Down(i * 520); Shot("hotkeys-conflict-" + i); }
            Go("Keyboard"); Down(300); Shot("keyboard-conflict");
            controller.Commit(NativeConfig.RewindId, OptionValue.From(true));
            controller.Commit(NativeConfig.WideId, OptionValue.From(true));
            Go("Speed and rewind"); Shot("speed-and-rewind-on");
            Go("Display"); Shot("display-wide-on");
        }
        form.Close();
    }

    /// <summary>Compares the list with saved copies of the site's own pages.</summary>
    private static void SitePages()
    {
        if (Environment.GetEnvironmentVariable("EBBR_SITE") is not { Length: > 0 } site) { Console.WriteLine("--  not checked: the site's own pages (EBBR_SITE)"); return; }
        static List<string> Lines(string path)
        {
            var text = Regex.Replace(File.ReadAllText(path), "<!--.*?-->|<(script|style)\\b.*?</\\1>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            text = Regex.Replace(text, "<(br|/p|/li|/h\\d|/div|/td|/tr)[^>]*>", "\n", RegexOptions.IgnoreCase);
            return WebUtility.HtmlDecode(Regex.Replace(text, "<[^>]+>", "")).Split('\n').Select(line => Regex.Replace(line, "\\s+", " ").Trim()).Where(line => line.Length > 0).ToList();
        }
        var credits = Lines(Path.Combine(site, "credits.html"));
        var from = credits.IndexOf("Graphics");
        var theirs = credits.Skip(from).Where(line => !line.StartsWith("Based on the work") && !line.StartsWith("and Clyde")).ToList();
        var ours = EbbrCredits.Page.Groups.Take(8).SelectMany(group => group.Entries.Select(entry => entry.Role is null ? entry.Name : entry.Name + " - " + entry.Role).Prepend(group.Title))
            .Concat(EbbrCredits.Page.Closing!.Split('\n')).ToList();
        var difference = theirs.Zip(ours).FirstOrDefault(pair => pair.First != pair.Second);
        Check(theirs.SequenceEqual(ours), $"the names match their credits page line for line ({theirs.Count}/{ours.Count}: {difference.First} / {difference.Second})");
        var songs = Lines(Path.Combine(site, "soundtrack_content.html"));
        Check(EbbrCredits.Page.Groups.Single(group => group.Title == "Soundtrack arrangements").Entries.All(entry => songs.Zip(songs.Skip(1)).Contains((entry.Name, entry.Role!))), "every song matches their soundtrack page");
    }
}
