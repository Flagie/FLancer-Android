using System;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.Media;

namespace FLancer;

// Padanan dbg_audio
public static class DebugAudio
{
    static int playing, decodeFails;
    static string libs = "belum dicek", lastTone = "belum dites";

    // Dipakai setelah mesin disambung
    public static void SoundStarted() => Interlocked.Increment(ref playing);
    public static void SoundStopped() => Interlocked.Decrement(ref playing);
    public static void DecodeFail(string file, string reason)
    {
        Interlocked.Increment(ref decodeFails);
        DebugKit.Log("audio", $"DECODE_GAGAL {file}: {reason}");
    }

    public static void CheckLibraries()
    {
        libs = "";
        foreach (var name in new[] { "openal", "lancerdecode" })
        {
            string result = "OK";
            try { Java.Lang.JavaSystem.LoadLibrary(name); }
            catch (Java.Lang.Throwable e) { result = "GAGAL"; DebugKit.Log("audio", $"lib{name}.so: {e.Message}"); }
            libs += $"lib{name}: {result}\n";
            DebugKit.Log("audio", $"muat lib{name}: {result}");
        }
    }

    public static string Status(Context c)
    {
        var a = (AudioManager)c.GetSystemService(Context.AudioService)!;
        var outputs = "";
        foreach (var d in a.GetDevices(GetDevicesTargets.Outputs)!) outputs += $"{d.Type} ";
        return $"Volume media: {a.GetStreamVolume(Android.Media.Stream.Music)}/{a.GetStreamMaxVolume(Android.Media.Stream.Music)}\n" +
               $"Output: {outputs}\n" +
               libs +
               $"Tes nada: {lastTone}\n" +
               $"Suara mesin diputar: {playing}, gagal decode: {decodeFails} (mesin belum disambung)";
    }

    // Nada 440 Hz selama 1 detik, memastikan output HP jalan
    public static async Task<string> TestTone()
    {
        const int rate = 44100;
        try
        {
            var pcm = new short[rate * 2];
            for (int i = 0; i < rate; i++)
                pcm[i * 2] = pcm[i * 2 + 1] = (short)(Math.Sin(2 * Math.PI * 440 * i / rate) * 8000);
            using var attributes = new AudioAttributes.Builder().SetUsage(AudioUsageKind.Game)!.Build()!;
            using var format = new AudioFormat.Builder().SetSampleRate(rate)!
                .SetEncoding(Android.Media.Encoding.Pcm16bit)!.SetChannelMask(ChannelOut.Stereo)!.Build()!;
            using var track = new AudioTrack.Builder().SetAudioAttributes(attributes)!.SetAudioFormat(format)!
                .SetBufferSizeInBytes(pcm.Length * 2)!.SetTransferMode(AudioTrackMode.Static)!.Build()!;
            int written = track.Write(pcm, 0, pcm.Length);
            track.Play();
            await Task.Delay(1200);
            lastTone = $"ditulis {written}/{pcm.Length}, diputar {track.PlaybackHeadPosition}/{rate} frame";
            track.Release();
        }
        catch (Exception e) { lastTone = "GAGAL: " + e.Message; }
        DebugKit.Log("audio", "tes nada: " + lastTone);
        return lastTone;
    }
}
