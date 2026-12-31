package org.earthboundbeginnings.port;

import android.annotation.SuppressLint;
import android.content.Context;
import android.content.SharedPreferences;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.RectF;
import android.graphics.Typeface;
import android.os.Build;
import android.os.SystemClock;
import android.util.SparseArray;
import android.view.HapticFeedbackConstants;
import android.view.MotionEvent;
import android.view.View;
import android.view.WindowInsets;
import java.util.ArrayList;
import java.util.Arrays;

/**
 * The touch controls: one view, drawn with plain shapes in the launcher's own colours. Nothing here comes from the game.
 *
 * Every finger is followed on its own. A thumb can slide from one letter to the next, and the D-pad appears under the thumb.
 * The button with the three dots opens a menu with the settings, save states, rewind, and the options of these controls.
 */
@SuppressLint("ViewConstructor")
final class TouchOverlay extends View {
    static final int GROUND = 0xFF111A22;
    private static final int SURFACE = 0xFF1C2934, LINE = 0xFF43545F, ACCENT = 0xFFF0B45A, TEXT = 0xFFF3F1EA, MUTED = 0xFFA9B5BD;
    /** As in src/touch.c. */
    private static final int CMD_SETTINGS = 0, CMD_TURBO = 1, CMD_REWIND = 2, CMD_STATES = 3, CMD_BACK = 4;
    private static final int CONTROLLER = 0x100, READY = 0x200, REWIND_ON = 0x400, SLOT_USED = 0x800;
    private static final int LIGHT = 1, FULL = 2;
    private static final int MIN_PRESS_MS = 50;      // three frames of the game: a quicker tap could fall between two of its looks at the pad

    private final GameActivity game;
    private final SharedPreferences prefs;
    private final TouchLayout layout = new TouchLayout();
    private final Paint fill = new Paint(Paint.ANTI_ALIAS_FLAG), line = new Paint(Paint.ANTI_ALIAS_FLAG), text = new Paint(Paint.ANTI_ALIAS_FLAG);
    private final Path path = new Path();
    private final RectF rect = new RectF();
    private final float dp;

    private static final class Finger { TouchLayout.Item item; boolean pad, row; float startX, startY; }
    private static final class Row { final RectF r = new RectF(); String title, value; Runnable action; boolean strong, pressed; }
    private final SparseArray<Finger> fingers = new SparseArray<>();
    private final boolean[] held = new boolean[TouchLayout.COUNT];
    private final long[] pressedAt = new long[TouchLayout.COUNT];
    private final Runnable send = this::send;
    private final TouchLayout.Ask ask = new TouchLayout.Ask();
    private int sent = -1, padDir, state;
    private boolean ready, rewindOn, controller, turbo, turboNew;
    private float padCx, padCy, knobX, knobY, presence = 1;
    private long lastTouch, lastDraw, turboDown, padGraceUntil;

    // the player's options
    private boolean follow, fade, contrast;
    private int haptics;
    private float opacity;

    private boolean panel, options, editing, confirmQuit;
    private final ArrayList<Row> rows = new ArrayList<>();
    private final RectF panelRect = new RectF();
    private TouchLayout.Item selected;
    private float grabX, grabY, pinchStart, pinchScale, deckTop;
    private int insetL, insetT, insetR, insetB;

    TouchOverlay(GameActivity game) {
        super(game);
        this.game = game;
        dp = getResources().getDisplayMetrics().density;
        prefs = game.getSharedPreferences("touch", Context.MODE_PRIVATE);
        text.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
        line.setStyle(Paint.Style.STROKE); line.setStrokeJoin(Paint.Join.ROUND); line.setStrokeCap(Paint.Cap.ROUND);
        lastTouch = SystemClock.uptimeMillis();
        readPrefs();
        setContentDescription("Touch controls");
        setOnApplyWindowInsetsListener((v, insets) -> { readInsets(insets); arrange(); return insets; });
        post(poll);
    }

