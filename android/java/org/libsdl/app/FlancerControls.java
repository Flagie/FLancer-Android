package org.libsdl.app;

import android.app.Activity;
import android.content.Context;
import android.content.SharedPreferences;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.RadialGradient;
import android.graphics.RectF;
import android.graphics.Shader;
import android.graphics.Typeface;
import android.os.Build;
import android.os.VibrationEffect;
import android.os.Vibrator;
import android.util.DisplayMetrics;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.View;
import android.view.ViewGroup;
import android.widget.FrameLayout;
import android.widget.LinearLayout;

// Tombol sentuh: tuas gas di kiri; tembak, misil, target, boost, cruise di kanan; SKIP cutscene
class FlancerControls {
    private static final int CYAN = 0xFF5FCDEB, AMBER = 0xFFFFAA32, RED = 0xFFFF5F55;
    private static final int WHITE = 0xFFE6F5FF, BACK = 0xBE08162C;
    // warna panel HUD bawaan: kaca ungu-abu, bingkai biru baja, pilihan kuning
    private static final int GLASS = 0x99484868, STEEL = 0xFF4F8DAA, GLOW = 0xFF86D2EC,
            SILVER = 0xFFD8E2EA, SELECT = 0xFFFFE63C;
    private static final int FIRE = 0, MISSILE = 1, TARGET = 2, BOOST = 3, CRUISE = 4, SKIP = 5, PAUSE = 6, GOTO = 7, CANCEL = 8;
    private static final int PURPLE = 0xFFF078FA;

    private final Throttle lever;
    private final Button[] flight;
    private final Button skip;
    private final Button go; // pop-up GO TO di sebelah waypoint yang diketuk
    private final Button cancel;
    private final View[] movableViews;
    private final boolean[] liftColumn;
    private static final String[] KEYS = { "lever", "fire", "missile", "target", "boost", "cruise" };
    private static boolean editing; // mode atur tata letak: tombol digeser, bukan ditekan
    private View shade, bar;
    Runnable onDone; // dipakai editor di launcher
    private final float unit; // ukuran mengikuti layar setinggi 1080

    FlancerControls(Activity activity) {
        DisplayMetrics m = new DisplayMetrics();
        activity.getWindowManager().getDefaultDisplay().getRealMetrics(m);
        unit = Math.min(m.widthPixels, m.heightPixels) / 1080f;
        // bahasa sama dengan launcher (default Indonesia)
        boolean id = activity.getSharedPreferences("ui", Activity.MODE_PRIVATE).getBoolean("indonesian", true);

        lever = new Throttle(activity, id ? "GAS" : "THRUST", id ? "MUNDUR" : "REVERSE");
        add(activity, lever, 150, 420, Gravity.TOP | Gravity.LEFT, 1, 660);

        flight = new Button[] {
                // sisa jarak dari kanan, posisi tengah, jari-jari (layar setinggi 1080)
                place(activity, new Button(activity, FIRE, id ? "TEMBAK" : "FIRE", CYAN), 157, 807, 145),
                place(activity, new Button(activity, MISSILE, id ? "MISIL" : "MISSILE", AMBER), 353, 905, 62),
                place(activity, new Button(activity, TARGET, "TARGET", RED), 247, 622, 62),
                new Button(activity, BOOST, "BOOST", CYAN), // di kiri bawah, sebelah tuas gas
                new Button(activity, CRUISE, "CRUISE", CYAN), // di atas tuas gas
        };

        add(activity, flight[3], 154, 154, Gravity.TOP | Gravity.LEFT, 164, 912);
        add(activity, flight[4], 140, 140, Gravity.TOP | Gravity.LEFT, 0, 499);

        skip = new Button(activity, SKIP, id ? "LEWATI >>" : "SKIP >>", CYAN);
        add(activity, skip, 260, 108, Gravity.BOTTOM | Gravity.RIGHT, 43, 22);
        go = new Button(activity, GOTO, "GO TO", PURPLE);
        add(activity, go, 188, 188, Gravity.TOP | Gravity.LEFT, 0, 0);
        go.setVisibility(View.GONE);
        cancel = new Button(activity, CANCEL, id ? "BATAL" : "CANCEL", RED);
        add(activity, cancel, 188, 188, Gravity.TOP | Gravity.LEFT, 0, 0);
        cancel.setVisibility(View.GONE);
        editing = false;
        movableViews = new View[] { lever, flight[FIRE], flight[MISSILE], flight[TARGET], flight[BOOST], flight[CRUISE] };
        liftColumn = new boolean[movableViews.length];
        SharedPreferences saved = activity.getSharedPreferences("layout4", Activity.MODE_PRIVATE);
        View[] views = movable();
        for (int i = 0; i < views.length; i++) {
            views[i].setTranslationX(saved.getFloat(KEYS[i] + "_x", 0) * unit);
            views[i].setTranslationY(saved.getFloat(KEYS[i] + "_y", 0) * unit);
        }
        show(0);
    }

