using Companion.Launcher.Core;

/// <summary>
/// One of the two games in the folder: its program, its own saves and the ROM file it plays. The numbers mirror
/// rom_identity.txt and rom_identity_redux.txt. To the shared launcher an edition is a profile, chosen at the top right.
/// </summary>
/// <param name="Name">Short name for messages.</param>
/// <param name="RomCache">Where the game itself remembers the ROM it last played.</param>
/// <param name="Older">Checksums of earlier versions of the patched game, to tell the player to patch again.</param>
/// <param name="HowTo">What to do to get the right file.</param>
public sealed record Edition(ProfileDescriptor Profile, string Name, string ExeName, string RomCache, string SaveFolder, string BackupFolder,
    string Sha256, long Size, string[] Older, string HowTo)
{
    /// <summary>The IDs name the folder with the player's saved choices. Never change them.</summary>
    public static readonly Edition Ebbr = new(new("original", "EarthBound Beginnings (EBBR) 1.2", "ebbr-1.2"), "EBBR 1.2",
        HostPlatform.Program("EarthBoundBeginningsSNESRecomp"), "rom.cfg", "saves", "save-backups",
        "e878b83e9b00b51f8da6d038a5cbaf31cb9dccff5e11f0a7014048f4511f582c", 4194304, [],
        "EBBR's site can patch your own EarthBound (USA) ROM in the browser. Then choose the file it gives you.");

    public static readonly Edition Redux = new(new("redux", "EarthBound Beginnings Redux", "redux"), "Redux",
        HostPlatform.Program("EarthBoundBeginningsReduxSNESRecomp"), "rom-redux.cfg", "saves-redux", "save-backups-redux",
        "4f01361224d789af30db5359cd93620253cb8b60a5e3f544b7dd4f4d04980079", 6291456,
        ["94ed848ef9427e90e841ec088feaed36854f15fe6e9c04394bd154c3105184f9", "5e1397fac0ddce06cc3b90c328c7d74aa6042d016aaf99f7d005468aeb5792a9"],
        "Apply ShadowOne333's newest Redux patch to your own EarthBound (USA) ROM. Then choose the new file.");

    public static readonly IReadOnlyList<Edition> All = new[] { Ebbr, Redux };

    public static Edition Of(ProfileDescriptor profile) => All.First(edition => edition.Profile.Id == profile.Id);
    public Edition Other => this == Ebbr ? Redux : Ebbr;
    public bool IsIn(string folder) => File.Exists(Path.Combine(folder, HostPlatform.Mobile ? HostPlatform.Marker : ExeName));
}
