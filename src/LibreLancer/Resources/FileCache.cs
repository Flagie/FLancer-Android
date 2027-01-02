using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LibreLancer.Data.IO;

namespace LibreLancer.Resources;

/// <summary>
/// Salinan berkas model dan tekstur (kapal, puing, dll) di memori internal. Kartu SD lambat,
/// jadi berkas yang pernah dibaca berikutnya diambil dari sini. Data asli tidak diubah.
/// </summary>
public static class FileCache
{
    /// <summary>Folder cache, null = mati.</summary>
    public static string? Directory;

    private const long MaxTotal = 1024L * 1024 * 1024;
    private const long MaxFile = 64L * 1024 * 1024;
    private static long total = -1;

    /// <summary>Apakah berkas terakhir di thread ini diambil dari cache (untuk log).</summary>
    [ThreadStatic] public static bool LastHit;

    public static Stream Open(FileSystem vfs, string filename)
    {
        LastHit = false;
        var source = vfs.Open(filename);
        var dir = Directory;
        // hanya berkas biasa di penyimpanan; isi arsip dan lainnya dibaca seperti biasa
        if (dir == null || source is not FileStream file)
            return source;

        string cached;
        long length;
        try
        {
            length = file.Length;
            if (length <= 0 || length > MaxFile)
                return source;
            // jalur asli, ukuran dan waktu ubah: data diganti = salinan lama tidak dipakai
            var key = $"{file.Name}|{length}|{File.GetLastWriteTimeUtc(file.Name).Ticks}";
            cached = Path.Combine(dir, Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(key))));
            var info = new FileInfo(cached);
            if (info.Exists && info.Length == length)
            {
                var hit = File.OpenRead(cached);
                source.Dispose();
                LastHit = true;
                return hit;
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return source;
        }

        var bytes = new byte[length];
        using (source)
            source.ReadExactly(bytes);
        // ditulis di belakang layar supaya tidak menambah macet
        Task.Run(() => Save(dir, cached, bytes));
        return new MemoryStream(bytes, false);
    }

    private static void Save(string dir, string path, byte[] bytes)
    {
        var temp = path + "." + Environment.CurrentManagedThreadId + ".tmp";
        try
        {
            System.IO.Directory.CreateDirectory(dir);
            if (Interlocked.Read(ref total) < 0)
                Interlocked.Exchange(ref total, new DirectoryInfo(dir).GetFiles().Sum(x => x.Length));
            if (Interlocked.Read(ref total) + bytes.Length > MaxTotal)
                return;
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, path, true);
            Interlocked.Add(ref total, bytes.Length);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // penyimpanan penuh atau semacamnya: game tetap jalan tanpa cache
            FLLog.Warning("Muat", $"cache gagal ditulis: {e.Message}");
            try { File.Delete(temp); }
            catch (Exception x) when (x is IOException or UnauthorizedAccessException) { }
        }
    }
}
