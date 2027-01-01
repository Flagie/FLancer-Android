using System;
using Stopwatch = System.Diagnostics.Stopwatch;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Opengl;
using Android.OS;
using Android.Views;
using Android.Widget;
using Javax.Microedition.Khronos.Opengles;

namespace FLancer;

// Layar tes OpenGL ES sampai mesin game disambung
[Activity(Label = "FLauncer", ScreenOrientation = ScreenOrientation.SensorLandscape,
    Theme = "@android:style/Theme.Material.NoActionBar.Fullscreen")]
public class MainActivity : Activity
{
    GLSurfaceView gl = null!;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        DebugKit.Init(this);
        var gfx = GetSharedPreferences("gfx", FileCreationMode.Private)!;
        int limit = gfx.GetInt("fps", 1) == 1 ? 30 : 60;
        bool show = gfx.GetInt("info", 1) == 1;
        DebugKit.Log("GAME", $"layar tes GL dibuka, batas {limit} FPS");

        var info = new TextView(this) { TextSize = 14 };
        info.SetTextColor(Android.Graphics.Color.White);
        info.SetPadding(60, 12, 12, 12);

        gl = new GLSurfaceView(this);
        gl.SetEGLContextClientVersion(3);
        gl.SetRenderer(new TestRenderer(this, limit, text => { if (show) RunOnUiThread(() => info.Text = text); }));

        var root = new FrameLayout(this);
        root.AddView(gl);
        root.AddView(info, new FrameLayout.LayoutParams(-2, -2));
        SetContentView(root);
    }

    public override void OnWindowFocusChanged(bool focus)
    {
        base.OnWindowFocusChanged(focus);
        if (focus) LauncherActivity.GoFullscreen(this);
    }

    public override bool DispatchTouchEvent(MotionEvent? e)
    {
        if (e?.Action == MotionEventActions.Down) DebugKit.Log("input", $"sentuh {e.GetX():0},{e.GetY():0}");
        return base.DispatchTouchEvent(e);
    }

    public override bool DispatchKeyEvent(KeyEvent? e)
    {
        if (e?.Action == KeyEventActions.Down) DebugKit.Log("input", $"tombol {e.KeyCode}");
        return base.DispatchKeyEvent(e);
    }

    protected override void OnResume()
    {
        base.OnResume();
        DebugKit.Log("APP", "resume");
        gl.OnResume();
    }

    protected override void OnPause()
    {
        gl.OnPause();
        DebugKit.Log("APP", "pause");
        base.OnPause();
    }
}

class TestRenderer : Java.Lang.Object, GLSurfaceView.IRenderer
{
    const string Vs = @"#version 300 es
uniform float t;
void main() {
    float a = t + float(gl_VertexID) * 2.0944;
    gl_Position = vec4(cos(a) * 0.3, sin(a) * 0.6, 0.0, 1.0);
}";
    const string Fs = @"#version 300 es
precision mediump float;
out vec4 c;
void main() { c = vec4(1.0, 0.59, 0.24, 1.0); }";

    readonly Context context;
    readonly int limit;
    readonly Action<string> show;
    readonly Stopwatch clock = Stopwatch.StartNew();
    readonly double[] frames = new double[120], work = new double[120];
    int program, time, count;
    double last;

    public TestRenderer(Context context, int limit, Action<string> show)
    {
        this.context = context;
        this.limit = limit;
        this.show = show;
    }

    static int Compile(int type, string source)
    {
        int shader = GLES20.GlCreateShader(type);
        GLES20.GlShaderSource(shader, source);
        GLES20.GlCompileShader(shader);
        var ok = new int[1];
        GLES20.GlGetShaderiv(shader, GLES20.GlCompileStatus, ok, 0);
        if (ok[0] == 0) DebugKit.Log("shader", $"COMPILE_FAIL: {GLES20.GlGetShaderInfoLog(shader)}");
        return shader;
    }

    public void OnSurfaceCreated(IGL10? unused, Javax.Microedition.Khronos.Egl.EGLConfig? config)
    {
        DebugKit.Log("gl", $"{GLES20.GlGetString(GLES20.GlRenderer)} | {GLES20.GlGetString(GLES20.GlVersion)}");
        program = GLES20.GlCreateProgram();
        GLES20.GlAttachShader(program, Compile(GLES20.GlVertexShader, Vs));
        GLES20.GlAttachShader(program, Compile(GLES20.GlFragmentShader, Fs));
        GLES20.GlLinkProgram(program);
        var ok = new int[1];
        GLES20.GlGetProgramiv(program, GLES20.GlLinkStatus, ok, 0);
        if (ok[0] == 0) DebugKit.Log("shader", $"LINK_FAIL: {GLES20.GlGetProgramInfoLog(program)}");
        time = GLES20.GlGetUniformLocation(program, "t");
        DebugKit.GlCheck("siapkan shader");
    }

    public void OnSurfaceChanged(IGL10? unused, int width, int height)
    {
        GLES20.GlViewport(0, 0, width, height);
        DebugKit.Log("gl", $"permukaan {width}x{height}");
        last = 0;
        count = 0;
    }

    public void OnDrawFrame(IGL10? unused)
    {
        // batasi FPS
        double wait = last + 1000.0 / limit - clock.Elapsed.TotalMilliseconds;
        if (wait > 1) System.Threading.Thread.Sleep((int)wait);

        double start = clock.Elapsed.TotalMilliseconds;
        GLES20.GlClearColor(0.05f, 0.06f, 0.13f, 1);
        GLES20.GlClear(GLES20.GlColorBufferBit);
        GLES20.GlUseProgram(program);
        GLES20.GlUniform1f(time, (float)(start / 1000));
        GLES20.GlDrawArrays(GLES20.GlTriangles, 0, 3);
        DebugKit.GlCheck("gambar");

        if (last != 0)
        {
            frames[count] = start - last;
            work[count] = clock.Elapsed.TotalMilliseconds - start;
            count++;
        }
        last = start;
        if (count < frames.Length) return;

        double sum = 0, busy = 0, max = 0;
        int slow = 0;
        for (int i = 0; i < count; i++)
        {
            sum += frames[i];
            busy += work[i];
            max = Math.Max(max, work[i]);
            if (frames[i] > 1500.0 / limit) slow++;
        }
        Array.Sort(frames);
        double avg = sum / count;
        var text = $"{1000 / avg:0} FPS";
        if (DebugKit.Enabled)
        {
            DebugKit.Log("fps", $"avg={avg:0.0}ms P90={frames[108]:0.0}ms P99={frames[118]:0.0}ms lambat={slow}");
            DebugKit.Log("bagian", $"gambar rata/maks {busy / count:0.00}/{max:0.00} ms");
            DebugKit.Log("mem", DebugKit.Health(context).Replace("\n", " | "));
            text += $"  {avg:0.0} ms  lambat {slow}";
        }
        show(text);
        count = 0;
    }
}
