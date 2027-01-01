package org.libsdl.app;

import android.app.Activity;
import android.content.Intent;
import android.os.Bundle;
import android.os.Process;

// Jalan di proses terpisah: matikan proses game lalu buka launcher dari awal
public class RestartActivity extends Activity {
    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        Process.killProcess(getIntent().getIntExtra("pid", -1));
        Intent i = getPackageManager().getLaunchIntentForPackage(getPackageName());
        i.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TASK);
        startActivity(i);
        finish();
        Process.killProcess(Process.myPid());
    }
}
