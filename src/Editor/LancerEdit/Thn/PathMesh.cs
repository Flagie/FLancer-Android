using System;
using System.Numerics;
using LibreLancer;
using LibreLancer.Graphics;
using LibreLancer.Graphics.Vertices;
using LibreLancer.Render;
using LibreLancer.Shaders;
using LibreLancer.Thn;

namespace LancerEdit.Thn;

public class PathMesh : IDisposable
{
    private const int PathSegments = 256;

    public VertexBuffer Vertices;
    public int LineCount;
    public int GizmoLineCount;
    public int Version;

    struct PointOnly : IVertexType
    {
        public VertexDeclaration GetVertexDeclaration()
            => new(12, new VertexElement(VertexSlots.Position, VertexElementType.Float3, 0));
    }

    public PathMesh(RenderContext rstate, MotionPath path)
    {
        Version = path.Version;

        Vector3[] points;

        int gizmoCapacity = path.HasOrientation
            ? path.SourcePoints.Count * 16
            : path.SourcePoints.Count * 24;

        int ptr = 0;
        if (path.SourcePoints.Count == 2)
        {
            points = new Vector3[2 + gizmoCapacity];
            points[0] = path.SourcePoints[0];
            points[1] = path.SourcePoints[1];
            LineCount = 1;
            ptr = 2;
        }
        else
        {
            int lineCount = Math.Max(0, PathSegments - 1);
            points = new Vector3[gizmoCapacity + (lineCount * 2)];
            float step = 1f / lineCount;

            var prev = path.GetPosition(0f);
            for (int i = 0; i < lineCount; i++)
            {
                var curr = path.GetPosition((i + 1) * step);
                int idx = i * 2;
                points[idx] = prev;
                points[idx + 1] = curr;
                prev = curr;
            }
            LineCount = lineCount;
            ptr = lineCount * 2;
        }

        if (path.HasOrientation)
        {
            for (int i = 0; i < path.SourcePoints.Count; i++)
            {
                AddPyramid(points.AsSpan(ptr), path.SourcePoints[i], path.SourceQuaternions[i]);
                ptr += 16;
            }
        }
        else
        {
            for (int i = 0; i < path.SourcePoints.Count; i++)
            {
                AddCube(points.AsSpan(ptr), path.SourcePoints[i]);
                ptr += 24;
            }
        }

        GizmoLineCount = gizmoCapacity / 2;
        Vertices = new VertexBuffer(rstate, new PointOnly(), points.Length);
        Vertices.SetData(points, SetOption.Keep);
    }

    static void AddPyramid(Span<Vector3> lines, Vector3 p, Quaternion q, float halfSize = 0.5f)
    {
        var tr = new Transform3D(p, q);
        var a = tr.Transform(new Vector3(-halfSize, -halfSize, halfSize));
        var b = tr.Transform(new Vector3(halfSize, -halfSize, halfSize));
        var c = tr.Transform(new Vector3(halfSize, -halfSize, -halfSize));
        var d = tr.Transform(new Vector3(-halfSize, -halfSize, -halfSize));
        var e = tr.Transform(new Vector3(0f, halfSize, 0f));

        lines[0] = a;
        lines[1] = b;
        lines[2] = b;
        lines[3] = c;
        lines[4] = c;
        lines[5] = d;
        lines[6] = d;
        lines[7] = a;

        lines[8] = a;
        lines[9] = e;
        lines[10] = b;
        lines[11] = e;
        lines[12] = c;
        lines[13] = e;
        lines[14] = d;
        lines[15] = e;
    }

    static void AddCube(Span<Vector3> lines, Vector3 p, float halfSize = 0.5f)
    {
        var a = p + new Vector3(-halfSize, -halfSize, halfSize);
        var b = p + new Vector3(-halfSize, halfSize, halfSize);
        var c = p + new Vector3(halfSize, halfSize, halfSize);
        var d = p + new Vector3(halfSize, -halfSize, halfSize);
        var e = p + new Vector3(-halfSize, -halfSize, -halfSize);
        var f = p + new Vector3(-halfSize, halfSize, -halfSize);
        var g = p + new Vector3(halfSize, halfSize, -halfSize);
        var h = p + new Vector3(halfSize, -halfSize, -halfSize);

        lines[0] = a;
        lines[1] = b;
        lines[2] = b;
        lines[3] = c;
        lines[4] = c;
        lines[5] = d;
        lines[6] = d;
        lines[7] = a;

        lines[8] = e;
        lines[9] = f;
        lines[10] = f;
        lines[11] = g;
        lines[12] = g;
        lines[13] = h;
        lines[14] = h;
        lines[15] = e;

        lines[16] = a;
        lines[17] = e;
        lines[18] = b;
        lines[19] = f;
        lines[20] = c;
        lines[21] = g;
        lines[22] = d;
        lines[23] = h;
    }

    public void Draw(RenderContext rstate, Transform3D transform, Color4 color)
    {
        var lineShader = AllShaders.PhysicsDebug.Get(0);
        rstate.Cull = false;
        rstate.DepthWrite = false;
        rstate.PolygonOffset = Vector2.One;
        var bm = rstate.BlendMode;
        rstate.BlendMode = BlendMode.Normal;
        var w = transform.Matrix();
        lineShader.SetUniformBlock(0, ref w);
        lineShader.SetUniformBlock(3, ref color);
        rstate.Shader = lineShader;
        if (LineCount > 0)
            Vertices.Draw(PrimitiveTypes.LineList, LineCount);
        var blue = Color4.CornflowerBlue;
        lineShader.SetUniformBlock(3, ref blue);
        if (GizmoLineCount > 0)
            Vertices.Draw(PrimitiveTypes.LineList, LineCount * 2, GizmoLineCount);
        rstate.PolygonOffset = Vector2.Zero;
        rstate.DepthWrite = true;
        rstate.BlendMode = bm;
        rstate.Cull = true;
    }

    public void Dispose()
    {
        Vertices?.Dispose();
    }
}
