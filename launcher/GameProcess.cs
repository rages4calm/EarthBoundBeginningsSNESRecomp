using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

/// <summary>
/// Whether either edition in this folder is running. They share config.ini, and a game rewrites it itself, so the launcher
/// does not write it while it plays. Each candidate's image path is read with the least access Windows offers;
/// a process that cannot be opened at all counts as running, to stay safe.
/// </summary>
public static class GameProcess
{
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageNameW(IntPtr process, int flags, StringBuilder name, ref int size);
    [DllImport("kernel32.dll")] private static extern bool GetExitCodeProcess(IntPtr process, out uint code);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

    public static bool IsRunning(string gameFolder) =>
        HostPlatform.Mobile ? HostPlatform.PackageGameRunning?.Invoke() == true : Edition.All.Any(edition => IsRunning(gameFolder, edition.ExeName));

    private static bool IsRunning(string gameFolder, string exeName)
    {
        if (string.IsNullOrEmpty(gameFolder)) return false;
        var expected = Path.GetFullPath(Path.Combine(gameFolder, exeName));
        if (!OperatingSystem.IsWindows()) return OperatingSystem.IsLinux() && HostPlatform.RunsOnLinux(expected);
        foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exeName)))
            using (process)
            {
                var handle = OpenProcess(0x1000, false, process.Id);   // PROCESS_QUERY_LIMITED_INFORMATION
                if (handle == IntPtr.Zero)
                {
                    if (Marshal.GetLastWin32Error() == 87) continue;    // already gone
                    return true;
                }
                try
                {
                    var name = new StringBuilder(32768);
                    var size = name.Capacity;
                    if (QueryFullProcessImageNameW(handle, 0, name, ref size))
                    {
                        if (string.Equals(Path.GetFullPath(name.ToString()), expected, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                    else if (!(GetExitCodeProcess(handle, out var code) && code != 259)) return true;   // still active and unreadable
                }
                finally { CloseHandle(handle); }
            }
        return false;
    }
}