    private void readPrefs() {
        follow = prefs.getBoolean("follow", true); fade = prefs.getBoolean("fade", true); contrast = prefs.getBoolean("contrast", false);
        haptics = prefs.getInt("haptics", LIGHT); opacity = prefs.getFloat("opacity", 0.8f);
        layout.userScale = prefs.getFloat("size", 1); layout.mirrored = prefs.getBoolean("mirror", false);
    }

    private void readInsets(WindowInsets w) {
        insetL = insetT = insetR = insetB = 0;
        if (Build.VERSION.SDK_INT < 28 || w.getDisplayCutout() == null) return;
        insetL = w.getDisplayCutout().getSafeInsetLeft(); insetT = w.getDisplayCutout().getSafeInsetTop();
        insetR = w.getDisplayCutout().getSafeInsetRight(); insetB = w.getDisplayCutout().getSafeInsetBottom();
    }

    // ---- layout

    @Override protected void onSizeChanged(int w, int h, int oldW, int oldH) { super.onSizeChanged(w, h, oldW, oldH); releaseAll(); arrange(); }

    private String layoutKey() { return "layout." + TouchLayout.FORM_KEYS[layout.form]; }

    private void arrange() {
        final int w = getWidth(), h = getHeight();
        if (w == 0 || h == 0) return;
        final int form = TouchLayout.formFor(w / dp, h / dp);
        layout.defaults(form);
        layout.decode(prefs.getString(layoutKey(), null));
        place();
        if (layout.upright()) {
            final int high = TouchLayout.pictureHeight(form, w, h, insetT, dp);
            deckTop = insetT + high;
            game.setPicture(insetT, high);
        } else { deckTop = 0; game.setPicture(0, 0); }
        if (panel) buildPanel();
        invalidate();
    }

    private void place() {
        final float side = (layout.upright() ? 4 : 12) * dp;
        layout.place(dp, Math.max(insetL, side), insetT + 2 * dp, getWidth() - Math.max(insetR, side), getHeight() - Math.max(insetB, 10 * dp));
        final TouchLayout.Item pad = layout.items[TouchLayout.PAD];
        padCx = pad.cx; padCy = pad.cy;
    }

    // ---- fingers

    @SuppressLint("ClickableViewAccessibility")
    @Override public boolean onTouchEvent(MotionEvent e) {
        final int index = e.getActionIndex();
        lastTouch = SystemClock.uptimeMillis();
        if (controller) { controller = false; padGraceUntil = lastTouch + 1500; }
        if (editing) { edit(e); return true; }
        switch (e.getActionMasked()) {
            case MotionEvent.ACTION_DOWN: case MotionEvent.ACTION_POINTER_DOWN: down(e.getPointerId(index), e.getX(index), e.getY(index)); break;
            case MotionEvent.ACTION_MOVE:
                for (int i = 0; i < e.getPointerCount(); i++) {
                    final Finger f = fingers.get(e.getPointerId(i));
                    if (f != null) move(f, e.getX(i), e.getY(i));
                }
                break;
            case MotionEvent.ACTION_UP: case MotionEvent.ACTION_POINTER_UP: up(e.getPointerId(index), e.getX(index), e.getY(index)); break;
            case MotionEvent.ACTION_CANCEL: releaseAll(); break;
            default: break;
        }
        send();
        invalidate();
        return true;
    }

    private void down(int id, float x, float y) {
        final Finger f = new Finger();
        f.startX = x; f.startY = y;
        fingers.put(id, f);
        if (panel) {
            f.row = true;
            for (Row r : rows) if (r.r.contains(x, y)) { r.pressed = true; tick(HapticFeedbackConstants.VIRTUAL_KEY, LIGHT); }
            return;
        }
        final TouchLayout.Item hit = layout.hit(x, y, state);
        if (hit != null) { f.item = hit; press(hit.id, true); return; }
        if (padHeld() || !layout.inPadZone(x, y, deckTop)) return;
        f.pad = true;
        final TouchLayout.Item pad = layout.items[TouchLayout.PAD];
        final float room = Math.max(pad.hw * 0.72f, 64 * dp);
        padCx = follow ? layout.padX(x, room) : pad.cx; padCy = follow ? layout.padY(y, room) : pad.cy;
        steer(x, y);
    }

