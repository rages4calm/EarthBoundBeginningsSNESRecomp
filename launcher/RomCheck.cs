using Companion.Launcher.Core;

/// <summary>
/// The one game this port plays: EarthBound (USA) patched with EBBR 1.2. The numbers mirror rom_identity.txt. Only the
/// player's own file is read; nothing is copied, changed or stored.
/// </summary>
public static class RomCheck
{
    public const string Sha256 = "e878b83e9b00b51f8da6d038a5cbaf31cb9dccff5e11f0a7014048f4511f582c";
    public const string UnpatchedSha256 = "a8fe2226728002786d68c27ddddf0b90a894db52e4dfe268fdf72a68cae5f02e";
    public const long Size = 4194304;
    private const string HowTo = "EBBR's site can patch your own EarthBound (USA) ROM in the browser; then choose the file it gives you.";

    public enum Kind { Missing, Ebbr12, Unpatched, Other, Unreadable }
    public sealed record Result(Kind Kind, string Message);

    private static readonly object Gate = new();
    private static (string Key, Result Value)? cache;

    /// <summary>Checks a file. The answer is remembered until the file's path, size or time changes.</summary>
    public static Result Check(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || !File.Exists(path))
            return new(Kind.Missing, "Choose your patched game file (EBBR 1.2) to begin. " + HowTo);
        try
        {
            var info = new FileInfo(path);
            var key = info.FullName + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
            lock (Gate) if (cache is { } hit && hit.Key == key) return hit.Value;
            var result = Judge(path, info);
            lock (Gate) cache = (key, result);
            return result;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return new(Kind.Unreadable, "Cannot read this file: " + error.Message);
        }
    }

    private static Result Judge(string path, FileInfo info)
    {
        if (info.Extension.Equals(".bps", StringComparison.OrdinalIgnoreCase))
            return new(Kind.Other, "This is the patch, not the patched game. " + HowTo);
        if (info.Length is not (Size or Size + 512 or 3145728 or 3145728 + 512))
            return new(Kind.Other, "This is not the EarthBound Beginnings remake 1.2: that file is 4,194,304 bytes and this one is " + info.Length.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + ".");
        // A 512-byte copier header is skipped, as the game does.
        var sha = RomIdentity.Compute(path, CopierHeaderRule.Snes512).Sha256;
        if (sha == Sha256) return new(Kind.Ebbr12, "EBBR 1.2 verified. Ready to play.");
        if (sha == UnpatchedSha256) return new(Kind.Unpatched, "This is EarthBound (USA) without the EBBR patch. " + HowTo);
        return new(Kind.Other, "This is not EBBR 1.2. It may be another version of the remake, another region's ROM, or a ROM with a different patch. This port plays version 1.2 only.");
    }
}
