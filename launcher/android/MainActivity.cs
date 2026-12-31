using System.Globalization;
using System.Text;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Avalonia;
using Avalonia.Android;
using Companion.Launcher.Android;
using Companion.Launcher.Avalonia;
using Companion.Launcher.Core;
using Environment = System.Environment;

namespace EbbrPort.Launcher;

/// <summary>
/// The launcher on Android. The "game folder" is <c>files/game</c> in the app's private storage: the packaged data files are
/// laid out there at the first start of each version, beside the player's config.ini and saves.
/// </summary>
[Activity(Label = "EarthBound Beginnings", MainLauncher = true, Exported = true, Theme = "@style/CompanionTheme", LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.UiMode | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Density
        // A controller that connects or falls asleep changes these two. A new activity would lose the game it is waiting for.
        | ConfigChanges.Navigation | ConfigChanges.Touchscreen | ConfigChanges.LayoutDirection | ConfigChanges.Locale | ConfigChanges.FontScale)]
[IntentFilter(new[] { Intent.ActionMain }, Categories = new[] { Intent.CategoryLeanbackLauncher })]
public sealed class MainActivity : AvaloniaMainActivity
{
    private static bool watching;
    private GameLauncher? launches;
    private AndroidControllers? controllers;

    protected override void OnCreate(Bundle? state)
    {
        var files = FilesDir!.AbsolutePath;
        var game = Path.Combine(files, "game");
        InstallGameFiles(game);
        launches = new GameLauncher(this);
        controllers ??= new AndroidControllers(this);
        HostPlatform.PackageGameRunning = () => GameLauncher.ProcessAlive(this);
        HostPlatform.ShowFiles = () => FilesProvider.Show(this, SharedFiles.Top);
        HostPlatform.ShareReport = Share;
        HostPlatform.DescribeDevice = DescribeDevice;
        CompanionApp.AdapterFactory = () => new GameAdapter(Path.Combine(files, "launcher"), game);
        CompanionApp.LaunchServiceFactory = () => launches;
        CompanionApp.ControllerBackendFactory = () => controllers.Backend;
        CompanionApp.SoundOutputFactory = () => new AndroidUiSoundOutput();
        base.OnCreate(state);
        if (watching) return;
        watching = true;
        // An error nobody expected is written down and said; it does not close the app. Settings are saved all or nothing.
        Avalonia.Threading.Dispatcher.UIThread.UnhandledException += (_, error) =>
        {
            HostPlatform.WriteError(game, error.Exception);
            error.Handled = true;
            Android.Widget.Toast.MakeText(Android.App.Application.Context, "Something went wrong. Game, Problem report has the details.", Android.Widget.ToastLength.Long)?.Show();
        };
        AppDomain.CurrentDomain.UnhandledException += (_, error) => HostPlatform.WriteError(game, error.ExceptionObject as Exception);
    }

    /// <summary>Copies the packaged data files out when this build has not done it yet. None of them has the name of a file the player owns.</summary>
    private void InstallGameFiles(string folder)
    {
        var marker = Path.Combine(folder, HostPlatform.Marker);
        var build = PackageManager!.GetPackageInfo(PackageName!, 0)!.LastUpdateTime.ToString(CultureInfo.InvariantCulture);
        if (File.Exists(marker) && File.ReadAllText(marker) == build) return;
        Directory.CreateDirectory(folder);
        Copy("game", folder);
        File.WriteAllText(marker, build);

        void Copy(string from, string to)
        {
            foreach (var name in Assets!.List(from) ?? Array.Empty<string>())
            {
                var asset = from + "/" + name;
                // Android's packer leaves out names that begin with _, so tools/package_android.py puts a u before them.
                var target = Path.Combine(to, name.StartsWith("u_", StringComparison.Ordinal) ? name[1..] : name);
                if (Assets.List(asset) is { Length: > 0 }) { Directory.CreateDirectory(target); Copy(asset, target); continue; }
                using (var input = Assets.Open(asset))
                using (var output = File.Create(target + ".new")) input.CopyTo(output);
                File.Move(target + ".new", target, overwrite: true);
            }
        }
    }

