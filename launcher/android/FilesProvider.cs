using Android;
using Android.App;
using Android.Content;
using Android.Database;
using Android.OS;
using Android.Provider;
using Android.Webkit;

namespace EbbrPort.Launcher;

/// <summary>The player's saves and their backups as a place in Android's own Files app, beside its downloads.
/// What may be seen and done is decided in SharedFiles.cs. Built after Triforge's FilesProvider by Lejiww (MIT, THIRD-PARTY.md).</summary>
[ContentProvider(new[] { Authority }, Exported = true, GrantUriPermissions = true, Permission = Manifest.Permission.ManageDocuments)]
[IntentFilter(new[] { "android.content.action.DOCUMENTS_PROVIDER" })]
public sealed class FilesProvider : DocumentsProvider
{
    public const string Authority = "org.earthboundbeginnings.port.files";

    private static readonly string[] RootColumns =
    {
        DocumentsContract.Root.ColumnRootId, DocumentsContract.Root.ColumnFlags, DocumentsContract.Root.ColumnIcon,
        DocumentsContract.Root.ColumnTitle, DocumentsContract.Root.ColumnDocumentId,
    };
    private static readonly string[] Columns =
    {
        DocumentsContract.Document.ColumnDocumentId, DocumentsContract.Document.ColumnMimeType, DocumentsContract.Document.ColumnDisplayName,
        DocumentsContract.Document.ColumnLastModified, DocumentsContract.Document.ColumnFlags, DocumentsContract.Document.ColumnSize,
    };

    private SharedFiles? files;
    private SharedFiles Files => files ??= new(Path.Combine(Context!.FilesDir!.AbsolutePath, "game"),
        Path.Combine(Context.FilesDir.AbsolutePath, "launcher", GameAdapter.GameId), Playing);

    private bool Playing() => GameLauncher.ProcessAlive(Context!);

    public override bool OnCreate() => true;

    /// <summary>Opens the Files app on one of the folders, also where the device hides that app.</summary>
    public static bool Show(Context from, string id)
    {
        var folder = DocumentsContract.BuildDocumentUri(Authority, id);
        try
        {
            from.StartActivity(new Intent(Intent.ActionView).SetDataAndType(folder, DocumentsContract.Document.MimeTypeDir)!
                .AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission | ActivityFlags.NewTask | ActivityFlags.ClearTask));
            return true;
        }
        catch (Exception error) when (error is ActivityNotFoundException or Java.Lang.SecurityException) { return false; }
    }

    /// <summary>Android passes only this kind of error on to the app that asked.</summary>
    private static T Try<T>(Func<T> work)
    {
        try { return work(); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { throw new Java.IO.FileNotFoundException(error.Message); }
    }

    public override ICursor QueryRoots(string[]? projection)
    {
        var table = new MatrixCursor(projection ?? RootColumns);
        table.NewRow()!.Add(DocumentsContract.Root.ColumnRootId, SharedFiles.Top)!
            .Add(DocumentsContract.Root.ColumnFlags, (int)(DocumentRootFlags.LocalOnly | DocumentRootFlags.SupportsCreate | DocumentRootFlags.SupportsIsChild))!
            .Add(DocumentsContract.Root.ColumnIcon, Resource.Mipmap.icon)!
            .Add(DocumentsContract.Root.ColumnTitle, "EarthBound Beginnings port")!
            .Add(DocumentsContract.Root.ColumnDocumentId, SharedFiles.Top);
        return table;
    }

    private static void Row(MatrixCursor table, SharedFiles.Entry entry)
    {
        DocumentContractFlags flags = 0;
        if (!entry.ReadOnly && entry.Id != SharedFiles.Top)
        {
            flags |= entry.Folder ? DocumentContractFlags.DirSupportsCreate : DocumentContractFlags.SupportsWrite;
            if (!entry.Fixed) flags |= DocumentContractFlags.SupportsDelete | DocumentContractFlags.SupportsRename;
        }
        var row = table.NewRow()!.Add(DocumentsContract.Document.ColumnDocumentId, entry.Id)!
            .Add(DocumentsContract.Document.ColumnMimeType, Kind(entry))!
            .Add(DocumentsContract.Document.ColumnDisplayName, entry.Name)!
            .Add(DocumentsContract.Document.ColumnLastModified, new DateTimeOffset(entry.Changed, TimeSpan.Zero).ToUnixTimeMilliseconds())!
            .Add(DocumentsContract.Document.ColumnFlags, (int)flags)!;
        if (!entry.Folder) row.Add(DocumentsContract.Document.ColumnSize, entry.Size);
    }

    private static string Kind(SharedFiles.Entry entry) => entry.Folder ? DocumentsContract.Document.MimeTypeDir
        : MimeTypeMap.Singleton!.GetMimeTypeFromExtension(Path.GetExtension(entry.Name).TrimStart('.').ToLowerInvariant()) ?? "application/octet-stream";

    public override ICursor QueryDocument(string? documentId, string[]? projection)
    {
        var table = new MatrixCursor(projection ?? Columns);
        Row(table, Try(() => Files.Get(documentId)));
        return table;
    }

    public override ICursor QueryChildDocuments(string? parentDocumentId, string[]? projection, string? sortOrder)
    {
        var table = new MatrixCursor(projection ?? Columns);
        foreach (var entry in Try(() => Files.List(parentDocumentId))) Row(table, entry);
        table.SetNotificationUri(Context!.ContentResolver, DocumentsContract.BuildChildDocumentsUri(Authority, parentDocumentId));
        return table;
    }

    public override string GetDocumentType(string? documentId) => Try(() => Kind(Files.Get(documentId)));
    public override bool IsChildDocument(string? parentDocumentId, string? documentId) => SharedFiles.Inside(parentDocumentId, documentId);
    public override DocumentsContract.Path FindDocumentPath(string? parentDocumentId, string? childDocumentId) =>
        new(parentDocumentId is null ? SharedFiles.Top : null, Try(() => SharedFiles.Way(parentDocumentId, childDocumentId ?? "")).ToList());

    public override ParcelFileDescriptor OpenDocument(string? documentId, string? mode, CancellationSignal? signal) =>
        ParcelFileDescriptor.Open(new Java.IO.File(Try(() => Files.Open(documentId, write: mode != "r"))), ParcelFileDescriptor.ParseMode(mode))!;

    public override string CreateDocument(string? parentDocumentId, string? mimeType, string? displayName)
    {
        var id = Try(() => Files.Create(parentDocumentId, displayName, mimeType == DocumentsContract.Document.MimeTypeDir));
        Changed(parentDocumentId!);
        return id;
    }

    public override void DeleteDocument(string? documentId)
    {
        Try(() => { Files.Delete(documentId); return true; });
        RevokeDocumentPermission(documentId);
        Changed(SharedFiles.Parent(documentId!));
    }

    public override string RenameDocument(string? documentId, string? displayName)
    {
        var id = Try(() => Files.Rename(documentId, displayName));
        Changed(SharedFiles.Parent(id));
        return id;
    }

    private void Changed(string folder) => Context!.ContentResolver!.NotifyChange(DocumentsContract.BuildChildDocumentsUri(Authority, folder)!, null);
}
