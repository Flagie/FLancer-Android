using System;

namespace LibreLancer.Graphics.Backends.SDLGPU;

class SDLStorageBuffer : IStorageBuffer
{
    public IntPtr Buffer;

    public bool IsDisposed { get; private set; }

    private IntPtr transferBuffer;
    private IntPtr mapping;
    private SDLRenderContext ctx;

    private int stride;
    private int size;

    public int GetAlignedIndex(int input) => input;

    public SDLStorageBuffer(int size, int stride, SDLRenderContext ctx)
    {
        this.size = size;
        this.stride = stride;
        this.ctx = ctx;
        uint sizeInBytes = (uint)(size * stride);
        Buffer = SDLChecked.SDL_CreateGPUBuffer(ctx.Device, new()
        {
            usage = SDL3.SDL_GPUBufferUsageFlags.SDL_GPU_BUFFERUSAGE_GRAPHICS_STORAGE_READ,
            size = sizeInBytes,
            props = 0
        });
        transferBuffer = SDLChecked.SDL_CreateGPUTransferBuffer(ctx.Device, new()
        {
            usage = SDL3.SDL_GPUTransferBufferUsage.SDL_GPU_TRANSFERBUFFERUSAGE_UPLOAD,
            size = sizeInBytes,
            props = 0
        });
    }


    public void BindTo(int binding, int start = 0, int count = 0)
    {
        ctx.StorageBindings[binding] = new(this, start);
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

    public IntPtr BeginStreaming()
    {
        mapping = SDL3.SDL_MapGPUTransferBuffer(ctx.Device, transferBuffer, true);
        return mapping;
    }

    public void EndStreaming(int count)
    {
        SDL3.SDL_UnmapGPUTransferBuffer(ctx.Device, transferBuffer);
        mapping = IntPtr.Zero;
        if (count > 0)
        {
            SDL3.SDL_UploadToGPUBuffer(
                ctx.CopyPass,
                new() {
                    transfer_buffer = transferBuffer,
                    offset = 0
                },
                new() {
                    buffer = Buffer,
                    offset = 0,
                    size = (uint)(count * stride)
                },
                true);
        }
    }

    public void Dispose()
    {
        if (IsDisposed)
            return;
        IsDisposed = true;
        SDL3.SDL_ReleaseGPUBuffer(ctx.Device, Buffer);
        SDL3.SDL_ReleaseGPUTransferBuffer(ctx.Device, transferBuffer);
    }
}
