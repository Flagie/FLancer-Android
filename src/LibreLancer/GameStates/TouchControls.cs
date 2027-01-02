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
    public static int PauseSeq;
    // jari yang menahan TEMBAK digeser: jarak geser dalam per seribu tinggi layar
    public static bool FireDrag;
    public static int FireDragX, FireDragY;
    public static bool GunsOpen; // panel daftar senjata sedang terbuka
    public static int PointX = -1; // posisi pop-up waypoint, per seribu layar
    public static int PointY;
    public static int GotoSeq;
    public static int PointMode; // 1 = GO TO, 2 = BATAL, 3 = keduanya
    public static int CancelSeq;
    public static bool CruiseOn;
    public static bool HasMissile;
    public static float Sensitivity = 1f; // pengali geser stik sentuh, dari launcher
    public static int GyroX; // -1000 (kiri) .. 1000 (kanan)
    public static int GyroY; // -1000 (atas) .. 1000 (bawah)

    public static void Set(int state)
    {
        State = state;
        Sync?.Invoke();
    }
}
