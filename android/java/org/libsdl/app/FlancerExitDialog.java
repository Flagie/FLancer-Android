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
        root.addView(new Checker(a), new LinearLayout.LayoutParams(-1, Math.round(14 * d)));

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

    /** The checkered flag strip along the top edge. */
    private static final class Checker extends View {
        private final Paint paint = new Paint();

        Checker(Activity a) {
            super(a);
        }

        @Override
        protected void onDraw(Canvas canvas) {
            int size = Math.max(1, getHeight() / 2);
            for (int row = 0; row < 2; row++) {
                for (int col = 0; col * size < getWidth(); col++) {
                    paint.setColor((row + col) % 2 == 0 ? Color.WHITE : Color.BLACK);
                    canvas.drawRect(col * size, row * size,
                            (col + 1) * size, (row + 1) * size, paint);
                }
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
