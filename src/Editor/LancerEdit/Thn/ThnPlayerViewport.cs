using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using ImGuiNET;
using LibreLancer;
using LibreLancer.Render;
using LibreLancer.Render.Cameras;
using LibreLancer.Thn;

namespace LancerEdit.Thn;

public sealed class ThnPlayerViewport : IDisposable
{
    public List<ThnSceneLayer> activeLayers = [];

    public bool showMarkers = true;
    public bool showCompoundLabels = true;
    public bool showPaths = true;
    public bool showCameras = true;
    public bool showLightLabels = true;
    public bool showLightRadius = false;
    public bool showAudioLabels = true;
    public bool showPSysLabels = true;

    public bool useFreeCamera;

    public double CurrentTime => cutscene.CurrentTime;

    public CameraModes Mode
    {
        get => _viewport.Mode;
        set => _viewport.Mode = value;
    }

    private Viewport3D _viewport;
    private Cutscene cutscene;

    private int lastWidth = 1, lastHeight = 1;

    private int selectedDfmMode = 0;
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

    public void RestartCutscene(GameDataContext gameData, MainWindow win)
    {
        var ctx = new ThnScriptContext(null);
        cutscene = new Cutscene(ctx, gameData.GameData, gameData.Resources, gameData.Sounds,
            new Rectangle(0, 0, 240, 240), win);
        cutscene.BeginScene(activeLayers.Select(x => new ThnScript(File.ReadAllBytes(x.File.FullName),
            gameData.GameData.Items.ThornReadCallback, x.File.FullName)));
    }

    public void Draw(double elapsed)
    {
        drawElapsed = elapsed;
        var cpos = ImGui.GetCursorPos();
        _viewport.SetInputsEnabled(useFreeCamera);
        _viewport.Draw();

        ImGui.SetCursorPos(cpos + ImGui.GetStyle().FramePadding);
        DrawMarkerOverlay();
    }

    private void DrawPath(List<Vector3> points)
    {
        for (var i = 0; i < points.Count - 1; i++)
        {
            var a = points[i];
            var b = points[i + 1];
            cutscene.Renderer!.DebugRenderer.DrawLine(a, b, Color4.White);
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
            if (showCameras)
            {
                for (var i = 0; i < layer.Cameras.Count; i++)
                {
                    // TODO: Get camera state and color the gizmo accordingly
                    var entityTransform = new Transform3D()
                    {
                        Position = layer.Cameras[i].Position ?? new Vector3(),
                        Orientation = layer.Cameras[i].Rotation
                    };
                    cutscene.Renderer!.DebugRenderer.DrawFrustum(entityTransform.Matrix(), 3, Color4.Violet);
                }
            }

            if (showPaths)
            {
                for (var i = 0; i < layer.Paths.Count; i++)
                {
                    DrawPath(layer.Paths[i]);
                }
            }
        }
    }

    private LookAtCamera GetFreeCamera(int renderWidth, int renderHeight)
    {
        if (!useFreeCamera)
        {
            return null;
        }

        var cam = new LookAtCamera();
        Matrix4x4 rot = Matrix4x4.CreateRotationX(_viewport.CameraRotation.Y) *
                        Matrix4x4.CreateRotationY(_viewport.CameraRotation.X);
        var dir = Vector3.Transform(-Vector3.UnitZ, rot);
        var to = _viewport.CameraOffset + (dir * 10);
        if (_viewport.Mode == CameraModes.Arcball)
        {
            to = Vector3.Zero;
        }

        cam.Update(renderWidth, renderHeight, _viewport.CameraOffset, to, rot);
        return cam;
    }

    private void DrawGL(int w, int h)
    {
        cutscene.Update(drawElapsed);
        cutscene.UpdateViewport(new Rectangle(0, 0, w, h), (float)w / h);
        cutscene.Renderer!.DfmMode = (DfmDrawMode)selectedDfmMode;
        cutscene.Renderer.OpaqueHook = RenderGizmos;
        cutscene.Draw(drawElapsed, w, h, GetFreeCamera(w, h));
        lastWidth = w;
        lastHeight = h;
    }

