// MIT License - Copyright (c) Callum McGing
// This file is subject to the terms and conditions defined in
// LICENSE, which is part of this source code package

using System;
using System.Collections.Generic;
using System.Numerics;
using LibreLancer.Graphics.Backends;
using LibreLancer.Graphics.Vertices;

namespace LibreLancer.Graphics;

public enum DepthFunction
{
    Less = 0x201,
    LessEqual = 0x203
}

//OpenGL Render States
public class RenderContext
{
    public long FrameNumber => frameNumber;
    private long frameNumber = 0;
    private Shader tintShader;
    internal Texture2D SMAAAreaTex;
    internal Texture2D SMAASearchTex;
    internal ShaderBundle SMAAEdgeDetection;
    internal ShaderBundle SMAABlendingWeightCalculation;
    internal ShaderBundle SMAANeighborhoodBlending;
    internal VertexBuffer FullScreenTriangle;

    public Color4 ClearColor
    {
        get => impl.State.ClearColor;
        set => impl.State.ClearColor = value;
    }

    public bool SupportsWireframe => impl.SupportsWireframe;

    public bool Wireframe
    {
        get => impl.State.Wireframe;
        set => impl.State.Wireframe = value;
    }

    public bool DepthEnabled
    {
        get => impl.State.DepthEnabled;
        set => impl.State.DepthEnabled = value;
    }

    private TextureFiltering _preferred = TextureFiltering.Trilinear;
    public TextureFiltering PreferredFilterLevel
    {
        get { return _preferred;  }
        set {
            if (value == TextureFiltering.Anisotropic && MaxAnisotropy == 0)
                _preferred = TextureFiltering.Trilinear;
            else
                _preferred = value;
        }
    }

    public int MaxAnisotropy => impl.MaxAnisotropy;
    public AntialiasMode MaxAntialias => impl.MaxAntialias;

    public int AnisotropyLevel
    {
        get => impl.AnisotropyLevel;
        set => impl.AnisotropyLevel = value;
    }

    public int[]? GetAnisotropyLevels()
    {
        if (MaxAnisotropy == 0)
        {
            return null;
        }

        var levels = new List<int>();
        int i = 2;
        while(i <= MaxAnisotropy)
        {
            levels.Add(i);
            i *= 2;
        }
        return levels.ToArray();
    }

    public bool DepthWrite
    {
        get => impl.State.DepthWrite;
        set => impl.State.DepthWrite = value;
    }
    public ushort BlendMode
    {
        get => impl.State.BlendMode;
        set => impl.State.BlendMode = value;
    }

    public DepthFunction DepthFunction
    {
        get => (DepthFunction) impl.State.DepthFunction;
        set => impl.State.DepthFunction = (int) value;
    }

    public Vector2 DepthRange
    {
        get => impl.State.DepthRange;
        set => impl.State.DepthRange = value;
    }

    public bool ColorWrite
    {
        get => impl.State.ColorWrite;
        set => impl.State.ColorWrite = value;
    }
    public bool Cull
    {
        get => impl.State.CullEnabled;
        set => impl.State.CullEnabled = value;
    }

    public bool ScissorEnabled
    {
        get => impl.State.ScissorEnabled;
        private set => impl.State.ScissorEnabled = value;
    }

    public Rectangle ScissorRectangle
    {
        get => impl.State.ScissorRect;
        private set => impl.State.ScissorRect = value;
    }

    private RenderTarget? requestedRenderTarget;
    public RenderTarget? RenderTarget
    {
        get => requestedRenderTarget;
        set
        {
            requestedRenderTarget = value;
            impl.State.RenderTarget = requestedRenderTarget?.Target;
        }
    }

    private Shader? requestedShader;
    public Shader? Shader
    {
        get => requestedShader;
        set
        {
            requestedShader = value;
            impl.State.Shader = value?.Backing;
        }
    }

    public CullFaces CullFace
    {
        get => impl.State.CullFaces;
        set => impl.State.CullFaces = value;
    }

    public bool StencilEnabled
    {
        get => impl.State.StencilEnabled;
        set => impl.State.StencilEnabled = value;
    }

    public StencilTest Stencil
    {
        get => impl.State.Stencil;
        set => impl.State.Stencil = value;
    }


    public void SetIdentityCamera() => Backend.SetIdentityCamera();
    public void SetCamera(ICamera camera) => Backend.SetCamera(camera);

    public Renderer2D Renderer2D { get; }

    private IRenderContext impl;

    internal IRenderContext Backend => impl;

    public bool HasFeature(GraphicsFeature feature) => impl.HasFeature(feature);

    public TextureSlots Textures { get; private set; }
    public SamplerSlots Samplers { get; private set; }