    private void move(Finger f, float x, float y) {
        if (f.row) { for (Row r : rows) r.pressed = r.pressed && r.r.contains(x, y); return; }
        if (f.pad) { steer(x, y); return; }
        if (f.item == null || !TouchLayout.isLetter(f.item.id)) return;
        final TouchLayout.Item now = layout.hit(x, y, state);
        if (now != null && now != f.item && TouchLayout.isLetter(now.id)) { press(f.item.id, false); f.item = now; press(now.id, true); }
    }

    private void up(int id, float x, float y) {
        final Finger f = fingers.get(id);
        if (f == null) return;
        fingers.remove(id);
        if (f.row) {
            Row chosen = null;
            for (Row r : rows) { if (r.pressed && r.r.contains(x, y)) chosen = r; r.pressed = false; }
            if (chosen != null) chosen.action.run();
            else if (!panelRect.contains(x, y) && !panelRect.contains(f.startX, f.startY)) closePanel();
        } else if (f.pad) centrePad();
        else if (f.item != null) press(f.item.id, false);
    }

    private boolean padHeld() { for (int i = 0; i < fingers.size(); i++) if (fingers.valueAt(i).pad) return true; return false; }

    private void centrePad() {
        final TouchLayout.Item pad = layout.items[TouchLayout.PAD];
        padDir = 0; knobX = knobY = 0; padCx = pad.cx; padCy = pad.cy;
    }

    private void steer(float x, float y) {
        final float dx = x - padCx, dy = y - padCy, far = (float) Math.hypot(dx, dy), max = layout.items[TouchLayout.PAD].hw * 0.42f;
        final int dir = TouchLayout.direction(dx, dy, 10 * dp, padDir);
        if (dir != padDir) { padDir = dir; if (dir != 0) { ask.id = -1; tick(HapticFeedbackConstants.CLOCK_TICK, FULL); } }
        final float k = far > max ? max / far : 1;
        knobX = dx * k; knobY = dy * k;
    }

    private void press(int id, boolean down) {
        if (down && state == TouchLayout.STATES && !ask.press(id, (GameActivity.nativeState() & SLOT_USED) != 0, SystemClock.uptimeMillis())) {
            tick(HapticFeedbackConstants.VIRTUAL_KEY, LIGHT);
            return;
        }
        held[id] = down;
        if (down) { pressedAt[id] = SystemClock.uptimeMillis(); tick(HapticFeedbackConstants.VIRTUAL_KEY, LIGHT); }
        if (id == TouchLayout.FAST) {      // a tap keeps it on until the next, holding works as long as it lasts
            if (down) { turboNew = !turbo; turboDown = SystemClock.uptimeMillis(); if (!turbo) { turbo = true; GameActivity.nativeCommand(CMD_TURBO, true); } }
            else if (!turboNew || SystemClock.uptimeMillis() - turboDown > 350) stopTurbo();
        }
        if (id == TouchLayout.MENU && !down) openPanel();
    }

    private void stopTurbo() { if (turbo) { turbo = false; GameActivity.nativeCommand(CMD_TURBO, false); } }

    private void send() {
        if (!ready) return;
        final long now = SystemClock.uptimeMillis();
        int b = padDir;
        boolean brief = false;
        for (int i = 0; i < TouchLayout.COUNT; i++) {
            final boolean late = !held[i] && now - pressedAt[i] < MIN_PRESS_MS;
            brief |= late;
            if (held[i] || late) b |= TouchLayout.bits(i);
        }
        if (brief) { removeCallbacks(send); postDelayed(send, MIN_PRESS_MS); }
        if (panel || editing) b = 0;
        if (b != sent) { sent = b; GameActivity.nativeButtons(b); }
    }

    void releaseAll() {
        fingers.clear(); Arrays.fill(held, false); Arrays.fill(pressedAt, 0); centrePad();
        for (Row r : rows) r.pressed = false;
        if (ready) stopTurbo();
        send(); invalidate();
    }

    /** The buttons go away while a controller is used, and come back with the next touch. */
    void controllerUsed() {
        if (controller || panel || editing || SystemClock.uptimeMillis() < padGraceUntil) return;
        controller = true;
        releaseAll();
    }

