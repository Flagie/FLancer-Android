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
        Enabled = c.GetSharedPreferences("debug", FileCreationMode.Private)!.GetBoolean("all", false);
        if (hooked) return;
        hooked = true;
        // Crash selalu dicatat, walau log biasa dimatikan
        AndroidEnvironment.UnhandledExceptionRaiser += (s, e) => Write("CRASH", e.Exception.ToString());
        AppDomain.CurrentDomain.UnhandledException += (s, e) => Write("CRASH", e.ExceptionObject.ToString() ?? "?");
        TaskScheduler.UnobservedTaskException += (s, e) => Write("TASK", e.Exception.ToString());
        if (File.Exists(file) && new FileInfo(file).Length > 2_000_000) File.Delete(file);
        try { KeepLastCrash(c); }
        catch (Exception e) { Write("CRASH", "gagal menyimpan catatan: " + e.Message); }
        Log("APP", "mulai");
        DebugAudio.CheckLibraries();
    }

    // Penanda "playing" masih ada = sesi main terakhir tidak ditutup dengan normal.
    // Simpan buktinya sekarang, sebelum tertimpa sesi berikutnya. Berlaku walau Debug mati.
    static void KeepLastCrash(Context c)
    {
        var dir = c.FilesDir!.AbsolutePath;
        var marker = Path.Combine(dir, "playing");
        if (!File.Exists(marker)) return;
        var sb = new StringBuilder($"Sesi main mulai {File.ReadAllText(marker)} tidak ditutup normal.\n");
        File.Delete(marker);
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) ExitReasons(c, sb);
        var engine = Path.Combine(dir, "engine.log");
        if (File.Exists(engine))
        {
            var log = File.ReadAllText(engine);
            sb.AppendLine("--- log mesin ---").AppendLine(log.Length > 30_000 ? log[^30_000..] : log);
        }
        sb.AppendLine("--- logcat ---").AppendLine(Logcat("1500"));
        File.WriteAllText(Path.Combine(dir, "crash.txt"), sb.ToString());
    }

    [System.Runtime.Versioning.SupportedOSPlatform("android30.0")]
    static void ExitReasons(Context c, StringBuilder sb)
    {
        var am = (ActivityManager)c.GetSystemService(Context.ActivityService)!;
        foreach (var x in am.GetHistoricalProcessExitReasons(c.PackageName, 0, 5))
            sb.AppendLine($"{DateTimeOffset.FromUnixTimeMilliseconds(x.Timestamp).LocalDateTime}: " +
                          $"{x.Reason} status={x.Status} memori={x.Rss >> 10}MB {x.Description}");
    }

    static string Logcat(string lines)
    {
        try
        {
            var p = Java.Lang.Runtime.GetRuntime()!.Exec(new[] { "logcat", "-d", "-t", lines })!;
            using var r = new StreamReader(p.InputStream!);
            return r.ReadToEnd();
        }
        catch (Exception e) { return e.Message; }
    }

    public static void Crash(string msg) => Write("CRASH", msg);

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
               AudioInfo(c) + "\n" +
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
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
            heat += $" headroom={((PowerManager)c.GetSystemService(Context.PowerService)!).GetThermalHeadroom(0):0.00}";
        return $"Memori app: {mem}\nSuhu: {heat}\nCPU MHz: {CpuMhz()}";
    }

    static string CpuMhz()
    {
        var list = new System.Collections.Generic.List<string>();
        for (int i = 0; i < Java.Lang.Runtime.GetRuntime()!.AvailableProcessors(); i++)
        {
            try { list.Add((long.Parse(File.ReadAllText($"/sys/devices/system/cpu/cpu{i}/cpufreq/scaling_cur_freq").Trim()) / 1000).ToString()); }
            catch (Exception) { list.Add("?"); }
        }
        return string.Join(" ", list);
    }

    static string AudioInfo(Context c)
    {
        var a = (Android.Media.AudioManager)c.GetSystemService(Context.AudioService)!;
        return $"Audio: {a.GetProperty(Android.Media.AudioManager.PropertyOutputSampleRate)} Hz, " +
               $"buffer {a.GetProperty(Android.Media.AudioManager.PropertyOutputFramesPerBuffer)} frame";
    }

    // Padanan dbg_gl_check
    public static void GlCheck(string where)
    {
        int err;
        while ((err = GLES20.GlGetError()) != GLES20.GlNoError) Log("gl", $"GL_ERROR 0x{err:x} di {where}");
    }

    // Padanan dbg_gpu_info: konteks EGL sementara
    public static string GpuInfo(bool full = false)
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
        var text = $"{GLES20.GlGetString(GLES20.GlVendor)} {GLES20.GlGetString(GLES20.GlRenderer)} | {GLES20.GlGetString(GLES20.GlVersion)}";
        if (full)
        {
            var max = new int[1];
            GLES20.GlGetIntegerv(GLES20.GlMaxTextureSize, max, 0);
            var ext = GLES20.GlGetString(GLES20.GlExtensions) ?? "";
            string Has(string name) => ext.Contains(name) ? "ya" : "TIDAK";
            text += $"\nGLSL: {GLES20.GlGetString(GLES20.GlShadingLanguageVersion)}\nTekstur maks: {max[0]}" +
                    $"\nS3TC/DXT: {Has("texture_compression_s3tc")}\nASTC: {Has("texture_compression_astc_ldr")}" +
                    $"\n\nEkstensi:\n{ext.Replace(' ', '\n')}";
        }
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
            ExitReasons(c, sb);
        }
        var crash = Path.Combine(c.FilesDir!.AbsolutePath, "crash.txt");
        if (File.Exists(crash))
            sb.AppendLine("\n=== CRASH TERAKHIR ===").AppendLine(File.ReadAllText(crash));
        sb.AppendLine("\n=== AUDIO ===").AppendLine(DebugAudio.Status(c));
        sb.AppendLine("=== OPENGL ES ===").AppendLine(GpuInfo(true));
        sb.AppendLine("\n=== LOG APP ===");
        if (File.Exists(file)) sb.AppendLine(File.ReadAllText(file));
        var engine = Path.Combine(c.FilesDir!.AbsolutePath, "engine.log");
        sb.AppendLine("\n=== LOG MESIN ===");
        if (File.Exists(engine))
        {
            using var fs = new FileStream(engine, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(fs);
            var log = reader.ReadToEnd();
            sb.AppendLine(log.Length > 100_000 ? log[^100_000..] : log);
        }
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
