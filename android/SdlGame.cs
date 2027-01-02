using System;
using System.IO;
using System.Runtime.InteropServices;
using LibreLancer;
using LibreLancer.Graphics;
using Android.Content;
using Android.Runtime;

namespace FLancer;

// Menjalankan mesin Librelancer di thread utama SDL.
class SdlGame : Java.Lang.Object, Java.Lang.IRunnable
{
    const string ActivityName = "org/libsdl/app/FlancerActivity";

    public static void Start(Context context)
    {
        var debug = context.GetSharedPreferences("debug", FileCreationMode.Private)!;
        LibreLancer.Interface.UiDebug.Inspect = debug.GetBoolean("all", false);
        LibreLancer.Interface.UiDebug.ScreenName = debug.GetBoolean("all", false);
        LibreLancer.Interface.UiDebug.Dialog = debug.GetBoolean("all", false);
        LibreLancer.Interface.UiDebug.Touch = debug.GetBoolean("all", false);
        var logging = debug.GetBoolean("all", false);
        LibreLancer.PerfLog.Enabled = logging;
        var app = context.ApplicationContext!;
        LibreLancer.PerfLog.Device = () => DebugKit.Health(app);
        // log mati: hanya error mesin yang masih dicatat
        FLLog.MinimumSeverity = logging ? LogSeverity.Info : LogSeverity.Error;

        var gfx = context.GetSharedPreferences("gfx", FileCreationMode.Private)!;
        // "Tekstur hemat": batasi tekstur besar (mod HD) ke 1024 piksel
        LibreLancer.ImageLib.DDS.MaxSize = gfx.GetInt("texsaver", 1) == 1 ? 1024 : 0;
        // "Cache berkas" Auto: hanya dipakai kalau data game ada di kartu SD / penyimpanan luar
        var dataFolder = DataRoot(context);
        var cacheDir = Path.Combine(context.CacheDir!.AbsolutePath, "berkas");
        var useCache = gfx.GetInt("filecache", 1) == 1 && IsExternal(dataFolder);
        LibreLancer.Resources.FileCache.Directory = useCache ? cacheDir : null;
        // tidak dipakai: salinan lama dibuang supaya tidak memakan ruang
        if (!useCache) System.Threading.Tasks.Task.Run(() => DeleteCache(cacheDir));
        DebugKit.Log("game", $"cache berkas: {(useCache ? "nyala" : "mati")}");
        AssistOptions.AutoAim = gfx.GetInt("autoaim", 1) == 1;
        AssistOptions.AutoFire = gfx.GetInt("autofire", 1) == 1;
        AssistOptions.AutoRoute = gfx.GetInt("autoroute", 1) == 1;
        LibreLancer.Server.WingmanSettings.Count = gfx.GetInt("wingman", 0);
        // 2 (Jauh) sama dengan bawaan sebelumnya
        AssistOptions.DrawScale = gfx.GetInt("drawdist", 2) switch { 0 => 0.5f, 1 => 0.75f, _ => 1f };
        DebugKit.Log("gfx", $"jarak gambar x{AssistOptions.DrawScale}");
        DebugKit.Log("dock", "keluar base mengikuti ruas jalur");
        AssistOptions.ModernContacts = gfx.GetInt("contacts", 1) == 1;
        AssistOptions.ContactPosition = gfx.GetInt("contactpos", 0);
        LibreLancer.Game.FrameLimit = gfx.GetInt("fpslimit", 45);

        var cls = JNIEnv.FindClass(ActivityName);
        var field = JNIEnv.GetStaticFieldID(cls, "game", "Ljava/lang/Runnable;");
        var report = new LogReport(context.ApplicationContext!);
        JNIEnv.SetStaticField(cls, JNIEnv.GetStaticFieldID(cls, "report", "Ljava/lang/Runnable;"), report.Handle);
        GC.KeepAlive(report);
        var pause = new SoundSwitch(true);
        var resume = new SoundSwitch(false);
        JNIEnv.SetStaticField(cls, JNIEnv.GetStaticFieldID(cls, "pauseSound", "Ljava/lang/Runnable;"), pause.Handle);
        JNIEnv.SetStaticField(cls, JNIEnv.GetStaticFieldID(cls, "resumeSound", "Ljava/lang/Runnable;"), resume.Handle);
        GC.KeepAlive(pause);
        GC.KeepAlive(resume);
        var game = new SdlGame(context.FilesDir!.AbsolutePath, dataFolder);
        JNIEnv.SetStaticField(cls, field, game.Handle);
        game.anisotropy = new[] { 0, 4, 8 }[Math.Clamp(gfx.GetInt("filter", 0), 0, 2)];
        game.antialias = new[] { AntialiasMode.None, AntialiasMode.MSAA2x, AntialiasMode.MSAA4x }[Math.Clamp(gfx.GetInt("aa", 0), 0, 2)];
        game.perPixelLighting = gfx.GetInt("perpixel", 0) == 1;
        TouchControls.Sensitivity = new[] { 0.7f, 1f, 1.35f, 1.75f }[Math.Clamp(gfx.GetInt("tsens", 1), 0, 3)];
        GC.KeepAlive(game);
        context.StartActivity(new Intent().SetClassName(context, ActivityName.Replace('/', '.')));
    }

