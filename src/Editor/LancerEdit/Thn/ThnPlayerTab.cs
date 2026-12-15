#nullable enable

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
    private readonly GameDataContext gameData;
    private readonly ThnPlayerViewport viewport;

    private int selectedScript = -1;
    private string selectedScriptName = "None";
    private bool decompiledOpen = false;
    private bool deformableInScene = false;

    private static readonly DropdownOption[] _camModes =
    [
        new("Arcball", Icons.Globe, CameraModes.Arcball),
        new("Walkthrough", Icons.StreetView, CameraModes.Walkthrough)
    ];

    private readonly DropdownOption[] dfmOptions =
    [
        new("Mesh", Icons.Cube),
        new("Mesh+Bones", Icons.Cube),
        new("Mesh+Hardpoints", Icons.Cube),
        new("Mesh+Bones+Hardpoints", Icons.Cube),
        new("Bones", Icons.Cube),
        new("Hardpoints", Icons.Cube),
        new("Bones+Hardpoints", Icons.Cube)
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

    private static Vector3 GetDefaultArcballOrigin(List<ThnSceneLayer> layers)
    {
        foreach (var layer in layers)
        {
            foreach (var camera in layer.Cameras)
            {
                return camera.Position ?? Vector3.Zero;
            }

            return Vector3.Zero;
        }

        return Vector3.Zero;
    }

    private void OnFileSelected(string[] paths)
    {
        var files = paths.Select(x => new FileInfo(x));
        deformableInScene = false;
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
                Cameras = [.. thnScript.Cameras],
                Deformables = [.. thnScript.Deformables],
                Paths = [.. thnScript.MotionPaths.Select(GetPathPoints)]
            };

            FLLog.Info("ThnPlayer", $"Added script {script.File} into player scene list");
            FLLog.Debug("ThnPlayer",
                $"Parsed {script.Script.Entities.Count} entities and {script.Script.Events.Count} events in {script.FriendlyName}");
            FLLog.Debug("ThnPlayer",
                $"Parsed {script.Cameras.Count} cameras and {script.Paths.Count} paths in {script.FriendlyName}");
            viewport.ActiveLayers.Add(script);
        }

        viewport.ActiveLayers =
        [
            .. viewport.ActiveLayers
                .GroupBy(x => x.File.FullName)
                .Select(x => x.First())
        ];

        foreach (var unused in viewport.ActiveLayers.Where(layer => layer.Deformables.Count > 0))
        {
            deformableInScene = true;
        }

        // Until we have object selection, to make the arcball camera usable, grab the first camera position in the scene and use that as the arcball target
        viewport.ArcballTarget = GetDefaultArcballOrigin(viewport.ActiveLayers);
        viewport.RestartCutscene(gameData, win);
    }

    private void Reload()
    {
        List<string> toReload = [];
        foreach (var layer in viewport.ActiveLayers)
        {
            toReload.Add(layer.File.FullName);
        }

        OnFileSelected([.. toReload]);
    }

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
            selectedScriptName = viewport.ActiveLayers[selectedScript].FriendlyName;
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

        if (viewport.ActiveLayers.Count == 0)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextDisabled("Load one or more scripts into the scene");
            ImGui.Spacing();
        }

        for (var scriptIdx = 0; scriptIdx < viewport.ActiveLayers.Count; scriptIdx++)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.PushID(scriptIdx);

            var script = viewport.ActiveLayers[scriptIdx];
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
                    viewport.ActiveLayers.RemoveAt(scriptIdx);
                    viewport.RestartCutscene(gameData, win);
                    FLLog.Info("ThornEditor", $"Removed script {script.File} from editor scene list");
                    scriptIdx--;
                    Reload();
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
            ImGui.BeginDisabled(!viewport.UseFreeCamera);
            var intMode = (int)viewport.Mode;
            tb.DropdownButtonItem("Camera Mode", ref intMode, _camModes);
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip("Select the camera mode to be used when free camera mode is enabled");
            }

            viewport.Mode = (CameraModes)_camModes[intMode].Tag!;
            if (tb.ButtonItem("Reset Camera"))
            {
                viewport.ResetCamera();
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip("Reset the free camera view to default");
            }

            ImGui.EndDisabled();
            tb.CheckItem("Free Cam", ref viewport.UseFreeCamera);
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip("Toggle free camera mode");
            }

            tb.ToggleButtonItem("Decompiled", ref decompiledOpen);
            if (tb.ButtonItem("Reload"))
            {
                Reload();
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip("Reload the active scene from the currently selected files");
            }

            ImGui.BeginDisabled(!deformableInScene);
            tb.DropdownButtonItem("DFM Mode", ref viewport.SelectedDfmMode, dfmOptions);
            ImGui.EndDisabled();
            if (ImGui.IsItemHovered())
            {
                ImGui.SetTooltip("Select the draw mode for deformable characters in the scene.");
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
        ImGui.Checkbox("Show Audio Labels", ref viewport.ShowAudioLabels);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Show audio markers and draw their dMin and dMax values");
        }

        ImGui.Checkbox("Show Cameras", ref viewport.ShowCameras);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Show camera objects and their orientation");
        }

        ImGui.Checkbox("Show Compound Labels", ref viewport.ShowCompoundLabels);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Mark and label compound objects in the scene");
        }

        ImGui.Checkbox("Show Simple Paths", ref viewport.ShowPaths);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Show simple point to point path representations");
        }

        ImGui.Checkbox("Show Markers", ref viewport.ShowMarkers);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Mark and label marker objects in the scene");
        }

        ImGui.Checkbox("Show PSys Labels", ref viewport.ShowPSysLabels);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Mark and label pSys objects in the scene");
        }

        ImGui.Checkbox("Show Light Labels", ref viewport.ShowLightLabels);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Mark and label light objects in the scene");
        }

        ImGui.BeginDisabled(!viewport.ShowLightLabels);
        ImGui.Checkbox("Show Light Radius", ref viewport.ShowLightRadius);
        if (ImGui.IsItemHovered())
        {
            ImGui.SetTooltip("Draw radius for active light objects in the scene");
        }

        ImGui.EndDisabled();
    }

    private void DrawDecompiled()
    {
        if (!decompiledOpen || viewport.ActiveLayers.Count == 0)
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
        foreach (var file in viewport.ActiveLayers)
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
            if (viewport.ActiveLayers.Count > 0)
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

    public override void Dispose() => viewport.Dispose();
}
