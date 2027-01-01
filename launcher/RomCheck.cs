using System.Globalization;
using Companion.Launcher.Core;

/// <summary>
/// Says which game a file is, and what to do when it is not the one the chosen edition plays. Only the player's own file
/// is read and never changed. Only when it is EBBR 1.2 in another order does the launcher keep a copy of its own (<see cref="Playable"/>).
/// </summary>
public static class RomCheck
{
    public const string UnpatchedSha256 = "a8fe2226728002786d68c27ddddf0b90a894db52e4dfe268fdf72a68cae5f02e";
    public const long UnpatchedSize = 3145728;

    public enum Kind { Missing, Ready, OtherEdition, Unpatched, Patch, Other, Unreadable }
    /// <param name="Summary">Which file this is and what to choose. The Play page has room for two lines, so at most 115 characters.</param>
    /// <param name="Detail">How to get the right one, for the Game page.</param>
    public sealed record Result(Kind Kind, string Summary, string Detail);

    private enum What { Edition, Rearranged, ChangedEbbr, Older, Unpatched, Unknown, WrongSize }
    private sealed record Found(What What, Edition? Edition, bool Header, long Length);

    private static readonly object Gate = new();
    private static readonly Dictionary<string, Found> Known = new(StringComparer.OrdinalIgnoreCase);

    public static Result Check(string path, Edition edition)
    {
        var choose = $"Choose your own EarthBound (USA) with the {edition.Name} patch applied.";
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || !File.Exists(path)) return new(Kind.Missing, choose, edition.HowTo);
        if (Path.GetExtension(path).ToLowerInvariant() is ".bps" or ".ips")
            return new(Kind.Patch, "This is a patch, not the patched game. " + choose, edition.HowTo);
        Found found;
        try { found = Identify(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return new(Kind.Unreadable, "This file cannot be read. " + choose, error.Message);
        }
        return found switch
        {
            { What: What.Edition } when found.Edition == edition => new(Kind.Ready, $"{edition.Name} verified. Ready to play.",
                found.Header ? "The file has an extra 512-byte header, which the game skips." : ""),
            { What: What.Rearranged } when found.Edition == edition => new(Kind.Ready, $"{edition.Name} verified. Ready to play.",
                "Your patch has the game's data in another order than the one this port was made from. Play puts a copy in the right order. Your file stays as it is."),
            { What: What.ChangedEbbr } when edition == Edition.Ebbr => new(Kind.Other, "This is a newer EBBR than this version of the port knows. Look for an update of the port.",
                "The EBBR team changed the game itself in this one. A file made with an earlier EBBR 1.2 patch works, and so does Redux."),
            { What: What.Older } when found.Edition == edition => new(Kind.Other, $"This is an older {edition.Name}. Apply the newest patch to your EarthBound (USA), then choose that file.",
                "This version of the port plays the newest one. Your saves carry over; save states made with the older one do not. " + edition.HowTo),
            { What: What.Edition or What.Older or What.Rearranged } => new(Kind.OtherEdition, $"This file is {found.Edition!.Name}, not {edition.Name}. Choose the {edition.Name} file, or pick {found.Edition.Name} {HostPlatform.Top}.", edition.HowTo),
            { What: What.Unpatched, Header: true } => new(Kind.Unpatched, "This is EarthBound (USA) with no patch, and with an extra 512-byte header.",
                "The patch needs a copy without the header, so remove that first. " + edition.HowTo),
            { What: What.Unpatched } => new(Kind.Unpatched, $"This is EarthBound (USA) with no patch. Choose the copy with the {edition.Name} patch applied.", edition.HowTo),
            { What: What.WrongSize } => new(Kind.Other, $"This is not {edition.Name}. {choose}",
                $"The right file is {Number(edition.Size)} bytes and this one is {Number(found.Length)}. {edition.HowTo}"),
            _ => new(Kind.Other, $"This is not {edition.Name}. {choose}", "It may be another version, another region's ROM, or a ROM with a different patch."
                + (found.Header ? " It also has an extra 512-byte header." : "") + $" {edition.HowTo}"),
        };
    }

    /// <summary>The answer is remembered until the file's path, size or time changes.</summary>
    private static Found Identify(string path)
    {
        var info = new FileInfo(path);
        var key = info.FullName + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks;
        lock (Gate) if (Known.TryGetValue(key, out var hit)) return hit;
        var header = info.Length % 0x2000 == 512;
        var size = info.Length - (header ? 512 : 0);
        Found found;
        if (size != UnpatchedSize && Edition.All.All(edition => edition.Size != size)) found = new(What.WrongSize, null, header, info.Length);
        else
        {
            var sha = RomIdentity.Compute(path, CopierHeaderRule.Snes512).Sha256;   // without the header, as the game does
            var edition = Edition.All.FirstOrDefault(edition => edition.Sha256 == sha);
            var older = Edition.All.FirstOrDefault(edition => edition.Older.Contains(sha));
            if (edition is null && older is null && size == Edition.Ebbr.Size)
            {
                var (rom, resembles) = EbbrLayout.Restore(File.ReadAllBytes(path).AsSpan(header ? 512 : 0));
                found = rom is not null ? new(What.Rearranged, Edition.Ebbr, header, info.Length) : new(resembles ? What.ChangedEbbr : What.Unknown, null, header, info.Length);
            }
            else found = older is not null ? new(What.Older, older, header, info.Length) : new(edition is not null ? What.Edition : sha == UnpatchedSha256 ? What.Unpatched : What.Unknown, edition, header, info.Length);
        }
        lock (Gate) Known[key] = found;
        return found;
    }

    /// <summary>
    /// The file the game can be started with: the player's own, or, when that is EBBR 1.2 in another order, a copy in the
    /// right one in the launcher's own folder. Made once and checked each time.
    /// </summary>
    public static string Playable(string path, string folder)
    {
        if (Identify(path).What != What.Rearranged) return path;
        var copy = Path.Combine(folder, "ebbr-1.2-in-order.sfc");
        if (File.Exists(copy) && Identify(copy).What == What.Edition) return copy;
        var data = File.ReadAllBytes(path);
        var rom = EbbrLayout.Restore(data.AsSpan(data.Length % 0x2000 == 512 ? 512 : 0)).Rom ?? throw new InvalidDataException("The file changed while it was read.");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(copy + ".new", rom);
        File.Move(copy + ".new", copy, true);
        return copy;
    }

    private static string Number(long value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
