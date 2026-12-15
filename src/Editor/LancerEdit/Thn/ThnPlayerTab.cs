using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using ImGuiNET;
using LibreLancer;
using LibreLancer.Dialogs;
using LibreLancer.ImUI;
using LibreLancer.Thn;

namespace LancerEdit.Thn;

public sealed class ThnPlayerTab : GameContentTab
{
    private readonly MainWindow win;
    private bool decompiledOpen = false;


    private ThnSceneLayer currentLayer;

    private readonly GameDataContext gameData;
    private readonly ThnPlayerViewport viewport;


    private int selectedScript = -1;
    private string selectedScriptName = "None";

    private bool isPlaying = true;

    private static readonly DropdownOption[] _camModes =
    [
        new DropdownOption("Arcball", Icons.Globe, CameraModes.Arcball),
        new DropdownOption("Walkthrough", Icons.StreetView, CameraModes.Walkthrough)
    ];

    public ThnPlayerTab(GameDataContext gd, MainWindow mw)
    {
        Title = "Thn Player";
        gameData = gd;
        win = mw;
        viewport = new ThnPlayerViewport(mw);
    }

    public ThnPlayerTab(GameDataContext gd, MainWindow mw, params string[] files)
        : this(gd, mw)
    {
    }

    private void OnFileSelected(string[] paths)
    {
        var files = paths.Select(x => new FileInfo(x));
        foreach (var file in files)
        {
            var thnScript = new ThnScript(File.ReadAllBytes(file.FullName), gameData.GameData.Items.ThornReadCallback,
                file.FullName);


            var script = new ThnSceneLayer()
            {
                File = file,
                FriendlyName = file.Name,
                Script = thnScript,
                IsActiveLayer = false,
                Decompiled = ThnDecompile.Decompile(file.FullName, gameData.GameData.Items.ThornReadCallback),
                Cameras = thnScript.Cameras.ToList(),
                Paths = thnScript.MotionPaths.Select(GetPathPoints).ToList()
            };

            FLLog.Info("ThnPlayer", $"Added script {script.File} into player scene list");
            FLLog.Debug("ThnPlayer",
                $"Parsed {script.Script.Entities.Count} entities and {script.Script.Events.Count} events in {script.FriendlyName}");
            FLLog.Debug("ThnPlayer",
                $"Parsed {script.Cameras.Count} cameras and {script.Paths.Count} paths in {script.FriendlyName}");
            viewport.activeLayers.Add(script);
        }

        viewport.activeLayers = viewport.activeLayers
            .GroupBy(x => x.File.FullName)
            .Select(x => x.First())
            .ToList();
        viewport.RestartCutscene(gameData, win);
    }

    void Reload()
    {
        List<string> toReload = [];
        foreach (var layer in viewport.activeLayers)
        {
            toReload.Add(layer.File.FullName);
        }

        OnFileSelected(toReload.ToArray());
    }

    DropdownOption[] dfmOptions = new DropdownOption[]
    {
        new DropdownOption("Mesh", Icons.Cube),
        new DropdownOption("Mesh+Bones", Icons.Cube),
        new DropdownOption("Mesh+Hardpoints", Icons.Cube),
        new DropdownOption("Mesh+Bones+Hardpoints", Icons.Cube),
        new DropdownOption("Bones", Icons.Cube),
        new DropdownOption("Hardpoints", Icons.Cube),
        new DropdownOption("Bones+Hardpoints", Icons.Cube),
    };

    private static List<Vector3> GetPathPoints(ThnEntity entity)
    {
        var path = entity.Path ?? throw new InvalidOperationException("Non path entity passed to GetPathPoints");
        if (path.segments.Length == 0)
        {
            return [path.startPoint, path.endPoint];
        }

        var pointList = path.segments.Select(x => x.c0).Concat([path.endPoint]).ToList();

        FLLog.Debug("ThnPlayer", $"Parsed path {entity.Name} with {pointList.Count} points.");
        return pointList;
    }

    private static readonly FileDialogFilters _thnFilters = new(new FileFilter("LUA files", "thn", "lua"));

    private void DrawSidebar()
    {
        if (ImGui.Button("Add Script"))
        {
            FileDialog.OpenMultiple(OnFileSelected, filters: _thnFilters);
        }

        if (selectedScript != -1)
        {
            selectedScriptName = viewport.activeLayers[selectedScript].FriendlyName;
        }

        ImGui.Separator();
        ImGui.TextDisabled($"Active Layer: {selectedScriptName}");
        ImGui.Separator();
        ImGui.TextDisabled("Loaded Scripts");
        ImGui.BeginChild("loaded_scripts_list");

        // Table of scripts and removal button
        if (!ImGui.BeginTable("loaded_scripts_table", 2))
        {
            ImGui.EndChild();
            return;
        }

        ImGui.TableSetupColumn("##tbl_label", ImGuiTableColumnFlags.WidthStretch, 8);
        ImGui.TableSetupColumn("##tbl_dismiss", ImGuiTableColumnFlags.WidthStretch, 2);

        if (viewport.activeLayers.Count == 0)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextDisabled("Load one or more scripts into the scene");
            ImGui.Spacing();
        }

        for (var scriptIdx = 0; scriptIdx < viewport.activeLayers.Count; scriptIdx++)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.PushID(scriptIdx);

            var script = viewport.activeLayers[scriptIdx];
            var isSel = selectedScript == scriptIdx;

