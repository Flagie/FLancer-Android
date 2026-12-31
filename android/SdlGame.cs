using System;
using System.Runtime.InteropServices;
using Android.Content;
using Android.Opengl;
using Android.Runtime;

namespace FLancer;

// Tahap 1: SDL3 membuka layar kosong. Tahap 2 mengganti loop ini dengan Librelancer.
class SdlGame : Java.Lang.Object, Java.Lang.IRunnable
{
    const string ActivityName = "org/libsdl/app/FlancerActivity";

    public static void Start(Context context)
    {
        var cls = JNIEnv.FindClass(ActivityName);
        var field = JNIEnv.GetStaticFieldID(cls, "game", "Ljava/lang/Runnable;");
        var game = new SdlGame();
        JNIEnv.SetStaticField(cls, field, game.Handle);
        GC.KeepAlive(game);
        context.StartActivity(new Intent().SetClassName(context, ActivityName.Replace('/', '.')));
    }

    public void Run()
    {
        try { Loop(); }
        catch (Exception e) { DebugKit.Log("CRASH", e.ToString()); }
    }

    static void Loop()
    {
        DebugKit.Log("sdl", "mulai");
        SDL_SetMainReady();
        AllowReopen();
        if (!SDL_Init(0x20)) { Fail("SDL_Init"); return; }

        SDL_GL_SetAttribute(17, 3); // versi mayor
        SDL_GL_SetAttribute(18, 0); // versi minor
        SDL_GL_SetAttribute(20, 4); // profil ES
        var window = SDL_CreateWindow("FLancer", 1280, 720, 0x1 | 0x2); // fullscreen, OpenGL
        if (window == IntPtr.Zero) { Fail("SDL_CreateWindow"); Quit(); return; }
        var gl = SDL_GL_CreateContext(window);
        if (gl == IntPtr.Zero) { Fail("SDL_GL_CreateContext"); SDL_DestroyWindow(window); Quit(); return; }
        DebugKit.Log("sdl", $"layar siap: {GLES20.GlGetString(GLES20.GlVersion)}");

        var ev = new byte[128];
        bool running = true;
        while (running)
        {
            while (SDL_PollEvent(ev))
            {
                if (BitConverter.ToUInt32(ev, 0) is 0x100 or 0x101) running = false; // quit, terminating
            }
            GLES20.GlClearColor(0.05f, 0.06f, 0.13f, 1);
            GLES20.GlClear(GLES20.GlColorBufferBit);
            SDL_GL_SwapWindow(window);
            System.Threading.Thread.Sleep(16);
        }

        SDL_GL_DestroyContext(gl);
        SDL_DestroyWindow(window);
        Quit();
        DebugKit.Log("sdl", "selesai");
    }

    // tanpa ini SDL mematikan aplikasi saat Main ditekan kedua kali
    static void AllowReopen() => SDL_SetHint("SDL_ANDROID_ALLOW_RECREATE_ACTIVITY", "1");

    static void Quit()
    {
        SDL_Quit();
        AllowReopen(); // SDL_Quit menghapus semua hint
    }

    static void Fail(string what) =>
        DebugKit.Log("sdl", $"{what} gagal: {Marshal.PtrToStringUTF8(SDL_GetError())}");

    const string Lib = "SDL3";
    [DllImport(Lib)] static extern void SDL_SetMainReady();
    [DllImport(Lib)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SDL_SetHint(string name, string value);
    [DllImport(Lib)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SDL_Init(uint flags);
    [DllImport(Lib)] static extern void SDL_Quit();
    [DllImport(Lib)] static extern IntPtr SDL_GetError();
    [DllImport(Lib)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SDL_GL_SetAttribute(int attr, int value);
    [DllImport(Lib)] static extern IntPtr SDL_CreateWindow(string title, int w, int h, ulong flags);
    [DllImport(Lib)] static extern void SDL_DestroyWindow(IntPtr window);
    [DllImport(Lib)] static extern IntPtr SDL_GL_CreateContext(IntPtr window);
    [DllImport(Lib)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SDL_GL_DestroyContext(IntPtr context);
    [DllImport(Lib)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SDL_GL_SwapWindow(IntPtr window);
    [DllImport(Lib)] [return: MarshalAs(UnmanagedType.I1)] static extern bool SDL_PollEvent(byte[] ev);
}
