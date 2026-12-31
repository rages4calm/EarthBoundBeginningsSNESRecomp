package org.earthboundbeginnings.port;

/**
 * Where the touch buttons sit and which finger presses what. No Android classes, so tests/TouchLayoutTest.java runs on
 * any computer. Positions are button centres in dp, measured from the safe area's edges (without cutouts).
 */
final class TouchLayout {
    static final int PAD = 0, A = 1, B = 2, X = 3, Y = 4, L = 5, R = 6, START = 7, SELECT = 8, FAST = 9, MENU = 10, COUNT = 11;
    /** The SNES pad word from bit 0: B Y Select Start Up Down Left Right A X L R. */
    static final int UP = 0x10, DOWN = 0x20, LEFT = 0x40, RIGHT = 0x80;
    private static final int[] BITS = {0, 0x100, 1, 0x200, 2, 0x400, 0x800, 8, 4, 0, 0};
    /** What src/touch.c says is on the screen: the game, a panel (settings, rewind, controls) or the save-state menu. */
    static final int PLAYING = 0, PANEL = 1, STATES = 2;
    static final int LANDSCAPE = 0, PORTRAIT = 1, TABLET = 2, UNFOLDED = 3;
    static final String[] FORM_KEYS = {"landscape", "portrait", "tablet", "unfolded"};
    static final String[] NAMES = {"D-pad", "A", "B", "X", "Y", "L", "R", "Start", "Select", "Fast-forward", "Menu"};

    static final class Item {
        final int id;
        float w, h;            // dp at scale 1
        float x, y;            // dp from the edges it belongs to
        boolean right, bottom, centre;
        float scale = 1;
        boolean hidden;
        float cx, cy, hw, hh;  // px, after place()
        Item(int id) { this.id = id; }
        void set(float w, float h, float x, float y, boolean right, boolean bottom, boolean centre) {
            this.w = w; this.h = h; this.x = x; this.y = y; this.right = right; this.bottom = bottom; this.centre = centre;
            scale = 1; hidden = false;
        }
    }

    final Item[] items = new Item[COUNT];
    int form;
    boolean mirrored;
    float userScale = 1;
    private float density = 1, left, top, right, bottom;

    TouchLayout() { for (int i = 0; i < COUNT; i++) items[i] = new Item(i); }

    static int formFor(float widthDp, float heightDp) {
        if (heightDp > widthDp) return widthDp >= 600 && widthDp * 0.75f > heightDp * 0.52f ? UNFOLDED : PORTRAIT;
        return Math.min(widthDp, heightDp) >= 600 ? TABLET : LANDSCAPE;
    }

    /** The picture on top and the buttons below it: a phone held upright, or an unfolded one, which is nearly square. */
    boolean upright() { return form == PORTRAIT || form == UNFOLDED; }

    /** The picture's height when upright, in pixels. */
    static int pictureHeight(int form, int w, int h, int top, float density) {
        return Math.round(Math.min(w * 0.75f, form == UNFOLDED ? h - top - 236 * density : h * 0.52f));
    }

    /** The four letters as on a SNES pad: A right, B bottom, X top, Y left. */
    private void letters(float x, float y, float apart, float size) {
        items[A].set(size, size, x - apart, y, true, true, false);
        items[B].set(size, size, x, y - apart, true, true, false);
        items[X].set(size, size, x, y + apart, true, true, false);
        items[Y].set(size, size, x + apart, y, true, true, false);
    }

