using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Content.Res;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using Android.Widget;
using G = Android.Graphics;
using Orientation = Android.Widget.Orientation;

namespace FLancer;

[Activity(Label = "FLancer", MainLauncher = true, ScreenOrientation = ScreenOrientation.SensorLandscape,
    Theme = "@android:style/Theme.Material.NoActionBar.Fullscreen")]
public partial class LauncherActivity : Activity
{
    const int PickFolder = 20, PickZip = 1, SaveLog = 2;
    TextView status = null!;
    bool busy;
    string GameDir => Path.Combine(FilesDir!.AbsolutePath, "freelancer");

    static readonly G.Color Accent = G.Color.Rgb(60, 160, 255), Panel = G.Color.Rgb(30, 30, 34);
    bool settings;
    int tab;

    ISharedPreferences Ui => GetSharedPreferences("ui", FileCreationMode.Private)!;
    string T(string en, string id) => Ui.GetBoolean("indonesian", true) ? id : en;
    int Dp(int v) => (int)(v * Resources!.DisplayMetrics!.Density);

    protected override void OnCreate(Bundle? state)
    {
        base.OnCreate(state);
        DebugKit.Init(this);
        if (OperatingSystem.IsAndroidVersionAtLeast(28))
        {
            var lp = Window!.Attributes!; // pakai area kamera juga
            lp.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.ShortEdges;
            Window.Attributes = lp;
        }
        Build();
    }

    public override void OnWindowFocusChanged(bool focus)
    {
        base.OnWindowFocusChanged(focus);
        if (focus) GoFullscreen(this);
    }

#pragma warning disable CA1422
    public static void GoFullscreen(Activity a)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(30)) a.Window!.SetDecorFitsSystemWindows(false);
        a.Window!.DecorView.SystemUiVisibility = (StatusBarVisibility)(int)(
            SystemUiFlags.LayoutStable | SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation |
            SystemUiFlags.Fullscreen | SystemUiFlags.HideNavigation | SystemUiFlags.ImmersiveSticky);
    }
#pragma warning restore CA1422

    static bool HasGamepad() => InputDevice.GetDeviceIds()!.Any(id =>
    {
        var d = InputDevice.GetDevice(id);
        return d != null && !d.IsVirtual && (d.Sources & InputSourceType.Gamepad) == InputSourceType.Gamepad;
    });

#pragma warning disable CS0672, CA1422
    public override void OnBackPressed()
    {
        if (settings) { settings = false; Build(); }
        else base.OnBackPressed();
    }