    private void tick(int kind, int level) { if (haptics >= level) performHapticFeedback(kind); }

    private final Runnable poll = new Runnable() {
        @Override public void run() {
            final int s = GameActivity.nativeState();
            if ((s & READY) != 0 && !ready) { ready = true; send(); }
            if ((s & CONTROLLER) == 0 && controller) { controller = false; invalidate(); }
            rewindOn = (s & REWIND_ON) != 0;
            if ((s & 0xFF) != state) {
                state = s & 0xFF; ask.id = -1;
                for (int i = 0; i < fingers.size(); i++) {      // a button that went away lets go
                    final Finger f = fingers.valueAt(i);
                    if (f.item == null || TouchLayout.shownIn(f.item.id, state)) continue;
                    held[f.item.id] = false; f.item = null;
                }
                if (state != TouchLayout.PLAYING) stopTurbo();
                invalidate();
            }
            send();
            game.keepFullScreen();
            postDelayed(this, 33);
        }
    };

    // ---- the menu behind the three dots

    /** Android's Back button. */
    void back() {
        if (editing) finishEditing();
        else if (options) { options = false; buildPanel(); invalidate(); }
        else if (panel) closePanel();
        else command(state == TouchLayout.PLAYING ? CMD_SETTINGS : CMD_BACK);
    }

    private void openPanel() { releaseAll(); panel = true; options = confirmQuit = false; GameActivity.nativePause(true); buildPanel(); invalidate(); }
    private void closePanel() { panel = options = confirmQuit = false; rows.clear(); GameActivity.nativePause(false); send(); invalidate(); }

    /** The menu closes first, so that the key reaches a running game. */
    private void command(int which) {
        if (panel) closePanel();
        GameActivity.nativeCommand(which, true);
        postDelayed(() -> GameActivity.nativeCommand(which, false), 100);
    }

    private void row(String title, String value, Runnable action) {
        final Row r = new Row();
        r.title = title; r.value = value; r.action = action; r.strong = rows.isEmpty();
        rows.add(r);
    }

    private void option(String title, String value, java.util.function.Consumer<SharedPreferences.Editor> change) {
        row(title, value, () -> {
            final SharedPreferences.Editor edit = prefs.edit();
            change.accept(edit); edit.apply();
            readPrefs(); arrange();
        });
    }

    private static String onOff(boolean on) { return on ? "On" : "Off"; }
    private static float next(float now, float... steps) { for (float s : steps) if (s > now + 0.01f) return s; return steps[0]; }

    private void buildPanel() {
        rows.clear();
        if (!options) {
            row("Resume", null, this::closePanel);
            row("Settings", null, () -> command(CMD_SETTINGS));
            row("Save states", null, () -> command(CMD_STATES));
            if (rewindOn) row("Rewind", null, () -> command(CMD_REWIND));
            else row("Rewind", "Off in Settings", () -> command(CMD_SETTINGS));
            row("Touch controls", null, () -> { options = true; buildPanel(); invalidate(); });
            row("Move buttons", null, this::startEditing);
            row(confirmQuit ? "Tap again to quit" : "Quit", null, () -> {
                if (confirmQuit) { closePanel(); GameActivity.nativeStop(); } else { confirmQuit = true; buildPanel(); invalidate(); }
            });
        } else {
            row("Done", null, this::back);
            option("Size", Math.round(layout.userScale * 100) + "%", e -> e.putFloat("size", next(layout.userScale, 0.8f, 0.9f, 1, 1.1f, 1.2f, 1.3f)));
            option("Visibility", Math.round(opacity * 100) + "%", e -> e.putFloat("opacity", next(opacity, 0.4f, 0.6f, 0.8f, 1)));
            option("Fade when not used", onOff(fade), e -> e.putBoolean("fade", !fade));
            option("Vibration", haptics == 0 ? "Off" : haptics == LIGHT ? "Light" : "Full", e -> e.putInt("haptics", (haptics + 1) % 3));
            option("D-pad", follow ? "Follows the thumb" : "Stays put", e -> e.putBoolean("follow", !follow));
            option("Left-handed", onOff(layout.mirrored), e -> e.putBoolean("mirror", !layout.mirrored));
            option("High contrast", onOff(contrast), e -> e.putBoolean("contrast", !contrast));
        }
        final int cols = layout.upright() ? 1 : 2, lines = (rows.size() + cols - 1) / cols;
        final float gap = 8 * dp, pad = 14 * dp, title = 34 * dp;
        final float w = Math.min(getWidth() - 32 * dp, (cols == 1 ? 340 : 560) * dp);
        final float rh = Math.max(40 * dp, Math.min(52 * dp, (getHeight() - insetT - insetB - 24 * dp - title - 2 * pad - gap * (lines - 1)) / lines));
        final float h = title + 2 * pad + lines * rh + (lines - 1) * gap, cw = (w - 2 * pad - gap * (cols - 1)) / cols;
        panelRect.set((getWidth() - w) / 2, (getHeight() - h) / 2, (getWidth() + w) / 2, (getHeight() + h) / 2);
        for (int i = 0; i < rows.size(); i++) {
            final float x = panelRect.left + pad + (i % cols) * (cw + gap), y = panelRect.top + title + pad + (i / cols) * (rh + gap);
            rows.get(i).r.set(x, y, x + cw, y + rh);
        }
    }

