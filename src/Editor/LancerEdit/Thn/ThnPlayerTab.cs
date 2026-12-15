using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using ImGuiNET;
using LancerEdit.ModelEditor;
using LibreLancer;
using LibreLancer.ContentEdit;
using LibreLancer.Dialogs;
using LibreLancer.ImUI;
using LibreLancer.Render;
using LibreLancer.Render.Cameras;
using LibreLancer.Thn;


namespace LancerEdit.Thn;

public class ThnPlayerTab : GameContentTab
{
    private MainWindow win;

    private bool decompiledOpen = false;

    private List<ThnSceneLayer> activeLayers = [];
    private ThnSceneLayer currentLayer;
    private Cutscene cutscene;
    private readonly GameDataContext gameData;
    private readonly Viewport3D viewport;
    private bool useFreeCamera;

    private int selectedScript = -1;
    private string selectedScriptName = "None";
    private int lastWidth = 1, lastHeight = 1;
    private int cameraMode;

    private bool showMarkers = true;
    private bool showCompoundLabels = true;
    private bool showPaths = true;
    private bool showCameras = true;
    private bool showLightLabels = true;
    private bool showLightRadius;
    private bool showAudioLabels = true;
    private bool showPSysLabels = true;

    private bool isPlaying = true;

    private static readonly DropdownOption[] _camModes=
    [
        new DropdownOption("Arcball", Icons.Globe, CameraModes.Arcball),
        new DropdownOption("Walkthrough", Icons.StreetView, CameraModes.Walkthrough)
    ];

    public ThnPlayerTab(GameDataContext gameData, MainWindow mw)
    {
        Title = "Thn Player";
        this.gameData = gameData;
        this.win = mw;
        viewport = new Viewport3D(mw);
        viewport.EnableAntiAliasing = false;
        viewport.Draw3D = DrawGL;
        viewport.Mode = CameraModes.Arcball;
        viewport.DefaultOffset =
            viewport.CameraOffset = new Vector3(0, 50, 0);
    }

