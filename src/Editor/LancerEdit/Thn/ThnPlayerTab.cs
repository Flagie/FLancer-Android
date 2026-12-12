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
using LibreLancer.Render;
using LibreLancer.Render.Cameras;
using LibreLancer.Thn;

namespace LancerEdit.Thn;

public class ThnPlayerTab : GameContentTab
{
    private MainWindow win;

    private DecompiledThn[] decompiled;
    private bool decompiledOpen = false;

    private List<ThnSceneLayer> activeLayers = [];
    private ThnSceneLayer currentLayer;
    private Cutscene cutscene;
    private GameDataContext gameData;

    private List<string> openFiles = new List<string>();

    private Viewport3D viewport;
    private bool useFreeCamera = false;

    private int selectedScript = -1;
    private string selectedScriptName = "None";
    private int lastWidth = 1, lastHeight = 1;
    private int cameraMode = 0;

    private bool showMarkers = true;
    private bool showCompoundLabels = true;
    private bool showPaths = true;
    private bool showCameras = true;
    private bool ShowLightLabels = true;
    private bool ShowLightRadius = true;
    private bool showAudioLabels = true;
    private bool showPSysLabels = true;

    private static readonly DropdownOption[] camModes= new[]
    {
        new DropdownOption("Arcball", Icons.Globe, CameraModes.Arcball),
        new DropdownOption("Walkthrough", Icons.StreetView, CameraModes.Walkthrough),
    };

    public class DecompiledThn
    {
        public string Name;
        public string Text;
    }

    public ThnPlayerTab(GameDataContext gameData, MainWindow mw)
    {
        Title = "Thn Player";
        this.gameData = gameData;
        this.win = mw;
        viewport = new Viewport3D(mw);
        viewport.EnableAntiAliasing = false;
        viewport.Draw3D = DrawGL;
    }

    public ThnPlayerTab(GameDataContext gameData, MainWindow mw, params string[] files)
        : this(gameData, mw)
    {
        //Open(files);
    }

    private void OnFileSelected(string[] paths)
    {
        var files = paths.Select(x => new FileInfo(x));
        foreach (var file in files)
        {
            var script = new ThnSceneLayer()
            {
                File = file,
                FriendlyName = file.Name,
                Script = new ThnScript(File.ReadAllBytes(file.FullName), gameData.GameData.Items.ThornReadCallback, file.FullName),
                IsActiveLayer = false,
                Decompiled = new DecompiledThn()
                {
                    Name = file.FullName,
                    Text = ThnDecompile.Decompile(file.FullName, gameData.GameData.Items.ThornReadCallback)
                }
            };
            FLLog.Info("ThnPlayer", $"Added script {script.File} into player scene list");
            FLLog.Debug("ThnPlayer", $"Parsed {script.Script.Entities.Count} entities and {script.Script.Events.Count} events in script");
            activeLayers.Add(script);
        }
        activeLayers = activeLayers
            .GroupBy(x => x.File.FullName)
            .Select(x => x.First())
            .ToList();
        RestartCutscene();
    }

    private void RestartCutscene()
    {
        var ctx = new ThnScriptContext(null);
        cutscene = new Cutscene(ctx, gameData.GameData,  gameData.Resources, gameData.Sounds, new Rectangle(0,0,240,240), win);
        cutscene.BeginScene(activeLayers.Select(x => new ThnScript(File.ReadAllBytes(x.File.FullName), gameData.GameData.Items.ThornReadCallback, x.File.FullName)));
    }

    void Reload()
    {
        List<string> toReload = [];
        foreach (var layer in activeLayers)
        {
            toReload.Add(layer.File.FullName);
        }
        OnFileSelected(toReload.ToArray());
    }