    private float lifted; // seberapa tinggi tombol kanan sedang dinaikkan (piksel)

    // panel senjata terbuka: tombol di kolom kanan naik dulu supaya daftarnya terlihat
    void lift() {
        View parent = (View) lever.getParent();
        if (parent == null || parent.getWidth() == 0) return;
        float left = parent.getWidth() - 465 * unit, top = parent.getHeight() - 415 * unit;
        float need = 0, room = parent.getHeight();
        View[] views = movable();
        boolean[] column = liftColumn;
        for (int i = 0; i < views.length; i++) {
            View v = views[i];
            float x = v.getLeft() + v.getTranslationX() + v.getWidth() / 2f;
            column[i] = x > left;
            if (!column[i]) continue;
            float y = v.getTop() + v.getTranslationY() + lifted;
            need = Math.max(need, y + v.getHeight() - top);
            room = Math.min(room, y);
        }
        boolean open = !editing && FlancerActivity.uiState == 1 && FlancerActivity.gunsOpen != 0;
        float target = open ? Math.max(0, Math.min(need, room)) : 0;
        if (Math.abs(target - lifted) < 1) return;
        for (int i = 0; i < views.length; i++) {
            if (column[i]) views[i].setTranslationY(views[i].getTranslationY() + lifted - target);
        }
        lifted = target;
    }

    // posisi waypoint dikirim mesin dalam per seribu layar, -1 = sembunyikan
    void point() {
        int px = FlancerActivity.pointX, py = FlancerActivity.pointY;
        View parent = (View) go.getParent();
        if (editing || FlancerActivity.uiState != 1 || px < 0 || parent == null) {
            go.setVisibility(View.GONE);
            cancel.setVisibility(View.GONE);
            return;
        }
        float size = 188 * unit, gap = 60 * unit, w = parent.getWidth(), h = parent.getHeight();
        float x = px * w / 1000f + gap;
        // pindah ke kiri waypoint kalau menabrak tombol di sisi kanan
        if (x + size > w - 300 * unit) x = px * w / 1000f - gap - size;
        float y = py * h / 1000f - size / 2;
        x = Math.max(0, Math.min(w - size, x));
        y = Math.max(150 * unit, Math.min(h - 2 * size, y));
        boolean showGo = (FlancerActivity.pointMode & 1) != 0;
        boolean showCancel = (FlancerActivity.pointMode & 2) != 0;
        go.setTranslationX(x);
        go.setTranslationY(y);
        go.setVisibility(showGo ? View.VISIBLE : View.GONE);
        // kalau dua-duanya tampil, BATAL di bawah GO TO
        cancel.setTranslationX(x);
        cancel.setTranslationY(showGo ? y + size : y);
        cancel.setVisibility(showCancel ? View.VISIBLE : View.GONE);
    }

    // urutannya sama dengan KEYS
    private View[] movable() {
        return movableViews;
    }

    boolean isEditing() {
        return editing;
    }

