# Other people's work in the download

**The game is the EBBR team's,** and the Redux version of it is ShadowOne333's. The port's programs are built from EBBR 1.2,
from Redux and from Nintendo's EarthBound, which both are made from. None of the licences below cover the game. Thank you to the EBBR team: [their site](https://ebbr.neocities.org),
[their credits](https://ebbr.neocities.org/credits). Thank you to ShadowOne333.

The full texts are in the `licenses` folder.

| Part | Used for | Licence |
|---|---|---|
| [snesrecomp](https://github.com/RetroPortingToolKit/snesrecomp) by mstan and contributors ([fork](https://github.com/rages4calm/snesrecomp)) | the framework the port is built on | PolyForm Noncommercial 1.0.0 |
| snesrev's [zelda3](https://github.com/snesrev/zelda3) and [smw](https://github.com/snesrev/smw), and LakeSnes by elzo_d | SNES hardware in the framework | MIT |
| [ares](https://github.com/ares-emulator/ares) | coprocessor code in the framework (this game has none) | ISC |
| Recomp shared cores | sound, input, saves and picture in the framework | MIT; one file PolyForm Noncommercial 1.0.0 |
| PSXRecomp screen colour models | part of the framework; not used by this port | MIT or Apache 2.0; PolyForm Noncommercial 1.0.0 |
| [SDL3](https://github.com/libsdl-org/SDL) | window, controllers and sound; also `SDL3.dll` (Linux: `libSDL3.so.0`) for the launcher | zlib |
| [rcheevos](https://github.com/RetroAchievements/rcheevos) | part of the framework; not used by this port | MIT |
| [zlib](https://zlib.net) | compression | zlib |
| [stb_image](https://github.com/nothings/stb) | reading pictures | public domain or MIT |
| [llvm-mingw](https://github.com/mstorsjo/llvm-mingw) | compiler runtime, Windows only | Apache 2.0 with LLVM exception, MIT, Zope and others |
| Companion Launcher | the launcher | MIT |
| Screen shaders in `assets/shaders`: xBRZ and HQ2x to HQ4x, unchanged from [glsl-shaders](https://github.com/libretro/glsl-shaders) | optional, shipped as source | GPL 3 with MIT, and LGPL 2.1 or later; stated in each file, full texts in `assets/shaders/_licenses` |
| The other shaders in `assets/shaders` | optional | part of the framework |

The Windows launcher runs on Microsoft's .NET 8 Desktop Runtime, which is not in the download.

The Linux download has these as well:

| Part | Used for | Licence |
|---|---|---|
| [.NET 10](https://github.com/dotnet/runtime) by Microsoft | what the launcher runs on, built into it | MIT |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) | the launcher's window | MIT |
| [Inter](https://github.com/rsms/inter) | the launcher's letters | SIL Open Font License 1.1 |
| [SkiaSharp](https://github.com/mono/SkiaSharp) with Google's Skia, and HarfBuzzSharp with HarfBuzz | drawing the launcher's window | MIT, BSD and others |
| The GNU C++ runtime | part of the game programs | GPL 3 with the GCC Runtime Library Exception |
| [AppImage type2-runtime](https://github.com/AppImage/type2-runtime) with squashfuse, libfuse, zstd and musl | the start of the AppImage | MIT, BSD, LGPL 2.1 and others |

The Android app has .NET 10, Avalonia, Inter, SkiaSharp and HarfBuzzSharp as well, and these:

| Part | Used for | Licence |
|---|---|---|
| [.NET for Android](https://github.com/dotnet/android) by Microsoft | what the launcher runs on, built into it | MIT |
| AndroidX by Google, and Kotlin by JetBrains | parts the launcher's window needs | Apache 2.0 |
| [Android NDK](https://developer.android.com/ndk) by Google, with LLVM | compiler runtime | Apache 2.0 with LLVM exception and others |
| [Triforge](https://github.com/Lejiww/Triforge) by Lejiww | the saves in Android's Files app are built after its code | MIT |