    // ---- moving buttons

    private final RectF barLess = new RectF(), barMore = new RectF(), barHide = new RectF(), barReset = new RectF(), barDone = new RectF();

    private void startEditing() { panel = false; rows.clear(); editing = true; selected = layout.items[TouchLayout.A]; invalidate(); }

    private void finishEditing() {
        prefs.edit().putString(layoutKey(), layout.encode()).apply();
        editing = false; selected = null;
        GameActivity.nativePause(false);
        arrange();
    }

    private void edit(MotionEvent e) {
        final float x = e.getX(), y = e.getY();
        switch (e.getActionMasked()) {
            case MotionEvent.ACTION_DOWN:
                grabX = Float.NaN; pinchStart = 0;
                if (barDone.contains(x, y)) { finishEditing(); return; }
                if (barReset.contains(x, y)) { layout.defaults(layout.form); prefs.edit().remove(layoutKey()).apply(); place(); }
                else if (barHide.contains(x, y)) { if (TouchLayout.canHide(selected.id)) selected.hidden = !selected.hidden; }
                else if (barLess.contains(x, y)) resize(selected.scale - 0.1f);
                else if (barMore.contains(x, y)) resize(selected.scale + 0.1f);
                else {
                    float nearest = Float.MAX_VALUE;
                    for (TouchLayout.Item i : layout.items) {
                        final float dx = x - i.cx, dy = y - i.cy, d = dx * dx + dy * dy;
                        if (Math.abs(dx) > i.hw + 10 * dp || Math.abs(dy) > i.hh + 10 * dp || d >= nearest) continue;
                        nearest = d; selected = i; grabX = dx; grabY = dy;
                    }
                }
                break;
            case MotionEvent.ACTION_POINTER_DOWN: if (e.getPointerCount() == 2) { pinchStart = spread(e); pinchScale = selected.scale; } break;
            case MotionEvent.ACTION_MOVE:
                if (e.getPointerCount() >= 2 && pinchStart > 0) resize(pinchScale * spread(e) / pinchStart);
                else if (!Float.isNaN(grabX)) { layout.moveTo(selected, x - grabX, y - grabY); centrePad(); }
                break;
            case MotionEvent.ACTION_POINTER_UP: grabX = Float.NaN; pinchStart = 0; break;
            default: break;
        }
        invalidate();
    }

    private static float spread(MotionEvent e) { return (float) Math.hypot(e.getX(0) - e.getX(1), e.getY(0) - e.getY(1)); }
    private void resize(float scale) { selected.scale = TouchLayout.clamp(scale, 0.7f, 1.6f); place(); }

    // ---- drawing

    private static int alpha(int color, float a) { return (color & 0xFFFFFF) | Math.round((color >>> 24) * TouchLayout.clamp(a, 0, 1)) << 24; }