    public ThnPlayerTab(GameDataContext gameData, MainWindow mw, params string[] files)
        : this(gameData, mw)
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
                Cameras = [],
                Paths = []


            };

            foreach (var entity in thnScript.Entities)
            {
                switch (entity.Value.Type)
                {
                    case EntityTypes.Camera:
                        script.Cameras.Add(entity.Value);
                        break;
                    case EntityTypes.MotionPath:
                        var pathPoints = _getPathPoints(entity.Value.Path);
                        script.Paths.Add(pathPoints);
                        break;
                }
            }

            FLLog.Info("ThnPlayer", $"Added script {script.File} into player scene list");
            FLLog.Debug("ThnPlayer", $"Parsed {script.Script.Entities.Count} entities and {script.Script.Events.Count} events in {script.FriendlyName}");
            FLLog.Debug("ThnPlayer", $"Parsed {script.Cameras.Count} cameras and {script.Paths.Count} paths in {script.FriendlyName}");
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
        cutscene.Renderer.OpaqueHook = RenderGizmos;
        cutscene.Draw(drawElapsed, w, h, GetFreeCamera(w, h));
        lastWidth = w;
        lastHeight = h;

    }

    // TODO initialize path point list on thn load, not on draw

    private List<Vector3> _getPathPoints(MotionPath path)
    {
        if(path.segments.Length == 0)
        {
            return new List<Vector3>([path.startPoint, path.endPoint]);
        }

        var pointList = new List<Vector3>();

        foreach (var segment in path.segments)
        {
            var rawPoint = segment.c0;
            pointList.Add(rawPoint);
        }
        pointList.Add(path.endPoint);


        return pointList;
    }


    private void DrawPath(List<Vector3> points)
    {
        for (int i = 0; i < points.Count -1; i++)
        {
            var a = points[i];
            var b = points[i + 1];
            cutscene.Renderer.DebugRenderer.DrawLine(a, b, Color4.White);

        }

    }


    private void RenderGizmos()
    {
        if (!showCameras || !showPaths)
        {
            return;
        }
        foreach (var layer in activeLayers)
        {

            if(showCameras)
            {
                foreach (var entity in layer.Cameras)
                {
                    // TODO: Get camera state and color the gizmo accordingly
                    var entityTransform = new Transform3D()
                    {
                        Position = entity.Position ?? new Vector3(),
                        Orientation = entity.Rotation
                    };
                    cutscene.Renderer.DebugRenderer.DrawFrustum(entityTransform.Matrix(), 3,  Color4.Violet);
                }
            }
            if(showPaths)
            {
                foreach (var path in layer.Paths)
                {
                    DrawPath(path);
                }
            }

        }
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

    private static void _drawTextLabel(Vector2 pos, ImDrawListPtr draw, string label)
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
                    // TODO: Get sParam and Active states of the PSys entry and represent these in the debug overlay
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
                    draw.AddCircle(pos, 6, ImGui.GetColorU32(new Vector4(1f, 1f, 0f, 0.9f)), 12);
                    _drawTextLabel(pos, draw, thnObject.Name);
                }
                break;
            case EntityTypes.Camera:
                if(showCameras)
                {
                    draw.AddCircleFilled(pos, 6, ImGui.GetColorU32(new Vector4(0.933f, 0.51f, 0.933f, 0.9f)), 12);
                    _drawTextLabel(pos, draw, thnObject.Name);

                }
                break;
            case EntityTypes.Light:
                if(showLightLabels)
                {
                    var coreLabelColor = new Vector4(0.906f, 0.920f, 0.0828f, 0.7f);
                    var labelColor = new Vector4(0.906f, 0.920f, 0.0828f, 0.05f);
                    if (!thnObject.Light.Active)
                    {
                        coreLabelColor =  new Vector4(0.279f, 0.282f, 0.118f, 0.7f);
                        labelColor = new Vector4(0.279f, 0.282f, 0.118f, 0f);
                    }
                    var lightRadius = thnObject.Light.Light.Range;
                    draw.AddCircleFilled(pos, 25, ImGui.GetColorU32(coreLabelColor), 5);

                    if (showLightRadius)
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
            ImGui.BeginDisabled(!useFreeCamera);
            tb.DropdownButtonItem("Camera Mode", ref cameraMode, _camModes);
            viewport.Mode = (CameraModes) _camModes[cameraMode].Tag;
            ImGui.EndDisabled();
            tb.CheckItem("Free Cam", ref useFreeCamera);
            tb.ToggleButtonItem("Decompiled", ref decompiledOpen);
            if (tb.ButtonItem("Reload", cutscene != null))
            {
                Reload();
            }
        }

        ImGui.SameLine();
        ImGui.BeginDisabled();
        ImGui.Button($"T: {(cutscene?.CurrentTime ?? 0):F4}");
        ImGui.EndDisabled();
    }

    private void DrawMain()
    {
        viewport.SetInputsEnabled(cutscene != null && useFreeCamera);
        ImGuiHelper.AnimatingElement();
        var cpos = ImGui.GetCursorPos();
        viewport.Draw();
        ImGui.SetCursorPos(cpos + ImGui.GetStyle().FramePadding);
        DrawMarkerOverlay();
        DrawToolbar();
    }

    private void ViewPanel()
    {
        ImGui.Checkbox("Show Audio Labels", ref showAudioLabels);
        ImGui.Checkbox("Show Cameras", ref showCameras);
        ImGui.Checkbox("Show Compound Labels", ref showCompoundLabels);
        ImGui.Checkbox("Show Paths", ref showPaths);
        ImGui.Checkbox("Show Markers", ref showMarkers);
        ImGui.Checkbox("Show PSys Labels", ref showPSysLabels);
        ImGui.Checkbox("Show Light Labels", ref showLightLabels);
        ImGui.Checkbox("Show Light Radius", ref showLightRadius);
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
                            win.SetClipboardText(file.Decompiled);
                        }

                        ImGui.SetNextItemWidth(-1);
                        var th = ImGui.GetWindowHeight() - 100;
                        ImGui.PushFont(ImGuiHelper.SystemMonospace, 0);
                        var bufSize = Encoding.UTF8.GetByteCount(file.Decompiled) + 1;
                        ImGui.InputTextMultiline("##src", ref file.Decompiled, (uint)bufSize, new Vector2(0, th),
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
    public required string Decompiled;
    public required List<ThnEntity> Cameras;
    public required List<List<Vector3>> Paths;
}
