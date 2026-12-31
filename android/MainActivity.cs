using System;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Widget;

namespace FLancer;

[Activity(Label = "FLancer", ScreenOrientation = ScreenOrientation.SensorLandscape,
    Theme = "@android:style/Theme.Material.NoActionBar.Fullscreen")]
public class MainActivity : Activity, Choreographer.IFrameCallback
{
    readonly double[] frames = new double[120];
    int count;
    long last;
    TextView fps = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        DebugKit.Init(this);
        DebugKit.Log("GAME", "layar game dibuka (engine belum disambung)");
        var root = new FrameLayout(this);
        root.AddView(new TextView(this) { Text = "FLancer Android\nGame belum dimuat.", TextSize = 20, Gravity = GravityFlags.Center });
        fps = new TextView(this) { TextSize = 14 };
        if (GetSharedPreferences("debug", FileCreationMode.Private)!.GetBoolean("fps", false))
            root.AddView(fps, new FrameLayout.LayoutParams(-2, -2));
        SetContentView(root);
    }

    protected override void OnResume()
    {
        base.OnResume();
        last = 0;
        count = 0;
        Choreographer.Instance!.PostFrameCallback(this);
    }

    protected override void OnPause()
    {
        Choreographer.Instance!.RemoveFrameCallback(this);
        base.OnPause();
    }

    // Padanan dbg_framestats: tiap 120 frame catat rata-rata, P90, P99
    public void DoFrame(long now)
    {
        if (last != 0) frames[count++] = (now - last) / 1e6;
        last = now;
        if (count == frames.Length)
        {
            double sum = 0;
            foreach (var f in frames) sum += f;
            Array.Sort(frames);
            var avg = sum / count;
            fps.Text = $"{1000 / avg:0} FPS";
            DebugKit.Log("fps", $"avg={avg:0.0}ms P90={frames[107]:0.0}ms P99={frames[118]:0.0}ms");
            DebugKit.Log("mem", DebugKit.Health(this).Replace("\n", " | "));
            count = 0;
        }
        Choreographer.Instance!.PostFrameCallback(this);
    }
}
