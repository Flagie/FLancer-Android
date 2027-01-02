namespace LibreLancer;

// Bantuan untuk layar sentuh, hanya dipakai di single player
public static class AssistOptions
{
    public static bool AutoAim;
    public static bool AutoFire;
    public static bool AutoRoute;
    public static bool ModernContacts; // daftar kontak kotak penuh di kiri
    public static int ContactPosition; // 0 atas, 1 bawah
    public static float DrawScale = 1f; // pengali jarak gambar model
    public const float FireRange = 700f;
}