    void startEdit(Activity activity) {
        if (editing) return;
        for (Button b : flight) b.release();
        lever.release();
        editing = true;
        lift(); // kembalikan dulu ke posisi asli sebelum diatur
        boolean id = activity.getSharedPreferences("ui", Activity.MODE_PRIVATE).getBoolean("indonesian", true);

        // lapisan gelap menahan sentuhan supaya kapal tidak ikut bergerak
        shade = new View(activity);
        shade.setBackgroundColor(0x99000000);
        shade.setClickable(true);
        activity.addContentView(shade, new FrameLayout.LayoutParams(-1, -1));
        for (View v : movable()) {
            v.setVisibility(View.VISIBLE);
            v.bringToFront();
            v.invalidate();
        }
        skip.setVisibility(View.GONE);

        LinearLayout row = new LinearLayout(activity);
        android.widget.Button reset = new android.widget.Button(activity);
        reset.setText(id ? "Posisi awal" : "Reset");
        FlancerExitDialog.slant(reset, false);
        reset.setOnClickListener(v -> {
            for (View each : movable()) {
                each.setTranslationX(0);
                each.setTranslationY(0);
            }
        });
        android.widget.Button done = new android.widget.Button(activity);
        done.setText(id ? "Simpan" : "Save");
        FlancerExitDialog.slant(done, true);
        done.setOnClickListener(v -> finishEdit(activity));
        row.addView(reset);
        row.addView(done);
        bar = row;
        activity.addContentView(bar, new FrameLayout.LayoutParams(-2, -2,
                Gravity.BOTTOM | Gravity.CENTER_HORIZONTAL));
    }

    void finishEdit(Activity activity) {
        if (!editing) return;
        editing = false;
        SharedPreferences.Editor out = activity.getSharedPreferences("layout4", Activity.MODE_PRIVATE).edit();
        View[] views = movable();
        for (int i = 0; i < views.length; i++) {
            out.putFloat(KEYS[i] + "_x", views[i].getTranslationX() / unit);
            out.putFloat(KEYS[i] + "_y", views[i].getTranslationY() / unit);
        }
        out.apply();
        ((ViewGroup) shade.getParent()).removeView(shade);
        ((ViewGroup) bar.getParent()).removeView(bar);
        show(FlancerActivity.uiState);
        if (onDone != null) onDone.run();
    }

    // geser tombol mengikuti jari, tetap di dalam layar
    private static void drag(View v, MotionEvent e, float[] last) {
        if (e.getActionMasked() == MotionEvent.ACTION_MOVE) {
            View parent = (View) v.getParent();
            float x = v.getTranslationX() + e.getRawX() - last[0];
            float y = v.getTranslationY() + e.getRawY() - last[1];
            v.setTranslationX(Math.max(-v.getLeft(), Math.min(parent.getWidth() - v.getRight(), x)));
            v.setTranslationY(Math.max(-v.getTop(), Math.min(parent.getHeight() - v.getBottom(), y)));
        }
        last[0] = e.getRawX();
        last[1] = e.getRawY();
    }

    // setelan "Getar tombol": 0 mati, 1 ringan, 2 sedang, 3 kuat
    static int hapticLevel(android.content.Context c) {
        return c.getSharedPreferences("gfx", android.content.Context.MODE_PRIVATE).getInt("haptic", 2);
    }

    private static void buzz(android.content.Context c) {
        int level = hapticLevel(c);
        Vibrator v = (Vibrator) c.getSystemService(android.content.Context.VIBRATOR_SERVICE);
        if (level <= 0 || v == null || !v.hasVibrator()) return;
        int ms = level == 1 ? 10 : level == 2 ? 18 : 30;
        if (Build.VERSION.SDK_INT >= 26) v.vibrate(VibrationEffect.createOneShot(ms, VibrationEffect.DEFAULT_AMPLITUDE));
        else v.vibrate(ms);
    }

    private Button place(Activity activity, Button b, int right, int centerY, int radius) {
        int size = radius * 2 + 24; // ruang untuk cahaya tepi
        add(activity, b, size, size, Gravity.TOP | Gravity.RIGHT, right - size / 2, centerY - size / 2);
        return b;
    }

    private void add(Activity activity, View view, int w, int h, int gravity, int x, int y) {
        FrameLayout.LayoutParams lp = new FrameLayout.LayoutParams(Math.round(w * unit), Math.round(h * unit), gravity);
        int mx = Math.round(Math.max(0, x) * unit), my = Math.round(y * unit);
        boolean left = (gravity & Gravity.LEFT) == Gravity.LEFT;
        boolean bottom = (gravity & Gravity.BOTTOM) == Gravity.BOTTOM;
        lp.setMargins(left ? mx : 0, bottom ? 0 : my, left ? 0 : mx, bottom ? my : 0);
        activity.addContentView(view, lp);
    }