    internal RenderContext (IRenderContext impl)
    {
        this.impl = impl;
        PreferredFilterLevel = TextureFiltering.Trilinear;
        Renderer2D = new Renderer2D(this);
        Textures = new(this);
        Samplers = new(this);
        SetIdentityCamera();
        tintShader = ShaderBundle.FromResource<RenderContext>(this, "FSTint.bin").Get(0);
        SMAAEdgeDetection = ShaderBundle.FromResource<RenderContext>(this, "SMAAEdgeDetection.bin");
        SMAABlendingWeightCalculation = ShaderBundle.FromResource<RenderContext>(this, "SMAABlendingWeightCalculation.bin");
        SMAANeighborhoodBlending = ShaderBundle.FromResource<RenderContext>(this, "SMAANeighborhoodBlending.bin");
        using (var stream = typeof(RenderContext).Assembly.GetManifestResourceStream("LibreLancer.Shaders.AreaTexDX10.dds")!)
        {
            SMAAAreaTex = (Texture2D)ImageLib.DDS.FromStream(this, stream);
        }
        using (var stream = typeof(RenderContext).Assembly.GetManifestResourceStream("LibreLancer.Shaders.SearchTex.dds")!)
        {
            SMAASearchTex = (Texture2D)ImageLib.DDS.FromStream(this, stream);
        }

        FullScreenTriangle = new VertexBuffer(this, typeof(VertexPositionTexture), 3);
        FullScreenTriangle.SetData(new VertexPositionTexture[]
        {
            new(new(-1f, -1f, 0f), new(0f, 0f)),
            new(new(-1f, 3f, 0f), new(0f, 2f)),
            new(new(3f, -1f, 0f), new(2f, 0f))
        });
    }

    public Rectangle CurrentViewport => impl.State.Viewport;

    private Stack<Rectangle> viewports = new Stack<Rectangle>();
    private Stack<Rectangle> clips = new Stack<Rectangle>();

    public bool PushScissor(Rectangle clip, bool parentClip = true)
    {
        if(clips.Count > 0 && parentClip) {
            if (!Rectangle.Clip(clip, clips.Peek(), out var newRect))
            {
                return false;
            }
            ScissorRectangle = newRect;
            clips.Push(newRect);
            ScissorEnabled = true;
        }
        else
        {
            ScissorRectangle = clip;
            clips.Push(clip);
            ScissorEnabled = true;
        }
        return true;
    }

    public bool ReplaceScissor(Rectangle newRect, bool parentClip = true)
    {
        if (clips.Count == 0)
            throw new InvalidOperationException();
        clips.Pop();
        return PushScissor(newRect, parentClip);
    }

    public void PopScissor()
    {
        if (clips.Count == 0)
            throw new InvalidOperationException();
        clips.Pop();
        if (clips.Count > 0)
        {
            ScissorRectangle = clips.Peek();
            ScissorEnabled = true;
        }
        else
        {
            ScissorEnabled = false;
        }
    }

    public void ClearScissor()
    {
        ScissorEnabled = false;
        clips.Clear();
    }


    public void PushViewport(Rectangle vp)
    {
        viewports.Push (vp);
        SetViewport(vp);
    }

    public void PushViewport(int x, int y, int width, int height)
    {
        PushViewport(new Rectangle(x,y,width,height));
    }

    public void ReplaceViewport(int x, int y, int width, int height)
    {
        if(viewports.Count >= 1)
            viewports.Pop ();
        PushViewport (x, y, width, height);
    }

    public void PopViewport()
    {
        viewports.Pop ();
        if (viewports.Count > 0) {
            var vp = viewports.Peek();
            SetViewport(new Rectangle(vp.X, vp.Y, vp.Width, vp.Height));
        }
    }

    private void SetViewport(Rectangle vp)
    {
        impl.State.Viewport = vp;
    }

    public Vector2 PolygonOffset
    {
        get => impl.State.PolygonOffset;
        set => impl.State.PolygonOffset = value;
    }

    public void ClearAll()
    {
        impl.ClearAll();
        frameNumber++;
    }

    public void ClearColorOnly()
    {
        impl.ClearColorOnly();
    }

    public void ClearDepth()
    {
        impl.ClearDepth();
    }

    private bool viewportErrorTriggered;

    internal void EndFrame()
    {
        if (viewports.Count != 1)
        {
            if (!viewportErrorTriggered)
            {
                FLLog.Error("Render", "Internal Error: viewports.Count != 1 at end of frame (single trigger)");
                viewportErrorTriggered = true;
            }
#if DEBUG
                throw new Exception ("viewports.Count != 1 at end of frame");
#else
            viewports = new Stack<Rectangle>([viewports.Peek()]);
#endif
        }
    }


    public void TintViewport(Color4 color)
    {
        tintShader.SetUniformBlock(3, ref color);
        // Save state
        var bm = impl.State.BlendMode;
        var cull = impl.State.CullEnabled;
        var depth = impl.State.DepthEnabled;
        var sh = impl.State.Shader;
        // Tint
        impl.State.BlendMode = Graphics.BlendMode.Normal;
        impl.State.CullEnabled = false;
        impl.State.DepthEnabled = false;
        impl.State.Shader = tintShader.Backing;
        impl.DrawNoVertexBuffer(PrimitiveTypes.TriangleList, 1);
        // Restore state
        impl.State.BlendMode = bm;
        impl.State.CullEnabled = cull;
        impl.State.DepthEnabled = depth;
        impl.State.Shader = sh;
    }
}
