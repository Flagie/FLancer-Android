package org.libsdl.app;

import android.app.Activity;
import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Paint;
import android.graphics.drawable.GradientDrawable;
import android.util.DisplayMetrics;
import android.view.Gravity;
import android.view.MotionEvent;
import android.view.View;
import android.widget.FrameLayout;
import android.widget.TextView;

// Tombol sentuh: tuas gas, TEMBAK, dan SKIP cutscene
class FlancerControls {
    private final Throttle lever;
    private final TextView fire, skip;

    FlancerControls(Activity activity) {
        DisplayMetrics m = new DisplayMetrics();
        activity.getWindowManager().getDefaultDisplay().getRealMetrics(m);
        int h = Math.min(m.widthPixels, m.heightPixels);

        lever = new Throttle(activity);
        add(activity, lever, h * 13 / 100, h * 46 / 100, Gravity.TOP | Gravity.RIGHT, h * 2 / 100, h * 14 / 100);

        fire = button(activity, "TEMBAK", h * 0.028f, true);
        fire.setOnTouchListener((v, e) -> {
            int a = e.getActionMasked();
            boolean down = a != MotionEvent.ACTION_UP && a != MotionEvent.ACTION_CANCEL;
            FlancerActivity.fire = down ? 1 : 0;
            v.setAlpha(down ? 1f : 0.75f);
            return true;
        });
        add(activity, fire, h * 20 / 100, h * 20 / 100, Gravity.BOTTOM | Gravity.RIGHT, h * 53 / 100, h * 8 / 100);

        skip = button(activity, "SKIP >>", h * 0.03f, false);
        skip.setOnClickListener(v -> FlancerActivity.skip = 1);
        add(activity, skip, h * 24 / 100, h * 10 / 100, Gravity.BOTTOM | Gravity.RIGHT, h * 4 / 100, h * 2 / 100);
        show(0);
    }

    private static TextView button(Context context, String text, float size, boolean round) {
        TextView view = new TextView(context);
        view.setText(text);
        view.setTextColor(Color.WHITE);
        view.setTextSize(0, size);
        view.setGravity(Gravity.CENTER);
        view.setAlpha(0.75f);
        GradientDrawable shape = new GradientDrawable();
        shape.setColor(0x80102040);
        shape.setStroke(3, 0xFF40C0E0);
        if (round) shape.setShape(GradientDrawable.OVAL);
        else shape.setCornerRadius(20);
        view.setBackground(shape);
        return view;
    }

    private static void add(Activity activity, View view, int w, int h, int gravity, int x, int y) {
        FrameLayout.LayoutParams lp = new FrameLayout.LayoutParams(w, h, gravity);
        if ((gravity & Gravity.BOTTOM) == Gravity.BOTTOM) lp.setMargins(0, 0, x, y);
        else lp.setMargins(0, y, x, 0);
        activity.addContentView(view, lp);
    }

    void show(int state) {
        int flight = state == 1 ? View.VISIBLE : View.GONE;
        if (state != 1) {
            FlancerActivity.fire = 0;
            fire.setAlpha(0.75f);
            lever.release();
        }
        lever.setVisibility(flight);
        fire.setVisibility(flight);
        skip.setVisibility(state == 2 ? View.VISIBLE : View.GONE);
        lever.invalidate();
    }

    // Atas = maju penuh, garis 0 = berhenti, di bawah garis = mundur (selama ditahan)
    private static class Throttle extends View {
        private static final float ZERO = 0.75f; // posisi angka 0 dari atas
        private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
        private boolean touching;

        Throttle(Context context) {
            super(context);
            setAlpha(0.8f);
        }

        @Override
        public boolean onTouchEvent(MotionEvent e) {
            int a = e.getActionMasked();
            if (a == MotionEvent.ACTION_UP || a == MotionEvent.ACTION_CANCEL) {
                release();
            } else {
                touching = true;
                float pos = Math.max(0, Math.min(1, e.getY() / getHeight()));
                float v = pos <= ZERO ? (ZERO - pos) / ZERO : -(pos - ZERO) / (1 - ZERO);
                if (Math.abs(v) < 0.06f) v = 0;
                send(Math.round(v * 1000));
            }
            invalidate();
            return true;
        }

        void release() {
            touching = false;
            if (FlancerActivity.throttle < 0) send(0); // lepas dari mundur = berhenti
        }

        private void send(int value) {
            FlancerActivity.throttle = value;
            FlancerActivity.throttleSeq++;
        }

        @Override
        protected void onDraw(Canvas c) {
            float w = getWidth(), h = getHeight(), zero = h * ZERO;
            int value = touching ? FlancerActivity.throttle : FlancerActivity.shipThrottle;
            paint.setStyle(Paint.Style.FILL);
            paint.setColor(0x80102040);
            c.drawRoundRect(0, 0, w, h, 20, 20, paint);
            float y = value >= 0 ? zero - zero * value / 1000f : zero - (h - zero) * value / 1000f;
            paint.setColor(value >= 0 ? 0x9040C0E0 : 0x90E08040);
            c.drawRect(w * 0.3f, Math.min(y, zero), w * 0.7f, Math.max(y, zero), paint);
            paint.setColor(Color.WHITE);
            c.drawRect(0, zero - 2, w, zero + 2, paint);
            c.drawRoundRect(w * 0.08f, y - h * 0.025f, w * 0.92f, y + h * 0.025f, 12, 12, paint);
            paint.setTextSize(w * 0.24f);
            paint.setTextAlign(Paint.Align.CENTER);
            c.drawText("GAS", w / 2, w * 0.32f, paint);
            c.drawText("MUNDUR", w / 2, h - w * 0.1f, paint);
        }
    }
}