    void defaults(int form) {
        this.form = form;
        if (upright()) {
            final boolean tall = form == PORTRAIT;
            final float y = tall ? 190 : 94, row = tall ? 330 : 202;
            items[PAD].set(136, 136, 84, y, false, true, false);
            letters(90, y, 48, 58);
            items[L].set(68, 42, 46, row, false, true, false);
            items[FAST].set(58, 42, 118, row, false, true, false);
            items[MENU].set(58, 42, 118, row, true, true, false);
            items[R].set(68, 42, 46, row, true, true, false);
            items[SELECT].set(72, 34, -42, tall ? 60 : 30, false, true, true);
            items[START].set(72, 34, 42, tall ? 60 : 30, false, true, true);
            return;
        }
        // Everything stays near the sides: on most phones that is beside the 4:3 picture, not over it.
        // The D-pad and the letters sit in the bottom corners, on a tablet too: that is where the thumbs of two holding hands are.
        final float k = form == TABLET ? 1.2f : 1;
        items[PAD].set(136 * k, 136 * k, 82 * k, 92 * k, false, true, false);
        letters(92 * k, 92 * k, 50 * k, 60 * k);
        items[L].set(68 * k, 38 * k, 44 * k, 28 * k, false, false, false);
        items[FAST].set(54 * k, 38 * k, 112 * k, 28 * k, false, false, false);
        items[SELECT].set(68 * k, 32 * k, 44 * k, 74 * k, false, false, false);
        items[R].set(68 * k, 38 * k, 44 * k, 28 * k, true, false, false);
        items[MENU].set(54 * k, 38 * k, 112 * k, 28 * k, true, false, false);
        items[START].set(68 * k, 32 * k, 44 * k, 74 * k, true, false, false);
    }

    /** Small screens shrink everything together. */
    private float fit() {
        final float heightDp = (bottom - top) / density, widthDp = (right - left) / density;
        return form == PORTRAIT ? Math.min(1, Math.min(heightDp / 700, widthDp / 340)) : Math.min(1, heightDp / 330);
    }

    /** Turns dp positions into pixels inside the safe area. */
    void place(float density, float left, float top, float right, float bottom) {
        this.density = density; this.left = left; this.top = top; this.right = right; this.bottom = bottom;
        final float s = density * fit();
        for (Item i : items) {
            i.hw = i.w * i.scale * userScale * s / 2; i.hh = i.h * i.scale * userScale * s / 2;
            i.cx = i.centre ? (left + right) / 2 + (mirrored ? -i.x : i.x) * s : i.right != mirrored ? right - i.x * s : left + i.x * s;
            i.cy = i.bottom ? bottom - i.y * s : top + i.y * s;
            i.cx = clamp(i.cx, left + i.hw, right - i.hw); i.cy = clamp(i.cy, top + i.hh, bottom - i.hh);
        }
    }

    /** A dragged button: the new centre in pixels, kept as dp from the same edges, in steps of 4 dp. */
    void moveTo(Item i, float px, float py) {
        final float s = density * fit();
        px = clamp(px, left + i.hw, right - i.hw); py = clamp(py, top + i.hh, bottom - i.hh);
        final float x = i.centre ? (px - (left + right) / 2) / s * (mirrored ? -1 : 1) : i.right != mirrored ? (right - px) / s : (px - left) / s;
        final float y = i.bottom ? (bottom - py) / s : (py - top) / s;
        i.x = Math.round(x / 4) * 4; i.y = Math.round(y / 4) * 4;
        place(density, left, top, right, bottom);
    }

    static float clamp(float v, float lo, float hi) { return hi < lo ? (lo + hi) / 2 : Math.max(lo, Math.min(hi, v)); }

    static int bits(int id) { return BITS[id]; }
    static boolean isLetter(int id) { return id == A || id == B || id == X || id == Y; }

    /** While a panel is open only the buttons that do something in it are there. */
    static boolean shownIn(int id, int state) { return state == PLAYING || id == PAD || id == A || id == B || id == X; }

    /** The word on a button; empty for the two that have a drawing. */
    static String label(int id, int state) {
        if (state == STATES) { if (id == A) return "Load"; if (id == X) return "Save"; }
        if (state != PLAYING && id == B) return "Back";
        return id == PAD || id == FAST || id == MENU ? "" : id == START ? "START" : id == SELECT ? "SELECT" : NAMES[id];
    }

    /**
     * Loading a state, or saving over one, needs a second tap: one stray tap must not cost the player anything. A free slot is
     * saved to at once. The second tap counts only after a moment, so that a double tap is not an answer.
     */
    static final class Ask {
        int id = -1;
        private long since;

        /** Whether this press goes to the game. */
        boolean press(int button, boolean slotUsed, long now) {
            final int asked = id;
            if (asked == button && now - since < 300) return false;
            id = -1;
            if (asked == button || button != A && button != X) return asked < 0 || button != B;      // B only takes the question back
            if (!slotUsed) return true;
            id = button; since = now;
            return false;
        }

