/// <summary>
/// What Android's own Files app may see of the app's private storage (FilesProvider.cs asks here): the folders a
/// player has a reason to open, and nothing else. The settings and the ROM stay hidden.
/// A document's id is its folder's id and the path in it: "saves/save.srm". <see cref="Top"/> is the list of folders.
/// </summary>
public sealed class SharedFiles(string game, string backups, Func<bool> playing)
{
    public const string Top = "top";
    public sealed record Entry(string Id, string Name, bool Folder, bool Fixed, bool ReadOnly, long Size, DateTime Changed);
    private sealed record Place(string Id, string Name, string Path);

    private readonly Place[] places =
    {
        new("saves", "Saves, EBBR 1.2", Path.GetFullPath(Path.Combine(game, Edition.Ebbr.SaveFolder))),
        new("saves-redux", "Saves, Mother Remake Redux", Path.GetFullPath(Path.Combine(game, Edition.Redux.SaveFolder))),
        new("backups", "Save backups, EBBR 1.2", Path.GetFullPath(Path.Combine(backups, Edition.Ebbr.BackupFolder))),
        new("backups-redux", "Save backups, Mother Remake Redux", Path.GetFullPath(Path.Combine(backups, Edition.Redux.BackupFolder))),
        new("logs", "Logs", Path.GetFullPath(Path.Combine(game, "logs"))),
    };

    private (Place Place, string Path) Find(string? id)
    {
        var parts = (id ?? "").Split('/');
        var place = places.FirstOrDefault(place => place.Id == parts[0]);
        // Another app can be given one folder and ask for anything "in" it, so a name that leads elsewhere is refused.
        if (place is null || parts.Any(part => part is "" or "." or ".." || part.Contains('\\') || part.Contains('\0'))) throw new FileNotFoundException("There is no such file: " + id);
        return (place, Path.Combine(parts.Skip(1).Prepend(place.Path).ToArray()));
    }

    /// <summary>The game writes its save when it closes, over whatever was put there meanwhile.</summary>
    private bool Locked(Place place) => place.Id.StartsWith("saves", StringComparison.Ordinal) && playing();

    private void MustBeFree(Place place) { if (Locked(place)) throw new IOException("Close the game first. It would write its own save over this one."); }

    public Entry Get(string? id)
    {
        if (id == Top) return new(Top, "EarthBound Beginnings port", true, true, false, 0, DateTime.UtcNow);
        var (place, path) = Find(id);
        var root = path == place.Path;
        if (root) Directory.CreateDirectory(path);
        var folder = Directory.Exists(path);
        if (!folder && !File.Exists(path)) throw new FileNotFoundException("There is no such file: " + id);
        return new(id!, root ? place.Name : Path.GetFileName(path), folder, root, Locked(place), folder ? 0 : new FileInfo(path).Length, File.GetLastWriteTimeUtc(path));
    }

    public IReadOnlyList<Entry> List(string? id)
    {
        if (id == Top) return places.Select(place => Get(place.Id)).ToList();
        if (!Get(id).Folder) throw new FileNotFoundException("That is not a folder: " + id);
        var found = new List<Entry>();
        foreach (var path in Directory.EnumerateFileSystemEntries(Find(id).Path).OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
            try { found.Add(Get(id + "/" + Path.GetFileName(path))); }
            catch (FileNotFoundException) { }        // gone since: the game replaces its files
        return found;
    }

    /// <summary>The file itself, to read it or to write it.</summary>
    public string Open(string? id, bool write)
    {
        if (Get(id).Folder) throw new FileNotFoundException("That is a folder: " + id);
        var (place, path) = Find(id);
        if (write) MustBeFree(place);
        return path;
    }

    /// <summary>A new empty file or folder. A name that is taken gets a number, so nothing is ever replaced by accident.</summary>
    public string Create(string? parent, string? name, bool folder)
    {
        if (parent == Top || !Get(parent).Folder) throw new FileNotFoundException("Nothing can be put there. Open one of the folders first.");
        var (place, directory) = Find(parent);
        MustBeFree(place);
        var clean = Clean(name);
        var free = clean;
        for (var n = 2; Path.Exists(Path.Combine(directory, free)); n++) free = $"{Path.GetFileNameWithoutExtension(clean)} ({n}){Path.GetExtension(clean)}";
        var path = Path.Combine(directory, free);
        if (folder) Directory.CreateDirectory(path);
        else using (new FileStream(path, FileMode.CreateNew)) { }
        return parent + "/" + free;
    }

    public void Delete(string? id)
    {
        var path = Changeable(id);
        if (Directory.Exists(path)) Directory.Delete(path, recursive: true); else File.Delete(path);
    }

    public string Rename(string? id, string? name)
    {
        var path = Changeable(id);
        var clean = Clean(name);
        var target = Path.Combine(Path.GetDirectoryName(path)!, clean);
        if (Path.Exists(target)) throw new IOException("There is a file with that name already.");
        if (Directory.Exists(path)) Directory.Move(path, target); else File.Move(path, target);
        return Parent(id!) + "/" + clean;
    }

    public static string Parent(string id) => id.LastIndexOf('/') is > 0 and var end ? id[..end] : Top;

    public static bool Inside(string? parent, string? id) => parent == Top || id is not null && id.StartsWith(parent + "/", StringComparison.Ordinal);

    /// <summary>The folders down to that one, the first being <paramref name="from"/>.</summary>
    public static IReadOnlyList<string> Way(string? from, string id)
    {
        var start = from ?? Top;
        if (id != start && !Inside(start, id)) throw new FileNotFoundException("There is no such file: " + id);
        var way = new List<string>();
        for (var at = id; at != start; at = Parent(at)) way.Insert(0, at);
        way.Insert(0, start);
        return way;
    }

    private string Changeable(string? id)
    {
        if (Get(id).Fixed) throw new IOException("This folder stays.");
        var (place, path) = Find(id);
        MustBeFree(place);
        return path;
    }

    private static string Clean(string? name)
    {
        var clean = (name ?? "").Replace('/', '_').Replace('\\', '_').Replace("\0", "").Trim();
        return clean is "" or "." or ".." ? "file" : clean;
    }
}
