package org.libsdl.app;

import android.app.Dialog;
import android.content.Intent;
import android.content.pm.ActivityInfo;
import android.graphics.Color;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.Process;
import android.view.Gravity;
import android.view.KeyEvent;
import android.view.View;
import android.view.WindowManager;
import android.widget.FrameLayout;
import android.widget.TextView;
import android.widget.Toast;

import java.io.File;
import java.io.FileInputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.text.SimpleDateFormat;
import java.util.Date;
import java.util.Locale;

// Activity game: SDL mengurus layar dan input, isi loop dijalankan dari C#
public class FlancerActivity extends SDLActivity {
    public static volatile Runnable game;
    public static volatile String fps = ""; // diisi dari C#
    private TextView fpsView;
    private final Handler handler = new Handler(Looper.getMainLooper());
    private final Runnable showFps = new Runnable() {
        @Override
        public void run() {
            fpsView.setText(fps);
            handler.postDelayed(this, 500);
        }
    };
    private Dialog exitDialog;
    private static final int SAVE_LOG = 4711;
    public static volatile Runnable report;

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
        // setelan "FPS" di launcher (default nyala)
        if (getSharedPreferences("gfx", MODE_PRIVATE).getInt("info", 1) == 1) {
            fps = "";
            fpsView = new TextView(this);
            fpsView.setTextColor(Color.GREEN);
            fpsView.setShadowLayer(4, 1, 1, Color.BLACK);
            fpsView.setPadding((int) (40 * d), (int) (6 * d), 0, 0);
            addContentView(fpsView, new FrameLayout.LayoutParams(-2, -2, Gravity.TOP | Gravity.LEFT));
            handler.post(showFps);
        }
    }

    @Override
    protected void onDestroy() {
        handler.removeCallbacks(showFps);
        super.onDestroy();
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
        exitDialog = FlancerExitDialog.create(this,
                () -> startActivity(new Intent(this, RestartActivity.class).putExtra("pid", Process.myPid())),
                this::pickLogFile);
        exitDialog.show();
    }

    private void pickLogFile() {
        String stamp = new SimpleDateFormat("yyyyMMdd-HHmm", Locale.US).format(new Date());
        startActivityForResult(new Intent(Intent.ACTION_CREATE_DOCUMENT)
                .addCategory(Intent.CATEGORY_OPENABLE)
                .setType("text/plain")
                .putExtra(Intent.EXTRA_TITLE, "flancer-" + stamp + ".txt"), SAVE_LOG);
    }

    @Override
    protected void onActivityResult(int request, int result, Intent data) {
        if (request != SAVE_LOG) {
            super.onActivityResult(request, result, data);
            return;
        }
        if (result != RESULT_OK || data == null || data.getData() == null || report == null) return;
        String message = "Log tersimpan";
        try {
            report.run(); // C# menulis laporan ke report.txt
            try (OutputStream out = getContentResolver().openOutputStream(data.getData())) {
                try (InputStream in = new FileInputStream(new File(getFilesDir(), "report.txt"))) {
                    byte[] buffer = new byte[65536];
                    for (int n; (n = in.read(buffer)) > 0; ) out.write(buffer, 0, n);
                }
            }
        } catch (Exception e) {
            message = "Gagal simpan log: " + e.getMessage();
        }
        Toast.makeText(this, message, Toast.LENGTH_LONG).show();
    }
}