        String label(int button, int state) {
            return state != STATES || id < 0 ? TouchLayout.label(button, state) : button == id ? "Sure?" : button == B ? "Cancel" : TouchLayout.label(button, state);
        }
    }

    /** The button under a finger: up to 12 dp outside the drawing, never less than 48 dp wide, the nearest where two meet. */
    Item hit(float px, float py, int state) {
        Item best = null; float bestD = Float.MAX_VALUE;
        final float reach = 12 * density, min = 24 * density;
        for (Item i : items) {
            if (i.id == PAD || i.hidden || !shownIn(i.id, state)) continue;
            final float dx = Math.abs(px - i.cx), dy = Math.abs(py - i.cy);
            if (dx > Math.max(min, i.hw + reach) || dy > Math.max(min, i.hh + reach)) continue;
            final float nx = dx / i.hw, ny = dy / i.hh, d = nx * nx + ny * ny;
            if (d < bestD) { bestD = d; best = i; }
        }
        return best;
    }

    /** Where a thumb may land to use the D-pad: its own side of the screen, below the top quarter. Upright, below the picture. */
    boolean inPadZone(float px, float py, float deckTop) {
        final Item p = items[PAD];
        if (Math.abs(px - p.cx) <= p.hw * 1.15f && Math.abs(py - p.cy) <= p.hh * 1.15f) return true;
        final float w = right - left, h = bottom - top, side = p.right != mirrored ? right - px : px - left;
        if (upright()) return side >= 0 && side < w * 0.5f && py > Math.max(deckTop, p.cy - p.hh * 1.8f);
        return side >= -left && side < w * 0.36f && py > top + h * 0.28f;
    }

    /** A pad that follows the thumb always leaves it room to push every way. */
    float padX(float px, float room) { return clamp(px, left + room, right - room); }
    float padY(float py, float room) { return clamp(py, top + room, bottom - room); }

    private static final int[] AROUND = {RIGHT, RIGHT | DOWN, DOWN, DOWN | LEFT, LEFT, LEFT | UP, UP, UP | RIGHT};

    /**
     * Eight directions, because the game walks diagonally. The four straight ones get more room (54 degrees, a diagonal 36),
     * so that a thumb does not slip in a menu, and the direction being held resists for 7 degrees past its border.
     */
    static int direction(float dx, float dy, float dead, int current) {
        if (dx * dx + dy * dy < dead * dead) return 0;
        final double angle = Math.toDegrees(Math.atan2(dy, dx));   // 0 right, 90 down
        int best = 0;
        for (int k = 0; k < 8; k++) {
            double gap = Math.abs(angle - k * 45) % 360;
            if (gap > 180) gap = 360 - gap;
            final double half = k % 2 == 0 ? 27 : 18;
            if (AROUND[k] == current && gap <= half + 7) return current;
            if (gap <= half) best = AROUND[k];
        }
        return best;
    }

    String encode() {
        final StringBuilder s = new StringBuilder("1");
        for (Item i : items) s.append(';').append(i.x).append(',').append(i.y).append(',').append(i.scale).append(',').append(i.hidden ? 1 : 0);
        return s.toString();
    }

    /** False, with the defaults kept, for anything that is not a complete saved layout. */
    boolean decode(String text) {
        if (text == null) return false;
        final String[] parts = text.split(";");
        if (parts.length != COUNT + 1 || !parts[0].equals("1")) return false;
        final float[][] v = new float[COUNT][4];
        try {
            for (int k = 0; k < COUNT; k++) {
                final String[] f = parts[k + 1].split(",");
                if (f.length != 4) return false;
                for (int j = 0; j < 4; j++) { v[k][j] = Float.parseFloat(f[j]); if (Float.isNaN(v[k][j]) || Math.abs(v[k][j]) > 4000) return false; }
            }
        } catch (NumberFormatException e) { return false; }
        for (int k = 0; k < COUNT; k++) {
            items[k].x = v[k][0]; items[k].y = v[k][1]; items[k].scale = clamp(v[k][2], 0.7f, 1.6f);
            items[k].hidden = v[k][3] != 0 && canHide(k);
        }
        return true;
    }

    /** Without these there would be no way to play or to get the others back. */
    static boolean canHide(int id) { return id != PAD && id != A && id != B && id != MENU; }
}
