#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using ImGuiNET;
using LancerEdit.GameContent.Lookups;
using LancerEdit.GameContent.Popups;
using LibreLancer;
using LibreLancer.Client;
using LibreLancer.ContentEdit;
using LibreLancer.Data.GameData;
using LibreLancer.Data.GameData.World;
using LibreLancer.Data.Schema;
using LibreLancer.Data.Schema.MBases;
using LibreLancer.ImUI;
using LibreLancer.Render.Cameras;
using LibreLancer.Resources;
using LibreLancer.Thn;
using LibreLancer.Dialogs;
namespace LancerEdit.GameContent;

public class ThornEditor : GameContentTab
{
    private List<ThnFile> openScripts = [];
    private int selectedScript = -1;
    private string selectedScriptName = "None";

    private static readonly DropdownOption[] camModes= new[]
    {
        new DropdownOption("Arcball", Icons.Globe, CameraModes.Arcball),
        new DropdownOption("Walkthrough", Icons.StreetView, CameraModes.Walkthrough),
    };
    public GameDataContext Data;
    private MainWindow window;

    public ThornEditor(GameDataContext gameData, MainWindow mainWindow)
    {
        Title = "Thorn Editor";
        Data = gameData;
        window = mainWindow;
    }

    private void OnFileSelected(string[] paths)
    {
        var files = paths.Select(x => new FileInfo(x));

        foreach (var file in files)
        {
            var script = new ThnFile()
            {
                // TODO: Validate path is valid thorn
                // TODO: Load metadata once it exists
                File = file,
                FriendlyName = file.Name

            };
            FLLog.Debug("ThornEditor", $"Added script {script.File} into editor scene list");
            openScripts.Add(script);
        }

        openScripts = openScripts
            .GroupBy(x => x.File.FullName)
            .Select(x => x.First())
            .ToList();
    }


    private static readonly FileDialogFilters _thnFilters =
        new FileDialogFilters(new FileFilter("LUA files", "thn", "lua"));

    void Open(params string[] file)
    {
        FileDialog.OpenMultiple(OnFileSelected, filters: _thnFilters);
    }

    void Save()
    {

    }

    public override void Draw(double elapsed)
    {
        var sz = ImGui.GetContentRegionAvail();
        sz.Y -= 3 * ImGuiHelper.Scale;

        if (ImGui.BeginTable("##root", 2,
                ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.SizingFixedFit |
                ImGuiTableFlags.NoHostExtendY, sz))
        {
            ImGui.TableSetupColumn("#sidebar", ImGuiTableColumnFlags.WidthFixed,
                300 * ImGuiHelper.Scale);
            ImGui.TableSetupColumn("#main", ImGuiTableColumnFlags.WidthStretch);

            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            DrawSidebar();

            ImGui.TableNextColumn();
            if (openScripts.Count > 0)
            {
                DrawMain();
            }
            else
                ImGui.TextDisabled("Load one or more scripts into the scene to begin");
            ImGui.EndTable();
        }
    }

    private void DrawMain()
    {
        if (ImGui.BeginTable("##editor", 2))
        {

        }

        ImGui.EndTable();

    }

    private void DrawSidebar()
    {
        if (ImGui.Button("Load Script"))
        {
            Open();
        }


        if (ImGui.Button("Save Active Script"))
        {
            Save();
        }

        if (selectedScript != -1)
        {
            selectedScriptName = openScripts[selectedScript].FriendlyName;
        }

        ImGui.Separator();
        ImGui.Text($"Active Script: {selectedScriptName}");
        ImGui.TextDisabled("Loaded Scripts");
        ImGui.Separator();
        ImGui.BeginChild("loaded_scripts_list");

        // Table of scripts and removal button

        if (!ImGui.BeginTable("loaded_scripts_table", 2))
        {
            ImGui.EndChild();
            return;
        }

        ImGui.TableSetupColumn("##tbl_label", ImGuiTableColumnFlags.WidthStretch, 8);
        ImGui.TableSetupColumn("##tbl_dismiss", ImGuiTableColumnFlags.WidthStretch, 2);


        for (int scriptIdx = 0; scriptIdx < openScripts.Count; scriptIdx++)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.PushID(scriptIdx);

            var script = openScripts[scriptIdx];
            var isSel = selectedScript == scriptIdx;

            if (ImGui.Selectable(script.FriendlyName, isSel))
            {
                selectedScript = scriptIdx;
            }

            ImGui.TableNextColumn();

            if (isSel)
            {
                ImGui.PushStyleVarY(ImGuiStyleVar.FramePadding, 0);
                ImGui.PushStyleColor(ImGuiCol.Button, new Vector4(1.0f, 0.3f, 0.3f, 0));
                ImGui.PushStyleColor(ImGuiCol.Border, new Vector4(1.0f, 0.3f, 0.3f, 0));
                ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1.0f, 0.3f, 0.3f, 1));
                if (ImGui.Button(Icons.X))
                {
                    if (selectedScript == scriptIdx)
                    {
                        selectedScript = -1;
                        selectedScriptName = "None";
                    }
                    openScripts.RemoveAt(scriptIdx);
                    scriptIdx--;
                }
                if (ImGui.IsItemHovered())
                {
                    ImGui.SetTooltip("Remove script from the current thorn scene");
                }

                ImGui.PopStyleVar();
                ImGui.PopStyleColor(3);
            }

            ImGui.PopID();
        }

        ImGui.EndTable();
        ImGui.EndChild();
    }
}

public class ThnFile
{
    public required FileInfo File;
    public required string FriendlyName;
}