    @Override protected void onDraw(Canvas c) {
        final long now = SystemClock.uptimeMillis();
        final float ms = Math.min(50, now - lastDraw);
        lastDraw = now;
        final boolean deck = layout.upright(), touched = fingers.size() > 0;
        if (deck) { fill.setColor(GROUND); c.drawRect(0, deckTop, getWidth(), getHeight(), fill); }
        final long idleFor = now - lastTouch;
        final boolean idles = fade && !deck && !touched && !editing && !panel;
        final float target = controller && !editing ? 0 : idles && idleFor > 4000 ? 0.35f : 1;
        final float step = ms / (target > presence ? 80 : 300);
        presence = presence < target ? Math.min(target, presence + step) : Math.max(target, presence - step);
        final float a = presence * (deck || contrast || editing ? 1 : opacity);
        if (a > 0.01f)
            for (TouchLayout.Item i : layout.items) {
                if (!editing && (i.hidden || !TouchLayout.shownIn(i.id, state))) continue;
                final float own = editing && i.hidden ? a * 0.35f : a;
                if (i.id == TouchLayout.PAD) drawPad(c, i, own); else drawButton(c, i, own, held[i.id] || i.id == TouchLayout.FAST && turbo);
            }
        if (editing) drawEditor(c);
        if (panel) drawPanel(c);
        if (presence != target) postInvalidateOnAnimation();
        else if (idles && idleFor <= 4000 && !controller) postInvalidateDelayed(4001 - idleFor);
    }

    private void drawButton(Canvas c, TouchLayout.Item i, float a, boolean lit) {
        final float r = TouchLayout.isLetter(i.id) ? i.hw : i.hh;      // round letters, and the others as pills
        rect.set(i.cx - i.hw, i.cy - i.hh, i.cx + i.hw, i.cy + i.hh);
        fill.setColor(alpha(lit ? ACCENT : SURFACE, a * (lit || contrast ? 1 : 0.78f))); c.drawRoundRect(rect, r, r, fill);
        line.setStrokeWidth((contrast ? 2.6f : 1.6f) * dp); line.setColor(alpha(lit ? ACCENT : contrast ? TEXT : MUTED, a)); c.drawRoundRect(rect, r, r, line);
        final int ink = alpha(lit ? GROUND : TEXT, a);
        if (i.id == TouchLayout.FAST) {
            final float s = i.hh * 0.42f;
            path.reset();
            for (int k = 0; k < 2; k++) { final float x = i.cx - s + k * s; path.moveTo(x, i.cy - s * 0.85f); path.lineTo(x + s, i.cy); path.lineTo(x, i.cy + s * 0.85f); path.close(); }
            fill.setColor(ink); c.drawPath(path, fill);
        } else if (i.id == TouchLayout.MENU) {
            fill.setColor(ink);
            for (int k = -1; k <= 1; k++) c.drawCircle(i.cx + k * i.hh * 0.5f, i.cy, i.hh * 0.14f, fill);
        } else {
            final String word = ask.label(i.id, state);
            text.setTextAlign(Paint.Align.CENTER); text.setColor(ink); text.setTextSize(word.length() == 1 ? i.hh * 0.86f : i.hh * 0.62f);
            final float wide = text.measureText(word);
            if (wide > i.hw * 1.5f) text.setTextSize(text.getTextSize() * i.hw * 1.5f / wide);
            c.drawText(word, i.cx, i.cy - (text.ascent() + text.descent()) / 2, text);
        }
    }

