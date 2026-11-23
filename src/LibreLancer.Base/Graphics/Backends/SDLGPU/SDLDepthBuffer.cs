using System;

namespace LibreLancer.Graphics.Backends.SDLGPU;

class SDLDepthBuffer : IDepthBuffer
{
    public IntPtr Texture;
    public SDL3.SDL_GPUTextureFormat Format;

    public bool HasStencil { get; private set; }

    private SDLRenderContext ctx;

    public SDLDepthBuffer(SDLRenderContext ctx, int width, int height, bool stencil)
    {
        HasStencil = stencil;
        Format = stencil ? ctx.DepthStencilFormat : ctx.DepthFormat;
        Texture = SDL3.SDL_CreateGPUTexture(ctx.Device, new()
        {
            type = SDL3.SDL_GPUTextureType.SDL_GPU_TEXTURETYPE_2D,
            format = Format,
            width = (uint)width,
            height = (uint)height,
            layer_count_or_depth = 1,
            num_levels = 1,
            props = 0,
            sample_count = SDL3.SDL_GPUSampleCount.SDL_GPU_SAMPLECOUNT_1,
            usage = SDL3.SDL_GPUTextureUsageFlags.SDL_GPU_TEXTUREUSAGE_DEPTH_STENCIL_TARGET
        });
        this.ctx = ctx;
    }
    public void Dispose()
    {
        SDL3.SDL_ReleaseGPUTexture(ctx.Device, Texture);
    }

}
