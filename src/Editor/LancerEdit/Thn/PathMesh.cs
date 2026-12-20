using System;
using System.Collections.Generic;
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

    public VertexBuffer? Vertices;
    public int LineCount;
    public Vector3 A;
    public Vector3 B;
    public int Version;
    public Vector3[] Points;

    struct PointOnly : IVertexType
    {
        public VertexDeclaration GetVertexDeclaration()
            => new(12, new VertexElement(VertexSlots.Position, VertexElementType.Float3, 0));
    }

    public PathMesh(RenderContext rstate, MotionPath path)
    {
        Version = path.Version;
        Points = path.RawVectors.ToArray();
        if (path.RawVectors.Count == 2)
        {
            A = path.RawVectors[0];
            B = path.RawVectors[1];
            LineCount = 1;
        }
        else if (path.RawVectors.Count > 1)
        {
            List<Vector3> points = new();
            var step = 1f / (PathSegments - 1);
            for (int i = 1; i < PathSegments; i++)
            {
                var t0 = path.GetPosition((i - 1) * step);
                var t1 = path.GetPosition(i * step);
                points.Add(t0);
                points.Add(t1);
            }

            Vertices = new VertexBuffer(rstate, new PointOnly(), points.Count);
            Vertices.SetData(points.ToArray(), SetOption.Keep);
            LineCount = points.Count / 2;
        }
    }

    public void Draw(RenderContext rstate, LineRenderer lines, Transform3D transform, Color4 color)
    {
        if (LineCount == 1)
        {
            lines.DrawLine(transform.Transform(A), transform.Transform(B), color);
        }
        else if (Vertices != null)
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
            Vertices.Draw(PrimitiveTypes.LineList, LineCount);
            rstate.PolygonOffset = Vector2.Zero;
            rstate.DepthWrite = true;
            rstate.BlendMode = bm;
            rstate.Cull = true;
        }
        for (int i = 0; i < Points.Length; i++)
        {
            var w= Matrix4x4.CreateTranslation(Points[i]) * transform.Matrix();
            lines.DrawFrustum(w, 1f, Color4.CornflowerBlue);
        }
    }

    public void Dispose()
    {
        Vertices?.Dispose();
    }
}
