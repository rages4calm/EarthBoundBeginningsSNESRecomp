using System.Net;
using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Companion.Launcher.Avalonia;
using Companion.Launcher.Core;
using Companion.Launcher.Updates;

// A Linux player's whole way on the real pages: choose the ROM, press Play, open every page, change every setting, put the keys
// back through the question window, look for an update.
internal static class Program
{
    private sealed class Launches : IGameLaunchService
    {
        public readonly List<LaunchPlan> Plans = new();
        public Task RunAsync(LaunchPlan plan, CancellationToken cancel = default) { Plans.Add(plan); return Task.CompletedTask; }
    }

    private sealed class Releases(string list) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(list, Encoding.UTF8, "application/json"), RequestMessage = request });
    }

    private static int checks;
    private static void Check(bool good, string what)
    {
        if (!good) throw new Exception("FAILED: " + what);
        checks++;
        Console.WriteLine("ok  " + what);
    }

    [STAThread]
    private static int Main()
    {
        var roms = new[] { ("EBBR_ROM", Edition.Ebbr), ("EBBR_REDUX_ROM", Edition.Redux) }.ToDictionary(x => x.Item2, x => Environment.GetEnvironmentVariable(x.Item1));
        if (roms.Values.Any(rom => !File.Exists(rom))) { Console.Error.WriteLine("Set EBBR_ROM and EBBR_REDUX_ROM to your own files."); return 1; }
        Environment.SetEnvironmentVariable(CompanionView.SilentVariable, "1");
        AppBuilder.Configure<CompanionApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false }).SetupWithoutStarting();
        var root = Path.Combine(Path.GetTempPath(), "ebbr-desktop-test-" + Guid.NewGuid().ToString("N"));
        var game = Directory.CreateDirectory(Path.Combine(root, "game")).FullName;
        try
        {
            foreach (var edition in Edition.All) File.WriteAllText(Path.Combine(game, edition.ExeName), "stand-in");
            HostPlatform.Ask = AskWindow.Show;                                   // what desktop/Program.cs does
            var adapter = new GameAdapter(Path.Combine(root, "companion"), game);
            var launches = new Launches();
            var controller = new LauncherController(adapter);
            // No request leaves this PC: the list of releases is made up here.
            string Entry(string version, string file) => $$"""{"tag_name":"v{{version}}","name":"{{version}}","body":"","draft":false,"prerelease":false,"assets":[{"name":"{{file}}","size":1,"digest":"sha256:{{new string('0', 64)}}","browser_download_url":"https://github.com/rages4calm/EarthBoundBeginningsSNESRecomp/releases/download/v{{version}}/{{file}}"}]}""";
            var list = "[" + Entry("99.0.1", "earthbound-beginnings-99.0.1-windows-x64.zip") + "," + Entry("99.0.0", "earthbound-beginnings-99.0.0-linux-x64.zip") + "]";
            var updates = new UpdateService(adapter, new Releases(list), "linux-x64");
            var view = new CompanionView(controller, launches, updates);
            var window = new Window { Width = 1280, Height = 800, Content = view };
            window.Show(); Pump();
            Button? Find(string name) => window.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.Name == name);
            void Wait(Func<bool> until) { for (var i = 0; i < 400 && !until(); i++) { Pump(); Thread.Sleep(10); } }
            void Press(string name)
            {
                (Find(name) ?? throw new Exception("FAILED: no button " + name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (var i = 0; i < 10; i++) { Pump(); Thread.Sleep(10); }
            }
            void Look(string name)
            {
                for (var i = 0; i < 5; i++) Pump();
                if (Environment.GetEnvironmentVariable("EBBR_SHOTS") is { Length: > 0 } to) window.CaptureRenderedFrame()?.Save(Path.Combine(Directory.CreateDirectory(to).FullName, name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
            }

            Check(Find("play") is { IsEnabled: false }, "no game file yet: Play waits");
            Look("first-start");
            // Browse on the Game page saves the file at once, without leaving the page.
            view.PickPath = _ => roms[Edition.Ebbr];
            view.Navigate("section:Game"); Pump();
            window.GetVisualDescendants().OfType<Button>().First(button => button.Content as string == "Browse…").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            for (var i = 0; i < 20; i++) { Pump(); Thread.Sleep(10); }
            Check(controller.Adapter.ReadSettings(controller.Profile).Values[GameAdapter.RomId].GetString() == roms[Edition.Ebbr], "the picked file is saved at once");
            view.Navigate("play");
            Wait(() => Find("play") is { IsEnabled: true });
            Check(Find("play") is { IsEnabled: true }, "with the right file Play is ready");
            Look("play");
            Press("play");
            Wait(() => launches.Plans.Count > 0);
            var plan = launches.Plans.Single();
            Check(plan.Executable == Path.Combine(game, Edition.Ebbr.ExeName) && plan.Arguments.SequenceEqual(new[] { "--rom", roms[Edition.Ebbr]! }), "Play starts EBBR 1.2 with it");

            var sections = controller.Definition.Options.Select(option => option.Section).Distinct().ToArray();
            foreach (var section in sections) { view.Navigate("section:" + section); Look("page-" + section.ToLowerInvariant().Replace(' ', '-')); }
            foreach (var page in new[] { "controller", "saves", "credits" }) { view.Navigate(page); Look("page-" + page); }
            Check(sections.Length > 4, $"{sections.Length} settings pages and the others open");

            // Every row to another value and back. A refusal in words is fine; anything else would have closed the launcher.
            var refused = 0;
            foreach (var option in controller.Definition.Options.Where(option => option.Id != GameAdapter.RomId))
            {
                var before = controller.Snapshot.Values[option.Id].Clone();
                foreach (var value in new[] { Other(option, before), before })
                    try { controller.Commit(option.Id, value); Pump(); }
                    catch (Exception error) when (error is SettingsValidationException or InvalidOperationException or ArgumentException) { refused++; }
            }
            Check(File.Exists(Path.Combine(game, "config.ini")), $"{controller.Definition.Options.Count - 1} settings changed and put back, {refused} refused in words");

            // A pressed key arrives under the name the game reads, also the ones beside the letters.
            foreach (var (pressed, place, name) in new[] { (Key.K, PhysicalKey.K, "K"), (Key.Enter, PhysicalKey.Enter, "Return"), (Key.Tab, PhysicalKey.Tab, "Tab"), (Key.Left, PhysicalKey.ArrowLeft, "Left"),
                (Key.Space, PhysicalKey.Space, "Space"), (Key.RightShift, PhysicalKey.ShiftRight, "Right Shift"), (Key.Enter, PhysicalKey.NumPadEnter, "Keypad Enter") })
            {
                view.Navigate("section:" + NativeConfig.KeyboardPage); Pump();
                var box = window.GetVisualDescendants().OfType<KeyCaptureButton>().First();
                box.Begin(); Pump();
                window.KeyPress(pressed, RawInputModifiers.None, place, null); Pump();
                window.KeyRelease(pressed, RawInputModifiers.None, place, null); Pump();
                var id = box.GetSelfAndVisualAncestors().OfType<Control>().Select(control => control.Name).First(n => n?.StartsWith("option:") == true)![7..];
                Check(adapter.ReadSettings(controller.Profile).Values[id].GetString() == name, $"pressing {name} binds it");
            }

            // The Default keys button and its question, a real window over the launcher.
            var keys = adapter.Tools.Single(tool => tool.Section == NativeConfig.KeyboardPage);
            var key = controller.Definition.Options.First(option => option.Section == NativeConfig.KeyboardPage);
            string Now() => adapter.ReadSettings(controller.Profile).Values[key.Id].GetString()!;
            controller.Commit(key.Id, OptionValue.From("K"));
            view.Navigate("section:" + NativeConfig.KeyboardPage); Pump();
            foreach (var (answer, expected) in new[] { ("ask.cancel", "K"), ("ask.ok", key.DefaultValue.GetString()!) })
            {
                Press("tool-run:" + keys.Id);
                Wait(() => window.OwnedWindows.Count == 1);
                var question = window.OwnedWindows.Single();
                if (Environment.GetEnvironmentVariable("EBBR_SHOTS") is { Length: > 0 } to) question.CaptureRenderedFrame()?.Save(Path.Combine(to, "question.png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
                question.GetVisualDescendants().OfType<Button>().Single(button => button.Name == answer).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Wait(() => window.OwnedWindows.Count == 0 && Now() == expected);
                for (var i = 0; i < 20; i++) { Pump(); Thread.Sleep(10); }          // the page is drawn again after the answer
                Check(Now() == expected, answer == "ask.ok" ? "OK puts the keys back" : "Cancel keeps the player's key");
            }

            view.Navigate("updates"); Pump();
            if (Find("update-check") is { IsEnabled: true }) Press("update-check");
            var found = updates.CheckAsync().GetAwaiter().GetResult();
            Look("page-updates");
            Check(found.IsNewer && found.Latest!.Version.ToString() == "99.0.0", "the updater takes the newest release that has a Linux file");

            // Redux, as the player's second edition.
            var second = new LauncherController(adapter);
            second.SelectProfile(Edition.Redux.Profile.Id);
            second.Commit(GameAdapter.RomId, OptionValue.From(roms[Edition.Redux]!));
            Check(adapter.BuildLaunchPlan(second.Profile, second.Snapshot.Values, false).Executable == Path.Combine(game, Edition.Redux.ExeName), "Redux starts with its own file");
            Console.WriteLine(checks + " checks passed");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally { try { Directory.Delete(root, true); } catch (IOException) { } }
    }

    private static JsonElement Other(OptionDefinition option, JsonElement now) => option.Kind switch
    {
        OptionKind.Boolean => OptionValue.From(!now.GetBoolean()),
        OptionKind.Integer => OptionValue.From(now.GetInt32() == option.Minimum ? option.Maximum!.Value : option.Minimum!.Value),
        OptionKind.Choice => OptionValue.From(option.Choices!.FirstOrDefault(choice => choice.Value != now.GetString())?.Value ?? now.GetString()!),
        OptionKind.Key => OptionValue.From("F12"),
        _ => OptionValue.From("something"),
    };

    private static void Pump() { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Dispatcher.UIThread.RunJobs(); }
}