#pragma warning restore CS0672, CA1422

    LinearLayout Column() => new(this) { Orientation = Orientation.Vertical };

    TextView Label(string s, float size, G.Color color, bool bold = false)
    {
        var v = new TextView(this) { Text = s, TextSize = size };
        v.SetTextColor(color);
        if (bold) v.SetTypeface(G.Typeface.Default, G.TypefaceStyle.BoldItalic);
        return v;
    }

    static LinearLayout.LayoutParams Lp(int w, int h, float weight = 0, int bottom = 0) =>
        new(w, h, weight) { BottomMargin = bottom };

    Button Slant(string s, bool primary, Action action)
    {
        var b = new Button(this) { Text = s };
        b.Background = new RippleDrawable(ColorStateList.ValueOf(G.Color.Argb(90, 255, 255, 255)),
            new SlantDrawable(primary ? Accent : G.Color.Rgb(44, 42, 50), Dp(10)), null);
        b.SetTextColor(primary ? G.Color.Black : G.Color.White);
        b.SetTypeface(G.Typeface.Default, G.TypefaceStyle.BoldItalic);
        b.SetPadding(Dp(22), Dp(6), Dp(18), Dp(6));
        b.StateListAnimator = null;
        b.SetAllCaps(true);
        b.Click += (x, e) => { if (busy) Toast(T("Wait for the import", "Tunggu impor selesai")); else action(); };
        return b;
    }

    void Build()
    {
        var page = Column();
        page.SetBackgroundColor(G.Color.Rgb(18, 18, 18));
        page.AddView(settings ? Settings() : Home(), Lp(-1, 0, 1));
        SetContentView(page);
        Refresh();
    }

    // resolusi penuh layar, sisi panjang ditulis dulu
    string ScreenSize()
    {
        var m = new Android.Util.DisplayMetrics();
#pragma warning disable CA1422
        WindowManager!.DefaultDisplay!.GetRealMetrics(m);
#pragma warning restore CA1422
        return $"{Math.Max(m.WidthPixels, m.HeightPixels)}x{Math.Min(m.WidthPixels, m.HeightPixels)}";
    }

    View Home()
    {
        var left = Column();
        left.SetGravity(GravityFlags.CenterVertical);
        left.SetPadding(Dp(56), Dp(16), Dp(24), Dp(16));
        // judul mengikuti data game yang terpasang
        var data = SdlGame.DataRoot(this);
        var title = data == null ? "FLANCER"
            : DataName(data).Contains("HD", StringComparison.OrdinalIgnoreCase) ? "FREELANCER HD" : "FREELANCER VANILLA";
        var titleLp = Lp(-2, -2);
        titleLp.LeftMargin = -Dp(14); // ruang cahaya, huruf tetap sejajar tombol
        left.AddView(new GlowTitle(this, title), titleLp);
        left.AddView(new GoldBadge(this, "PORT FROM FLAGIE"), Lp(-2, -2, 0, Dp(18)));
        var play = Slant(T("Play", "Main"), true, () => SdlGame.Start(this));
        play.Gravity = GravityFlags.Start | GravityFlags.CenterVertical;
        play.TextSize = 24;
        left.AddView(play, Lp(Dp(320), -2, 0, Dp(10)));
        var more = Slant(T("Settings", "Pengaturan"), false, () => { settings = true; Build(); });
        more.Gravity = GravityFlags.Start | GravityFlags.CenterVertical;
        left.AddView(more, Lp(Dp(320), -2, 0, Dp(10)));
        left.AddView(Label(T("Engine: ", "Mesin: ") + "Librelancer (MIT)\ngithub.com/Librelancer/Librelancer", 12, G.Color.Gray));
        var repo = Label("github.com/Flagie/FLancer-Android", 14, Accent, true);
        repo.PaintFlags |= G.PaintFlags.UnderlineText;
        repo.SetPadding(0, Dp(8), 0, Dp(8));
        repo.Click += (x, e) =>
        {
            try { StartActivity(new Intent(Intent.ActionView, Android.Net.Uri.Parse("https://github.com/Flagie/FLancer-Android"))); }
            catch (ActivityNotFoundException) { Toast(T("No browser found", "Tidak ada aplikasi browser")); }
        };
        left.AddView(repo, Lp(-2, -2));
        var scroll = new ScrollView(this) { FillViewport = true };
        scroll.AddView(left);

        var right = Column();
        right.SetGravity(GravityFlags.Bottom | GravityFlags.End);
        right.SetPadding(0, Dp(16), Dp(20), Dp(10));
        status = Label("", 14, G.Color.White);
        status.Gravity = GravityFlags.End;
        status.SetShadowLayer(Dp(3), 0, Dp(1), G.Color.Black);
        // tombol impor hanya selama data belum ada; ganti data lewat Pengaturan > Data
        if (SdlGame.DataRoot(this) == null)
        {
            // dua cara: baca folder langsung (tanpa menyalin) atau impor ZIP
            right.AddView(Slant(T("Use game folder", "Pilih folder game"), false, PickGameFolder), Lp(-1, -2, 0, Dp(6)));
            right.AddView(Slant(T("Import data (ZIP)", "Impor data (ZIP)"), false, PickData), Lp(-1, -2, 0, Dp(6)));
        }
        // keterangan menempel di pojok kanan bawah
        right.AddView(status, Lp(-2, -2));
        void Info(string text, float size, G.Color color)
        {
            var v = Label(text, size, color, true);
            v.SetShadowLayer(Dp(3), 0, Dp(1), G.Color.Black);
            right.AddView(v, Lp(-2, -2));
        }
        Info(T("Version ", "Versi ") + PackageManager!.GetPackageInfo(PackageName!, 0)!.VersionName, 15, G.Color.Rgb(255, 214, 64));
        Info(T("Screen ", "Layar ") + ScreenSize(), 13, G.Color.Rgb(140, 220, 255));

        var columns = new LinearLayout(this);
        columns.AddView(scroll, Lp(0, -1, 1.2f));
        columns.AddView(right, Lp(0, -1, 1));
        var home = new FrameLayout(this);
        var cover = new ImageView(this);
        cover.SetImageResource(Resources!.GetIdentifier("launcher_bg", "drawable", PackageName));
        cover.SetScaleType(ImageView.ScaleType.CenterCrop);
        home.AddView(cover, new FrameLayout.LayoutParams(-1, -1));
        var shade = new View(this);
        shade.Background = new GradientDrawable(GradientDrawable.Orientation.LeftRight!,
            new[] { unchecked((int)0xF0121212), unchecked((int)0xA0121212), 0x10121212 });
        home.AddView(shade, new FrameLayout.LayoutParams(-1, -1));
        home.AddView(columns, new FrameLayout.LayoutParams(-1, -1));
        return home;
    }

    View Settings()
    {
        var page = Column();
        page.SetPadding(Dp(48), Dp(10), Dp(48), Dp(10));
        var header = new LinearLayout(this);
        header.SetGravity(GravityFlags.CenterVertical);
        header.AddView(Label(T("SETTINGS", "PENGATURAN"), 22, Accent, true), Lp(0, -2, 1));
        header.AddView(Slant(T("‹ Back", "‹ Kembali"), false, () => { settings = false; Build(); }));
        page.AddView(header, Lp(-1, -2, 0, Dp(8)));

        LinearLayout tabs = Column(), rows = Column();
        string[] names = { T("Display", "Tampilan"), T("Graphics", "Grafis"), T("Controls", "Kontrol"),
            T("Mods", "Modifikasi"), "Data", "Debug" };
        for (int i = 0; i < names.Length; i++)
        {
            int n = i;
            var tabButton = Slant(names[i], tab == i, () => { tab = n; Build(); });
            tabButton.Gravity = GravityFlags.Start | GravityFlags.CenterVertical;
            tabs.AddView(tabButton, Lp(-1, -2, 0, Dp(6)));
        }
        status = Label("", 14, G.Color.White);

        void Row(string name, string value, Action run, bool highlight = false)
        {
            var r = new LinearLayout(this);
            r.SetGravity(GravityFlags.CenterVertical);
            r.SetMinimumHeight(Dp(52));
            r.SetPadding(Dp(18), Dp(2), Dp(8), Dp(2));
            var shape = new GradientDrawable();
            shape.SetColor(Panel);
            shape.SetCornerRadius(Dp(8));
            r.Background = shape;
            r.AddView(Label(name, 16, G.Color.White), Lp(0, -2, 1));
            r.AddView(Slant(value, highlight, run), Lp(Dp(216), -2));
            rows.AddView(r, Lp(-1, -2, 0, Dp(6)));
        }
        void Toggle(string name, ISharedPreferences p, string key, bool def, Action<bool>? after = null)
        {
            bool on = p.GetBoolean(key, def);
            Row(name, on ? T("On", "Nyala") : T("Off", "Mati"), () =>
            {
                p.Edit()!.PutBoolean(key, !on)!.Apply();
                after?.Invoke(!on);
                Build();
            });
        }
        var gfx = GetSharedPreferences("gfx", FileCreationMode.Private)!;
        string off = T("Off", "Mati"), on = T("On", "Nyala");
        Button Arrow(string symbol, Action run)
        {
            var b = new Button(this) { Text = symbol, TextSize = 26 };
            b.SetTextColor(Accent);
            b.SetBackgroundColor(G.Color.Transparent);
            b.SetPadding(0, 0, 0, 0);
            b.Click += (x, e) => run();
            return b;
        }
        void Option(string name, string key, int def, params string[] values) => Choice(name, key, def, null, values);
        // stored = angka yang disimpan per pilihan (kalau null, yang disimpan nomor urut)
        void Choice(string name, string key, int def, int[]? stored, string[] values)
        {
            int saved = gfx.GetInt(key, def);
            int now = stored == null ? Math.Clamp(saved, 0, values.Length - 1) : Math.Max(0, Array.IndexOf(stored, saved));
            var r = new LinearLayout(this);
            r.SetGravity(GravityFlags.CenterVertical);
            r.SetMinimumHeight(Dp(52));
            r.SetPadding(Dp(18), Dp(2), Dp(8), Dp(2));
            var shape = new GradientDrawable();
            shape.SetColor(Panel);
            shape.SetCornerRadius(Dp(8));
            r.Background = shape;
            r.AddView(Label(name, 16, G.Color.White), Lp(0, -2, 1));
            void Set(int v)
            {
                gfx.Edit()!.PutInt(key, stored == null ? v : stored[v])!.Apply();
                DebugKit.Log("SET", $"{key}={values[v]}");
                Build();
            }
            r.AddView(Arrow("‹", () => Set((now + values.Length - 1) % values.Length)), Lp(Dp(48), Dp(48)));
            var text = Label(values[now], 16, G.Color.White);
            text.Gravity = GravityFlags.Center;
            r.AddView(text, Lp(Dp(120), -2));
            r.AddView(Arrow("›", () => Set((now + 1) % values.Length)), Lp(Dp(48), Dp(48)));
            rows.AddView(r, Lp(-1, -2, 0, Dp(6)));
        }
        void Note(string text) => rows.AddView(Label(text, 12, G.Color.Gray), Lp(-1, -2, 0, Dp(6)));
        var debug = GetSharedPreferences("debug", FileCreationMode.Private)!;
        if (tab == 0)
        {
            Row(T("Language", "Bahasa"), T("English", "Indonesia"), () =>
            {
                Ui.Edit()!.PutBoolean("indonesian", !Ui.GetBoolean("indonesian", true))!.Apply();
                Build();
            });
            // resolusi game: tinggi dipilih, lebar mengikuti bentuk layar HP
            var size = ScreenSize().Split('x');
            int wide = int.Parse(size[0]), tall = int.Parse(size[1]);
            int[] heights = new[] { 0, 1080, 900, 720, 540, 480 }.Where(h => h < tall).ToArray();
            Choice(T("Game resolution", "Resolusi game"), "res_h", 0, heights,
                heights.Select(h => h == 0 ? T("Native", "Asli") : $"{(int)Math.Round(wide * (double)h / tall) / 2 * 2}x{h}").ToArray());
            Option(T("Aspect ratio", "Rasio layar"), "ratio", 0, T("Screen", "Ikut layar"), "4:3", "16:9", "20:9", "21:9");
            Option(T("Stretch to screen", "Stretch penuh"), "stretch", 1, off, on);
            Choice(T("FPS limit", "Batas FPS"), "fpslimit", 45, new[] { 30, 45, 60 }, new[] { "30 FPS", "45 FPS", "60 FPS" });
            Option("FPS", "info", 1, off, on);
            Note(T("Stretch off keeps the ratio with black bars.", "Stretch mati = perbandingan dijaga dengan garis hitam."));
        }
        else if (tab == 1)
        {
            Option(T("Texture saver", "Tekstur hemat"), "texsaver", 1, off, on);
            Option(T("File cache", "Cache berkas"), "filecache", 1, off, "Auto");
            Option(T("Texture filter", "Filter tekstur"), "filter", 0, off, "4x", "8x");
            Option(T("Draw distance", "Jarak gambar"), "drawdist", 2, T("Near", "Dekat"), T("Medium", "Sedang"), T("Far", "Jauh"));
            Option("Anti-aliasing", "aa", 0, off, "2x", "4x");
            Option(T("Per-pixel lighting", "Cahaya per-piksel"), "perpixel", 0, off, on);
            Note(T("Higher settings can make the phone warmer.", "Setelan tinggi bisa membuat HP lebih panas."));
        }
        else if (tab == 2)
        {
            Row(T("Touch layout", "Tata letak tombol sentuh"), T("Edit", "Atur"),
                () => StartActivity(new Intent().SetClassName(this, "org.libsdl.app.LayoutActivity")));
            if (HasGamepad())
            {
                Option(T("Vibrate on gamepad press", "Getar saat tekan gamepad"), "padvibe", 0, off, on);
                Option(T("Swap A/B and X/Y", "Tukar A/B dan X/Y"), "swap", 0, off, on);
            }
            Option(T("Touch stick sensitivity", "Sensitivitas stik sentuh"), "tsens", 1,
                T("Low", "Rendah"), T("Medium", "Sedang"), T("High", "Tinggi"), T("Max", "Maksimal"));
            Option(T("Button vibration", "Getar tombol"), "haptic", 2, off, T("Light", "Ringan"), T("Medium", "Sedang"), T("Strong", "Kuat"));
            Option(T("Gyro steering", "Kemudi gyro"), "gyro", 0, off, on);
            Option(T("Gyro sensitivity", "Sensitivitas gyro"), "gyrosens", 1,
                T("Low", "Rendah"), T("Medium", "Sedang"), T("High", "Tinggi"), T("Max", "Maksimal"));
        }
        else if (tab == 3)
        {
            Option(T("Auto aim", "Bidik otomatis"), "autoaim", 1, off, on);
            Option(T("Auto fire", "Tembak otomatis"), "autofire", 1, off, on);
            Option(T("Auto route", "Rute otomatis"), "autoroute", 1, off, on);
            Option("Wingman", "wingman", 0, off, "1", "2");
            Option(T("Contact list", "Daftar kontak"), "contacts", 1, "Original", "Modern");
            Option(T("Modern list position", "Posisi daftar Modern"), "contactpos", 0,
                T("Top", "Atas"), T("Bottom", "Bawah"));
            Note(T("Auto route: ship flies to your waypoint and docks by itself.", "Rute otomatis: kapal terbang ke waypoint dan dock sendiri."));
            Note(T("Single player only. Select an enemy ship first.", "Hanya single player. Pilih dulu kapal musuh."));
        }
        else if (tab == 4)
        {
            rows.AddView(status);
            Row(T("Game folder", "Folder game"), T("Choose", "Pilih folder"), PickGameFolder);
            if (SdlGame.ChosenFolder(this) is { } chosen)
            {
                Note((SdlGame.DataRoot(this)?.StartsWith(chosen) == true ? "" : T("NOT READABLE: ", "TIDAK TERBACA: ")) + chosen);
                Row(T("Stop using folder", "Berhenti pakai folder"), T("Remove", "Lepas"), () => SetFolder(null));
            }
            Row(T("Game data (ZIP)", "Data game (ZIP)"), T("Import ZIP", "Impor ZIP"), PickData);
            Note(T($"Save game: {SaveFiles().Length} file", $"Save game: {SaveFiles().Length} file"));
            Row(T("All saves", "Semua save"), T("Export ZIP", "Ekspor ZIP"), ExportSavesZip);
            Row(T("One save", "Satu save"), T("Export file", "Ekspor file"), ExportSaveFile);
            Row(T("Load saves (ZIP / .fl)", "Masukkan save (ZIP / .fl)"), T("Import", "Impor"), PickSaves);
        }
        else
        {
            // satu tombol untuk semua: log, inspeksi UI, nama layar, log dialog, posisi sentuhan
            Toggle("Debug", debug, "all", false, v => DebugKit.Enabled = v);
            // daftar alat debug hanya tampil saat Debug dinyalakan
            if (debug.GetBoolean("all", false))
            {
                Row(T("Device info", "Info perangkat"), T("Show", "Lihat"), () => Show("Info", DebugKit.DeviceInfo(this)));
                Row("OpenGL ES", T("Show", "Lihat"), () => Show("OpenGL ES", DebugKit.GpuInfo(true)));
                Row(T("Sound test", "Tes suara"), T("Play", "Putar"), async () => Toast(await DebugAudio.TestTone()));
                Row(T("Audio status", "Status audio"), T("Show", "Lihat"), () => Show("Audio", DebugAudio.Status(this)));
                Row("Log", T("Show", "Lihat"), () =>
                {
                    var t = DebugKit.Report(this);
                    Show("Log", t.Length > 20000 ? t[^20000..] : t);
                });
                Row(T("Save log", "Simpan log"), T("Save", "Simpan"), SaveReport, true);
                Row(T("Clear log", "Hapus log"), T("Clear", "Hapus"), () => { DebugKit.Clear(); Toast("OK"); });
                Row(T("Crash test", "Tes crash"), "Crash", () => throw new InvalidOperationException("Tes crash dari launcher"));
            }
        }

        var body = new LinearLayout(this);
        var side = new ScrollView(this);
        side.AddView(tabs);
        body.AddView(side, Lp(Dp(170), -1));
        var scroll = new ScrollView(this);
        scroll.AddView(rows);
        body.AddView(scroll, new LinearLayout.LayoutParams(0, -1, 1) { LeftMargin = Dp(16) });
        page.AddView(body, Lp(-1, 0, 1));
        return page;
    }

    // baca langsung dari memori internal / kartu SD butuh izin "Akses semua file"
    void PickGameFolder()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            if (!Android.OS.Environment.IsExternalStorageManager)
            {
                Toast(T("Allow file access, then tap again", "Izinkan akses file, lalu ketuk lagi"));
                StartActivity(new Intent(Android.Provider.Settings.ActionManageAppAllFilesAccessPermission,
                    Android.Net.Uri.Parse("package:" + PackageName)));
                return;
            }
        }
        else if (CheckSelfPermission(Android.Manifest.Permission.ReadExternalStorage) != Permission.Granted)
        {
            RequestPermissions(new[] { Android.Manifest.Permission.ReadExternalStorage }, PickFolder);
            return;
        }

        StartActivityForResult(new Intent(Intent.ActionOpenDocumentTree), PickFolder);
    }

    // ubah alamat dari pemilih folder Android menjadi alamat folder biasa
    static string? FolderPath(Android.Net.Uri uri)
    {
        if (uri.Authority != "com.android.externalstorage.documents") return null;
        var parts = Android.Provider.DocumentsContract.GetTreeDocumentId(uri)!.Split(':', 2);
        if (parts.Length != 2) return null;
        var root = parts[0] == "primary"
            ? Android.OS.Environment.ExternalStorageDirectory!.AbsolutePath
            : "/storage/" + parts[0];
        return parts[1].Length == 0 ? root : root + "/" + parts[1];
    }

    void SetFolder(string? folder)
    {
        var edit = GetSharedPreferences("data", FileCreationMode.Private)!.Edit()!;
        if (folder == null) edit.Remove("folder"); else edit.PutString("folder", folder);
        edit.Apply();
        Build();
    }

    void PickData()
    {
        var i = new Intent(Intent.ActionOpenDocument);
        i.AddCategory(Intent.CategoryOpenable);
        i.SetType("application/zip");
        StartActivityForResult(i, PickZip);
    }

    void SaveReport()
    {
        var i = new Intent(Intent.ActionCreateDocument);
        i.AddCategory(Intent.CategoryOpenable);
        i.SetType("text/plain");
        i.PutExtra(Intent.ExtraTitle, $"flancer-{DateTime.Now:yyyyMMdd-HHmm}.txt");
        StartActivityForResult(i, SaveLog);
    }

    void Refresh()
    {
        var root = SdlGame.DataRoot(this);
        status.Text = root != null ? T("Game: ", "Game: ") + DataName(root) : T("No game data yet", "Data game: BELUM ADA");
    }

    // Nama data: folder pilihan, atau nama ZIP yang diimpor, atau folder pembungkus di dalam ZIP
    string DataName(string root)
    {
        var data = GetSharedPreferences("data", FileCreationMode.Private)!;
        var folder = data.GetString("folder", null);
        var name = Path.GetFileName(root.TrimEnd('/'));
        if (folder != null && root.StartsWith(folder)) return name;
        var zip = data.GetString("zipname", null);
        if (zip != null) return zip;
        // data yang diimpor sebelum nama ZIP dicatat, dan ZIP-nya tanpa folder pembungkus
        return root.TrimEnd('/') == GameDir.TrimEnd('/') ? T("imported data", "data impor") : name;
    }

    string? FileName(Android.Net.Uri uri)
    {
        using var cursor = ContentResolver!.Query(uri, new[] { "_display_name" }, null, null, null);
        return cursor != null && cursor.MoveToFirst() ? Path.GetFileNameWithoutExtension(cursor.GetString(0)) : null;
    }

    void Toast(string s) => Android.Widget.Toast.MakeText(this, s, ToastLength.Short)!.Show();

    void Show(string title, string text) =>
        new AlertDialog.Builder(this).SetTitle(title)!.SetMessage(text)!.SetPositiveButton("Tutup", (s, e) => { })!.Show();

    protected override async void OnActivityResult(int request, Result result, Intent? data)
    {
        base.OnActivityResult(request, result, data);
        var uri = data?.Data;
        if (result != Result.Ok || data == null) return;
        if (request != ImportSaves && uri == null) return; // pilih banyak file: Data kosong
        try
        {
            if (request == PickFolder)
            {
                var folder = FolderPath(uri!);
                if (folder == null || SdlGame.FindData(folder) == null)
                    Toast(T("EXE/freelancer.ini not found in that folder", "EXE/freelancer.ini tidak ada di folder itu"));
                else
                    SetFolder(folder);
            }
            else if (request == ImportSaves)
                ReadSaves(data);
            else if (request is ExportAll or ExportOne)
                WriteSaves(request, uri!);
            else if (request == SaveLog)
            {
                using var o = ContentResolver!.OpenOutputStream(uri!)!;
                var bytes = Encoding.UTF8.GetBytes(DebugKit.Report(this));
                o.Write(bytes, 0, bytes.Length);
                Toast("Log tersimpan");
            }
            else if (request == PickZip)
            {
                busy = true;
                Window!.AddFlags(WindowManagerFlags.KeepScreenOn);
                status.Text = "Mengimpor, jangan tutup app...";
                var box = new LinearLayout(this) { Orientation = Orientation.Vertical };
                box.SetPadding(48, 24, 48, 24);
                var bar = new ProgressBar(this, null, Android.Resource.Attribute.ProgressBarStyleHorizontal) { Max = 100 };
                var percent = new TextView(this) { Text = "0%", TextSize = 20 };
                var files = new TextView(this) { TextSize = 12 };
                files.SetLines(6);
                box.AddView(percent);
                box.AddView(bar);
                box.AddView(files);
                var dialog = new AlertDialog.Builder(this).SetTitle("Mengimpor ZIP")!.SetView(box)!.SetCancelable(false)!.Create()!;
                dialog.Show();
                try
                {
                    await Task.Run(() => Extract(uri!, (p, count, names) => RunOnUiThread(() =>
                    {
                        bar.Indeterminate = p < 0;
                        bar.Progress = Math.Max(0, p);
                        percent.Text = (p < 0 ? "" : $"{p}%  ·  ") + $"{count} file";
                        files.Text = names;
                    })));
                }
                finally { dialog.Dismiss(); }
                var edit = GetSharedPreferences("data", FileCreationMode.Private)!.Edit()!;
                var zipName = FileName(uri!);
                if (zipName == null) edit.Remove("zipname"); else edit.PutString("zipname", zipName);
                edit.Apply();
                Toast("Impor selesai");
                Build();
            }
        }
        catch (Exception e)
        {
            DebugKit.Log("ERROR", e.ToString());
            Show("Gagal", e.Message);
            Refresh();
        }
        finally { busy = false; }
    }

    void Extract(Android.Net.Uri uri, Action<int, int, string> progress)
    {
        // ekstrak ke folder sementara dulu, supaya data lama aman kalau impor gagal
        var temp = GameDir + ".baru";
        if (Directory.Exists(temp)) Directory.Delete(temp, true);
        Directory.CreateDirectory(temp);
        var root = Path.GetFullPath(temp) + "/";
        int count = 0;
        // lewat file descriptor supaya ukuran ZIP dan posisi baca diketahui
        using var fd = ContentResolver!.OpenFileDescriptor(uri, "r")!;
        long size = fd.StatSize;
        using var input = new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle((IntPtr)fd.Fd, false), FileAccess.Read);
        var recent = new System.Collections.Generic.Queue<string>();
        long shown = 0;
        void Report(bool force)
        {
            if (!force && System.Environment.TickCount64 - shown < 120) return;
            shown = System.Environment.TickCount64;
            int p = size > 0 && input.CanSeek ? (int)Math.Min(99, input.Position * 100 / size) : -1;
            progress(p, count, string.Join("\n", recent));
        }
        using var zip = new Java.Util.Zip.ZipInputStream(input);
        var buf = new byte[1 << 16];
        Java.Util.Zip.ZipEntry? entry;
        while ((entry = zip.NextEntry) != null)
        {
            var dest = Path.GetFullPath(Path.Combine(root, entry.Name!.Replace('\\', '/')));
            if (!dest.StartsWith(root)) continue; // tolak path keluar folder
            if (entry.IsDirectory) { Directory.CreateDirectory(dest); continue; }
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            recent.Enqueue(entry.Name!);
            if (recent.Count > 6) recent.Dequeue();
            Report(false);
            using var o = File.Create(dest);
            int n;
            while ((n = zip.Read(buf, 0, buf.Length)) > 0) { o.Write(buf, 0, n); Report(false); }
            count++;
        }
        Report(true);
        if (count == 0) throw new InvalidDataException("ZIP kosong atau bukan ZIP");
        if (Directory.Exists(GameDir)) Directory.Delete(GameDir, true);
        Directory.Move(temp, GameDir);
        DebugKit.Log("DATA", $"{count} file diimpor");
    }
}