    void show(int state) {
        if (editing) return;
        int visible = state == 1 ? View.VISIBLE : View.GONE;
        if (state != 1) {
            for (Button b : flight) b.release();
            lever.release();
        }
        lever.setVisibility(visible);
        for (Button b : flight) {
            b.setVisibility(visible);
            b.invalidate();
        }
        skip.setVisibility(state == 2 ? View.VISIBLE : View.GONE);
        // tombol misil hanya ada kalau kapal punya misil/torpedo
        if (FlancerActivity.hasMissile == 0) {
            flight[MISSILE].release();
            flight[MISSILE].setVisibility(View.GONE);
        }
        lever.invalidate();
    }

    private static class Button extends View {
        private final int kind, color;
        private final String label;
        private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final Path path = new Path();
        private final RectF oval = new RectF();
        private boolean down;
        private float startX, startY;
        private final float[] last = new float[2];

        Button(Context context, int kind, String label, int color) {
            super(context);
            this.kind = kind;
            this.label = label;
            this.color = color;
        }

        @Override
        public boolean onTouchEvent(MotionEvent e) {
            if (editing) {
                drag(this, e, last);
                return true;
            }
            int a = e.getActionMasked();
            if (a == MotionEvent.ACTION_DOWN) {
                // sudut kotak di luar lingkaran diteruskan ke tombol/game di bawahnya
                if (kind != SKIP && Math.hypot(e.getX() - getWidth() / 2f, e.getY() - getHeight() / 2f)
                        > getWidth() * (kind == FIRE ? 0.36f : 0.46f)) return false;
                down = true;
                buzz(getContext());
                startX = e.getRawX();
                startY = e.getRawY();
                if (kind == FIRE) FlancerActivity.fire = 1;
                else if (kind == MISSILE) FlancerActivity.missile = 1;
                else if (kind == BOOST) FlancerActivity.boost = 1;
                else if (kind == CRUISE) FlancerActivity.cruiseSeq++;
                else if (kind == TARGET) FlancerActivity.targetSeq++;
                else if (kind == PAUSE) FlancerActivity.pauseSeq++;
                else if (kind == GOTO) FlancerActivity.gotoSeq++;
                else if (kind == CANCEL) FlancerActivity.cancelSeq++;
                else FlancerActivity.skip = 1;
                invalidate();
            } else if (a == MotionEvent.ACTION_MOVE && kind == FIRE && down) {
                // jari penahan TEMBAK digeser = membidik sambil menembak
                float dx = e.getRawX() - startX, dy = e.getRawY() - startY;
                int screen = ((View) getParent()).getHeight();
                if (screen > 0 && (FlancerActivity.fireDrag != 0 || Math.hypot(dx, dy) > screen * 0.03f)) {
                    FlancerActivity.fireDragX = Math.round(dx * 1000 / screen);
                    FlancerActivity.fireDragY = Math.round(dy * 1000 / screen);
                    FlancerActivity.fireDrag = 1;
                }
            } else if (a == MotionEvent.ACTION_UP || a == MotionEvent.ACTION_CANCEL) {
                release();
            }
            return true;
        }

        void release() {
            down = false;
            if (kind == FIRE) {
                FlancerActivity.fire = 0;
                FlancerActivity.fireDrag = 0;
            }
            else if (kind == MISSILE) FlancerActivity.missile = 0;
            else if (kind == BOOST) FlancerActivity.boost = 0;
            invalidate();
        }

        private void stroke(int c, float width) {
            paint.setStyle(Paint.Style.STROKE);
            paint.setStrokeWidth(width);
            paint.setColor(c);
        }

        private void fill(int c) {
            paint.setStyle(Paint.Style.FILL);
            paint.setColor(c);
        }

        private void line(Canvas c, float... p) {
            path.reset();
            path.moveTo(p[0], p[1]);
            for (int i = 2; i < p.length; i += 2) path.lineTo(p[i], p[i + 1]);
            c.drawPath(path, paint);
        }

        private void shape(Canvas c, float... p) {
            line(c, p); // paint dalam mode isi, jalurnya tertutup otomatis
        }

