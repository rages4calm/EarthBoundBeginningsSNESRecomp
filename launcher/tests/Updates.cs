using System.Drawing;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Companion.Launcher.Core;
using Companion.Launcher.Input;
using Companion.Launcher.Updates;
using Companion.Launcher.Windows;

/// <summary>Updates, from made-up releases on disk. Shortcuts are looked for in a temporary folder only.</summary>
internal static partial class Tests
{
    private static string NoReleases = "";
    private const string Launcher = "EarthBound Beginnings Launcher.exe";

    /// <summary>The launcher as if it were in `folder` and had this version.</summary>
    private sealed class Installed(GameAdapter adapter, string folder, string version) : IUpdatableGame
    {
        public UpdateSource UpdateSource => adapter.UpdateSource;
        public string UpdateDataDirectory => adapter.UpdateDataDirectory;
        public string? CurrentVersion => version;
        public string InstallDirectory => folder;
        public void MigrateInstall(UpdateMigrationContext context) => ((IUpdatableGame)adapter).MigrateInstall(context);
    }

    /// <summary>A list of releases as GitHub gives it. Returns its address.</summary>
    private static string Feed(string path, params (string Version, string Zip, string Hash)[] releases)
    {
        File.WriteAllText(path, JsonSerializer.Serialize(releases.Select(release => new
        {
            tag_name = "v" + release.Version, name = release.Version, body = "What is new:\n- A made-up release for a test.", draft = false, prerelease = false,
            assets = new[] { new { name = Path.GetFileName(release.Zip), size = new FileInfo(release.Zip).Length, digest = "sha256:" + release.Hash, browser_download_url = new Uri(release.Zip).AbsoluteUri } }
        })));
        return new Uri(path).AbsoluteUri;
    }

    /// <summary>What a download holds, each file saying which version it is of.</summary>
    private static Dictionary<string, string> Shipped(string version) => new[]
    {
        Edition.Ebbr.ExeName, Edition.Redux.ExeName, Launcher, "SDL3.dll", "README.md", "LICENSE", "docs/CONTROLS.md", "assets/shaders/crt-soft.glslp", "licenses/SDL3-LICENSE.txt"
    }.ToDictionary(name => name, name => name + " of " + version);

