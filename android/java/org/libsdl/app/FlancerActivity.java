package org.libsdl.app;

import android.app.AlertDialog;
import android.content.Intent;
import android.content.pm.ActivityInfo;
import android.graphics.Color;
import android.os.Build;
import android.os.Bundle;
import android.os.Process;
import android.view.Gravity;
import android.view.KeyEvent;
import android.view.View;
import android.view.WindowManager;
import android.widget.FrameLayout;
import android.widget.TextView;

// Activity game: SDL mengurus layar dan input, isi loop dijalankan dari C#
public class FlancerActivity extends SDLActivity {
    public static volatile Runnable game;
    private AlertDialog exitDialog;

    @Override
    protected String[] getLibraries() {
        return new String[] { "SDL3" };
    }

    @Override
    protected void main() {
        Runnable r = game;
        if (r != null) r.run();
    }

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        if (Build.VERSION.SDK_INT >= 28) { // isi sampai area notch
            WindowManager.LayoutParams lp = getWindow().getAttributes();
            lp.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
            getWindow().setAttributes(lp);
        }
        TextView back = new TextView(this);
        back.setText("‹ LAUNCHER");
        back.setTextColor(Color.WHITE);
        back.setBackgroundColor(0x80000000);
        float d = getResources().getDisplayMetrics().density;
        back.setPadding((int) (14 * d), (int) (6 * d), (int) (14 * d), (int) (6 * d));
        back.setOnClickListener(v -> confirmExit());
        addContentView(back, new FrameLayout.LayoutParams(-2, -2, Gravity.TOP | Gravity.CENTER_HORIZONTAL));
    }

    // SDL mengatur ulang orientasi sesuai jendela; paksa tetap landscape
    @Override
    public void setOrientationBis(int w, int h, boolean resizable, String hint) {
        setRequestedOrientation(ActivityInfo.SCREEN_ORIENTATION_SENSOR_LANDSCAPE);
    }

    @Override
    public void onWindowFocusChanged(boolean focus) {
        super.onWindowFocusChanged(focus);
        if (!focus) return;
        if (Build.VERSION.SDK_INT >= 30) getWindow().setDecorFitsSystemWindows(false);
        getWindow().getDecorView().setSystemUiVisibility(
                View.SYSTEM_UI_FLAG_LAYOUT_STABLE | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN
                | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_FULLSCREEN
                | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION | View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY);
    }

    @Override
    public boolean dispatchKeyEvent(KeyEvent event) {
        if (event.getKeyCode() == KeyEvent.KEYCODE_BACK) {
            if (event.getAction() == KeyEvent.ACTION_UP) confirmExit();
            return true;
        }
        return super.dispatchKeyEvent(event);
    }

    private void confirmExit() {
        if (exitDialog != null && exitDialog.isShowing()) return;
        exitDialog = new AlertDialog.Builder(this)
                .setMessage("Kembali ke launcher? Progres yang belum disimpan akan hilang.")
                .setPositiveButton("Kembali", (dialog, which) -> startActivity(
                        new Intent(this, RestartActivity.class).putExtra("pid", Process.myPid())))
                .setNegativeButton("Batal", null)
                .show();
    }
}