        @Override
        protected void onDraw(Canvas c) {
            float w = getWidth(), h = getHeight(), x = w / 2, y = h / 2;
            float u = h / (kind == SKIP ? 108f : 100f);
            // menyala saat ditekan, atau saat cruise aktif
            boolean lit = down || (kind == CRUISE && FlancerActivity.cruiseOn != 0);
            int back = lit ? 0xC06A6A48 : GLASS;
            paint.setTypeface(Typeface.create("sans-serif-condensed", Typeface.BOLD));
            paint.setTextAlign(Paint.Align.CENTER);

            if (kind == SKIP) {
                fill(back);
                c.drawRect(4, 4, w - 4, h - 4, paint);
                stroke(lit ? SELECT : STEEL, 3);
                c.drawRect(4, 4, w - 4, h - 4, paint);
                fill(WHITE);
                paint.setTextSize(h * 0.34f);
                c.drawText(label, x, y + h * 0.12f, paint);
                return;
            }

            float r = w * (kind == FIRE ? 107f / 314f : 0.42f);
            int accent = lit ? SELECT : kind == GOTO ? PURPLE : color;

            // isi biru gelap dengan cahaya tipis di tepi
            paint.setStyle(Paint.Style.FILL);
            paint.setShader(new RadialGradient(x, y - r * 0.3f, r * 1.3f,
                    lit ? 0xE0565A3C : 0xD02C3C66, 0xD00C1630, Shader.TileMode.CLAMP));
            c.drawCircle(x, y, r, paint);
            paint.setShader(null);
            stroke((accent & 0x00FFFFFF) | 0x40000000, r * 0.09f);
            c.drawCircle(x, y, r, paint);
            stroke(accent, Math.max(2, r * 0.035f));
            c.drawCircle(x, y, r, paint);
            stroke((accent & 0x00FFFFFF) | 0x66000000, 2);
            c.drawCircle(x, y, r * 0.86f, paint);
            // empat busur luar
            stroke((accent & 0x00FFFFFF) | 0xAA000000, Math.max(2, r * 0.045f));
            float o = r * 1.11f;
            oval.set(x - o, y - o, x + o, y + o);
            for (int a = 30; a < 360; a += 90)
                c.drawArc(oval, a, 30, false, paint);
            if (kind == FIRE) {
                stroke((accent & 0x00FFFFFF) | 0x88000000, 3);
                for (int a = 0; a < 360; a += 15) {
                    double t = Math.toRadians(a);
                    float cos = (float) Math.cos(t), sin = (float) Math.sin(t);
                    c.drawLine(x + cos * r * 0.78f, y + sin * r * 0.78f,
                            x + cos * r * 0.84f, y + sin * r * 0.84f, paint);
                }
                // garis lengkung pemandu di kiri
                float g = r * 1.31f;
                oval.set(x - g, y - g, x + g, y + g);
                c.drawArc(oval, 140, 135, false, paint);
            }

            int icon = kind == FIRE ? WHITE : accent;

            float s = r * 0.36f, cy = y - r * 0.14f;
            stroke(icon, Math.max(3, u * (kind == FIRE ? 2.0f : 2.8f)));
            if (kind == CANCEL) {
                stroke(RED, Math.max(3, u * 3.2f));
                line(c, x - s * 0.8f, cy - s * 0.8f, x + s * 0.8f, cy + s * 0.8f);
                line(c, x + s * 0.8f, cy - s * 0.8f, x - s * 0.8f, cy + s * 0.8f);
            } else if (kind == GOTO) {
                stroke(PURPLE, Math.max(3, u * 2.8f));
                path.reset();
                path.moveTo(x, cy - s * 1.2f);
                path.lineTo(x + s * 1.2f, cy);
                path.lineTo(x, cy + s * 1.2f);
                path.lineTo(x - s * 1.2f, cy);
                path.close();
                c.drawPath(path, paint);
                fill(PURPLE);
                shape(c, x, cy - s * 0.6f, x + s * 0.55f, cy + s * 0.45f, x, cy + s * 0.15f,
                        x - s * 0.55f, cy + s * 0.45f);
            } else if (kind == FIRE) {
                c.drawCircle(x, cy, s * 0.75f, paint);
                line(c, x + s * 0.4f, cy, x + s * 1.15f, cy);
                line(c, x - s * 0.4f, cy, x - s * 1.15f, cy);
                line(c, x, cy + s * 0.4f, x, cy + s * 1.15f);
                line(c, x, cy - s * 0.4f, x, cy - s * 1.15f);
                fill(icon);
                c.drawCircle(x, cy, s * 0.14f, paint);
            } else if (kind == MISSILE) {
                fill(icon);
                c.save();
                c.rotate(-45, x, cy);
                shape(c, x + 1.3f * s, cy, x + 0.6f * s, cy - 0.28f * s, x - 0.7f * s, cy - 0.28f * s,
                        x - 0.7f * s, cy + 0.28f * s, x + 0.6f * s, cy + 0.28f * s);
                shape(c, x - 0.3f * s, cy - 0.28f * s, x - s, cy - 0.75f * s, x - 0.9f * s, cy - 0.2f * s);
                shape(c, x - 0.3f * s, cy + 0.28f * s, x - s, cy + 0.75f * s, x - 0.9f * s, cy + 0.2f * s);
                c.restore();
            } else if (kind == PAUSE) {
                fill(icon);
                c.drawRect(x - s * 0.65f, cy - s * 0.8f, x - s * 0.2f, cy + s * 0.8f, paint);
                c.drawRect(x + s * 0.2f, cy - s * 0.8f, x + s * 0.65f, cy + s * 0.8f, paint);
            } else if (kind == TARGET) {
                for (int a = -1; a <= 1; a += 2)
                    for (int b = -1; b <= 1; b += 2)
                        line(c, x + a * s, cy + b * s * 0.4f, x + a * s, cy + b * s, x + a * s * 0.4f, cy + b * s);
                fill(icon);
                shape(c, x, cy - s * 0.55f, x + s * 0.5f, cy + s * 0.4f, x, cy + s * 0.15f,
                        x - s * 0.5f, cy + s * 0.4f);
            } else if (kind == BOOST) {
                for (float k = -0.7f; k < 0.9f; k += 0.75f)
                    line(c, x - s * 0.8f, cy + k * s + s * 0.35f, x, cy + k * s - s * 0.35f,
                            x + s * 0.8f, cy + k * s + s * 0.35f);
            } else {
                for (float k = -0.8f; k < 0.9f; k += 0.8f)
                    line(c, x + k * s - s * 0.35f, cy - s * 0.8f, x + k * s + s * 0.35f, cy,
                            x + k * s - s * 0.35f, cy + s * 0.8f);
            }

            fill(accent);
            paint.setTextSize(r * (kind == FIRE ? 0.23f : 0.28f));
            c.drawText(label, x, y + r * 0.6f, paint);
        }
    }