    readonly string filesDir;
    readonly string? dataRoot;
    int anisotropy;
    bool perPixelLighting;
    AntialiasMode antialias;

    SdlGame(string filesDir, string? dataRoot)
    {
        this.filesDir = filesDir;
        this.dataRoot = dataRoot;
    }

    // /storage/emulated = memori internal; /storage/XXXX-XXXX = kartu SD atau USB
    static bool IsExternal(string? path) =>
        path != null &&
        (path.StartsWith("/storage/", StringComparison.Ordinal) &&
         !path.StartsWith("/storage/emulated/", StringComparison.Ordinal) &&
         !path.StartsWith("/storage/self/", StringComparison.Ordinal) ||
         path.StartsWith("/mnt/media_rw/", StringComparison.Ordinal));

    static void DeleteCache(string dir)
    {
        try
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            DebugKit.Log("game", "cache lama gagal dihapus: " + e.Message);
        }
    }

    public static string? ChosenFolder(Context context) =>
        context.GetSharedPreferences("data", FileCreationMode.Private)!.GetString("folder", null);

    // folder pilihan pemain didahulukan (dibaca langsung), kalau tidak ada pakai hasil impor ZIP
    public static string? DataRoot(Context context)
    {
        var folder = ChosenFolder(context);
        return (folder == null ? null : FindData(folder)) ??
               FindData(Path.Combine(context.FilesDir!.AbsolutePath, "freelancer"));
    }

    public void Run()
    {
        try { Loop(); }
        catch (Exception e)
        {
            DebugKit.Log("CRASH", e.ToString());
            LibreLancer.FLLog.Flush();
            Android.OS.Process.KillProcess(Android.OS.Process.MyPid()); // hentikan juga suara yang masih jalan
        }
    }

    void Loop()
    {
        DebugKit.Log("sdl", "mulai");
        SDL_SetMainReady();
        AllowReopen();

        // harus diisi sebelum kelas Platform milik mesin dipakai pertama kali
        Android.Systems.Os.Setenv("librelancer_renderer", "gles", true);

        var root = dataRoot;
        if (root == null) { DebugKit.Log("game", "data tidak ditemukan, pilih folder game atau impor ZIP dulu"); return; }
        DebugKit.Log("game", $"data: {root}");

        if (LibreLancer.PerfLog.Enabled)
            FLLog.CreateSpewFile(Path.Combine(filesDir, "engine.log"));
        var config = GameConfig.Create(true, () => Path.Combine(filesDir, "librelancer.ini"));
        config.FreelancerPath = root;
        config.Settings.Anisotropy = anisotropy;
        config.Settings.Antialias = (int)antialias;
        config.Settings.PerPixelLighting = perPixelLighting;
        try
        {
            var engine = new FreelancerGame(config);
            var cls = JNIEnv.FindClass(ActivityName);
            var field = JNIEnv.GetStaticFieldID(cls, "fps", "Ljava/lang/String;");
            using var meter = new System.Threading.Timer(_ =>
            {
                using var text = new Java.Lang.String($"{engine.RenderFrequency:0} FPS");
                JNIEnv.SetStaticField(cls, field, text.Handle);
            }, null, 1000, 500);
            TouchLink(cls);
            DebugKit.Log("perf", "pencatat waktu aktif, ringkasan tiap 10 detik");
            var marker = Path.Combine(filesDir, "playing");
            File.WriteAllText(marker, DateTime.Now.ToString("MM-dd HH:mm:ss"));
            DebugKit.Log("dock", "jalur lurus keluar dock dan masuk ring");
            DebugKit.Log("ui", "teks tawaran misi di bar aktif");
            engine.Run();
            File.Delete(marker); // sampai di sini = mesin berhenti dengan normal
        }
        catch (Exception e)
        {
            DebugKit.Crash("mesin berhenti: " + e);
            throw;
        }
        finally
        {
            FLLog.Flush();
            AllowReopen(); // SDL_Quit di mesin menghapus semua hint
        }
        DebugKit.Log("sdl", "selesai");
    }

    // tombol sentuh digambar Java, nilainya dipakai mesin tiap frame
    static void TouchLink(IntPtr cls)
    {
        IntPtr Id(string name) => JNIEnv.GetStaticFieldID(cls, name, "I");
        IntPtr state = Id("uiState"), ship = Id("shipThrottle"), value = Id("throttle"),
            seq = Id("throttleSeq"), fire = Id("fire"), skip = Id("skip"),
            missile = Id("missile"), boost = Id("boost"), cruise = Id("cruiseSeq"), target = Id("targetSeq"),
            cruiseOn = Id("cruiseOn"), hasMissile = Id("hasMissile"), pause = Id("pauseSeq"), guns = Id("gunsOpen"), fdrag = Id("fireDrag"), fx = Id("fireDragX"), fy = Id("fireDragY"),
            gyroX = Id("gyroX"), gyroY = Id("gyroY"), padX = Id("padX"), padY = Id("padY"),
            pointX = Id("pointX"), pointY = Id("pointY"), go = Id("gotoSeq"),
            mode = Id("pointMode"), cancel = Id("cancelSeq");
        TouchControls.Sync = () =>
        {
            JNIEnv.SetStaticField(cls, state, TouchControls.State);
            JNIEnv.SetStaticField(cls, pointX, TouchControls.PointX);
            JNIEnv.SetStaticField(cls, pointY, TouchControls.PointY);
            TouchControls.GotoSeq = JNIEnv.GetStaticIntField(cls, go);
            JNIEnv.SetStaticField(cls, mode, TouchControls.PointMode);
            TouchControls.CancelSeq = JNIEnv.GetStaticIntField(cls, cancel);
            JNIEnv.SetStaticField(cls, ship, TouchControls.ShipThrottle);
            TouchControls.Throttle = JNIEnv.GetStaticIntField(cls, value);
            TouchControls.ThrottleSeq = JNIEnv.GetStaticIntField(cls, seq);
            TouchControls.Fire = JNIEnv.GetStaticIntField(cls, fire) != 0;
            TouchControls.GyroX = Math.Clamp(JNIEnv.GetStaticIntField(cls, gyroX) + JNIEnv.GetStaticIntField(cls, padX), -1000, 1000);
            TouchControls.GyroY = Math.Clamp(JNIEnv.GetStaticIntField(cls, gyroY) + JNIEnv.GetStaticIntField(cls, padY), -1000, 1000);
            TouchControls.Missile = JNIEnv.GetStaticIntField(cls, missile) != 0;
            TouchControls.Boost = JNIEnv.GetStaticIntField(cls, boost) != 0;
            TouchControls.CruiseSeq = JNIEnv.GetStaticIntField(cls, cruise);
            TouchControls.TargetSeq = JNIEnv.GetStaticIntField(cls, target);
            TouchControls.PauseSeq = JNIEnv.GetStaticIntField(cls, pause);
            JNIEnv.SetStaticField(cls, cruiseOn, TouchControls.CruiseOn ? 1 : 0);
            JNIEnv.SetStaticField(cls, guns, TouchControls.GunsOpen ? 1 : 0);
            TouchControls.FireDrag = JNIEnv.GetStaticIntField(cls, fdrag) != 0;
            TouchControls.FireDragX = JNIEnv.GetStaticIntField(cls, fx);
            TouchControls.FireDragY = JNIEnv.GetStaticIntField(cls, fy);
            JNIEnv.SetStaticField(cls, hasMissile, TouchControls.HasMissile ? 1 : 0);
            if (JNIEnv.GetStaticIntField(cls, skip) != 0)
            {
                TouchControls.Skip = true;
                JNIEnv.SetStaticField(cls, skip, 0);
            }
        };
    }

    // ZIP bisa punya folder pembungkus, jadi cari EXE/freelancer.ini
    public static string? FindData(string dir)
    {
        if (!Directory.Exists(dir)) return null;
        // dibatasi 4 tingkat dan folder terkunci dilewati, supaya aman di penyimpanan bersama
        var options = new EnumerationOptions
            { RecurseSubdirectories = true, MaxRecursionDepth = 4, IgnoreInaccessible = true };
        foreach (var file in Directory.EnumerateFiles(dir, "*", options))
        {
            var exe = Path.GetDirectoryName(file)!;
            if (Path.GetFileName(file).Equals("freelancer.ini", StringComparison.OrdinalIgnoreCase) &&
                Path.GetFileName(exe).Equals("EXE", StringComparison.OrdinalIgnoreCase))
                return Path.GetDirectoryName(exe);
        }
        return null;
    }

    // tanpa ini SDL mematikan aplikasi saat Main ditekan kedua kali
    static void AllowReopen() => SDL_SetHint("SDL_ANDROID_ALLOW_RECREATE_ACTIVITY", "1");

    const string Lib = "SDL3";
    [DllImport(Lib)] static extern void SDL_SetMainReady();
    [DllImport(Lib)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SDL_SetHint(string name, string value);
    [DllImport(Lib)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SDL_Init(uint flags);
}

// Dipanggil tombol "Simpan log" di dialog keluar
class LogReport : Java.Lang.Object, Java.Lang.IRunnable
{
    readonly Context context;
    public LogReport(Context context) => this.context = context;
    public void Run()
    {
        FLLog.Flush();
        File.WriteAllText(Path.Combine(context.FilesDir!.AbsolutePath, "report.txt"), DebugKit.Report(context));
    }
}

// Menghentikan / melanjutkan semua suara OpenAL saat game diminimize
class SoundSwitch : Java.Lang.Object, Java.Lang.IRunnable
{
    readonly bool pause;
    public SoundSwitch(bool pause) => this.pause = pause;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    delegate void DeviceCall(IntPtr device);

    public void Run()
    {
        try
        {
            var context = alcGetCurrentContext();
            if (context == IntPtr.Zero) return;
            var device = alcGetContextsDevice(context);
            var proc = alcGetProcAddress(device, pause ? "alcDevicePauseSOFT" : "alcDeviceResumeSOFT");
            if (proc == IntPtr.Zero) { DebugKit.Log("audio", "jeda suara tidak didukung"); return; }
            Marshal.GetDelegateForFunctionPointer<DeviceCall>(proc)(device);
            DebugKit.Log("audio", pause ? "jeda" : "lanjut");
        }
        catch (Exception e) { DebugKit.Log("audio", e.ToString()); }
    }

    const string Lib = "openal";
    [DllImport(Lib)] static extern IntPtr alcGetCurrentContext();
    [DllImport(Lib)] static extern IntPtr alcGetContextsDevice(IntPtr context);
    [DllImport(Lib)] static extern IntPtr alcGetProcAddress(IntPtr device, string name);
}
