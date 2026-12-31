using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Companion.Launcher.Avalonia;
using Companion.Launcher.Core;

// A phone player's whole way on the real pages: choose each edition's ROM through a picker that gives no path, press Play, open
// every page, change every setting, use the tools, and find everything again after a restart.
internal static class Program
{
    private sealed class Launches : IGameLaunchService
    {
        public readonly List<LaunchPlan> Plans = new();
        public Task RunAsync(LaunchPlan plan, CancellationToken cancel = default) { Plans.Add(plan); return Failure is { } why ? Task.FromException(new IOException(why)) : Task.CompletedTask; }
        public string? Failure;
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
        var root = Path.Combine(Path.GetTempPath(), "ebbr-phone-test-" + Guid.NewGuid().ToString("N"));
        var game = Directory.CreateDirectory(Path.Combine(root, "game")).FullName;
        var data = Path.Combine(root, "launcher");
        try
        {
            File.WriteAllText(Path.Combine(game, HostPlatform.Marker), "1");
            var shaders = Directory.CreateDirectory(Path.Combine(game, "assets", "shaders")).FullName;
            foreach (var name in new[] { "crt-soft", "lcd-grid" }) File.WriteAllText(Path.Combine(shaders, name + ".glslp"), "");
            var shared = "";
            var shown = 0;
            var running = false;
            HostPlatform.ShareReport = text => { shared = text; return true; };
            HostPlatform.ShowFiles = () => { shown++; return true; };
            HostPlatform.DescribeDevice = () => "a test phone";
            HostPlatform.PackageGameRunning = () => running;
            Check(HostPlatform.Mobile, "this is what a phone shows");

            var launches = new Launches();
            LauncherController controller = null!;
            Readiness Ready() => controller.Adapter.CheckReady(controller.Profile, controller.Snapshot.Values);
            CompanionView view = null!;
            Window window = null!;
            var next = Edition.Ebbr;
            void Open()
            {
                window?.Close();
                controller = new LauncherController(new GameAdapter(data, game));
                view = new CompanionView(controller, launches)
                {
                    ImportDirectory = Path.Combine(root, "imports"),
                    // As Android's picker: a name and a stream, no path.
                    PickItem = kind => kind == "option:" + GameAdapter.RomId ? new PickedFile("my game.sfc", null, _ => Task.FromResult<Stream>(File.OpenRead(roms[next]!))) : null,
                };
                window = new Window { Width = 412, Height = 915, Content = view };
                window.Show(); Pump();
            }
            Button? Find(string name) => window.GetVisualDescendants().OfType<Button>().FirstOrDefault(button => button.Name == name);
            void Wait(Func<bool> until) { for (var i = 0; i < 600 && !until(); i++) { Pump(); Thread.Sleep(10); } }
            void Press(string name)
            {
                (Find(name) ?? throw new Exception("FAILED: no button " + name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (var i = 0; i < 15; i++) { Pump(); Thread.Sleep(10); }
            }
            void Choose(Edition edition)      // the list at the top
            {
                var list = window.GetVisualDescendants().OfType<ComboBox>().First(list => list.Name == "profiles");
                list.SelectedIndex = controller.Profiles.ToList().FindIndex(profile => profile.Id == edition.Profile.Id);
                Pump();
            }
            void Look(string name)
            {
                for (var i = 0; i < 5; i++) Pump();
                if (Environment.GetEnvironmentVariable("EBBR_SHOTS") is { Length: > 0 } to) window.CaptureRenderedFrame()?.Save(Path.Combine(Directory.CreateDirectory(to).FullName, "phone-" + name + ".png"), new Avalonia.Media.Imaging.PngBitmapEncoderOptions());
            }

            Open();
            Check(Find("play") is { IsEnabled: false }, "no game file yet: Play waits");
            Look("first-start");
            foreach (var edition in Edition.All)
            {
                next = edition;
                Choose(edition);
                view.Navigate("play"); Pump();
                Press("play.browse:" + GameAdapter.RomId);
                Wait(() => Find("play") is { IsEnabled: true });
                Check(Find("play") is { IsEnabled: true }, edition.Name + ": the picked file is copied, checked and kept, and Play is ready");
                Look("play-" + edition.Profile.Id);
                var before = launches.Plans.Count;
                Press("play");
                Wait(() => launches.Plans.Count > before);
                var plan = launches.Plans.Last();
                Check(plan.Executable == HostPlatform.Route(edition) && plan.WorkingDirectory == game && plan.Arguments is ["--rom", { } copy] && copy.StartsWith(root) && File.Exists(copy), "Play starts this edition with that copy");
            }
            foreach (var (edition, ready) in new[] { (Edition.Ebbr, false), (Edition.Redux, true) })
            {
                next = edition;
                view.Navigate("section:Game"); Pump();
                Press("browse:" + GameAdapter.RomId);
                bool Says(string text) => window.GetVisualDescendants().OfType<TextBlock>().Any(block => block.Text?.StartsWith(text) == true);
                Wait(() => Says("Copied "));
                view.Navigate("play");                                          // kit 0.20.4 saves this pick when the page is left
                Wait(() => Ready().Ready == ready);
                Check(controller.Profile.Id == Edition.Redux.Profile.Id && Ready().Ready == ready, ready ? "the right one can be picked again" : "the other edition's file is not taken for Redux: " + Ready().Summary);
            }

            for (var i = 0; i < 2; i++)
            {
                Open();
                Check(controller.Profile.Id == Edition.Redux.Profile.Id && Find("play") is { IsEnabled: true }, "a new start opens on the edition last played, ready to play");
            }
            Choose(Edition.Ebbr);
            Check(Ready().Ready, "and the other edition still has its file");

            var sections = controller.Definition.Options.Select(option => option.Section).Distinct().ToArray();
            Check(!sections.Contains(NativeConfig.KeyboardPage) && !sections.Contains(NativeConfig.HotkeysPage) && !controller.Definition.Options.Any(option => option.Id is "video.fullscreen" or "video.scale" or "video.vsync"), "no rows for a keyboard or a window");
            foreach (var section in sections) { view.Navigate("section:" + section); Look("page-" + section.ToLowerInvariant().Replace(' ', '-')); }
            foreach (var page in new[] { "controller", "saves", "credits" }) { view.Navigate(page); Look("page-" + page); }
            Check(Find("update-check") is null, sections.Length + " settings pages and the others open, and nothing looks for updates");

            // Every row to another value and back. A refusal in words is fine; anything else would have closed the app.
            var refused = 0;
            foreach (var option in controller.Definition.Options.Where(option => option.Id != GameAdapter.RomId))
            {
                var before = controller.Snapshot.Values[option.Id].Clone();
                foreach (var value in new[] { Other(option, before), before })
                    try { controller.Commit(option.Id, value); Pump(); }
                    catch (Exception error) when (error is SettingsValidationException or InvalidOperationException or ArgumentException) { refused++; }
            }
            Check(File.Exists(Path.Combine(game, "config.ini")) && refused == 0, $"{controller.Definition.Options.Count - 1} settings changed and put back, {refused} refused");

            HostPlatform.WriteError(game, new InvalidOperationException("made up for the test"));
            view.Navigate("section:Game"); Look("page-game-tools");
            Press("tool-run:files");
            Check(shown == 1, "a button opens the saves in the Files app");
            Press("tool-run:report");
            Check(shared.Contains("made up for the test") && shared.Contains("a test phone") && !shared.Contains(root), "the problem report has the last error and the device");
            var log = Path.Combine(game, "logs", "last-game.log");
            string? Why(string text) { File.WriteAllText(log, text); return HostPlatform.WhyNotStarted(game, DateTime.UtcNow); }
            File.Delete(log);
            Check(HostPlatform.WhyNotStarted(game, DateTime.UtcNow) is not null && Why("[host +0.010s] window created\n[host +0.020s] renderer FAILED: no GLES\n")!.Contains("renderer FAILED: no GLES")
                && Why("[host +0.010s] window created\n[host +0.100s] entering main loop\n[host +0.200s] audio device open FAILED: busy\n") is null, "a game that could not start says why, one that ran says nothing");

            view.Navigate("play"); Pump();
            launches.Failure = "The game could not start. renderer FAILED";
            Press("play");
            Check(window.GetVisualDescendants().OfType<TextBlock>().Any(block => block.IsEffectivelyVisible && block.Text?.Contains("renderer FAILED") == true), "and the launcher shows that reason");
            Look("not-started");

            // Held sideways: Play is on the screen, or a swipe away.
            window.Width = 915; window.Height = 412;
            view.Navigate("play"); Look("sideways");
            var play = Find("play")!;
            var at = play.TranslatePoint(new Point(0, play.Bounds.Height), window)!.Value.Y;
            Check(at <= 412 || play.GetVisualAncestors().OfType<ScrollViewer>().Any(scroll => scroll.Extent.Height > scroll.Viewport.Height), $"held sideways, Play is reachable (its lower edge is at {at:0} of 412)");
            running = true;
            Check(!Ready().Ready || GameProcess.IsRunning(game), "a running game is seen");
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
        _ => OptionValue.From("something"),
    };

    private static void Pump() { Dispatcher.UIThread.RunJobs(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); Dispatcher.UIThread.RunJobs(); }
}