    public override void Update(double elapsed)
    {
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

    private int selectedDfmMode = 0;

    private double drawElapsed;

    void DrawGL(int w, int h)
    {
        cutscene.Update(drawElapsed);
        cutscene.UpdateViewport(new Rectangle(0, 0, w, h), (float)w / h);
        cutscene.Renderer.DfmMode = (DfmDrawMode)selectedDfmMode;
        cutscene.Draw(drawElapsed, w, h);
        lastWidth = w;
        lastHeight = h;
    }

    LookAtCamera? GetFreeCamera(int renderWidth, int renderHeight)
    {
        if (!useFreeCamera)
            return null;
        var cam = new LookAtCamera();
        Matrix4x4 rot = Matrix4x4.CreateRotationX(viewport.CameraRotation.Y) *
                        Matrix4x4.CreateRotationY(viewport.CameraRotation.X);
        var dir = Vector3.Transform(-Vector3.UnitZ, rot);
        var to = viewport.CameraOffset + (dir * 10);
        if (viewport.Mode == CameraModes.Arcball)
            to = Vector3.Zero;
        cam.Update(renderWidth, renderHeight, viewport.CameraOffset, to, rot);
        return cam;
    }

    private bool WorldToScreen(Vector3 world, out Vector2 screen, LookAtCamera? freeCam)
    {
        screen = Vector2.Zero;
        if (cutscene == null)
            return false;

        var proj = freeCam?.ViewProjection ?? cutscene.CameraHandle.ViewProjection;
        var clip = Vector4.Transform(new Vector4(world, 1), proj);
        if (Math.Abs(clip.W) < float.Epsilon)
            return false;

        clip /= clip.W;
        if (clip.X < -1 || clip.X > 1 || clip.Y < -1 || clip.Y > 1 || clip.Z < 0 || clip.Z > 1)
            return false;

        screen = new Vector2(
            (clip.X * 0.5f + 0.5f) * viewport.ControlWidth,
            (1f - (clip.Y * 0.5f + 0.5f)) * viewport.ControlHeight);
        return true;
    }


    private void _drawTextLabel(Vector2 pos, ImDrawListPtr draw, string label)
    {
        draw.AddText(pos + new Vector2(8, -8), ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.9f)), label);
    }

    private void DrawIndividualLabel(Vector2 pos, ImDrawListPtr draw, ThnSceneObject thnObject)
    {
        switch (thnObject.Entity.Type)
        {
            case EntityTypes.Marker:
                if(showMarkers)
                {
                    draw.AddCircle(pos, 10, ImGui.GetColorU32(new Vector4(1f, 0.4f, 0.1f, 0.9f)), 12);
                    _drawTextLabel(pos, draw, thnObject.Name);
                }
                break;
            case EntityTypes.PSys:
                if(showPSysLabels)
                {
                    draw.AddCircle(pos, 10, ImGui.GetColorU32(new Vector4(0.0968f, 0.0828f, 0.920f, 0.9f)), 3);
                    _drawTextLabel(pos, draw, thnObject.Name);
                }
                break;
            case EntityTypes.Compound:

                if(showCompoundLabels)
                {
                    draw.AddCircleFilled(pos, 6, ImGui.GetColorU32(new Vector4(0.0968f, 0.920f, 0.0828f, 0.9f)), 4);
                    _drawTextLabel(pos, draw, thnObject.Name);
                }
                break;
            case EntityTypes.MotionPath:
                if(showPaths)
                {
                    // TODO: Draw this in 3D
                    var startPoint = thnObject.Entity.Path;
                    //draw.AddCircle(pos, 6, ImGui.GetColorU32(new Vector4(1f, 0.4f, 0.1f, 0.9f)), 12);
                    //_drawTextLabel(pos, draw, thnObject.Name);
                }
                break;
            case EntityTypes.Camera:
                if(showCameras)
                {
                    // TODO: Draw this in 3D
                    //draw.AddCircle(pos, 6, ImGui.GetColorU32(new Vector4(1f, 0.4f, 0.1f, 0.9f)), 4);
                    //_drawTextLabel(pos, draw, thnObject.Name);
                }
                break;
            case EntityTypes.Light:
                if(ShowLightLabels)
                {
                    var coreLabelColor = new Vector4(0.906f, 0.920f, 0.0828f, 0.7f);
                    var labelColor = new Vector4(0.906f, 0.920f, 0.0828f, 0.05f);
                    if (!thnObject.Light.Active)
                    {
                        coreLabelColor =  new Vector4(0.920f, 0.0828f, 0.167f, 0.7f);
                        labelColor = new Vector4(0.920f, 0.0828f, 0.167f, 0f);
                    }
                    var lightRadius = thnObject.Light.Light.Range;
                    draw.AddCircleFilled(pos, 25, ImGui.GetColorU32(coreLabelColor), 5);

                    if (ShowLightRadius)
                    {
                        draw.AddCircleFilled(pos, lightRadius, ImGui.GetColorU32(labelColor), 36);
                    }

                    _drawTextLabel(pos, draw, thnObject.Name);
                }
                break;
            case EntityTypes.Sound:
                if(showAudioLabels)
                {
                    var soundRadiusMin = thnObject.Sound.Props.Dmin;
                    var soundRadiusMax = thnObject.Sound.Props.Dmax;
                    var coreLabelColor = new Vector4(0.920f, 0.0828f, 0.167f, 0.9f);
                    var labelColor = new Vector4(0.920f, 0.0828f, 0.167f, 0.2f);

                    draw.AddCircle(pos, 15, ImGui.GetColorU32(coreLabelColor), 6);
                    draw.AddCircleFilled(pos, soundRadiusMin, ImGui.GetColorU32(labelColor), 12);
                    draw.AddCircle(pos, soundRadiusMax, ImGui.GetColorU32(coreLabelColor), 36);
                    _drawTextLabel(pos, draw, thnObject.Name);
                }
                break;
        }
    }

    private void DrawMarkerOverlay()
    {
        if (cutscene == null)
            return;

        var freeCam = GetFreeCamera(lastWidth, lastHeight);
        var min = ImGui.GetItemRectMin();
        var draw = ImGui.GetWindowDrawList();

        foreach (var thnObject in cutscene.AllObjects)
        {
            if (!WorldToScreen(thnObject.Translate, out var screen, freeCam))
                continue;

            var pos = min + screen;
            DrawIndividualLabel(pos, draw, thnObject);
        }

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
            selectedScriptName = activeLayers[selectedScript].FriendlyName;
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


        if (activeLayers.Count == 0)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextDisabled("Load one or more scripts into the scene");
            ImGui.Spacing();
        }

        for (int scriptIdx = 0; scriptIdx < activeLayers.Count; scriptIdx++)
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.PushID(scriptIdx);

            var script = activeLayers[scriptIdx];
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
                    activeLayers.RemoveAt(scriptIdx);
                    RestartCutscene();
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

    public void DrawMain()
    {
        viewport.SetInputsEnabled(cutscene != null && useFreeCamera);
        ImGuiHelper.AnimatingElement();
        viewport.Draw();
        DrawMarkerOverlay();
    }

    private void ViewPanel()
    {
        ImGui.Checkbox("Show Audio Labels", ref showAudioLabels);
        ImGui.Checkbox("Show Cameras", ref showCameras);
        ImGui.Checkbox("Show Compound Labels", ref showCompoundLabels);
        ImGui.Checkbox("Show Paths", ref showPaths);
        ImGui.Checkbox("Show Markers", ref showMarkers);
        ImGui.Checkbox("Show PSys Labels", ref showPSysLabels);
        ImGui.Checkbox("Show Light Labels", ref ShowLightLabels);
        ImGui.Checkbox("Show Light Radius", ref ShowLightRadius);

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
            if(ImGuiExt.Button("Reload", cutscene != null))
                Reload();
            ImGui.SameLine();
            ImGui.Text($"T: {(cutscene?.CurrentTime ?? 0):F4}");
            ImGui.SameLine();
            if(ImGuiExt.ToggleButton("Decompiled", decompiledOpen, activeLayers.Count > 0))
                decompiledOpen = !decompiledOpen;
            ImGui.SameLine();
            ImGuiExt.DropdownButton("Dfm Mode", ref selectedDfmMode, dfmOptions);
            ImGui.SameLine();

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

            ImGui.Checkbox("Free Cam", ref useFreeCamera);
            ImGui.SameLine();
            ImGui.BeginDisabled(!useFreeCamera);
            ImGuiExt.DropdownButton("Camera Mode", ref cameraMode, camModes);
            viewport.Mode = (CameraModes) camModes[cameraMode].Tag;
            ImGui.EndDisabled();

            if (cutscene != null && activeLayers.Count > 0)
            {
                drawElapsed = elapsed;
                DrawMain();
            }
            else
                ImGui.TextDisabled("Load a thorn script to begin.");

            ImGui.EndTable();
            DrawDecompiled();
        }
    }

    void DrawDecompiled()
    {
        if (activeLayers.Count > 0 && decompiledOpen)
        {
            ImGui.SetNextWindowSize(new Vector2(300,300), ImGuiCond.FirstUseEver);
            int j = 0;
            if (ImGui.Begin("Decompiled", ref decompiledOpen))
            {
                ImGui.BeginTabBar("##tabs", ImGuiTabBarFlags.Reorderable);
                foreach (var file in activeLayers)
                {
                    var tab = ImGuiExt.IDWithExtra(file.FriendlyName, j++);
                    if (ImGui.BeginTabItem(tab))
                    {
                        if (ImGui.Button("Copy"))
                        {
                            win.SetClipboardText(file.Decompiled.Text);
                        }

                        ImGui.SetNextItemWidth(-1);
                        var th = ImGui.GetWindowHeight() - 100;
                        ImGui.PushFont(ImGuiHelper.SystemMonospace, 0);
                        var bufSize = Encoding.UTF8.GetByteCount(file.Decompiled.Text) + 1;
                        ImGui.InputTextMultiline("##src", ref file.Decompiled.Text, (uint)bufSize, new Vector2(0, th),
                            ImGuiInputTextFlags.ReadOnly);
                        ImGui.PopFont();
                        ImGui.EndTabItem();
                    }
                }
                ImGui.EndTabBar();
            }
            ImGui.End();
        }
    }

    public override void Dispose()
    {
        cutscene?.Dispose();
        viewport.Dispose();
    }
}


public class ThnSceneLayer
{
    public required FileInfo File;
    public required string FriendlyName;
    public required ThnScript Script;
    public required bool IsActiveLayer;
    public required ThnPlayerTab.DecompiledThn Decompiled;
}
