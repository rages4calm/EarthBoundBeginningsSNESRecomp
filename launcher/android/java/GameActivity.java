package org.earthboundbeginnings.port;

import android.content.Intent;
import android.os.Build;
import android.os.Bundle;
import android.os.Process;
import android.view.InputDevice;
import android.view.KeyEvent;
import android.view.View;
import android.view.ViewGroup;
import android.view.WindowManager;
import android.widget.RelativeLayout;
import org.libsdl.app.SDLActivity;

/**
 * The game, EBBR 1.2; {@link ReduxActivity} is the same for Redux. Each runs in a process of its own (AndroidManifest.xml),
 * so every start is a clean one, the two libraries never meet, and a crash cannot take the launcher down with it.
 * The launcher passes the command line in "companion.arguments" and the game folder in "companion.sessionDirectory".
 */
public class GameActivity extends SDLActivity {
    static native void nativeButtons(int buttons);
    static native void nativeCommand(int which, boolean down);
    static native int nativeState();
    static native void nativePause(boolean paused);
    static native void nativeStop();

    private TouchOverlay overlay;

    /** libebbr.so. The names of the native methods above belong to this class in both libraries. */
    @Override protected String[] getLibraries() { return new String[] {"ebbr"}; }

    @Override protected String[] getArguments() {
        final String[] args = getIntent().getStringArrayExtra("companion.arguments");
        return args == null ? new String[0] : args;
    }

    /** The player's own rotation lock decides, not the window size SDL asked for. */
    @Override public void setOrientationBis(int w, int h, boolean resizable, String hint) { }

    @Override protected void onCreate(Bundle saved) {
        // Where the toolkit reads and writes everything (host_paths.c). Set before the library is loaded.
        final String folder = getIntent().getStringExtra("companion.sessionDirectory");
        try { if (folder != null) android.system.Os.setenv("SNESRECOMP_DATA_DIR", folder, true); } catch (android.system.ErrnoException ignored) { }
        super.onCreate(saved);
        if (mBrokenLibraries) return;
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        if (Build.VERSION.SDK_INT >= 28)
            getWindow().getAttributes().layoutInDisplayCutoutMode = Build.VERSION.SDK_INT >= 30
                    ? WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_ALWAYS
                    : WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
        mLayout.setBackgroundColor(TouchOverlay.GROUND);
        overlay = new TouchOverlay(this);
        addContentView(overlay, new ViewGroup.LayoutParams(-1, -1));
        if (Build.VERSION.SDK_INT >= 33)
            getOnBackInvokedDispatcher().registerOnBackInvokedCallback(android.window.OnBackInvokedDispatcher.PRIORITY_DEFAULT, this::back);
        immersive();
    }

    /** SDL's library cannot start a second time in one process, so the process goes with the game. By then SDL has waited for
     *  the game's own thread, which has written the save. */
    @Override protected void onDestroy() {
        final boolean done = isFinishing();
        super.onDestroy();
        if (done) Process.killProcess(Process.myPid());
    }

    /** Held upright, the picture takes the top and the buttons get the rest; held sideways it fills the screen. */
    void setPicture(int top, int height) {
        final View surface = mSurface;
        if (surface == null) return;
        final int h = height <= 0 ? -1 : height, t = height <= 0 ? 0 : top;
        final ViewGroup.LayoutParams now = surface.getLayoutParams();
        if (now instanceof RelativeLayout.LayoutParams && now.height == h && ((RelativeLayout.LayoutParams) now).topMargin == t) return;
        final RelativeLayout.LayoutParams p = new RelativeLayout.LayoutParams(-1, h);
        p.topMargin = t;
        surface.post(() -> surface.setLayoutParams(p));      // called while the overlay is being laid out
    }

    /** Back closes what is open, else opens the settings. It never throws the player out of the game. */
    private void back() {
        if (mBrokenLibraries) { finish(); return; }
        if (overlay != null) overlay.back();
    }

    @SuppressWarnings("deprecation")
    @Override public void onBackPressed() { back(); }

    /** A few old controllers send Select as Back and have no other. Everywhere else Back is Android's. */
    private static boolean backIsSelect(InputDevice d) { return !d.hasKeys(KeyEvent.KEYCODE_BUTTON_SELECT)[0]; }

    @Override public boolean dispatchKeyEvent(KeyEvent e) {
        final InputDevice d = e.getDevice();
        final boolean back = e.getKeyCode() == KeyEvent.KEYCODE_BACK;
        final boolean pad = KeyEvent.isGamepadButton(e.getKeyCode()) ||
                d != null && (d.supportsSource(InputDevice.SOURCE_GAMEPAD) || d.supportsSource(InputDevice.SOURCE_JOYSTICK)) && (!back || backIsSelect(d));
        if (back && !pad && !mBrokenLibraries) {
            if (e.getAction() == KeyEvent.ACTION_UP && !e.isCanceled()) back();
            return true;
        }
        if (pad && e.getAction() == KeyEvent.ACTION_DOWN && overlay != null) overlay.controllerUsed();
        return super.dispatchKeyEvent(e);
    }

    @Override public void onWindowFocusChanged(boolean focused) {
        super.onWindowFocusChanged(focused);
        if (focused) immersive(); else if (overlay != null) overlay.releaseAll();
    }

    @Override protected void onPause() { if (overlay != null) overlay.releaseAll(); super.onPause(); }

    /** SDL asks for a normal window once as it starts, after onCreate. On Android 10 and older that brings the status bar
     *  back over the picture for good, so the overlay checks. */
    void keepFullScreen() {
        if ((getWindow().getAttributes().flags & WindowManager.LayoutParams.FLAG_FORCE_NOT_FULLSCREEN) != 0) immersive();
    }

    @SuppressWarnings("deprecation")
    private void immersive() {
        getWindow().clearFlags(WindowManager.LayoutParams.FLAG_FORCE_NOT_FULLSCREEN);
        if (Build.VERSION.SDK_INT >= 30) {
            getWindow().setDecorFitsSystemWindows(false);
            final android.view.WindowInsetsController c = getWindow().getInsetsController();
            if (c == null) return;
            c.hide(android.view.WindowInsets.Type.systemBars());
            c.setSystemBarsBehavior(android.view.WindowInsetsController.BEHAVIOR_SHOW_TRANSIENT_BARS_BY_SWIPE);
        } else {
            getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY | View.SYSTEM_UI_FLAG_FULLSCREEN
                    | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_LAYOUT_STABLE
                    | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION);
        }
    }
}
