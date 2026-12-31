using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Opengl;
using Android.OS;
using Android.Runtime;

namespace FLancer;

public static class DebugKit
{
    static readonly object Gate = new();
    static string file = "";
    static bool hooked;
    public static bool Enabled = true;
    public static string LogPath => file;

    public static void Init(Context c)
    {
        file = Path.Combine(c.FilesDir!.AbsolutePath, "flancer.log");
        Enabled = c.GetSharedPreferences("debug", FileCreationMode.Private)!.GetBoolean("on", true);
        if (hooked) return;
        hooked = true;
        // Crash selalu dicatat, walau log biasa dimatikan
        AndroidEnvironment.UnhandledExceptionRaiser += (s, e) => Write("CRASH", e.Exception.ToString());
        AppDomain.CurrentDomain.UnhandledException += (s, e) => Write("CRASH", e.ExceptionObject.ToString() ?? "?");
        TaskScheduler.UnobservedTaskException += (s, e) => Write("TASK", e.Exception.ToString());
        if (File.Exists(file) && new FileInfo(file).Length > 2_000_000) File.Delete(file);
        Log("APP", "mulai");
    }

    public static void Log(string tag, string msg)
    {
        if (Enabled) Write(tag, msg);
    }

    static void Write(string tag, string msg)
    {
        try
        {
            lock (Gate) File.AppendAllText(file, $"{DateTime.Now:MM-dd HH:mm:ss.fff} [{tag}] {msg}\n");
        }
        catch (IOException) { }
    }

    public static string DeviceInfo(Context c)
    {
        var am = (ActivityManager)c.GetSystemService(Context.ActivityService)!;
        var mem = new ActivityManager.MemoryInfo();
        am.GetMemoryInfo(mem);
        var dm = c.Resources!.DisplayMetrics!;
        var ver = c.PackageManager!.GetPackageInfo(c.PackageName!, 0)!.VersionName;
        return $"FLancer {ver}\n" +
               $"HP: {Build.Manufacturer} {Build.Model}\n" +
               $"Android: {Build.VERSION.Release} (API {(int)Build.VERSION.SdkInt})\n" +
               $"ABI: {string.Join(", ", Build.SupportedAbis!)}\n" +
               $"OpenGL ES: {am.DeviceConfigurationInfo!.GlEsVersion}\n" +
               $"RAM: {mem.AvailMem >> 20} MB bebas dari {mem.TotalMem >> 20} MB\n" +
               $"Layar: {dm.WidthPixels}x{dm.HeightPixels}\n" +
               $"Ruang kosong: {c.FilesDir!.UsableSpace >> 20} MB\n" +
               $"GPU: {GpuInfo()}\n" +
               Health(c);
    }

    // Padanan dbg_memory + nr_thermal
    public static string Health(Context c)
    {
        var mem = "?";
        try
        {
            mem = string.Join(", ", File.ReadLines("/proc/self/status")
                .Where(l => l.StartsWith("VmRSS") || l.StartsWith("VmSize"))
                .Select(l => l.Replace("\t", " ")));
        }
        catch (IOException) { }
        var heat = "?";
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
            heat = ((PowerManager)c.GetSystemService(Context.PowerService)!).CurrentThermalStatus.ToString();
        return $"Memori app: {mem}\nSuhu: {heat}";
    }

    // Padanan dbg_gpu_info: konteks EGL sementara
    static string GpuInfo()
    {
        var dpy = EGL14.EglGetDisplay(EGL14.EglDefaultDisplay)!;
        var v = new int[2];
        if (!EGL14.EglInitialize(dpy, v, 0, v, 1)) return "EGL gagal";
        var cfg = new Android.Opengl.EGLConfig[1];
        var n = new int[1];
        // 0x3040 = EGL_RENDERABLE_TYPE, 0x40 = bit ES3
        EGL14.EglChooseConfig(dpy, new[] { 0x3040, 0x40, EGL14.EglSurfaceType, EGL14.EglPbufferBit, EGL14.EglNone }, 0, cfg, 0, 1, n, 0);
        if (n[0] == 0) return "tidak ada konfigurasi ES3";
        var ctx = EGL14.EglCreateContext(dpy, cfg[0], EGL14.EglNoContext, new[] { EGL14.EglContextClientVersion, 3, EGL14.EglNone }, 0)!;
        var sur = EGL14.EglCreatePbufferSurface(dpy, cfg[0], new[] { EGL14.EglWidth, 1, EGL14.EglHeight, 1, EGL14.EglNone }, 0)!;
        EGL14.EglMakeCurrent(dpy, sur, sur, ctx);
        var text = $"{GLES20.GlGetString(GLES20.GlRenderer)} | {GLES20.GlGetString(GLES20.GlVersion)}";
        EGL14.EglMakeCurrent(dpy, EGL14.EglNoSurface, EGL14.EglNoSurface, EGL14.EglNoContext);
        EGL14.EglDestroySurface(dpy, sur);
        EGL14.EglDestroyContext(dpy, ctx);
        return text;
    }

    public static string Report(Context c)
    {
        var sb = new StringBuilder("=== PERANGKAT ===\n").AppendLine(DeviceInfo(c));
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            // Menangkap juga crash native dan app yang dimatikan sistem
            sb.AppendLine("\n=== KELUAR TERAKHIR ===");
            var am = (ActivityManager)c.GetSystemService(Context.ActivityService)!;
            foreach (var x in am.GetHistoricalProcessExitReasons(c.PackageName, 0, 5))
                sb.AppendLine($"{DateTimeOffset.FromUnixTimeMilliseconds(x.Timestamp).LocalDateTime}: {x.Reason} {x.Description}");
        }
        sb.AppendLine("\n=== LOG APP ===");
        if (File.Exists(file)) sb.AppendLine(File.ReadAllText(file));
        sb.AppendLine("\n=== LOGCAT ===");
        try
        {
            var p = Java.Lang.Runtime.GetRuntime()!.Exec(new[] { "logcat", "-d", "-t", "600" })!;
            using var r = new StreamReader(p.InputStream!);
            sb.AppendLine(r.ReadToEnd());
        }
        catch (Exception e) { sb.AppendLine(e.Message); }
        return sb.ToString();
    }

    public static void Clear()
    {
        lock (Gate) File.Delete(file);
    }
}
