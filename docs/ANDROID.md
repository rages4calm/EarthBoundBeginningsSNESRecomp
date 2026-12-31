# Android

EBBR 1.2, Mother Remake Redux and the launcher in one app. You need your own patched game file, exactly as on Windows. Nothing
of the game is included.

**It is new, and it has not been run on any phone or tablet yet.** It was made on a computer without one. What was checked and
what was not is at the end of this page. Please [say what you find](https://github.com/rages4calm/EarthBoundBeginningsSNESRecomp/issues), good or bad.

It needs a 64-bit ARM phone, tablet or handheld with Android 8 or newer.

1. Download `earthbound-beginnings-VERSION-android-arm64.apk` on the device and open it. Android asks once to allow installing
   from your browser or file manager.
2. Make your patched file as for Windows ([README](../README.md)) and put it on the device.
3. Open **EarthBound Beginnings**. Pick the edition in the first list at the top, press **Choose your game file…** and pick your
   `.sfc` or `.smc` file. The app checks it and keeps a copy of its own. Do the same for the other edition if you play both.
4. Press **Play**.

The app asks for no permission, not even for the internet. So it does not look for new versions: see
[the releases](https://github.com/rages4calm/EarthBoundBeginningsSNESRecomp/releases).

## Touch controls

They are the buttons of a SNES pad: the D-pad on the left, **A B X Y** on the right, **L** and **R**, **Start** and **Select**. Hold the
phone upright for the game on top and the buttons below, or sideways for the whole screen. Turn on **Widescreen** in the
settings to fill it.

- **Fast-forward** has a button of its own: hold it, or tap it to keep it on and tap again to stop.
- **The three dots** pause the game and open a menu: settings, save states, rewind (once it is switched on in the settings), the
  options of the touch controls, **Move buttons**, and **Quit**.
- In the save-state menu, **Load**, and **Save** on a slot that is in use, ask first: tap the same button again.
- **Back**, the system's own button or gesture, opens the settings and closes what is open. It never leaves the game.
- **Touch controls** in the menu has their size, how visible they are, fading when not used, vibration, left-handed, high contrast,
  and whether the D-pad follows your thumb.
- **Move buttons**: drag one where you want it, pinch to resize it. Upright and sideways are kept apart.

With a controller the touch buttons go away; touch the screen to bring them back. The controller's buttons are those in
[CONTROLS.md](CONTROLS.md), and the launcher's **Controller** page changes them. The extra buttons on the back of some handhelds
(C and Z) cannot be used yet.

## Where your saves are

Inside the app, where other apps cannot reach them. EBBR 1.2 and Mother Remake Redux each have their own. A save made in the game is
written at once, and again when you leave the app.

**Uninstalling the app deletes your saves.** To keep them, or to move them:

- **Saves** page: **Save a copy elsewhere…** and **Add a backup from a file…**. The launcher also backs up your saves before each
  session.
- **Game** page, **Saves in the Files app**: shows the folders in Android's own Files app. `save.srm` in **Saves, EBBR 1.2** or
  **Saves, Mother Remake Redux** is the same file as `saves\save.srm` and `saves-redux\save.srm` on Windows, so a save can go from one to
  the other. Close the game first; while it is open these folders can only be read.

A new version installed over the old one keeps everything.

## If something goes wrong

**Game** page, **Problem report**: it collects the last error, the end of the game's log, the version and the device model, and opens
Android's share menu. You choose where it goes. Nothing is sent by itself.

If the game says **No sound**, it gives the reason and tries again by itself a few times, and once more each time you come back to it.
Another app may be holding the sound output: close that app and return to the game. If it stays silent, a problem report has the reason.

## What is different from Windows

- No keyboard pages, window size, fullscreen or vertical sync in the launcher, and no updates page.
- The game's programs are built without the profile from real play that the Windows ones have. What that costs on a phone is not known.
- The screen shaders are included, but nobody has tried one on a phone. If the picture goes wrong, choose **None**.

## What was checked

On a computer, without starting the app: that it holds exactly what it should and nothing private or from the game, that it is signed,
that its libraries fit devices with 16 KB memory pages, that the touch buttons stay on the screen and apart on many screen
shapes, and the launcher's way from choosing each edition's file to **Play**, with every page and setting, on the toolkit it
uses on Android.

**Not checked:** everything that needs a device. Installing, playing, touch, sound, controllers, speed, battery, leaving the app and
coming back, Android's file picker and the Files app.

## Building it

The generated C has to be there first ([README](../README.md)). Then, with the Android SDK, NDK, a JDK and the .NET 10 SDK with its
`android` workload:

    tools/build_android.sh                      both editions, into work/build-android and work/build-redux-android
    python -B tools/package_android.py          the app, into dist, and checks it

The top of the second script says how to give it a signing key. Without one the file is called `-debug.apk`: for your own tests only,
because Android refuses to update it with a released version. The app is `org.earthboundbeginnings.port`.

Tests: `dotnet run -c Release` in `launcher/tests/phone`, and `launcher/android/tests/TouchLayoutTest.java` (its first lines say how).
