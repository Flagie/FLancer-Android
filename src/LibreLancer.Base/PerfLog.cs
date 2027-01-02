using System;
using System.Diagnostics;

namespace LibreLancer;

// Ringkasan waktu tiap 10 detik ke log, untuk mencari sumber lag
public static class PerfLog
{
    private struct Stat
    {
        public double Sum, Max;
        public int Count, Slow;

        public void Add(double ms)
        {
            Sum += ms;
            Count++;
            if (ms > Max) Max = ms;
            if (ms > 33) Slow++;
        }

        public override string ToString() =>
            $"rata {(Count > 0 ? Sum / Count : 0):0.0} maks {Max:0} lambat {Slow}";
    }

    // mati kalau Debug di launcher mati: tidak mengukur dan tidak menulis apa pun
    public static bool Enabled;

    private static readonly object sync = new();

    // ---- catatan lonjakan ----
    public static string Screen = "";

    // ---- hitungan render per frame ----
    public static int DrawCalls, Scenes, GlErrors;
    public static string SceneSize = "-", WindowSize = "-";
    private static int maxScenes, maxCalls, doubleFrames, framesCounted, errorFrames;
    private static long sumCalls;

    private static void RenderCounts()
    {
        framesCounted++;
        sumCalls += DrawCalls;
        maxCalls = Math.Max(maxCalls, DrawCalls);
        maxScenes = Math.Max(maxScenes, Scenes);
        if (Scenes > 1) doubleFrames++;
        errorFrames += GlErrors > 0 ? 1 : 0;
    }

    private static void RenderSummary()
    {
        var aspect = "-";
        var parts = WindowSize.Split('x');
        if (parts.Length == 2 && double.TryParse(parts[0], out var w) && double.TryParse(parts[1], out var h) && h > 0)
            aspect = (w / h).ToString("0.00");
        FLLog.Info("Render", $"layar={Screen} jendela={WindowSize} rasio={aspect} adegan3D={SceneSize} " +
                             $"| adegan/frame maks {maxScenes} frame dobel {doubleFrames}/{framesCounted} " +
                             $"| draw call rata {(framesCounted > 0 ? sumCalls / framesCounted : 0)} maks {maxCalls} " +
                             $"| frame ber-GL-error {errorFrames}");
        maxScenes = maxCalls = doubleFrames = framesCounted = errorFrames = 0;
        sumCalls = 0;
    }
    public static Func<string>? Device; // suhu, CPU, memori; diisi oleh aplikasi Android

    private const double SpikeMs = 60;
    private static readonly System.Collections.Generic.List<(double Ms, string Text)> events = new();
    private static readonly Stopwatch clock = Stopwatch.StartNew();
    private static double lastFrame, lastDevice = -10;
    private static long lastBytes;
    private static int last0, last1, last2;

    // using var t = PerfLog.Track("jenis", nama); mengukur pekerjaan berat
    public static Work Track(string kind, string? name = null) =>
        new(Enabled ? Stopwatch.GetTimestamp() : 0, kind, name);

    public readonly struct Work(long start, string kind, string? name) : IDisposable
    {
        public void Dispose()
        {
            if (start == 0) return;
            var ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            lock (sync) events.Add((ms, name == null ? kind : $"{kind} {name}"));
        }
    }

    private static void Spike(double updateMs, double drawMs, double swapMs)
    {
        var now = clock.Elapsed.TotalMilliseconds;
        var interval = lastFrame > 0 ? now - lastFrame : 0;
        lastFrame = now;
        var bytes = GC.GetTotalAllocatedBytes();
        int a = GC.CollectionCount(0), b = GC.CollectionCount(1), c = GC.CollectionCount(2);

        // lebih dari 2 detik = aplikasi dijeda, bukan lonjakan
        if (interval > SpikeMs && interval < 2000)
        {
            // "lainnya" = di luar tiga bagian itu: unggah tekstur, antrean kerja, GC, jeda pembatas FPS
            var other = interval - updateMs - drawMs - swapMs;
            FLLog.Info("Lonjakan", $"{interval:0}ms layar={Screen} | update {updateMs:0} gambar {drawMs:0} " +
                                   $"tampil {swapMs:0} lainnya {other:0} | GC {a - last0}/{b - last1}/{c - last2} " +
                                   $"memori baru {(bytes - lastBytes) / 1048576.0:0.0}MB | kejadian {events.Count} | " +
                                   $"adegan {Scenes} draw call {DrawCalls} GL error {GlErrors}");
            events.Sort((x, y) => y.Ms.CompareTo(x.Ms));
            for (int i = 0; i < Math.Min(events.Count, 5); i++)
                FLLog.Info("Lonjakan", $"  {events[i].Ms:0}ms {events[i].Text}");
            if (now - lastDevice > 5000 && Device != null)
            {
                lastDevice = now;
                FLLog.Info("Lonjakan", "  " + Device().Replace("\n", " | "));
            }
        }

        events.Clear();
        lastBytes = bytes;
        last0 = a;
        last1 = b;
        last2 = c;
    }
    private static Stat update, draw, swap, server;
    private static readonly Stopwatch window = Stopwatch.StartNew();
    private static long allocated;
    private static int gc0, gc1, gc2;

    public static void Server(double ms)
    {
        if (!Enabled) return;
        lock (sync) server.Add(ms);
    }

    public static void Frame(double updateMs, double drawMs, double swapMs)
    {
        if (!Enabled) return;
        lock (sync)
        {
            Spike(updateMs, drawMs, swapMs);
            RenderCounts();
            DrawCalls = Scenes = GlErrors = 0;
            update.Add(updateMs);
            draw.Add(drawMs);
            swap.Add(swapMs);
            var seconds = window.Elapsed.TotalSeconds;
            if (seconds < 10) return;
            var bytes = GC.GetTotalAllocatedBytes();
            int a = GC.CollectionCount(0), b = GC.CollectionCount(1), c = GC.CollectionCount(2);
            FLLog.Info("Perf", $"FPS {update.Count / seconds:0} | update {update} | gambar {draw} | " +
                               $"tampil {swap} | server {server} | memori baru {(bytes - allocated) / 1048576.0 / seconds:0.0} MB/dtk | " +
                               $"GC {a - gc0}/{b - gc1}/{c - gc2}");
            RenderSummary();
            allocated = bytes;
            gc0 = a;
            gc1 = b;
            gc2 = c;
            update = draw = swap = server = default;
            window.Restart();
        }
    }
}
