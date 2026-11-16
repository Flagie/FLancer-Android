// MIT License - Copyright (c) Callum McGing
// This file is subject to the terms and conditions defined in
// LICENSE, which is part of this source code package

using System;
using LibreLancer.Graphics.Backends;
using LibreLancer.Graphics.Vertices;

namespace LibreLancer.Graphics;

public class VertexBuffer : IDisposable
{
    public static int TotalDrawcalls = 0;
    public static int TotalBuffers = 0;

    internal IVertexBuffer Backing;

    public int VertexCount => Backing.VertexCount;
    public IVertexType VertexType => Backing.VertexType;
    public bool HasElements => Elements != null;
    public ElementBuffer? Elements { get; private set; }


    public VertexBuffer(RenderContext context, Type type, int length, bool isStream = false)
    {
        TotalBuffers++;
        Backing = context.Backend.CreateVertexBuffer(type, length, isStream);
    }

    public VertexBuffer(RenderContext context, IVertexType type, int length, bool isStream = false)
    {
        TotalBuffers++;
        Backing = context.Backend.CreateVertexBuffer(type, length, isStream);
    }

    public void SetData<T>(ReadOnlySpan<T> data, int offset = 0) where T : unmanaged
        => Backing.SetData(data, offset);

    public void Expand(int newSize)
        => Backing.Expand(newSize);

    public void Draw(PrimitiveTypes primitiveType, int baseVertex, int startIndex, int primitiveCount)
        => Backing.Draw(primitiveType, baseVertex, startIndex, primitiveCount);

    public unsafe void DrawImmediateElements(PrimitiveTypes primitiveTypes, int baseVertex,
        ReadOnlySpan<ushort> elements)
        => Backing.DrawImmediateElements(primitiveTypes, baseVertex, elements);

    public IntPtr BeginStreaming() => Backing.BeginStreaming();

    //Count is for if emulation is required
    public void EndStreaming(int count) => Backing.EndStreaming(count);

    public void Draw(PrimitiveTypes primitiveType, int primitiveCount)
    {
        TotalDrawcalls++;
        Backing.Draw(primitiveType, primitiveCount);
    }

    public void Draw(PrimitiveTypes primitiveType, int start, int primitiveCount)
    {
        TotalDrawcalls++;
        Backing.Draw(primitiveType, start, primitiveCount);
    }

    public void SetElementBuffer(ElementBuffer elems)
    {
        Elements = elems;
        Backing.SetElementBuffer(elems.Backend);
    }

    public void UnsetElementBuffer()
    {
        Backing.UnsetElementBuffer();
        Elements = null;
    }

    public void Dispose()
    {
        TotalBuffers--;
        Backing.Dispose();
    }
}