            if (ImGui.Selectable(script.FriendlyName, isSel))
            {
                selectedScript = scriptIdx;
                script.IsActiveLayer = true;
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

                    script.IsActiveLayer = false;
                    viewport.activeLayers.RemoveAt(scriptIdx);
                    viewport.RestartCutscene(gameData, win);
                    FLLog.Info("ThornEditor", $"Removed script {script.File} from editor scene list");
                    scriptIdx--;
                }

                ImGui.PopStyleVar();
                ImGui.PopStyleColor(3);

                if (ImGui.IsItemHovered())
                {
                    ImGui.SetTooltip("Remove script layer from the current thorn scene");
                }
            }

            ImGui.PopID();
        }

        ImGui.EndTable();
        ImGui.EndChild();
    }

    private void DrawToolbar()
    {
        if (ImGuiExt.DropdownButton($"{Icons.Eye} View"))
        {
            ImGui.OpenPopup("viewpanel");
        }

        if (ImGui.BeginPopup("viewpanel"))
        {
            ViewPanel();
            ImGui.EndPopup();
        }

        ImGui.SameLine();
        using (var tb = Toolbar.Begin("##toolbar", true))
        {
            ImGui.BeginDisabled(!viewport.useFreeCamera);
            var intMode = (int)viewport.Mode;
            tb.DropdownButtonItem("Camera Mode", ref intMode, _camModes);
            viewport.Mode = (CameraModes)_camModes[intMode].Tag!;
            ImGui.EndDisabled();
            tb.CheckItem("Free Cam", ref viewport.useFreeCamera);
            tb.ToggleButtonItem("Decompiled", ref decompiledOpen);
            if (tb.ButtonItem("Reload"))
            {
                Reload();
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip("Reload the active scene from the currently selected files");
            }
        }

        ImGui.SameLine();
        ImGui.BeginDisabled();
        ImGui.Button($"T: {viewport.CurrentTime:F4}");
        ImGui.EndDisabled();
    }

    private void DrawMain(double elapsed)
    {
        ImGuiHelper.AnimatingElement();
        viewport.Draw(elapsed);
        DrawToolbar();
    }

    private void ViewPanel()
    {
        ImGui.Checkbox("Show Audio Labels", ref viewport.showAudioLabels);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Show audio markers and draw their dmin and dmax values");
        }

        ImGui.Checkbox("Show Cameras", ref viewport.showCameras);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Show camera objects and their orientation");
        }

        ImGui.Checkbox("Show Compound Labels", ref viewport.showCompoundLabels);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Mark and label compound objects in the scene");
        }

        ImGui.Checkbox("Show Simple Paths", ref viewport.showPaths);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Show simple point to point path representations");
        }

        ImGui.Checkbox("Show Markers", ref viewport.showMarkers);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Mark and label marker objects in the scene");
        }

        ImGui.Checkbox("Show PSys Labels", ref viewport.showPSysLabels);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Mark and label pSys objects in the scene");
        }

        ImGui.Checkbox("Show Light Labels", ref viewport.showLightLabels);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Mark and label light objects in the scene");
        }

        ImGui.Checkbox("Show Light Radius", ref viewport.showLightRadius);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Draw radius for active light objects in the scene");
        }
    }

    public override void Draw(double elapsed)
    {
        var size = ImGui.GetContentRegionAvail();
        size.Y -= 3 * ImGuiHelper.Scale;

        if (ImGui.BeginTable("##root", 2,
                ImGuiTableFlags.BordersInnerV | ImGuiTableFlags.SizingFixedFit |
                ImGuiTableFlags.NoHostExtendY, size))
        {
            ImGui.TableSetupColumn("#sidebar", ImGuiTableColumnFlags.WidthFixed, 300 * ImGuiHelper.Scale);
            ImGui.TableSetupColumn("#main", ImGuiTableColumnFlags.WidthStretch);

            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            DrawSidebar();

            ImGui.TableNextColumn();
            if (viewport.activeLayers.Count > 0)
            {
                DrawMain(elapsed);
            }
            else
            {
                ImGui.TextDisabled("Load a thorn script to begin.");
            }

            ImGui.EndTable();
            DrawDecompiled();
        }
    }

    private void DrawDecompiled()
    {
        if (!decompiledOpen || viewport.activeLayers.Count == 0)
        {
            return;
        }

        ImGui.SetNextWindowSize(new Vector2(300, 300), ImGuiCond.FirstUseEver);
        var j = 0;
        if (!ImGui.Begin("Decompiled", ref decompiledOpen))
        {
            ImGui.End();
            return;
        }

        ImGui.BeginTabBar("##tabs", ImGuiTabBarFlags.Reorderable);
        // ReSharper disable once ForeachCanBePartlyConvertedToQueryUsingAnotherGetEnumerator
        foreach (var file in viewport.activeLayers)
        {
            var tab = ImGuiExt.IDWithExtra(file.FriendlyName, j++);
            if (!ImGui.BeginTabItem(tab))
            {
                continue;
            }

            if (ImGui.Button(Icons.Copy))
            {
                win.SetClipboardText(file.Decompiled);
            }

            var th = ImGui.GetWindowHeight() - 100;
            var bufSize = Encoding.UTF8.GetByteCount(file.Decompiled) + 1;

            ImGui.SetNextItemWidth(-1);
            ImGui.PushFont(ImGuiHelper.SystemMonospace, 0);
            ImGui.InputTextMultiline("##src", ref file.Decompiled, (uint)bufSize, new Vector2(0, th),
                ImGuiInputTextFlags.ReadOnly);
            ImGui.PopFont();
            ImGui.EndTabItem();
        }

        ImGui.EndTabBar();
        ImGui.End();
    }

    public override void Dispose() => viewport.Dispose();
}