    // Atas = maju penuh, garis 0 = berhenti, di bawah garis = mundur (selama ditahan)
    private static class Throttle extends View {
        // ukuran dalam view 150 x 420: garis 0, ujung maju, ujung mundur
        private static final float ZERO = 289, FULL = 46, BACKEND = 346;
        private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final Path path = new Path();
        private final String bottom;
        private boolean touching;
        private final Vibrator vibrator;
        private int notch; // takik terakhir yang dilewati
        private final float[] last = new float[2];

        Throttle(Context context, String top, String bottom) {
            super(context);
            this.bottom = bottom;
            vibrator = (Vibrator) context.getSystemService(Context.VIBRATOR_SERVICE);
            paint.setTypeface(Typeface.create("sans-serif-condensed", Typeface.BOLD));
            paint.setTextAlign(Paint.Align.CENTER);
        }

        @Override
        public boolean onTouchEvent(MotionEvent e) {
            if (editing) {
                drag(this, e, last);
                return true;
            }
            int a = e.getActionMasked();
            if (a == MotionEvent.ACTION_UP || a == MotionEvent.ACTION_CANCEL) {
                release();
            } else {
                touching = true;
                float pos = e.getY() * 420 / getHeight();
                float v = pos <= ZERO ? (ZERO - pos) / (ZERO - FULL) : -(pos - ZERO) / (BACKEND - ZERO);
                v = Math.max(-1, Math.min(1, v));
                if (Math.abs(v) < 0.06f) v = 0;
                int value = Math.round(v * 1000);
                send(value);
                feel(value, a == MotionEvent.ACTION_DOWN);
            }
            invalidate();
            return true;
        }