class SlantDrawable : Drawable
{
    readonly G.Paint paint = new(G.PaintFlags.AntiAlias);
    readonly int lean;
    public SlantDrawable(G.Color color, int lean) { paint.Color = color; this.lean = lean; }
    public override void Draw(G.Canvas canvas)
    {
        var r = Bounds;
        using var p = new G.Path();
        p.MoveTo(r.Left + lean, r.Top);
        p.LineTo(r.Right, r.Top);
        p.LineTo(r.Right - lean, r.Bottom);
        p.LineTo(r.Left, r.Bottom);
        p.Close();
        canvas.DrawPath(p, paint);
    }
    public override void SetAlpha(int alpha) => paint.Alpha = alpha;
    public override void SetColorFilter(G.ColorFilter? filter) => paint.SetColorFilter(filter);
    public override int Opacity => -3; // translucent
}

// Judul menyala: cahaya berdenyut dan kilau putih yang melintas
class GlowTitle : TextView
{
    readonly G.Matrix move = new();
    readonly float d;
    G.LinearGradient? band;
    Android.Animation.ValueAnimator? anim;
    float phase;

    public GlowTitle(Context c, string text) : base(c)
    {
        d = c.Resources!.DisplayMetrics!.Density;
        Text = text;
        TextSize = 34;
        SetTextColor(G.Color.White);
        SetTypeface(G.Typeface.Default, G.TypefaceStyle.BoldItalic);
        SetPadding((int)(14 * d), (int)(8 * d), (int)(18 * d), (int)(8 * d));
        SetShadowLayer(10 * d, 0, 0, G.Color.Rgb(40, 150, 255));
    }

