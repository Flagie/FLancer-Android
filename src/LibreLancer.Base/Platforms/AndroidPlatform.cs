// MIT License - port Android FLancer
using System;
using System.IO;

namespace LibreLancer.Platforms;

// Android tidak punya GTK, X11, GLib atau Fontconfig yang dipakai LinuxPlatform
internal class AndroidPlatform : IPlatform
{
    private class NoEvents : PlatformEvents
    {
        public override void Dispose() { }
    }

    public void Init(string sdlBackend) { }

    public string GetLocalConfigFolder() =>
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    public bool IsDirCaseSensitive(string directory) => true;

    public byte[]? GetMonospaceBytes()
    {
        foreach (var font in new[] { "/system/fonts/DroidSansMono.ttf", "/system/fonts/CutiveMono.ttf" })
            if (File.Exists(font))
                return File.ReadAllBytes(font);
        return null;
    }

    public PlatformEvents SubscribeEvents(IUIThread mainThread) => new NoEvents();

    public MountInfo[] GetMounts() => Array.Empty<MountInfo>();

    public void Shutdown() { }
}