        // getar tiap takik: pelan = ketukan pendek halus, makin tinggi makin panjang dan kuat,
        // mentok = dua hentakan keras, berhenti (0) = satu ketukan sedang
        private void feel(int value, boolean first) {
            int now = value >= 0 ? value * 12 / 1000 : -1 + value * 4 / 1000;
            if (now == notch && !first) return;
            notch = now;
            if (vibrator == null || !vibrator.hasVibrator() || hapticLevel(getContext()) <= 0) return;
            boolean full = value >= 1000;
            int ms = value == 0 ? 35 : value < 0 ? 22 : 12 + value * 20 / 1000;
            int strength = value == 0 ? 120 : value < 0 ? 90 : 40 + value * 170 / 1000;
            int level = hapticLevel(getContext());
            strength = Math.min(255, level == 1 ? strength / 2 : level == 3 ? strength * 3 / 2 : strength);
            if (Build.VERSION.SDK_INT < 26) {
                if (full) vibrator.vibrate(new long[] { 0, 45, 60, 70 }, -1);
                else vibrator.vibrate(ms);
                return;
            }
            VibrationEffect effect = full
                    ? VibrationEffect.createWaveform(new long[] { 0, 45, 60, 70 }, new int[] { 0, 255, 0, 255 }, -1)
                    : VibrationEffect.createOneShot(ms,
                            vibrator.hasAmplitudeControl() ? strength : VibrationEffect.DEFAULT_AMPLITUDE);
            // ditandai getar game, supaya tidak ikut mati bersama "getar saat disentuh"
            vibrator.vibrate(effect, new android.media.AudioAttributes.Builder()
                    .setUsage(android.media.AudioAttributes.USAGE_GAME).build());
        }

        void release() {
            touching = false;
            if (FlancerActivity.throttle < 0) send(0); // lepas dari mundur = berhenti
        }

        private void send(int value) {
            FlancerActivity.throttle = value;
            FlancerActivity.throttleSeq++;
        }

        private void polygon(float... p) {
            path.reset();
            path.moveTo(p[0], p[1]);
            for (int i = 2; i < p.length; i += 2) path.lineTo(p[i], p[i + 1]);
            path.close();
        }

        @Override
        protected void onDraw(Canvas c) {
            float u = getWidth() / 150f;
            int value = touching ? FlancerActivity.throttle : FlancerActivity.shipThrottle;
            c.save();
            c.scale(u, u);

            // bingkai bawah
            polygon(20, 340, 20, 367, 38, 385, 113, 385, 131, 367, 131, 340);
            paint.setStyle(Paint.Style.STROKE);
            paint.setStrokeWidth(4);
            paint.setColor(0xFF2596BE);
            c.drawPath(path, paint);
            // panel
            polygon(44, 20, 105, 20, 123, 38, 123, 359, 105, 377, 44, 377, 26, 359, 26, 38);
            paint.setStyle(Paint.Style.FILL);
            paint.setColor(GLASS);
            c.drawPath(path, paint);
            paint.setStyle(Paint.Style.STROKE);
            paint.setStrokeWidth(3);
            paint.setColor(STEEL);
            c.drawPath(path, paint);

            paint.setStyle(Paint.Style.FILL);
            float step = (ZERO - FULL) / 12;
            for (int i = 0; i < 12; i++) {
                float y = ZERO - (i + 1) * step;
                paint.setColor(value > i * 1000 / 12 ? CYAN : 0x385FCDEB);
                c.drawRect(49, y, 101, y + 10, paint);
            }
            paint.setColor(AMBER);
            c.drawRect(49, ZERO, 101, ZERO + 10, paint);
            for (int i = 0; i < 3; i++) {
                paint.setColor(value < -i * 333 ? AMBER : 0x70FFAA32);
                c.drawRect(49, ZERO + (i + 1) * 19, 101, ZERO + (i + 1) * 19 + 10, paint);
            }
            paint.setColor(AMBER);
            paint.setTextSize(22);
            c.drawText(bottom, 75, 410, paint);

            // pegangan
            float y = value >= 0 ? ZERO - (ZERO - FULL) * value / 1000f : ZERO - (BACKEND - ZERO) * value / 1000f;
            polygon(20, y, 38, y - 18, 112, y - 18, 130, y, 112, y + 18, 38, y + 18);
            paint.setColor(SILVER);
            c.drawPath(path, paint);
            paint.setColor(0xFF1E4664);
            for (int k = -1; k <= 1; k++)
                c.drawRect(75 + k * 11 - 2, y - 10, 75 + k * 11 + 2, y + 10, paint);
            c.restore();
        }
    }
}
