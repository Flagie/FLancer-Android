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
            allocated = bytes;
            gc0 = a;
            gc1 = b;
            gc2 = c;
            update = draw = swap = server = default;
            window.Restart();
        }
    }
}
