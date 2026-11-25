// MIT License - Copyright (c) Callum McGing
// This file is subject to the terms and conditions defined in
// LICENSE, which is part of this source code package

using System;

namespace LibreLancer.Graphics.Backends.OpenGL;

internal sealed class GLUniformStorageBuffer : GLAbstractStorage, IStorageBuffer
{
    private int stride;
    private int size;
    private int gAlignment;
    private IntPtr mapping;
    private GLRenderContext ctx;

    public uint ID;

    public GLUniformStorageBuffer(int size, int stride, GLRenderContext ctx) : base(ctx)
    {
        this.stride = stride;
        this.size = size;
        this.ctx = ctx;

        ID = GL.GenBuffer();
        GLBind.UniformBuffer(ID);
        GL.BufferData(GL.GL_UNIFORM_BUFFER, new IntPtr(size * stride), IntPtr.Zero, GL.GL_DYNAMIC_DRAW);

        GL.GetIntegerv(GL.GL_UNIFORM_BUFFER_OFFSET_ALIGNMENT, out int align);

        var lval = stride % align;
        gAlignment = lval == 0 ? 0 : align;
#if DEBUG
        if (align < 256 && 256 % align != 0)
            gAlignment = 256; //Set larger alignment on debug for testing
#endif
    }

    public int GetAlignedIndex(int input)
    {
        if (gAlignment == 0)
        {
            return input;
        }

        int offset = input * stride;
        var aOffset = (offset + (gAlignment - 1)) & ~(gAlignment - 1);
        return aOffset / stride;
    }

    public override void BindCurrent(int index, IntPtr start, IntPtr length)
    {
        GL.BindBufferRange(GL.GL_UNIFORM_BUFFER, (uint) index,ID, start, length);
    }

    public void BindTo(int binding, int start = 0, int count = 0)
    {
        if (GetAlignedIndex(start) != start)
        {
            throw new InvalidOperationException("Uniform buffer alignment error");
        }

        var startPtr = (IntPtr)(start * stride);
        var length = (IntPtr)((count <= 0 ? size : count) * stride);
        if ((long)startPtr + (long)length > (size * stride))
            throw new IndexOutOfRangeException();
        ctx.RequestedStores[binding] = new(this, startPtr, length);
    }

    public unsafe ref T Data<T>(int i) where T : unmanaged
    {
        if (i >= size)
        {
            throw new IndexOutOfRangeException();
        }

        if (mapping == IntPtr.Zero)
        {
            throw new InvalidOperationException();
        }

        return ref ((T*)mapping)[i];
    }


    // GL_MAP_INVALIDATE_BUFFER_BIT causes slowdowns on intel hardware.
    public IntPtr BeginStreaming()
    {
        if (mapping != IntPtr.Zero) throw new InvalidOperationException("Already mapped!");
        GLBind.UniformBuffer(ID);
        mapping = GL.MapBufferRange(GL.GL_UNIFORM_BUFFER, 0, size * stride,
            GL.GL_MAP_WRITE_BIT);
        return mapping;
    }

    public void EndStreaming(int count)
    {
        if (mapping == IntPtr.Zero) throw new InvalidOperationException("Not mapped!");
        mapping = IntPtr.Zero;
        GLBind.UniformBuffer(ID);
        GL.UnmapBuffer(GL.GL_UNIFORM_BUFFER);
        for (int i = 0; i < ctx.BoundStores.Length; i++)
        {
            if (ctx.BoundStores[i].Binding == this)
                ctx.BoundStores[i] = default;
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        GL.DeleteBuffer(ID);
    }
}
