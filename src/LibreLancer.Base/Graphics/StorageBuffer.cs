// MIT License - Copyright (c) Callum McGing
// This file is subject to the terms and conditions defined in
// LICENSE, which is part of this source code package

using System;
using LibreLancer.Graphics.Backends;

namespace LibreLancer.Graphics;

public class StorageBuffer : IDisposable
{
    private IStorageBuffer impl;
    #if DEBUG
    private int stride;
    private const int DebugAlignment = 256;
    #endif
    public StorageBuffer(RenderContext renderContext, int size, int stride)
    {
        if (stride % 16 != 0)
        {
            throw new Exception("StorageBuffer must be aligned to minimum 16");
        }
        impl = renderContext.Backend.CreateStorageBuffer(size, stride);
        #if DEBUG
        this.stride = stride;
        #endif
    }



    public int GetAlignedIndex(int input)
    {
        #if DEBUG
        int offset = input * stride;
        var aOffset = (offset + (DebugAlignment - 1)) & ~(DebugAlignment - 1);
        return aOffset / stride;
        #else
        return impl.GetAlignedIndex(input);
        #endif
    }


    public void BindTo(int binding, int start = 0, int count = 0)
    {
        #if DEBUG
        if (GetAlignedIndex(start) != start)
        {
            throw new InvalidOperationException("Uniform buffer alignment error");
        }
        #endif
        impl.BindTo(binding, start, count);
    }

    public ref T Data<T>(int i) where T : unmanaged
        => ref impl.Data<T>(i);

    public IntPtr BeginStreaming() => impl.BeginStreaming();

    //Count is for if emulation is required
    public void EndStreaming(int count) => impl.EndStreaming(count);

    public void Dispose() => impl.Dispose();
}
