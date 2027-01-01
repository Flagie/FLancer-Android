package org.libsdl.app;

import android.app.Activity;
import android.app.Dialog;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.drawable.ColorDrawable;
import android.view.Gravity;
import android.view.View;
import android.view.Window;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.TextView;

/** "Quit?" popup in the same look as the launcher. */
final class FlancerExitDialog {
    private static final int ACCENT = Color.rgb(60, 160, 255);

    // pilihan bahasa sama dengan launcher (default Indonesia)
    private static String t(Activity a, String english, String indonesian) {
        return a.getSharedPreferences("ui", Activity.MODE_PRIVATE).getBoolean("indonesian", true)
                ? indonesian : english;
    }

    private FlancerExitDialog() {
    }

    static Dialog create(Activity a, Runnable onExit, Runnable onSaveLog, Runnable onLayout) {
        final float d = a.getResources().getDisplayMetrics().density;
        final Dialog dialog = new Dialog(a);
        dialog.requestWindowFeature(Window.FEATURE_NO_TITLE);

        LinearLayout root = new LinearLayout(a);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setBackgroundColor(Color.rgb(30, 30, 34));
        root.addView(new ShipStrip(a), new LinearLayout.LayoutParams(-1, Math.round(22 * d)));

        LinearLayout body = new LinearLayout(a);
        body.setOrientation(LinearLayout.VERTICAL);
        int pad = Math.round(24 * d);
        body.setPadding(pad, Math.round(18 * d), pad, Math.round(20 * d));
        root.addView(body, new LinearLayout.LayoutParams(-1, -2));

        TextView title = new TextView(a);
        title.setText(t(a, "Exit the game?", "Keluar dari game?"));
        title.setTextColor(ACCENT);
        title.setTextSize(22);
        title.setTypeface(android.graphics.Typeface.DEFAULT, android.graphics.Typeface.BOLD_ITALIC);
        title.setGravity(Gravity.CENTER);
        body.addView(title, new LinearLayout.LayoutParams(-1, -2));

        TextView note = new TextView(a);
        note.setText(t(a, "You will return to the launcher. Unsaved progress is lost.",
                "Kamu akan kembali ke launcher. Progres yang belum disimpan hilang."));
        note.setTextColor(Color.rgb(150, 155, 165));
        note.setTextSize(14);
        note.setGravity(Gravity.CENTER);
        note.setPadding(0, Math.round(6 * d), 0, Math.round(18 * d));
        body.addView(note, new LinearLayout.LayoutParams(-1, -2));

        LinearLayout row = new LinearLayout(a);
        body.addView(row, new LinearLayout.LayoutParams(-1, -2));

        Button stay = new Button(a);
        stay.setText(t(a, "Keep playing", "Lanjut main"));
        slant(stay, true);
        stay.setOnClickListener(v -> dialog.dismiss());

        Button exit = new Button(a);
        exit.setText(t(a, "Exit", "Keluar"));
        slant(exit, false);
        exit.setOnClickListener(v -> {
            dialog.dismiss();
            onExit.run();
        });

        LinearLayout.LayoutParams left = new LinearLayout.LayoutParams(0, Math.round(48 * d), 1);
        left.rightMargin = Math.round(8 * d);
        row.addView(stay, left);
        row.addView(exit, new LinearLayout.LayoutParams(0, Math.round(48 * d), 1));

        if (onLayout != null) {
            Button layout = new Button(a);
            layout.setText(t(a, "Touch layout", "Atur tombol sentuh"));
            slant(layout, false);
            layout.setOnClickListener(v -> {
                dialog.dismiss();
                onLayout.run();
            });
            LinearLayout.LayoutParams under = new LinearLayout.LayoutParams(-1, Math.round(44 * d));
            under.topMargin = Math.round(8 * d);
            body.addView(layout, under);
        }

        if (onSaveLog != null) {
            Button log = new Button(a);
            log.setText(t(a, "Save log", "Simpan log"));
            slant(log, false);
            log.setOnClickListener(v -> {
                dialog.dismiss();
                onSaveLog.run();
            });
            LinearLayout.LayoutParams under = new LinearLayout.LayoutParams(-1, Math.round(44 * d));
            under.topMargin = Math.round(8 * d);
            body.addView(log, under);
        }

        dialog.setContentView(root);
        Window w = dialog.getWindow();
        w.setBackgroundDrawable(new ColorDrawable(Color.TRANSPARENT));
        w.setDimAmount(0.7f);
        w.setLayout(Math.round(380 * d), -2);
        return dialog;
    }