    private bool WorldToScreen(Vector3 world, out Vector2 screen, LookAtCamera freeCam)
    {
        screen = Vector2.Zero;
        if (cutscene == null)
        {
            return false;
        }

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

    private static void _drawTextLabel(Vector2 pos, ImDrawListPtr draw, string label)
    {
        draw.AddText(pos + new Vector2(8, -8), ImGui.GetColorU32(new Vector4(1f, 1f, 1f, 0.9f)), label);
    }

    private void DrawIndividualLabel(Vector2 pos, ImDrawListPtr draw, ThnSceneObject thnObject)
    {
        switch (thnObject.Entity.Type)
        {
            case EntityTypes.Marker:
                if (showMarkers)
                {
                    draw.AddCircle(pos, 10, ImGui.GetColorU32(new Vector4(1f, 0.4f, 0.1f, 0.9f)), 12);
                    _drawTextLabel(pos, draw, thnObject.Name);
                }

                break;
            case EntityTypes.PSys:
                if (showPSysLabels)
                {
                    // TODO: Get sParam and Active states of the PSys entry and represent these in the debug overlay
                    draw.AddCircle(pos, 10, ImGui.GetColorU32(new Vector4(0.0968f, 0.0828f, 0.920f, 0.9f)), 3);
                    _drawTextLabel(pos, draw, thnObject.Name);
                }

                break;
            case EntityTypes.Compound:

                if (showCompoundLabels)
                {
                    draw.AddCircleFilled(pos, 6, ImGui.GetColorU32(new Vector4(0.0968f, 0.920f, 0.0828f, 0.9f)), 4);
                    _drawTextLabel(pos, draw, thnObject.Name);
                }

                break;
            case EntityTypes.MotionPath:
                if (showPaths)
                {
                    // TODO: Draw this in 3D
                    var startPoint = thnObject.Entity.Path;
                    draw.AddCircle(pos, 6, ImGui.GetColorU32(new Vector4(1f, 1f, 0f, 0.9f)), 12);
                    _drawTextLabel(pos, draw, thnObject.Name);
                }

                break;
            case EntityTypes.Camera:
                if (showCameras)
                {
                    draw.AddCircleFilled(pos, 6, ImGui.GetColorU32(new Vector4(0.933f, 0.51f, 0.933f, 0.9f)), 12);
                    _drawTextLabel(pos, draw, thnObject.Name);
                }

                break;
            case EntityTypes.Light:
                if (showLightLabels)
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

                    if (showLightRadius)
                    {
                        draw.AddCircleFilled(pos, lightRadius, ImGui.GetColorU32(labelColor), 36);
                    }

                    _drawTextLabel(pos, draw, thnObject.Name);
                }

                break;
            case EntityTypes.Sound:
                if (showAudioLabels)
                {
                    var soundRadiusMin = thnObject.Sound!.Props?.Dmin;
                    var soundRadiusMax = thnObject.Sound!.Props?.Dmax;
                    var coreLabelColor = new Vector4(0.920f, 0.0828f, 0.167f, 0.9f);
                    var labelColor = new Vector4(0.920f, 0.0828f, 0.167f, 0.2f);

                    draw.AddCircle(pos, 15, ImGui.GetColorU32(coreLabelColor), 6);
                    draw.AddCircleFilled(pos, soundRadiusMin ?? 0, ImGui.GetColorU32(labelColor), 12);
                    draw.AddCircle(pos, soundRadiusMax ?? 0, ImGui.GetColorU32(coreLabelColor), 36);
                    _drawTextLabel(pos, draw, thnObject.Name);
                }

                break;
        }
    }

    private void DrawMarkerOverlay()
    {
        if (cutscene == null)
        {
            return;
        }

        var freeCam = GetFreeCamera(lastWidth, lastHeight);
        var min = ImGui.GetItemRectMin();
        var draw = ImGui.GetWindowDrawList();

        foreach (var thnObject in cutscene.AllObjects)
        {
            if (!WorldToScreen(thnObject.Translate, out var screen, freeCam))
            {
                continue;
            }

            var pos = min + screen;
            DrawIndividualLabel(pos, draw, thnObject);
        }
    }


    public void Dispose()
    {
        cutscene.Dispose();
        _viewport.Dispose();
    }
}
