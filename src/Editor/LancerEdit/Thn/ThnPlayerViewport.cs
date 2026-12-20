#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using ImGuiNET;
using LibreLancer;
using LibreLancer.Graphics;
using LibreLancer.Graphics.Vertices;
using LibreLancer.Render;
using LibreLancer.Render.Cameras;
using LibreLancer.Shaders;
using LibreLancer.Thn;

namespace LancerEdit.Thn;

public sealed class ThnPlayerViewport : IDisposable
{
    public List<ThnSceneLayer> ActiveLayers = [];

    public bool ShowMarkers = true;
    public bool ShowCompoundLabels = true;
    public bool ShowPaths = true;
    public bool ShowCameras = true;
    public bool ShowLightLabels = true;
    public bool ShowLightRadius = false;
    public bool ShowAudioLabels = true;
    public bool ShowPSysLabels = true;

    public bool UseFreeCamera;
    public float CameraWidgetScale = 0.2f;
    public int SelectedDfmMode = 0;
    public bool DeformableInScene = false;

    public double CurrentTime => cutscene.CurrentTime;

    private List<ThnSceneObject> deformables;
    private Dictionary<MotionPath, PathMesh> pathMeshCache = new();

    public CameraModes Mode
    {
        get => _viewport.Mode;
        set => _viewport.Mode = value;
    }

    private readonly Viewport3D _viewport;
    private Cutscene cutscene;

    private Vector3 arcballTarget = Vector3.Zero;

    private List<ThnSceneObject> motionPaths;
    private List<ThnSceneObject> cameras;

    private int lastWidth = 1, lastHeight = 1;
    private double drawElapsed;

    public ThnPlayerViewport(MainWindow mw)
    {
        _viewport = new Viewport3D(mw);
        _viewport.EnableAntiAliasing = false;
        _viewport.Draw3D = DrawGL;
        _viewport.Mode = CameraModes.Arcball;
        _viewport.DefaultOffset =
            _viewport.CameraOffset = new Vector3(0, 50, 0);
    }

    private Vector3 GetDefaultArcballOrigin()
    {
        foreach (var camera in cameras)
        {
            return camera.Entity.Position ?? Vector3.Zero;
        }

        return Vector3.Zero;
    }

    public void RestartCutscene(GameDataContext gameData, MainWindow win)
    {
        var ctx = new ThnScriptContext(null);
        cutscene = new Cutscene(ctx, gameData.GameData, gameData.Resources, gameData.Sounds,
            new Rectangle(0, 0, 240, 240), win);
        cutscene.BeginScene(ActiveLayers.Select(x => new ThnScript(File.ReadAllBytes(x.File.FullName),
            gameData.GameData.Items.ThornReadCallback, x.File.FullName)));

        DeformableInScene = false;
        cameras = [.. cutscene.AllCameras];
        motionPaths = [.. cutscene.AllMotionPaths];
        deformables = [.. cutscene.AllDeformables];

        if (deformables.Count > 0)
        {
            DeformableInScene = true;
        }

        arcballTarget = GetDefaultArcballOrigin();
    }

    public void ResetCamera()
    {
        _viewport.ResetControls();
    }

    public void Draw(double elapsed)
    {
        drawElapsed = elapsed;
        var cpos = ImGui.GetCursorPos();
        _viewport.SetInputsEnabled(UseFreeCamera);
        _viewport.Draw();

        ImGui.SetCursorPos(cpos + ImGui.GetStyle().FramePadding);
        DrawMarkerOverlay();
    }

    private void DrawPath(RenderContext rstate, LineRenderer lines, ThnSceneObject thnObject)
    {
        var path = thnObject.Entity.Path!;
        if(!pathMeshCache.TryGetValue(path, out var mesh) || mesh.Version != path.Version)
        {
            mesh?.Dispose();
            mesh = new PathMesh(rstate, path);
        }
        mesh.Draw(rstate, lines, new(thnObject.Translate, thnObject.Rotate), Color4.White);
    }