    /** A row of original spaceship silhouettes along the top edge. */
    private static final class ShipStrip extends View {
        private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
        private final android.graphics.Path path = new android.graphics.Path();
        // titik dalam kotak 24 x 10, hidung menghadap kanan (sama dengan launcher)
        private static final float[][] SHIPS = {
            {24,5, 14,4, 7,0, 9,4, 2,3, 2,7, 9,6, 7,10, 14,6},
            {24,4, 24,6, 20,8, 16,8, 16,7, 14,7, 14,9, 4,9, 4,7, 1,7, 1,3, 4,3, 4,1, 14,1, 14,3, 16,3, 16,2, 20,2},
            {24,5, 17,3, 13,3, 12,0, 9,0, 9,3, 1,2, 3,5, 1,8, 9,7, 9,10, 12,10, 13,7, 17,7},
            {22,5, 18,2, 8,2, 3,0, 5,4, 2,5, 5,6, 3,10, 8,8, 18,8},
        };
        private static final int[] COLORS = {
            Color.rgb(60, 160, 255), Color.rgb(255, 180, 60), Color.rgb(190, 200, 215), Color.rgb(90, 220, 150),
        };

        ShipStrip(Activity a) {
            super(a);
        }

        @Override
        protected void onDraw(Canvas canvas) {
            canvas.drawColor(Color.rgb(10, 14, 28));
            float u = getHeight() * 0.8f / 10, w = 24 * u, step = w * 1.8f;
            for (int i = 0; i * step < getWidth(); i++) {
                float[] s = SHIPS[i % SHIPS.length];
                float x = i * step + w * 0.4f, y = getHeight() * 0.1f;
                path.reset();
                path.moveTo(x + s[0] * u, y + s[1] * u);
                for (int k = 2; k < s.length; k += 2) {
                    path.lineTo(x + s[k] * u, y + s[k + 1] * u);
                }
                path.close();
                paint.setColor(COLORS[i % COLORS.length]);
                canvas.drawPath(path, paint);
            }
        }
    }

    /** A slanted game-menu button; orange when primary or selected. */
    static void slant(Button b, boolean selected) {
        float density = b.getResources().getDisplayMetrics().density;
        int lean = Math.round(10 * density);
        b.setBackground(new android.graphics.drawable.RippleDrawable(
                android.content.res.ColorStateList.valueOf(Color.argb(90, 255, 255, 255)),
                new SlantDrawable(selected ? ACCENT : Color.rgb(44, 42, 50), lean), null));
        b.setTextColor(selected ? Color.BLACK : Color.WHITE);
        b.setTypeface(android.graphics.Typeface.DEFAULT, android.graphics.Typeface.BOLD_ITALIC);
        b.setGravity(Gravity.CENTER);
        b.setPadding(Math.round(22 * density), Math.round(6 * density),
                Math.round(18 * density), Math.round(6 * density));
        b.setAllCaps(true);
        b.setStateListAnimator(null);
    }

    private static final class SlantDrawable extends android.graphics.drawable.Drawable {
        private final android.graphics.Paint paint =
                new android.graphics.Paint(android.graphics.Paint.ANTI_ALIAS_FLAG);
        private final android.graphics.Path path = new android.graphics.Path();
        private final int lean;

        SlantDrawable(int color, int lean) {
            paint.setColor(color);
            this.lean = lean;
        }

        @Override
        public void draw(android.graphics.Canvas canvas) {
            android.graphics.Rect r = getBounds();
            path.reset();
            path.moveTo(r.left + lean, r.top);
            path.lineTo(r.right, r.top);
            path.lineTo(r.right - lean, r.bottom);
            path.lineTo(r.left, r.bottom);
            path.close();
            canvas.drawPath(path, paint);
        }

        @Override
        public void setAlpha(int alpha) {
            paint.setAlpha(alpha);
        }

        @Override
        public void setColorFilter(android.graphics.ColorFilter filter) {
            paint.setColorFilter(filter);
        }

        @Override
        public int getOpacity() {
            return android.graphics.PixelFormat.TRANSLUCENT;
        }
    }
}