    private static (string, string, string) Release(string work, string version)
    {
        var name = $"earthbound-beginnings-{version}-windows-x64";
        var zip = Path.Combine(work, name + ".zip");
        using (var archive = ZipFile.Open(zip, ZipArchiveMode.Create))
            foreach (var (file, text) in Shipped(version))
                using (var writer = new StreamWriter(archive.CreateEntry(name + "/" + file).Open())) writer.Write(text);
        return (version, zip, Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(zip))).ToLowerInvariant());
    }

    private static void Put(string folder, string name, string text)
    {
        var path = Path.Combine(folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static SortedDictionary<string, string> Contents(string folder) => new(Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
        .ToDictionary(path => Path.GetRelativePath(folder, path).Replace('\\', '/'), path => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)))), StringComparer.Ordinal);

    private static GameAdapter With(string feed, string data, string game)
    {
        Environment.SetEnvironmentVariable("EBBR_UPDATE_FEED", feed);
        try { return new(data, game); }
        finally { Environment.SetEnvironmentVariable("EBBR_UPDATE_FEED", NoReleases); }
    }

    private static void Updates(string root)
    {
        var work = Directory.CreateDirectory(Path.Combine(root, "updates")).FullName;
        var games = Directory.CreateDirectory(Path.Combine(work, "Games")).FullName;
        var links = Directory.CreateDirectory(Path.Combine(work, "links")).FullName;
        var data = Path.Combine(work, "data");
        var old = Path.Combine(games, "earthbound-beginnings-0.2.0-windows-x64");
        var next = Path.Combine(games, "earthbound-beginnings-9.8.7-windows-x64");
        UpdateService Service(GameAdapter adapter, string folder, string version) =>
            new(new Installed(adapter, folder, version), null) { InstallOptions = new() { ShortcutDirectories = new[] { links } } };
        string Fails(UpdateService service, UpdateRelease release) { try { service.DownloadAndInstallAsync(release).GetAwaiter().GetResult(); } catch (UpdateException error) { return error.Message; } return ""; }

        // The names are the ones the packaging script makes.
        var script = Source("tools", "package_release.py");
        var source = With(NoReleases, data, games).UpdateSource;
        var pattern = Regex.Match(script, "NAME = f\"([^\"]+)\"").Groups[1].Value.Replace("{VERSION}", "{version}") + ".zip";
        Check(source.AssetPatterns["windows-x64"] == pattern && Regex.Match(script, "LAUNCHER = \"([^\"]+)\"").Groups[1].Value == source.LauncherPath && source.LauncherPath == Launcher,
            "the updater looks for the zip and the launcher that tools/package_release.py makes");
        Check(source.AssetPatterns["linux-x64"] == Regex.Match(Source("tools", "package_linux.py"), "NAME = f\"([^\"]+)\"").Groups[1].Value.Replace("{VERSION}", "{version}") + ".zip", "on Linux for the zip that tools/package_linux.py makes");
        Check(source.Owner + "/" + source.Repository == "rages4calm/EarthBoundBeginningsSNESRecomp" && !source.IncludePrereleases, "in this project's releases");
        Environment.SetEnvironmentVariable("EBBR_UPDATE_FEED", null);
        var real = new GameAdapter(data, games);
        Environment.SetEnvironmentVariable("EBBR_UPDATE_FEED", NoReleases);
        Check(real.UpdateSource.FeedUri.AbsoluteUri.StartsWith("https://api.github.com/repos/rages4calm/EarthBoundBeginningsSNESRecomp/releases"), "a player's launcher asks GitHub");

        // A download unpacked by hand and played for a while.
        foreach (var (file, text) in Shipped("0.2.0")) Put(old, file, text);
        var mine = new Dictionary<string, string>
        {
            ["saves/save.srm"] = "EBBR save", ["saves/save1.sav"] = "EBBR state", ["saves-redux/save.srm"] = "Redux save", ["saves-redux/save4.sav"] = "Redux state",
            ["config.ini"] = "[Sound]\r\nVolume = 40\r\n# mine\r\n", ["keybinds.ini"] = "[player1]\na = K\n", ["rom.cfg"] = Path.Combine(old, "my ebbr.sfc"), ["rom-redux.cfg"] = @"D:\roms\redux.sfc",
            ["screenshots/one.png"] = "picture", ["my ebbr.sfc"] = "stand-in ROM", ["my notes.txt"] = "notes", ["assets/shaders/mine.glslp"] = "my shader",
        };
        foreach (var (file, text) in mine) Put(old, file, text);
        Put(old, "EarthBoundBeginningsOld.exe", "a program of an older version");
        var before = Contents(old);
        var link = Path.Combine(links, "EarthBound Beginnings.lnk");
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        dynamic made = shell.CreateShortcut(link); made.TargetPath = Path.Combine(old, Launcher); made.WorkingDirectory = old; made.Save();

        var release = Release(work, "9.8.7");
        var feed = Feed(Path.Combine(work, "feed.json"), release, Release(work, "0.2.0"));
        var adapter = With(feed, data, old);

        // Refused, and nothing is left behind.
        var bad = With(Feed(Path.Combine(work, "bad.json"), release with { Item3 = new string('0', 64) }), data, old);
        using (var service = Service(bad, old, "0.2.0"))
        {
            var found = service.CheckAsync().GetAwaiter().GetResult();
            Check(found.IsNewer && Fails(service, found.Latest!).Contains("does not match its published SHA-256"), "a download with the wrong checksum is refused");
            Check(Directory.GetFileSystemEntries(games).Single() == old && Contents(old).SequenceEqual(before), "and nothing has changed");
        }
        // Another program with the game's name, running from the folder, stands for the open game.
        var game = Path.Combine(old, Edition.Redux.ExeName);
        File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), game, true);
        using (var open = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(game, "-n 30 127.0.0.1") { CreateNoWindow = true, UseShellExecute = false })!)
        {
            using var service = Service(adapter, old, "0.2.0");
            var why = Fails(service, service.CheckAsync().GetAwaiter().GetResult().Latest!);
            open.Kill(); open.WaitForExit();
            Check(why.Contains("Close the game first") && Directory.GetFileSystemEntries(games).Single() == old, "with the game open the update waits, and nothing is left behind");
        }
        File.WriteAllText(game, Shipped("0.2.0")[Edition.Redux.ExeName]);
        Check(Contents(old).SequenceEqual(before), "the old folder is as it was");
        using (var service = Service(adapter, old, "9.8.7"))
        {
            var found = service.CheckAsync().GetAwaiter().GetResult();
            Check(!found.IsNewer && found.Latest?.Version.ToString() == "9.8.7", "the newest version is not offered to itself");
        }

        // The whole way with the page's own buttons.
        var controller = new LauncherController(adapter);
        controller.Commit(GameAdapter.RomId, OptionValue.From(Path.Combine(old, "my ebbr.sfc")));
        foreach (var edition in Edition.All) SaveBackups.Create(adapter.SaveSources(edition.Profile), adapter.BackupDirectory(edition.Profile), automatic: true);
        using (var service = Service(adapter, old, "0.2.0"))
        using (var form = Hidden(new LauncherForm(controller, service, new SimulatedControllerBackend())))
        {
            Check(Wait(() => Buttons(form).Any(button => button.Text == "Updates · 9.8.7")), "the new version is announced when the launcher starts");
            Check(!Directory.Exists(next) && Directory.GetFileSystemEntries(games).Length == 1, "and nothing is downloaded by itself");
            Buttons(form).Single(button => button.Text.StartsWith("Updates")).PerformClick();
            Shot(form, "updates-new");
            Buttons(form).Single(button => button.Text == "Download and install").PerformClick();
            Check(Wait(() => Buttons(form).Any(button => button.Text == "Restart now")), "Download and install puts it in");
            Shot(form, "updates-installed");
            form.Close();
        }
        var after = Contents(next);
        Check(Contents(old).SequenceEqual(before), "the old version stays as it was, beside the new one");
        var lost = mine.Keys.Where(name => !after.TryGetValue(name, out var hash) || hash != before[name]).ToArray();
        Check(lost.Length == 0, "both editions' saves, settings, keys, game files, screenshots and the player's own files come along byte for byte " + string.Join(" ", lost));
        var stale = Shipped("9.8.7").Where(file => File.ReadAllText(Path.Combine(next, file.Key)) != file.Value).Select(file => file.Key).ToArray();
        Check(stale.Length == 0, "every program and document is the new version's " + string.Join(" ", stale));
        var extra = after.Keys.Except(mine.Keys).Except(Shipped("9.8.7").Keys).ToArray();
        Check(extra.Order(StringComparer.Ordinal).SequenceEqual(new[] { ".companion-package.json", ".companion-update.json" }), "no program of the old version comes along " + string.Join(" ", extra));
        Check(!Directory.GetDirectories(games).Any(path => Path.GetFileName(path).StartsWith('.')), "no work folder is left");
        Check((string)shell.CreateShortcut(link).TargetPath == Path.Combine(next, Launcher), "a shortcut to the old launcher opens the new one");

        // The new version's launcher: same choices, its own folder.
        var fresh = new GameAdapter(data, next);
        string Rom() => fresh.ReadSettings(Edition.Ebbr.Profile).Values[GameAdapter.RomId].GetString()!;
        Check(Rom() == Path.Combine(old, "my ebbr.sfc") && fresh.GameFolder == next && fresh.SaveSources(Edition.Ebbr.Profile).Single() == Path.Combine(next, "saves")
            && fresh.ReadSettings(Edition.Ebbr.Profile).Values["audio.volume"].GetRawText() == "40", "the new launcher has the player's choices and uses the new folder's saves");
        foreach (var edition in Edition.All)
        {
            var save = Path.Combine(edition.SaveFolder, "save.srm");
            Put(next, save, "a save the player wants to undo");
            var backups = fresh.BackupDirectory(edition.Profile);
            var why = "";
            try { SaveBackups.Restore(SaveBackups.List(backups).Single(), fresh.SaveSources(edition.Profile), backups); } catch (InvalidDataException error) { why = error.Message; }
            Check(File.ReadAllText(Path.Combine(next, save)) == mine[save.Replace('\\', '/')], edition.Name + ": a save backup made before the update can be restored after it. " + why);
            Put(next, save, mine[save.Replace('\\', '/')]);
        }
        using (var service = Service(With(feed, data, next), next, "9.8.7"))
            Check(service.FinishPending() is { Version: "9.8.7", PreviousStillPresent: true } && service.FinishPending() is null, "its first start says once that it was updated");

        // Again, from a folder the updater made; the old folder is gone by then.
        var gone = Path.Combine(work, "gone");
        Directory.Move(old, gone);
        Check(Rom() == Path.Combine(next, "my ebbr.sfc"), "a game file from the deleted folder is found in the new one");
        File.Delete(Path.Combine(data, GameAdapter.GameId, "ebbr-1.2", "original", "unseeded", "settings.json"));
        Put(next, "saves/save.srm", "EBBR save, later");
        Put(next, "mine.dll", "the player's own");
        using (var service = Service(With(Feed(Path.Combine(work, "feed2.json"), Release(work, "10.0.0")), data, next), next, "9.8.7"))
        {
            var result = service.DownloadAndInstallAsync(service.CheckAsync().GetAwaiter().GetResult().Latest!).GetAwaiter().GetResult();
            Check(result.NewDirectory == Path.Combine(games, "earthbound-beginnings-10.0.0-windows-x64") && File.ReadAllText(Path.Combine(result.NewDirectory, "saves/save.srm")) == "EBBR save, later"
                && mine.Keys.Append("mine.dll").All(name => File.ReadAllBytes(Path.Combine(result.NewDirectory, name)).SequenceEqual(File.ReadAllBytes(Path.Combine(next, name))))
                && Shipped("10.0.0").All(file => File.ReadAllText(Path.Combine(result.NewDirectory, file.Key)) == file.Value), "a second update carries the same, with the latest save");
            Check(result.Shortcuts.SequenceEqual(new[] { link }) && result.Warnings.Count == 0, "only the test's own shortcut was touched");
        }

        // The page when there is nothing new.
        foreach (var (address, answer, name) in new[] { (feed, "You have the latest version (9.8.7).", "updates-latest"), (NoReleases, "No releases published yet.", "updates-none") })
        {
            var same = With(address, data, next);
            using var service = Service(same, next, "9.8.7");
            using var form = Hidden(new LauncherForm(new LauncherController(same), service, new SimulatedControllerBackend()));
            var foot = Buttons(form).Where(button => button.Text == "Check for updates").ToArray();
            Check(foot.Length == 1 && foot[0].Visible, "every page has a Check for updates button");
            foot[0].PerformClick();
            Check(Wait(() => form.Controls.Find("update.summary", true).FirstOrDefault()?.Text == answer), "it answers: " + answer);
            Shot(form, name);
            form.Close();
        }

        if (Environment.GetEnvironmentVariable("EBBR_LIVE_FEED") != "1") { Console.WriteLine("--  not checked: the published releases (EBBR_LIVE_FEED=1)"); return; }
        using (var service = Service(real, next, "0.1.1"))
        {
            var found = service.CheckAsync().GetAwaiter().GetResult();
            Check(found is { IsNewer: true, PublishedReleases: >= 3, Latest: { } latest } && latest.Package.Name == $"earthbound-beginnings-{latest.Version}-windows-x64.zip" && latest.Package.Sha256 is { Length: 64 } && latest.ChecksumFile is not null && latest.Package.Url.Host == "github.com",
                $"the published releases can be read: {found.Latest?.Tag}, {found.Latest?.Package.Name}, {found.Latest?.Package.Size} bytes, {found.Latest?.Package.Sha256}");
        }
        // And installed for real, over a stand-in for 0.2.0 with the player's files.
        var home = Path.Combine(Directory.CreateDirectory(Path.Combine(work, "live")).FullName, "earthbound-beginnings-0.2.0-windows-x64");
        foreach (var (file, text) in Shipped("0.2.0").Concat(mine)) Put(home, file, text);
        Environment.SetEnvironmentVariable("EBBR_UPDATE_FEED", null);
        var player = new GameAdapter(data, home);
        Environment.SetEnvironmentVariable("EBBR_UPDATE_FEED", NoReleases);
        using (var service = Service(player, home, "0.2.0"))
        {
            var latest = service.CheckAsync().GetAwaiter().GetResult().Latest!;
            var result = service.DownloadAndInstallAsync(latest).GetAwaiter().GetResult();
            var now = Contents(result.NewDirectory);
            Check(Path.GetFileName(result.NewDirectory) == $"earthbound-beginnings-{latest.Version}-windows-x64" && result.Warnings.Count == 0
                && System.Diagnostics.FileVersionInfo.GetVersionInfo(Path.Combine(result.NewDirectory, Launcher)).ProductVersion == latest.Version.ToString()
                && Edition.All.All(edition => new FileInfo(Path.Combine(result.NewDirectory, edition.ExeName)).Length > 50_000_000), $"{latest.Tag} is downloaded from GitHub and installed");
            Check(mine.All(file => File.ReadAllText(Path.Combine(result.NewDirectory, file.Key)) == file.Value), "with the player's saves, settings and files in it");
            var kept = Environment.GetEnvironmentVariable("EBBR_LIST");
            if (kept is { Length: > 0 }) File.WriteAllLines(kept, now.Select(file => file.Value.ToLowerInvariant() + "  " + file.Key));
        }
    }

    // ---- a launcher window nobody sees

    private static LauncherForm Hidden(LauncherForm form)
    {
        form.StartPosition = FormStartPosition.Manual;
        form.Opacity = 0;
        form.ShowInTaskbar = false;
        form.Location = new Point(-20000, -20000);
        form.Show();
        return form;
    }

    private static IEnumerable<Button> Buttons(Control root) => root.Controls.Cast<Control>().SelectMany(child => Buttons(child).Concat(child is Button button ? new[] { button } : Array.Empty<Button>()));

    private static bool Wait(Func<bool> until)
    {
        for (var i = 0; i < 500; i++) { Application.DoEvents(); if (until()) return true; Thread.Sleep(20); }
        return false;
    }

    private static void Shot(Form form, string name)
    {
        if (Environment.GetEnvironmentVariable("EBBR_SHOTS") is not { Length: > 0 } shots) return;
        Directory.CreateDirectory(shots);
        for (var i = 0; i < 30; i++) { Application.DoEvents(); Thread.Sleep(20); }
        using var picture = new Bitmap(form.Width, form.Height);
        form.DrawToBitmap(picture, new(Point.Empty, form.Size));
        picture.Save(Path.Combine(shots, name + ".png"));
    }
}