    private void drawPad(Canvas c, TouchLayout.Item i, float a) {
        final float r = i.hw;
        fill.setColor(alpha(SURFACE, a * (contrast ? 1 : 0.62f))); c.drawCircle(padCx, padCy, r, fill);
        line.setStrokeWidth((contrast ? 2.6f : 1.6f) * dp); line.setColor(alpha(contrast ? TEXT : MUTED, a)); c.drawCircle(padCx, padCy, r - dp, line);
        final int[] dirs = {TouchLayout.UP, TouchLayout.RIGHT, TouchLayout.DOWN, TouchLayout.LEFT};
        for (int k = 0; k < 4; k++) {
            c.save(); c.rotate(90 * k, padCx, padCy);
            final float t = padCy - r * 0.8f, w = r * 0.17f;
            path.reset(); path.moveTo(padCx, t); path.lineTo(padCx + w, t + w * 1.15f); path.lineTo(padCx - w, t + w * 1.15f); path.close();
            fill.setColor(alpha((padDir & dirs[k]) != 0 ? ACCENT : MUTED, a)); c.drawPath(path, fill);
            c.restore();
        }
        fill.setColor(alpha(padDir != 0 ? ACCENT : LINE, a)); c.drawCircle(padCx + knobX, padCy + knobY, r * 0.34f, fill);
    }

    private void box(Canvas c, RectF r, int color, float radius) {
        fill.setColor(color); c.drawRoundRect(r, radius, radius, fill);
        line.setStrokeWidth(1.4f * dp); line.setColor(LINE); c.drawRoundRect(r, radius, radius, line);
    }

    private void words(Canvas c, String s, float x, float middle, float size, int color, Paint.Align align) {
        text.setTextAlign(align); text.setTextSize(size); text.setColor(color);
        c.drawText(s, x, middle - (text.ascent() + text.descent()) / 2, text);
    }

    private void drawPanel(Canvas c) {
        fill.setColor(0xA8060A0E); c.drawRect(0, 0, getWidth(), getHeight(), fill);
        box(c, panelRect, GROUND, 14 * dp);
        words(c, options ? "Touch controls" : "Paused", panelRect.left + 18 * dp, panelRect.top + 25 * dp, 17 * dp, ACCENT, Paint.Align.LEFT);
        for (Row r : rows) {
            final boolean bright = r.pressed || r.strong;
            box(c, r.r, bright ? ACCENT : SURFACE, 10 * dp);
            words(c, r.title, r.r.left + 14 * dp, r.r.centerY(), 15 * dp, bright ? GROUND : TEXT, Paint.Align.LEFT);
            if (r.value != null) words(c, r.value, r.r.right - 14 * dp, r.r.centerY(), 14 * dp, bright ? GROUND : MUTED, Paint.Align.RIGHT);
        }
    }

    private void drawEditor(Canvas c) {
        rect.set(selected.cx - selected.hw - 7 * dp, selected.cy - selected.hh - 7 * dp, selected.cx + selected.hw + 7 * dp, selected.cy + selected.hh + 7 * dp);
        line.setStrokeWidth(2.5f * dp); line.setColor(ACCENT); c.drawRoundRect(rect, 14 * dp, 14 * dp, line);
        final float w = Math.min(getWidth() - 24 * dp, 400 * dp), h = 98 * dp, x = (getWidth() - w) / 2;
        final float y = layout.upright() ? insetT + 24 * dp : getHeight() * 0.42f - h / 2;
        rect.set(x, y, x + w, y + h);
        box(c, rect, GROUND, 12 * dp);
        words(c, TouchLayout.NAMES[selected.id] + "  " + Math.round(selected.scale * 100) + "%   Drag to move, pinch to resize", getWidth() / 2f, y + 21 * dp, 13.5f * dp, TEXT, Paint.Align.CENTER);
        final RectF[] bars = {barLess, barMore, barHide, barReset, barDone};
        final String[] names = {"Smaller", "Bigger", selected.hidden ? "Show" : "Hide", "Reset", "Done"};
        final float bw = (w - 24 * dp - 4 * 6 * dp) / 5;
        for (int k = 0; k < 5; k++) {
            final float bx = x + 12 * dp + k * (bw + 6 * dp);
            bars[k].set(bx, y + 42 * dp, bx + bw, y + 86 * dp);
            box(c, bars[k], k == 4 ? ACCENT : SURFACE, 10 * dp);
            words(c, names[k], bars[k].centerX(), bars[k].centerY(), 14 * dp, k == 4 ? GROUND : k == 2 && !TouchLayout.canHide(selected.id) ? LINE : TEXT, Paint.Align.CENTER);
        }
    }
}
