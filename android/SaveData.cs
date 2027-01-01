using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Android.App;
using Android.Content;
using AUri = Android.Net.Uri;

namespace FLancer;

// Export / impor save game (.fl), satuan atau ZIP
public partial class LauncherActivity
{
    const int ExportAll = 3, ExportOne = 4, ImportSaves = 5;
    const int MaxSaveSize = 8 * 1024 * 1024;

    // sama dengan folder save mesin game (lihat log: files/.local/share/Librelancer)
    string SaveDir => Path.Combine(FilesDir!.AbsolutePath, ".local", "share", "Librelancer");

    string[] SaveFiles() => Directory.Exists(SaveDir)
        ? Directory.GetFiles(SaveDir).Where(IsSave).OrderByDescending(File.GetLastWriteTime).ToArray()
        : Array.Empty<string>();

    static bool IsSave(string name) => name.EndsWith(".fl", StringComparison.OrdinalIgnoreCase);

    void CreateFile(int request, string mime, string name)
    {
        var i = new Intent(Intent.ActionCreateDocument);
        i.AddCategory(Intent.CategoryOpenable);
        i.SetType(mime);
        i.PutExtra(Intent.ExtraTitle, name);
        StartActivityForResult(i, request);
    }

    void ExportSavesZip()
    {
        if (SaveFiles().Length == 0) { Toast(T("No saves yet", "Belum ada save")); return; }
        CreateFile(ExportAll, "application/zip", $"flancer-save-{DateTime.Now:yyyyMMdd-HHmm}.zip");
    }

    void ExportSaveFile()
    {
        var files = SaveFiles();
        if (files.Length == 0) { Toast(T("No saves yet", "Belum ada save")); return; }
        var items = files.Select(f => $"{Path.GetFileName(f)}  ({File.GetLastWriteTime(f):dd/MM/yyyy HH:mm})").ToArray();
        new AlertDialog.Builder(this).SetTitle(T("Choose a save", "Pilih save"))!.SetItems(items, (s, e) =>
        {
            var name = Path.GetFileName(files[e.Which]);
            Ui.Edit()!.PutString("export_save", name)!.Apply();
            CreateFile(ExportOne, "application/octet-stream", name);
        })!.Show();
    }

    void PickSaves()
    {
        var i = new Intent(Intent.ActionOpenDocument);
        i.AddCategory(Intent.CategoryOpenable);
        i.SetType("*/*"); // .fl tidak punya tipe MIME sendiri
        i.PutExtra(Intent.ExtraAllowMultiple, true);
        StartActivityForResult(i, ImportSaves);
    }

    void WriteSaves(int request, AUri uri)
    {
        // "wt": file lama yang ditimpa harus dikosongkan dulu
        using var output = ContentResolver!.OpenOutputStream(uri, "wt")!;
        if (request == ExportOne)
        {
            var bytes = File.ReadAllBytes(Path.Combine(SaveDir, Ui.GetString("export_save", "")!));
            output.Write(bytes, 0, bytes.Length);
            Toast(T("Save exported", "Save diekspor"));
            return;
        }

        var files = SaveFiles();
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            foreach (var file in files)
            {
                using var entry = zip.CreateEntry(Path.GetFileName(file)).Open();
                using var source = File.OpenRead(file);
                source.CopyTo(entry);
            }
        }
        var data = buffer.ToArray();
        output.Write(data, 0, data.Length);
        Toast(T($"{files.Length} saves exported", $"{files.Length} save diekspor"));
    }

    string DisplayName(AUri uri)
    {
        using var c = ContentResolver!.Query(uri, new[] { "_display_name" }, null, null, null);
        return c != null && c.MoveToFirst() ? c.GetString(0) ?? "" : Path.GetFileName(uri.Path ?? "");
    }

    static byte[] ReadLimited(Stream source)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[1 << 16];
        int n;
        while ((n = source.Read(chunk, 0, chunk.Length)) > 0)
        {
            buffer.Write(chunk, 0, n);
            if (buffer.Length > MaxSaveSize) throw new InvalidDataException("File terlalu besar untuk sebuah save");
        }
        return buffer.ToArray();
    }

    void ReadSaves(Intent data)
    {
        var uris = new List<AUri>();
        if (data.ClipData is { } clip)
            for (int i = 0; i < clip.ItemCount; i++) uris.Add(clip.GetItemAt(i)!.Uri!);
        else if (data.Data is { } one)
            uris.Add(one);

        // dibaca semua dulu, supaya tidak ada yang tertulis kalau salah satunya rusak
        var found = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var uri in uris)
        {
            var name = Path.GetFileName(DisplayName(uri));
            using var source = ContentResolver!.OpenInputStream(uri)!;
            if (name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                using var copy = new MemoryStream();
                source.CopyTo(copy);
                using var zip = new ZipArchive(copy, ZipArchiveMode.Read);
                foreach (var entry in zip.Entries)
                {
                    // hanya nama file, folder di dalam ZIP diabaikan
                    var file = Path.GetFileName(entry.FullName.Replace('\\', '/'));
                    if (!IsSave(file)) continue;
                    using var s = entry.Open();
                    found[file] = ReadLimited(s);
                }
            }
            else if (IsSave(name))
                found[name] = ReadLimited(source);
        }

        if (found.Count == 0)
        {
            Show(T("Import", "Impor"), T("No .fl save found", "Tidak ada save .fl di file itu"));
            return;
        }

        void Write()
        {
            try
            {
                Directory.CreateDirectory(SaveDir);
                var existing = SaveFiles();
                foreach (var (name, bytes) in found)
                {
                    // nama yang sudah ada dipakai lagi, biar tidak dobel karena beda huruf besar
                    var old = existing.FirstOrDefault(x => Path.GetFileName(x).Equals(name, StringComparison.OrdinalIgnoreCase));
                    File.WriteAllBytes(old ?? Path.Combine(SaveDir, name), bytes);
                }
                DebugKit.Log("DATA", $"{found.Count} save diimpor");
                Toast(T($"{found.Count} saves imported", $"{found.Count} save diimpor"));
                Build();
            }
            catch (Exception e)
            {
                DebugKit.Log("ERROR", e.ToString());
                Show("Gagal", e.Message);
            }
        }

        var clash = SaveFiles().Select(x => Path.GetFileName(x)).Where(found.ContainsKey).ToArray();
        if (clash.Length == 0) { Write(); return; }
        new AlertDialog.Builder(this)
            .SetTitle(T("Overwrite saves?", "Timpa save lama?"))!
            .SetMessage(string.Join("\n", clash))!
            .SetPositiveButton(T("Overwrite", "Timpa"), (s, e) => Write())!
            .SetNegativeButton(T("Cancel", "Batal"), (s, e) => { })!
            .Show();
    }
}
