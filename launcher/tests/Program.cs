using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Companion.Launcher.Core;
using Companion.Launcher.Input;
using Companion.Launcher.Windows;

internal static class Tests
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
            File.WriteAllText(Path.Combine(game, GameProcess.ExeName), "stand-in");
            Settings(work, game);
            Roms(work, game);
            CreditsPage(work, game);
            SitePages();
            Console.WriteLine(passed + " checks passed");
            return 0;
        }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
        finally { Directory.Delete(work, true); }
    }

    private static void Settings(string work, string game)
    {
        var source = File.ReadAllText(Path.Combine(Root(), "src", "port.c"));
        var start = source.IndexOf("kPortDefaultConfig[] =", StringComparison.Ordinal);
        var body = source[start..source.IndexOf(";\n", source.IndexOf("ControlsP2", start, StringComparison.Ordinal), StringComparison.Ordinal)];
        var text = string.Concat(Regex.Matches(body, "\"((?:[^\"\\\\]|\\\\.)*)\"").Select(match => match.Groups[1].Value)).Replace("\\n", "\n");
        Check(Encoding.UTF8.GetString(NativeConfig.StartingConfig()).ReplaceLineEndings("\n") == text, "the starting config.ini is the game's own");

        var adapter = new GameAdapter(Path.Combine(work, "data"), game);
        var before = adapter.ReadSettings(GameAdapter.Original);
        var values = new Dictionary<string, System.Text.Json.JsonElement>(before.Values) { ["audio.volume"] = OptionValue.From(40), ["video.integer"] = OptionValue.From(true) };
        adapter.ApplySettings(GameAdapter.Original, values, before.Revision);
        var file = File.ReadAllText(Path.Combine(game, "config.ini"));
        Check(file.Contains("Volume = 40") && file.Contains("SaveStateMenu = F7") && file.Contains("Turbo = None"), "a changed setting is written into a complete config.ini");
        var after = adapter.ReadSettings(GameAdapter.Original);
        Check(after.Values["audio.volume"].GetInt32() == 40 && after.Values["video.integer"].GetBoolean() && !after.Values["video.fullscreen"].GetBoolean(), "and read back");
        Check(adapter.Definition.Options.Select(option => option.Section).Distinct().SequenceEqual(new[] { "Game", "Display", "Sound" }), "no pages for extras");
    }

    private static void Roms(string work, string game)
    {
        Check(RomCheck.Check("").Kind == RomCheck.Kind.Missing, "no file: asks for one");
        string Make(string name, int size) { var path = Path.Combine(work, name); File.WriteAllBytes(path, new byte[size]); return path; }
        Check(RomCheck.Check(Make("patch.bps", 100)).Message.StartsWith("This is the patch"), "the patch file is explained");
        Check(RomCheck.Check(Make("small.sfc", 100)).Kind == RomCheck.Kind.Other, "a wrong size is refused");
        Check(RomCheck.Check(Make("other.sfc", (int)RomCheck.Size)).Message.Contains("version 1.2 only"), "another version is refused");
        if (Environment.GetEnvironmentVariable("EBBR_CLEAN_ROM") is { Length: > 0 } clean) Check(RomCheck.Check(clean).Kind == RomCheck.Kind.Unpatched, "the unpatched ROM is recognised");
        else Console.WriteLine("--  not checked: the unpatched ROM (EBBR_CLEAN_ROM)");
        if (Environment.GetEnvironmentVariable("EBBR_ROM") is not { Length: > 0 } rom) { Console.WriteLine("--  not checked: the real game file (EBBR_ROM)"); return; }
        var adapter = new GameAdapter(Path.Combine(work, "data"), game);
        var before = adapter.ReadSettings(GameAdapter.Original);
        var values = new Dictionary<string, System.Text.Json.JsonElement>(before.Values) { [GameAdapter.RomId] = OptionValue.From(rom) };
        Check(!adapter.CheckReady(GameAdapter.Original, before.Values).Ready && adapter.CheckReady(GameAdapter.Original, values).Ready, "EBBR 1.2 makes it ready to play");
        adapter.ApplySettings(GameAdapter.Original, values, before.Revision);
        var plan = adapter.BuildLaunchPlan(GameAdapter.Original, adapter.ReadSettings(GameAdapter.Original).Values, false);
        Check(plan.Arguments.SequenceEqual(new[] { "--rom", rom }) && plan.WorkingDirectory == game, "Play starts the game with that file");
    }

    private static void CreditsPage(string work, string game)
    {
        var opened = new List<Uri>();
        using var form = new LauncherForm(new LauncherController(new GameAdapter(Path.Combine(work, "data-ui"), game)), null, new SimulatedControllerBackend()) { OpenWebPage = opened.Add };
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
        Find<Button>("credits.link:0").PerformClick();
        Find<Button>("credits.link:1").PerformClick();
        Check(opened.SequenceEqual(new[] { EbbrCredits.Site, EbbrCredits.CreditsPage }), "both links open EBBR's site");
        var cut = All(form).OfType<Label>().Where(label => label.AutoEllipsis && label.Parent is TableLayoutPanel { Name: { } name } && name.StartsWith("credits."))
            .Where(label => TextRenderer.MeasureText(label.Text, label.Font, new System.Drawing.Size(label.Width, 0), TextFormatFlags.WordBreak).Height > label.Height + 2
                || TextRenderer.MeasureText(label.Text, label.Font).Width > label.Width && label.Height < label.Font.Height * 2).Select(label => label.Text).ToArray();
        Check(cut.Length == 0, "nothing is cut off" + string.Join("|", cut));
        if (Environment.GetEnvironmentVariable("EBBR_SHOTS") is { Length: > 0 } shots)
        {
            Directory.CreateDirectory(shots);
            var scroller = Find<Button>("credits.link:0").Parent!.Parent as ScrollableControl;
            void Shot(string name) { Application.DoEvents(); using var picture = new System.Drawing.Bitmap(form.Width, form.Height); form.DrawToBitmap(picture, new(System.Drawing.Point.Empty, form.Size)); picture.Save(Path.Combine(shots, name + ".png")); }
            for (var i = 0; i < 5; i++) { scroller!.AutoScrollPosition = new(0, i * 520); Shot("credits-" + i); }
            foreach (var name in new[] { "Play", "Game", "Display" }) { All(form).OfType<Button>().First(button => button.Text == name).PerformClick(); Shot(name.ToLowerInvariant()); }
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