    private bool Share(string text)
    {
        var send = new Intent(Intent.ActionSend).SetType("text/plain")!.PutExtra(Intent.ExtraSubject, "EarthBound Beginnings port: problem report")!.PutExtra(Intent.ExtraText, text)!;
        try { StartActivity(Intent.CreateChooser(send, "Send the problem report")); return true; }
        catch (ActivityNotFoundException) { return false; }
    }

    private string DescribeDevice()
    {
        var text = new StringBuilder($"{Build.Manufacturer} {Build.Model}, Android {Build.VERSION.Release}, page size {Environment.SystemPageSize}");
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
            foreach (var end in ((ActivityManager)GetSystemService(ActivityService)!).GetHistoricalProcessExitReasons(PackageName, 0, 5))
                text.Append($"\n{DateTimeOffset.FromUnixTimeMilliseconds(end.Timestamp).LocalDateTime:g} {end.ProcessName?.Split(':').ElementAtOrDefault(1) ?? "launcher"} ended: reason {end.Reason}, status {end.Status}, {end.Description}");
        return text.ToString();
    }

    public override bool DispatchKeyEvent(Android.Views.KeyEvent? e) => controllers?.Handle(e) == true || base.DispatchKeyEvent(e);
    public override bool DispatchGenericMotionEvent(Android.Views.MotionEvent? e) => controllers?.Handle(e) == true || base.DispatchGenericMotionEvent(e);
    protected override void OnDestroy() { if (IsFinishing) { controllers?.Dispose(); controllers = null; } base.OnDestroy(); }
    protected override void OnActivityResult(int code, Result result, Intent? data)
    {
        if (launches?.Returned(code) != true) base.OnActivityResult(code, result, data);
    }
}

/// <summary>Starts the edition's activity (java/GameActivity.java, java/ReduxActivity.java) with the command line and the game folder.</summary>
internal sealed class GameLauncher(Activity owner) : IGameLaunchService
{
    /// <summary>The game processes, as AndroidManifest.xml names them.</summary>
    private static readonly string[] Processes = { ":game", ":redux" };
    private const int RequestCode = 17494;
    private TaskCompletionSource? pending;
    private DateTime started;
    private string folder = "";

    public static bool ProcessAlive(Context context) => ((ActivityManager)context.GetSystemService(Context.ActivityService)!).RunningAppProcesses
        ?.Any(process => Processes.Any(name => process.ProcessName == context.PackageName + name)) == true;

    public Task RunAsync(LaunchPlan plan, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (pending is not null) throw new InvalidOperationException("The game is already running.");
        var activity = plan.Executable == HostPlatform.Route(Edition.Ebbr) ? "GameActivity" : plan.Executable == HostPlatform.Route(Edition.Redux) ? "ReduxActivity"
            : throw new InvalidOperationException("This app has no such edition.");
        var intent = new Intent();
        intent.SetClassName(owner, "org.earthboundbeginnings.port." + activity);
        intent.PutExtra("companion.arguments", plan.Arguments.ToArray());
        intent.PutExtra("companion.sessionDirectory", plan.WorkingDirectory);
        var run = pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        started = DateTime.UtcNow;
        folder = plan.WorkingDirectory;
        try { owner.StartActivityForResult(intent, RequestCode); }
        catch { pending = null; throw; }
        return run.Task;
    }

    public bool Returned(int code)
    {
        if (code != RequestCode) return false;
        var run = pending;
        pending = null;
        if (HostPlatform.WhyNotStarted(folder, started) is { } why) run?.TrySetException(new IOException(why));
        else run?.TrySetResult();
        return true;
    }
}

[Application]
public sealed class LauncherApplication(nint reference, Android.Runtime.JniHandleOwnership ownership) : AvaloniaAndroidApplication<CompanionApp>(reference, ownership)
{
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder) => base.CustomizeAppBuilder(builder).WithInterFont();
}
