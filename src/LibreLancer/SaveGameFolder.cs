using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using LibreLancer.Data;
using LibreLancer.Data.Schema.Save;
using LibreLancer.Interface;
using WattleScript.Interpreter;

namespace LibreLancer
{
    [WattleScriptUserData]
    public class SaveGameFolder : ITableData
    {
        private List<MetaSave> files = [];
        private Dictionary<int, string> dateCache = new();
        private InfocardManager infocards = null!;

        [WattleScriptHidden]
        public InfocardManager Infocards
        {
            get => infocards;
            set => infocards = value;
        }

        [WattleScriptHidden] public string? SelectedFile => ValidSelection() ? files[Selected].Filename : null;
        public int Count => files.Count;
        public int Selected { get; set; }

        public string GetContentString(int row, string column)
        {
            if (row < 0 || row >= files.Count) return "";

            if (column == "name")
            {
                return GetDescription(row);
            }
            else if (column == "date")
            {
                if (files[row].Timestamp == null)
                    return "";
                if (!dateCache.TryGetValue(row, out var formatted))
                {
                    formatted = $"{files[row].Timestamp!.Value.ToShortDateString()} {files[row].Timestamp!.Value:HH:mm}";
                    dateCache[row] = formatted;
                }
                return formatted;
            }

            return "[invalid]";
        }

        private string GetDescription(int row)
        {
            var desc = files[row].Description;
            if (!string.IsNullOrWhiteSpace(desc))
                return desc;

            var str = infocards != null
                ? infocards.GetStringResource(files[row].DescriptionStrid)
                : "";
            if (!string.IsNullOrWhiteSpace(str))
                return str;

            return string.IsNullOrWhiteSpace(files[row].Filename)
                ? "Save"
                : Path.GetFileNameWithoutExtension(files[row].Filename);
        }

        private string folder = null!;

        public SaveGameFolder()
        {
        }

        public void Load(string folder)
        {
            FLLog.Info("Save", $"Loading folder {folder}");
            this.infocards = infocards;
            this.folder = folder;

            if (Directory.Exists(folder))
            {
                files = LoadFiles(folder).OrderByDescending(x => x.Timestamp.HasValue)
                    .ThenByDescending(x => x.Timestamp).ToList();
                dateCache.Clear();
                FLLog.Info("Save", $"Located {files.Count} saves");
            }
            else
            {
                files = [];
                dateCache.Clear();
                FLLog.Info("Save", "Folder does not exist");
            }
        }

        public void AddFile(string path)
        {
            Selected = -1;
            files.Add(MetaSave.FromFile(path));
            files = files.OrderByDescending(x => x.Timestamp.HasValue)
                .ThenByDescending(x => x.Timestamp).ToList();
            dateCache.Clear();
        }

        private static IEnumerable<MetaSave> LoadFiles(string folder)
        {
            foreach (var f in Directory.GetFiles(folder, "*.fl"))
            {
                MetaSave? sg;

                try
                {
                    sg = MetaSave.FromFile(f);
                }
                catch (Exception)
                {
                    FLLog.Error("Save", $"Can't load save game `{f}`");
                    continue;
                }

                if (!Path.GetFileNameWithoutExtension(f).Equals("restart", StringComparison.OrdinalIgnoreCase))
                {
                    yield return sg;
                }
            }
        }

        public void TryDelete(int index)
        {
            if (!ValidSelection()) return;

            try
            {
                File.Delete(files[index].Filename!);
                files.RemoveAt(index);
                dateCache.Clear();
                Selected = -1;
            }
            catch
            {
            }
        }

        public string CurrentDescription()
        {
            return ValidSelection() ? GetDescription(Selected) : "";
        }

        public bool ValidSelection()
        {
            return Selected >= 0 && Selected < files.Count;
        }
    }
}
