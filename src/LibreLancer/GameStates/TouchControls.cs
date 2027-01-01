using System;

namespace LibreLancer;

// Penghubung tombol sentuh di Android (tuas gas, tembak, skip) dengan mesin
public static class TouchControls
{
    public static Action? Sync;  // diisi dari Android
    public static int State;     // 0 sembunyi, 1 terbang, 2 cutscene
    public static int Throttle;  // -1000 (mundur) .. 1000 (maju penuh)
    public static int ThrottleSeq;
    public static int ShipThrottle;
    public static bool Fire;
    public static bool Skip;
    public static bool Missile;
    public static bool Boost;
    public static int CruiseSeq;
    public static int TargetSeq;
    public static bool CruiseOn;

    public static void Set(int state)
    {
        State = state;
        Sync?.Invoke();
    }
}
