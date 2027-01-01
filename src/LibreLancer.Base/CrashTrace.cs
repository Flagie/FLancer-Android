using System;
using System.Threading;

namespace LibreLancer;

// Log jejak sementara untuk crash SIGSEGV di thread Game Server (keluar planet).
// Mati sampai Arm() dipanggil, lalu mencatat beberapa tick server berikutnya.
// Console.WriteLine dipakai karena langsung masuk logcat sebelum proses mati.
public static class CrashTrace
{
    static volatile int ticks;
    static int line;

    public static bool Active => ticks > 0;

    public static void Arm(int count)
    {
        line = 0;
        ticks = count;
        Step($"mulai jejak, {count} tick");
    }

    public static void Step(string what)
    {
        if (ticks <= 0) return;
        Console.WriteLine($"[JEJAK {Interlocked.Increment(ref line)}] [{Thread.CurrentThread.Name}] {what}");
    }

    public static void EndTick()
    {
        if (ticks <= 0) return;
        Step($"tick selesai, sisa {ticks - 1}");
        ticks--;
    }
}