    private void RenderGizmos()
    {
        if (ShowCameras)
        {
            for (var i = 0; i < cameras.Count; i++)
            {
                // TODO: Get camera state and color the gizmo accordingly
                var entityTransform = new Transform3D()
                {
                    Position = cameras[i].Translate,
                    Orientation = cameras[i].Rotate
                };
                cutscene.Renderer!.DebugRenderer.DrawFrustum(entityTransform.Matrix(), CameraWidgetScale,
                    Color4.Violet);
            }
        }

        if (ShowPaths)
        {
            for (var i = 0; i < motionPaths.Count; i++)
            {
                DrawPath(cutscene.Renderer!.RenderContext, cutscene.Renderer!.DebugRenderer, motionPaths[i]);
            }
        }
    }

    private LookAtCamera? GetFreeCamera(int renderWidth, int renderHeight)
    {
        if (!UseFreeCamera)
        {
            return null;
        }

        var cam = new LookAtCamera();
        Matrix4x4 rot = Matrix4x4.CreateRotationX(_viewport.CameraRotation.Y) *
                        Matrix4x4.CreateRotationY(_viewport.CameraRotation.X);
        var dir = Vector3.Transform(-Vector3.UnitZ, rot);
        var to = _viewport.CameraOffset + (dir * 10);
        var from = _viewport.CameraOffset;
        if (_viewport.Mode == CameraModes.Arcball)
        {
            to = arcballTarget;
            from += to;
        }

        cam.Update(renderWidth, renderHeight, from, to, rot);
        return cam;
    }

    private void DrawGL(int w, int h)
    {
        cutscene.Update(drawElapsed);
        cutscene.UpdateViewport(new Rectangle(0, 0, w, h), (float)w / h);
        cutscene.Renderer!.DfmMode = (DfmDrawMode)SelectedDfmMode;
        cutscene.Renderer.OpaqueHook = RenderGizmos;
        cutscene.Draw(drawElapsed, w, h, GetFreeCamera(w, h));
        lastWidth = w;
        lastHeight = h;
    }

    private bool WorldToScreen(Vector3 world, out Vector2 screen, LookAtCamera freeCam)
    {
        screen = Vector2.Zero;
        var proj = freeCam?.ViewProjection ?? cutscene.CameraHandle.ViewProjection;
        var clip = Vector4.Transform(new Vector4(world, 1), proj);
        if (Math.Abs(clip.W) < float.Epsilon)
        {
            return false;
        }

        clip /= clip.W;
        if (clip.X < -1 || clip.X > 1 || clip.Y < -1 || clip.Y > 1 || clip.Z < 0 || clip.Z > 1)
        {
            return false;
        }

        screen = new Vector2(
            (clip.X * 0.5f + 0.5f) * _viewport.ControlWidth,
            (1f - (clip.Y * 0.5f + 0.5f)) * _viewport.ControlHeight);
        return true;
    }

