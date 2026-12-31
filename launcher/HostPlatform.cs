using System.Diagnostics;

/// <summary>What differs between the systems this one adapter serves: Windows (Program.cs), Linux (desktop/Program.cs) and
/// Android (android/MainActivity.cs, HostPlatform.Mobile.cs).</summary>
public static partial class HostPlatform
{
    /// <summary>A program's file name on this system.</summary>
    public static string Program(string name) => OperatingSystem.IsWindows() ? name + ".exe" : name;

    /// <summary>Set by each host: asks the player something, with OK and Cancel. It gets the tool's owner, a title and the question.</summary>
    public static Func<object?, string, string, Task<bool>> Ask { get; set; } = (_, _, _) => Task.FromResult(false);

    /// <summary>Linux: whether any process runs the program at this path (one of another user's cannot be read and is not ours).</summary>
    public static bool RunsOnLinux(string program)
    {
        foreach (var process in Process.GetProcesses())
            using (process)
            {
                // The second form: the file was replaced while the program runs.
                try { if (new FileInfo($"/proc/{process.Id}/exe").LinkTarget is { } running && (running == program || running == program + " (deleted)")) return true; }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
            }
        return false;
    }
}
