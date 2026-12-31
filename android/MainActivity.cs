using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Views;
using Android.Widget;

namespace FLancer;

[Activity(Label = "FLancer", MainLauncher = true, ScreenOrientation = ScreenOrientation.SensorLandscape)]
public class MainActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        var text = new TextView(this)
        {
            Text = "FLancer Android\nAPK percobaan pertama. Game belum dimuat.",
            TextSize = 20,
            Gravity = GravityFlags.Center
        };
        SetContentView(text);
    }
}
