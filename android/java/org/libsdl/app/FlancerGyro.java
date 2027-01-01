package org.libsdl.app;

import android.app.Activity;
import android.content.Context;
import android.content.SharedPreferences;
import android.hardware.Sensor;
import android.hardware.SensorEvent;
import android.hardware.SensorEventListener;
import android.hardware.SensorManager;
import android.view.Surface;

// Kemudi gyro: miringkan HP dari posisi awal, kapal berbelok seperti stik
class FlancerGyro implements SensorEventListener {
    private static final float DEAD = 2f; // derajat

    private final Activity activity;
    private final SensorManager manager;
    private final Sensor sensor;
    private final float full; // derajat untuk belok penuh
    private final float[] vector = new float[4], matrix = new float[9];
    private float neutralX, neutralY;
    private boolean centered;

    FlancerGyro(Activity activity) {
        this.activity = activity;
        SharedPreferences gfx = activity.getSharedPreferences("gfx", Context.MODE_PRIVATE);
        int level = Math.max(0, Math.min(3, gfx.getInt("gyrosens", 1)));
        full = new float[] { 35, 25, 18, 12 }[level];
        manager = (SensorManager) activity.getSystemService(Context.SENSOR_SERVICE);
        sensor = gfx.getInt("gyro", 0) == 1 ? manager.getDefaultSensor(Sensor.TYPE_GAME_ROTATION_VECTOR) : null;
    }

    void start() {
        centered = false;
        if (sensor != null) manager.registerListener(this, sensor, SensorManager.SENSOR_DELAY_GAME);
    }

    void stop() {
        if (sensor != null) manager.unregisterListener(this);
        FlancerActivity.gyroX = FlancerActivity.gyroY = 0;
    }

    @Override
    public void onSensorChanged(SensorEvent event) {
        // di luar mode terbang: posisi awal diambil ulang saat terbang lagi
        if (FlancerActivity.uiState != 1) {
            centered = false;
            FlancerActivity.gyroX = FlancerActivity.gyroY = 0;
            return;
        }
        System.arraycopy(event.values, 0, vector, 0, Math.min(4, event.values.length));
        SensorManager.getRotationMatrixFromVector(matrix, vector);
        // arah "atas" dunia dilihat dari layar landscape
        boolean flipped = activity.getWindowManager().getDefaultDisplay().getRotation() == Surface.ROTATION_270;
        float right = flipped ? matrix[7] : -matrix[7];
        float up = flipped ? -matrix[6] : matrix[6];
        float x = (float) Math.toDegrees(Math.asin(Math.max(-1, Math.min(1, -right))));
        float y = (float) Math.toDegrees(Math.atan2(matrix[8], up));
        if (!centered) {
            neutralX = x;
            neutralY = y;
            centered = true;
        }
        FlancerActivity.gyroX = scale(x - neutralX);
        FlancerActivity.gyroY = scale(y - neutralY); // positif = hidung turun
    }

    private int scale(float degrees) {
        while (degrees > 180) degrees -= 360;
        while (degrees < -180) degrees += 360;
        float v = Math.max(0, Math.abs(degrees) - DEAD) / (full - DEAD);
        return Math.round(Math.copySign(Math.min(1, v), degrees) * 1000);
    }

    @Override
    public void onAccuracyChanged(Sensor s, int accuracy) {
    }
}