    private void DrawIndividualLabel(Vector2 pos, ImDrawListPtr draw, ThnSceneObject thnObject)
    {
        Action<Vector2, ImDrawListPtr, ThnSceneObject>? func = thnObject.Entity.Type switch
        {
            EntityTypes.Marker when ShowMarkers => DrawMarker,
            EntityTypes.PSys when ShowPSysLabels => DrawPSysLabel,
            EntityTypes.Compound when ShowCompoundLabels => DrawCompound,
            EntityTypes.Camera when ShowCameras => DrawCamera,
            EntityTypes.Sound when ShowAudioLabels => DrawSound,
            EntityTypes.MotionPath when ShowPaths => DrawMotionPath,
            EntityTypes.Light when ShowLightLabels => DrawLight,
            _ => null,
        };

        if (func is not null)
        {
            func.Invoke(pos, draw, thnObject);
            DrawTextLabel(pos, draw, thnObject.Name);
        }

        return;

        static void DrawTextLabel(Vector2 pos, ImDrawListPtr draw, string label)
        {
            draw.AddText(pos + new Vector2(8, -8), ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.9f)), label);
        }

        static void DrawCompound(Vector2 pos, ImDrawListPtr draw, ThnSceneObject thnObject)
        {
            draw.AddCircleFilled(pos, 6, ImGui.GetColorU32(new Vector4(0.0968f, 0.920f, 0.0828f, 0.9f)), 4);
        }

        static void DrawPSysLabel(Vector2 pos, ImDrawListPtr draw, ThnSceneObject thnObject)
        {
            // TODO: Get sParam and Active states of the PSys entry and represent these in the debug overlay
            draw.AddCircle(pos, 10, ImGui.GetColorU32(new Vector4(0.0968f, 0.0828f, 0.920f, 0.9f)), 3);
            DrawTextLabel(pos, draw, thnObject.Name);
        }

        void DrawMotionPath(Vector2 unused1, ImDrawListPtr unused2, ThnSceneObject unused3)
        {
            draw.AddCircle(pos, 6, ImGui.GetColorU32(new Vector4(1f, 1f, 0f, 0.9f)), 12);
        }

        static void DrawCamera(Vector2 pos, ImDrawListPtr draw, ThnSceneObject thnObject)
        {
            draw.AddCircleFilled(pos, 6, ImGui.GetColorU32(new Vector4(0.933f, 0.51f, 0.933f, 0.9f)), 12);
        }

        static void DrawMarker(Vector2 pos, ImDrawListPtr draw, ThnSceneObject thnObject)
        {
            draw.AddCircle(pos, 10, ImGui.GetColorU32(new Vector4(1f, 0.4f, 0.1f, 0.9f)), 12);
        }

        void DrawLight(Vector2 unused1, ImDrawListPtr unused2, ThnSceneObject unused3)
        {
            var coreLabelColor = new Vector4(0.906f, 0.920f, 0.0828f, 0.7f);
            var labelColor = new Vector4(0.906f, 0.920f, 0.0828f, 0.05f);
            if (!thnObject.Light!.Active)
            {
                coreLabelColor = new Vector4(0.279f, 0.282f, 0.118f, 0.7f);
                labelColor = new Vector4(0.279f, 0.282f, 0.118f, 0f);
            }

            var lightRadius = thnObject.Light.Light.Range;
            draw.AddCircleFilled(pos, 25, ImGui.GetColorU32(coreLabelColor), 5);

            if (ShowLightRadius)
            {
                draw.AddCircleFilled(pos, lightRadius, ImGui.GetColorU32(labelColor), 36);
            }
        }

        static void DrawSound(Vector2 pos, ImDrawListPtr draw, ThnSceneObject thnObject)
        {
            var soundRadiusMin = thnObject.Sound!.Props?.Dmin;
            var soundRadiusMax = thnObject.Sound!.Props?.Dmax;
            var coreLabelColor = new Vector4(0.920f, 0.0828f, 0.167f, 0.9f);
            var labelColor = new Vector4(0.920f, 0.0828f, 0.167f, 0.2f);

            draw.AddCircle(pos, 15, ImGui.GetColorU32(coreLabelColor), 6);
            draw.AddCircleFilled(pos, soundRadiusMin ?? 0, ImGui.GetColorU32(labelColor), 12);
            draw.AddCircle(pos, soundRadiusMax ?? 0, ImGui.GetColorU32(coreLabelColor), 36);
        }
    }

    private void DrawPathPoints(ImDrawListPtr draw)
    {
        if (!ShowPaths)
        {
            return;
        }

        for (int i = 0; i < motionPaths.Count; i++)
        {
            var rawVectors = motionPaths[i].Entity.Path!.RawVectors;
            for (int v = 0; v < rawVectors.Count; v++)
            {
                var freeCam = GetFreeCamera(lastWidth, lastHeight);
                var min = ImGui.GetItemRectMin();
                WorldToScreen(rawVectors[v] + motionPaths[i].Translate, out var screen, freeCam!);

                var pointPos = min + screen;
                if (screen == Vector2.Zero)
                {
                    continue;
                }

                draw.AddCircleFilled(pointPos, 6, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.9f)), 12);
            }
        }
    }

    private void DrawMarkerOverlay()
    {
        var freeCam = GetFreeCamera(lastWidth, lastHeight);
        var min = ImGui.GetItemRectMin();
        var draw = ImGui.GetWindowDrawList();

        foreach (var thnObject in cutscene.AllObjects)
        {
            if (!WorldToScreen(thnObject.Translate, out var screen, freeCam!))
            {
                continue;
            }

            var pos = min + screen;
            DrawIndividualLabel(pos, draw, thnObject);
            DrawPathPoints(draw);
        }
    }

    public void Dispose()
    {
        cutscene.Dispose();
        _viewport.Dispose();
        foreach (var m in pathMeshCache.Values)
            m.Dispose();
    }
}
