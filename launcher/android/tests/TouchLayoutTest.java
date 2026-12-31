package org.earthboundbeginnings.port;

/** Plain Java, no Android: every size a phone or tablet can have, the D-pad's directions and the saved format.
 *  javac -d OUT java/TouchLayout.java tests/TouchLayoutTest.java && java -cp OUT org.earthboundbeginnings.port.TouchLayoutTest */
public final class TouchLayoutTest {
    static int checks;
    static void check(boolean ok, String what) { checks++; if (!ok) throw new AssertionError(what); }

    static boolean apart(TouchLayout.Item i, TouchLayout.Item j) {
        final float dx = Math.abs(i.cx - j.cx), dy = Math.abs(i.cy - j.cy);
        if (TouchLayout.isLetter(i.id) && TouchLayout.isLetter(j.id)) return Math.hypot(dx, dy) >= i.hw + j.hw;      // round
        return dx >= i.hw + j.hw - 0.5f || dy >= i.hh + j.hh - 0.5f;
    }

    public static void main(String[] a) {
        final int[][] sizes = {{640, 320}, {800, 360}, {915, 412}, {960, 432}, {1280, 800}, {1024, 768}, {320, 568}, {360, 800}, {412, 915}, {600, 960}, {800, 1280}, {707, 823}, {690, 829}, {851, 883}, {768, 1024}};
        for (int[] z : sizes) for (int flip = 0; flip < 2; flip++) for (float size : new float[] {0.8f, 1, 1.3f}) {
            final TouchLayout t = new TouchLayout();
            final int form = TouchLayout.formFor(z[0], z[1]);
            final String at = z[0] + "x" + z[1] + " size " + size + ": ";
            t.defaults(form); t.mirrored = flip == 1; t.userScale = size; t.place(1, 12, 2, z[0] - 12, z[1] - 10);
            for (TouchLayout.Item i : t.items) {
                final String name = TouchLayout.NAMES[i.id];
                check(i.cx - i.hw >= 11.9f && i.cx + i.hw <= z[0] - 11.9f && i.cy - i.hh >= 1.9f && i.cy + i.hh <= z[1] - 9.9f, at + name + " leaves the screen");
                if (i.id != TouchLayout.PAD) check(t.hit(i.cx, i.cy, TouchLayout.PLAYING) == i, at + "the middle of " + name + " is another button");
                if (size > 1) continue;
                for (TouchLayout.Item j : t.items) if (j.id > i.id) check(apart(i, j), at + name + " overlaps " + TouchLayout.NAMES[j.id]);
            }
            final TouchLayout u = new TouchLayout();
            u.defaults(form);
            check(u.decode(t.encode()) && u.encode().equals(t.encode()), at + "a saved layout comes back the same");
            final TouchLayout.Item b = t.items[TouchLayout.B];
            final float bx = b.cx - 30, by = b.cy - 20;
            t.moveTo(b, bx, by);
            check(Math.abs(b.cx - bx) <= 2.6f && Math.abs(b.cy - by) <= 2.6f, at + "a dragged button lands where it was dropped");
        }
        // Upright: the picture is as wide as the screen, and every button is below it.
        for (int[] z : sizes) for (int top : new int[] {0, 30}) {
            final int form = TouchLayout.formFor(z[0], z[1]);
            final TouchLayout p = new TouchLayout();
            p.defaults(form);
            if (!p.upright()) continue;
            final int high = TouchLayout.pictureHeight(form, z[0] * 2, z[1] * 2, top * 2, 2);
            p.place(2, 8, top * 2 + 4, z[0] * 2 - 8, z[1] * 2 - 20);
            check(high * 4 / 3f >= z[0] * 2 * 0.95f, z[0] + "x" + z[1] + ": the picture is only " + Math.round(high * 400 / 3f / (z[0] * 2)) + "% as wide as the screen");
            for (TouchLayout.Item i : p.items) check(i.cy - i.hh >= top * 2 + high, z[0] + "x" + z[1] + ": " + TouchLayout.NAMES[i.id] + " covers the picture");
        }
        final TouchLayout t = new TouchLayout();
        t.defaults(TouchLayout.LANDSCAPE);
        for (String bad : new String[] {null, "", "1", "2;0,0,1,0", "1;a,b,c,d", t.encode().replace("1.0", "NaN")}) check(!t.decode(bad), "accepted a broken layout: " + bad);

        final int[] around = {TouchLayout.RIGHT, TouchLayout.RIGHT | TouchLayout.DOWN, TouchLayout.DOWN, TouchLayout.DOWN | TouchLayout.LEFT, TouchLayout.LEFT, TouchLayout.LEFT | TouchLayout.UP, TouchLayout.UP, TouchLayout.UP | TouchLayout.RIGHT};
        for (int k = 0; k < 8; k++) check(push(k * 45, 0) == around[k], "direction " + k * 45);
        for (int d = 0; d < 360; d++) {
            final int now = push(d, 0);
            check(now != 0 && (now & 0x30) != 0x30 && (now & 0xC0) != 0xC0, "at " + d + " degrees there is one direction, never two opposite ones");
        }
        check(TouchLayout.direction(3, 3, 10, TouchLayout.UP) == 0, "a resting thumb does nothing");
        check(push(24, 0) == TouchLayout.RIGHT && push(30, 0) == around[1], "straight has more room than diagonal");
        check(push(32, TouchLayout.RIGHT) == TouchLayout.RIGHT && push(36, TouchLayout.RIGHT) == around[1], "a held direction resists a little");

        for (int id = 0; id < TouchLayout.COUNT; id++) {
            check(TouchLayout.shownIn(id, TouchLayout.PLAYING), "every button while playing");
            check(TouchLayout.label(id, TouchLayout.PLAYING).isEmpty() == (id == TouchLayout.PAD || id == TouchLayout.FAST || id == TouchLayout.MENU), "a word on every SNES button");
        }
        int all = 0;
        for (int id = 0; id < TouchLayout.COUNT; id++) { check((all & TouchLayout.bits(id)) == 0, "two buttons send the same"); all |= TouchLayout.bits(id); }
        check(all == 0xF0F, "the eight SNES buttons are all there");
        for (int s : new int[] {TouchLayout.PANEL, TouchLayout.STATES}) check(TouchLayout.shownIn(TouchLayout.PAD, s) && TouchLayout.shownIn(TouchLayout.A, s) && TouchLayout.shownIn(TouchLayout.B, s) && TouchLayout.shownIn(TouchLayout.X, s) && !TouchLayout.shownIn(TouchLayout.MENU, s), "a panel's own buttons");
        check(TouchLayout.label(TouchLayout.A, TouchLayout.STATES).equals("Load") && TouchLayout.label(TouchLayout.X, TouchLayout.STATES).equals("Save") && TouchLayout.label(TouchLayout.B, TouchLayout.PANEL).equals("Back"), "words in the panels");
        final TouchLayout.Ask ask = new TouchLayout.Ask();
        final int A = TouchLayout.A, B = TouchLayout.B, X = TouchLayout.X, S = TouchLayout.STATES;
        check(ask.press(X, false, 1000) && ask.press(B, true, 1100), "a free slot is saved to at once, and B goes back");
        check(!ask.press(A, true, 2000) && ask.label(A, S).equals("Sure?") && ask.label(B, S).equals("Cancel") && ask.label(X, S).equals("Save"), "a state is not loaded by one tap");
        check(!ask.press(A, true, 2100) && ask.press(A, true, 2400) && ask.label(A, S).equals("Load"), "a double tap is no answer, a second tap is");
        check(!ask.press(X, true, 3000) && !ask.press(A, true, 3400) && ask.label(A, S).equals("Sure?") && ask.label(X, S).equals("Save"), "another button is another question");
        check(!ask.press(B, true, 4000) && ask.id == -1 && ask.press(B, true, 4100), "Cancel takes the question back and leaves the menu open");
        for (int[] z : new int[][] {{1280, 800}, {1024, 768}}) {
            final TouchLayout p = new TouchLayout();
            p.defaults(TouchLayout.formFor(z[0], z[1])); p.place(1, 12, 2, z[0] - 12, z[1] - 10);
            for (int id : new int[] {TouchLayout.PAD, B}) check(p.items[id].cy + p.items[id].hh > z[1] - 60, z[0] + "x" + z[1] + ": " + TouchLayout.NAMES[id] + " is in the bottom corner");
        }
        System.out.println("TouchLayout: " + checks + " checks passed");
    }

    static int push(double degrees, int current) {
        return TouchLayout.direction((float) (50 * Math.cos(Math.toRadians(degrees))), (float) (50 * Math.sin(Math.toRadians(degrees))), 10, current);
    }
}
