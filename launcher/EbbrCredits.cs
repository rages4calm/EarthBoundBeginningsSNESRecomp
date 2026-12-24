using Companion.Launcher.Core;

/// <summary>
/// The Credits page. Names, spelling and order are the EBBR team's own, from the credits, soundtrack, FAQ and disclaimer
/// pages of their site (read 2026-12-23). Check them again whenever EBBR releases a new version.
/// </summary>
public static class EbbrCredits
{
    public static readonly Uri Site = new("https://ebbr.neocities.org/");
    public static readonly Uri CreditsPage = new("https://ebbr.neocities.org/credits");

    private static readonly (string, string)[] Soundtrack =
    {
        ("Mother Earth", "livvy94"),
        ("Home", "Snyderman/BlueStone"),
        ("Poltergeist", "Snyderman/BlueStone/livvy94/Pinci"),
        ("Underground", "Pinci/livvy94"),
        ("Dangerous Foe", "livvy94"),
        ("Pollyanna", "livvy94/MaryStrawberry"),
        ("Flippant Foe", "livvy94"),
        ("A Ghastly Site", "Snyderman/livvy94"),
        ("A Bad Dream", "livvy94"),
        ("Alien Investigation", "livvy94"),
        ("Magicant", "BlueStone/livvy94"),
        ("Pink Robes", "Pinci"),
        ("Wisdom of the World", "Pinci"),
        ("Crystal Caverns (Unused)", "Pinci"),
        ("Bein' Friends", "livvy94"),
        ("Twinkle Elementary School", "livvy94"),
        ("Factory", "livvy94"),
        ("Paradise Line", "Snyderman/livvy94"),
        ("Reindeer", "livvy94"),
        ("Snowman", "Pinci"),
        ("Eternal Frost (Ana's Sanctuary)", "smh arr. livvy94"),
        ("Spookane", "SupremeKirb/livvy94"),
        ("Yucca Desert", "Pinci"),
        ("Airplane Ride", "livvy94"),
        ("Roving Tank", "Pinci/livvy94"),
        ("Monkey Cave", "Snyderman"),
        ("Swamp", "MaryStrawberry arr. livvy94"),
        ("Junto a Ti ~ The City of Ellay", "MaryStrawberry arr. livvy94"),
        ("Live House", "Pinci"),
        ("All That I Needed (Was You)", "livvy94"),
        ("Who Is That? (Ambience)", "SupremeKirb"),
        ("Mt. Itoi", "Snyderman/BlueStone"),
        ("Underwater Lab", "livvy94"),
        ("Water Rushes In (Ambience)", "livvy94"),
        ("Fallin' Love", "livvy94"),
        ("Teddy Is Injured", "livvy94"),
        ("Gravestone", "livvy94"),
        ("The Ocarina", "livvy94"),
        ("Wisdom of the World (Complete)", "livvy94"),
        ("Eight Melodies (All The Children Sing)", "livvy94"),
        ("Queen Mary Remembers", "livvy94"),
        ("Captured Humans", "livvy94"),
        ("Confronting Giygas", "livvy94"),
        ("Giygas Attacks", "livvy94"),
        ("The Mothership Blasts Off", "gabbls_"),
        ("Epilogue After Epilogue", "livvy94"),
        ("Staff Credits", "livvy94"),
        ("Eight Melodies (Post-Credits)", "livvy94"),
        ("Melody 1 - Music Box", "Pinci"),
        ("Melody 2 - Canary", "Pinci"),
        ("Melody 3 - Monkey", "Pinci"),
        ("Melody 4 - Piano", "livvy94"),
        ("Melody 5 - Cactus", "Pinci"),
        ("Melody 6 - Dragon", "Pinci"),
        ("Melody 7 - EVE", "Pinci"),
        ("Melody 8 - Tombstone", "Pinci"),
        ("Programmer's Meditation (Debug Room)", "livvy94")
    };

    public static GameCredits Page { get; } = new(
        "This game is the EBBR team's work, and all credit for it goes to them. The names below are the ones on their website. " +
        "EarthBound Beginnings Redux is ShadowOne333's version of it.\n\n" +
        "This PC port is unofficial, for both editions. The EBBR team did not make, approve or endorse it, and is not responsible for it. " +
        "Being named here does not mean that anyone supports it. " +
        "It was made with AI assistance and static recompilation. Widescreen, shaders, fast-forward and rewind are the port's own additions, not the EBBR team's. " +
        "Report problems to this port, never to the EBBR team or ShadowOne333.",
        new CreditLink[] { new("EBBR website: ebbr.neocities.org", Site), new("Credits on their website", CreditsPage) },
        new[]
        {
            CreditGroup.Of("Graphics", "Tricimir", "CoolMike", "BigSharkZ", "Gabbi", "Akogiri", "dart_nova", "AvatarNeo", "Zeta_Null",
                "ShadowOne333", "djont", "chalkmuncher", "stickychannel92", "H.S"),
            CreditGroup.Of("Maps", "Tricimir", "Gabbi", "CoolMike", "dweise1998", "food_eater", "ShadowOne333", "H.S"),
            CreditGroup.Of("Translation", "livvy94", "Gabbi", "Khaj", "SupremeKirb") with
                { Note = "Based on the work of Phil Sandhop, Marcus Lindblom, and Clyde \"Tomato\" Mandelin, with touchups by..." },
            CreditGroup.Of("Programmers", "Gabbi", "SupremeKirb", "Tricimir", "Catador", "Vittorio", "cooprocks123e", "JTolmar", "PhoenixBound",
                "ShadowOne333", "livvy94", "D-Man", "thekirby1", "Herringway", "H.S"),
            CreditGroup.Of("Music & Sound", "livvy94", "Pinci", "MaryStrawberry", "SupremeKirb", "Gabbi", "ShadowOne333", "BlueStone", "Snyderman"),
            CreditGroup.Of("Box Art & Logo", "BigSharkZ", "MP64"),
            CreditGroup.Of("Player's Guide Layout & Design", "The_Void", "Khaj", "GentleGhost", "sooty", "Tricimir", "Ne0n", "SupremeKirb", "kenisu3000"),
            CreditGroup.WithRoles("Special Thanks",
                ("SupremeKirb", "EarthBound Map Editor"), ("Catador & cooprocks123e", "png2fts"), ("Vittorio", "Battle Background Preview Tool"),
                ("Herringway", "ebsrc"), ("Goplat", "EarthBound Music Editor"), ("mrtenda & the PK Hack community", "CoilSnake"),
                ("MonkeyNess", "for helping us commission the box art"), ("OhmShironeko", "inspiration for PK Freeze Ω"),
                ("PixelSprite", "inspiration for PK Beam")),
            CreditGroup.WithRoles("Project directors", ("Gabbi", "current director"), ("H.S", "before Gabbi"), ("Tomato", "before H.S")),
            CreditGroup.Of("EarthBound Beginnings Redux", "ShadowOne333"),
            CreditGroup.WithRoles("Soundtrack arrangements", Soundtrack) with
                { Note = "\"A tribute to the timeless work of Keiichi Suzuki and Hirokazu Tanaka\". Each song, and who arranged it:" },
            CreditGroup.WithRoles("Copyright",
                ("SHIGESATO ITOI/HOBONICHI and Nintendo", "EarthBound/MOTHER games and scenario"),
                ("HAL Laboratory, Inc. and Nintendo", "EarthBound/MOTHER music")) with
                { Note = "Neither the EBBR team nor this port represents Nintendo, SHIGESATO ITOI/HOBONICHI or HAL Laboratory in any way." },
        },
        "Dedicated to H.S\nWelcome back!");
}