    protected override void OnSizeChanged(int w, int h, int oldw, int oldh)
    {
        base.OnSizeChanged(w, h, oldw, oldh);
        int blue = unchecked((int)0xFF4AA8FF), white = unchecked((int)0xFFFFFFFF);
        band = new G.LinearGradient(0, 0, w * 0.35f, h * 0.5f,
            new[] { blue, white, blue }, null, G.Shader.TileMode.Clamp!);
        Paint!.SetShader(band);
    }

    protected override void OnDraw(G.Canvas canvas)
    {
        move.SetTranslate(-Width * 0.45f + phase * Width * 2.0f, 0);
        band?.SetLocalMatrix(move);
        base.OnDraw(canvas);
    }

    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        anim = Android.Animation.ValueAnimator.OfFloat(0f, 1f)!;
        anim.SetDuration(2400);
        anim.RepeatCount = Android.Animation.ValueAnimator.Infinite;
        anim.SetInterpolator(new Android.Views.Animations.LinearInterpolator());
        anim.Update += (s, e) =>
        {
            phase = (float)e.Animation.AnimatedValue!;
            // cahaya membesar dan mengecil
            var pulse = 0.5f + 0.5f * MathF.Sin(phase * MathF.PI * 2);
            SetShadowLayer((6 + 7 * pulse) * d, 0, 0, G.Color.Rgb(40, 150, 255));
        };
        anim.Start();
    }

    protected override void OnDetachedFromWindow()
    {
        anim?.Cancel();
        base.OnDetachedFromWindow();
    }
}

