package org.libsdl.app;

import android.app.Dialog;
import android.content.Context;
import android.content.Intent;
import android.content.pm.ActivityInfo;
import android.graphics.Color;
import android.graphics.Matrix;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.Process;
import android.util.DisplayMetrics;
import android.view.MotionEvent;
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
    // tombol sentuh, dibaca/diisi dari C#
    public static volatile int uiState, shipThrottle, throttle, throttleSeq, fire, skip;
    public static volatile int missile, boost, cruiseSeq, targetSeq, cruiseOn, hasMissile;
    public static volatile int pauseSeq;
    public static volatile int gunsOpen;
    public static volatile int fireDrag, fireDragX, fireDragY;
    public static volatile int pointX = -1, pointY, gotoSeq, pointMode, cancelSeq;
    public static volatile int gyroX, gyroY; // -1000..1000
    private FlancerGyro gyro;
    private FlancerControls controls;
    private int shownState, shownThrottle, shownCruise, shownMissile;
    private final Runnable showControls = new Runnable() {
        @Override
        public void run() {
            if (uiState != shownState || shipThrottle != shownThrottle || cruiseOn != shownCruise
                    || hasMissile != shownMissile) {
                shownMissile = hasMissile;
                shownCruise = cruiseOn;
                shownState = uiState;
                shownThrottle = shipThrottle;
                controls.show(shownState);
            }
            controls.point();
            controls.lift();
            handler.postDelayed(this, 33);
        }
    };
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
    public static volatile Runnable pauseSound, resumeSound; // diisi dari C#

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
        applyResolution();
        if (Build.VERSION.SDK_INT >= 28) { // isi sampai area notch
            WindowManager.LayoutParams lp = getWindow().getAttributes();
            lp.layoutInDisplayCutoutMode = WindowManager.LayoutParams.LAYOUT_IN_DISPLAY_CUTOUT_MODE_SHORT_EDGES;
            getWindow().setAttributes(lp);
        }
        uiState = shipThrottle = throttle = fire = skip = 0;
        missile = boost = cruiseOn = hasMissile = 0;
        pointX = -1;
        controls = new FlancerControls(this);
        gyro = new FlancerGyro(this);
        handler.post(showControls);
        float d = getResources().getDisplayMetrics().density;
        // setelan "FPS" di launcher (default nyala)
        if (getSharedPreferences("gfx", MODE_PRIVATE).getInt("info", 1) == 1) {
            fps = "";
            fpsView = new TextView(this);
            fpsView.setTextColor(Color.GREEN);
            fpsView.setShadowLayer(4, 1, 1, Color.BLACK);
            // di sebelah kiri bar atas
            DisplayMetrics screen = new DisplayMetrics();
            getWindowManager().getDefaultDisplay().getRealMetrics(screen);
            fpsView.setPadding((int) (screen.widthPixels * 0.262f), (int) (screen.heightPixels * 0.015f), 0, 0);
            addContentView(fpsView, new FrameLayout.LayoutParams(-2, -2, Gravity.TOP | Gravity.LEFT));
            handler.post(showFps);
        }
    }

    // game diminimize: suara ikut berhenti
    @Override
    protected void onStop() {
        Runnable r = pauseSound;
        if (r != null) r.run();
        super.onStop();
    }

    @Override
    protected void onStart() {
        super.onStart();
        Runnable r = resumeSound;
        if (r != null) r.run();
    }

    // SDL membagi koordinat sentuh dengan ukuran gambar, jadi diskalakan dulu dari ukuran layar.
    // Harus lewat subclass: SDL memasang ulang pendengar sentuhnya setiap game dilanjutkan.
    @Override
    protected SDLSurface createSDLSurface(Context context) {
        return new SDLSurface(context) {
            @Override
            public boolean onTouch(View view, MotionEvent event) {
                if (view.getWidth() <= 0 || view.getHeight() <= 0) return super.onTouch(view, event);
                Matrix scale = new Matrix();
                scale.setScale(mWidth / view.getWidth(), mHeight / view.getHeight());
                MotionEvent copy = MotionEvent.obtain(event);
                copy.transform(scale);
                boolean used = super.onTouch(view, copy);
                copy.recycle();
                return used;
            }
        };
    }

    // setelan "Resolusi game" di launcher; gambar diperbesar sistem ke layar penuh
    private void applyResolution() {
        int height = getSharedPreferences("gfx", MODE_PRIVATE).getInt("res_h", 0);
        if (height <= 0 || mSurface == null) return;
        DisplayMetrics m = new DisplayMetrics();
        getWindowManager().getDefaultDisplay().getRealMetrics(m);
        int wide = Math.max(m.widthPixels, m.heightPixels);
        int tall = Math.min(m.widthPixels, m.heightPixels);
        if (height >= tall) return;
        int width = Math.round(wide * (float) height / tall) / 2 * 2;
        mSurface.getHolder().setFixedSize(width, height);
        // tanpa ini SurfaceView ikut mengecil ke ukuran gambar (pojok kiri atas)
        mSurface.setLayoutParams(new android.widget.RelativeLayout.LayoutParams(-1, -1));

    }

    @Override
    protected void onResume() {
        super.onResume();
        if (gyro != null) gyro.start();
    }

    @Override
    protected void onPause() {
        if (gyro != null) gyro.stop();
        super.onPause();
    }

    @Override
    protected void onDestroy() {
        handler.removeCallbacks(showFps);
        handler.removeCallbacks(showControls);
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
        if (controls.isEditing()) { // tombol Back saat mengatur tata letak = simpan
            controls.finishEdit(this);
            return;
        }
        if (exitDialog != null && exitDialog.isShowing()) return;
        // "Simpan log" hanya muncul kalau Debug dinyalakan di launcher
        Runnable saveLog = null;
        if (getSharedPreferences("debug", MODE_PRIVATE).getBoolean("all", false)) saveLog = this::pickLogFile;
        exitDialog = FlancerExitDialog.create(this,
                () -> startActivity(new Intent(this, RestartActivity.class).putExtra("pid", Process.myPid())),
                saveLog,
                () -> controls.startEdit(this));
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
        boolean id = getSharedPreferences("ui", MODE_PRIVATE).getBoolean("indonesian", true);
        String message = id ? "Log tersimpan" : "Log saved";
        try {
            report.run(); // C# menulis laporan ke report.txt
            try (OutputStream out = getContentResolver().openOutputStream(data.getData())) {
                try (InputStream in = new FileInputStream(new File(getFilesDir(), "report.txt"))) {
                    byte[] buffer = new byte[65536];
                    for (int n; (n = in.read(buffer)) > 0; ) out.write(buffer, 0, n);
                }
            }
        } catch (Exception e) {
            message = (id ? "Gagal simpan log: " : "Could not save log: ") + e.getMessage();
        }
        Toast.makeText(this, message, Toast.LENGTH_LONG).show();
    }
}
