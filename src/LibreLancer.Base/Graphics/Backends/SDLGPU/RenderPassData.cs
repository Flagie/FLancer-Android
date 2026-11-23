using System;
using System.Numerics;

namespace LibreLancer.Graphics.Backends.SDLGPU;

struct RenderPassData
{
    public struct CmdUniformSlot
    {
        public IntPtr Data;
        public int DataSize;
    }

    [System.Runtime.CompilerServices.InlineArray(16)]
    public struct UniformsArray
    {
        public CmdUniformSlot _0;
    }

    public UniformsArray VertexSlots;
    public UniformsArray FragmentSlots;
    public IntPtr CurrentGraphicsPipeline;
    public int CurrentStencilReference;
    public bool NeedFragmentSamplerBind;
    public bool NeedVertexSamplerBind;
    public bool NeedVertexBufferBind;
    public VertexBufferBinding VertexBinding;
    public IntPtr ElementBuffer;
    public Rectangle Viewport;
    public Vector2 DepthRange;
    public Rectangle Scissor;

    public static RenderPassData WithPipeline(IntPtr pipeline) => new()
    {
        CurrentGraphicsPipeline = pipeline,
        NeedVertexSamplerBind = true,
        NeedFragmentSamplerBind = true,
        NeedVertexBufferBind = true,
    };

    public static RenderPassData WithPipelineAndViewport(
        IntPtr pipeline,
        Rectangle viewport,
        Vector2 depthRange,
        Rectangle scissor) => WithPipeline(pipeline) with
    {
        Viewport = viewport, DepthRange = depthRange, Scissor = scissor
    };
}
