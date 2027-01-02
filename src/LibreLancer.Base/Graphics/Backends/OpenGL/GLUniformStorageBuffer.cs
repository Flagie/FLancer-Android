// MIT License - Copyright (c) Callum McGing
// This file is subject to the terms and conditions defined in
// LICENSE, which is part of this source code package

using System;

namespace LibreLancer.Graphics.Backends.OpenGL;

internal sealed class GLUniformStorageBuffer : GLAbstractStorage, IStorageBuffer
{
    private int stride;
    private int size;
    private int alignment;
    private IntPtr mapping;
    private NativeBuffer? fallbackBuffer;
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

        GL.GetIntegerv(GL.GL_UNIFORM_BUFFER_OFFSET_ALIGNMENT, out alignment);
    }

    public int GetAlignedOffset(int input)
    {
        if (alignment <= 16)
        {
            return input;
        }

        int offset = input;
        return (offset + alignment - 1) / alignment * alignment;
    }

    public override void BindCurrent(int index, IntPtr start, IntPtr length)
    {
        GL.BindBufferRange(GL.GL_UNIFORM_BUFFER, (uint) index,ID, start, length);
    }

    public void BindTo(int binding, int offset, int length)
    {
        var startPtr = (IntPtr)offset;
        if (startPtr + (long)length > size * stride)
            throw new IndexOutOfRangeException();
        ctx.RequestedStores[binding - 8] = new(this, offset, length);
    }

    public unsafe ref T Data<T>(int i) where T : unmanaged
    {
        if (i >= (size * stride))
        {
            throw new IndexOutOfRangeException();
        }

        if (mapping == IntPtr.Zero)
        {
            throw new InvalidOperationException();
        }

        return ref ((T*)(mapping + i))[0];
    }


    // GL_MAP_INVALIDATE_BUFFER_BIT causes slowdowns on intel hardware,
    // but avoids implicit GPU stalls on mobile tile-based GPUs (GLES/Adreno).
    public IntPtr BeginStreaming()
    {
        if (mapping != IntPtr.Zero) throw new InvalidOperationException("Already mapped!");
        GLBind.UniformBuffer(ID);
        uint flags = GL.GLES
            ? (uint)(GL.GL_MAP_WRITE_BIT | GL.GL_MAP_INVALIDATE_BUFFER_BIT)
            : GL.GL_MAP_WRITE_BIT;
        mapping = GL.MapBufferRange(GL.GL_UNIFORM_BUFFER, 0, size * stride, flags);
        if (mapping == IntPtr.Zero)
        {
            fallbackBuffer ??= UnsafeHelpers.Allocate(size * stride);
            mapping = fallbackBuffer.Handle;
        }
        return mapping;
    }

    public void EndStreaming(int length)
    {
        if (mapping == IntPtr.Zero) throw new InvalidOperationException("Not mapped!");
        GLBind.UniformBuffer(ID);
        if (fallbackBuffer != null && mapping == fallbackBuffer.Handle)
        {
            var uploadBytes = length > 0 ? Math.Min(length, size * stride) : size * stride;
            GL.BufferData(GL.GL_UNIFORM_BUFFER, new IntPtr(size * stride), IntPtr.Zero, GL.GL_DYNAMIC_DRAW);
            GL.BufferSubData(GL.GL_UNIFORM_BUFFER, IntPtr.Zero, new IntPtr(uploadBytes), mapping);
        }
        else
        {
            GL.UnmapBuffer(GL.GL_UNIFORM_BUFFER);
        }
        mapping = IntPtr.Zero;
        for (int i = 0; i < ctx.BoundStores.Length; i++)
        {
            if (ctx.BoundStores[i].Binding == this)
                ctx.BoundStores[i] = default;
        }
    }

    public override void Dispose()
    {
        fallbackBuffer?.Dispose();
        fallbackBuffer = null;
        base.Dispose();
        GL.DeleteBuffer(ID);
    }
}