// Badge emas dengan kilau yang bergerak halus
class GoldBadge : TextView
{
    readonly G.Paint fill = new(G.PaintFlags.AntiAlias), shine = new(G.PaintFlags.AntiAlias);
    readonly G.Matrix move = new();
    readonly float d;
    G.LinearGradient? band;
    Android.Animation.ValueAnimator? anim;
    float phase;

    public GoldBadge(Context c, string text) : base(c)
    {
        d = c.Resources!.DisplayMetrics!.Density;
        Text = text;
        TextSize = 14;
        LetterSpacing = 0.08f;
        SetTextColor(G.Color.Rgb(6, 24, 46));
        SetTypeface(G.Typeface.Default, G.TypefaceStyle.BoldItalic);
        SetPadding((int)(14 * d), (int)(5 * d), (int)(16 * d), (int)(5 * d));
    }

    protected override void OnSizeChanged(int w, int h, int oldw, int oldh)
    {
        base.OnSizeChanged(w, h, oldw, oldh);
        fill.SetShader(new G.LinearGradient(0, 0, 0, h,
            new[] { unchecked((int)0xFFBFE3FF), unchecked((int)0xFF4AA8FF), unchecked((int)0xFF1F6FD0) }, null, G.Shader.TileMode.Clamp!));
        band = new G.LinearGradient(0, 0, w * 0.3f, h * 0.6f,
            new[] { 0x00FFFFFF, unchecked((int)0xD0FFFFFF), 0x00FFFFFF }, null, G.Shader.TileMode.Clamp!);
        shine.SetShader(band);
    }

    protected override void OnDraw(G.Canvas canvas)
    {
        using var box = new G.RectF(0, 0, Width, Height);
        canvas.DrawRoundRect(box, 6 * d, 6 * d, fill);
        move.SetTranslate(-Width * 0.4f + phase * Width * 2.2f, 0);
        band?.SetLocalMatrix(move);
        canvas.DrawRoundRect(box, 6 * d, 6 * d, shine);
        base.OnDraw(canvas);
    }

    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        anim = Android.Animation.ValueAnimator.OfFloat(0f, 1f)!;
        anim.SetDuration(2400);
        anim.RepeatCount = Android.Animation.ValueAnimator.Infinite;
        anim.SetInterpolator(new Android.Views.Animations.LinearInterpolator());
        anim.Update += (s, e) => { phase = (float)e.Animation.AnimatedValue!; Invalidate(); };
        anim.Start();
    }

    protected override void OnDetachedFromWindow()
    {
        anim?.Cancel();
        base.OnDetachedFromWindow();
    }
}
