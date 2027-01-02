// MIT License - Copyright (c) Callum McGing
// This file is subject to the terms and conditions defined in
// LICENSE, which is part of this source code package

using System;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Threading;
using LibreLancer.Graphics.Backends;
using LibreLancer.Graphics.Backends.OpenGL;

namespace LibreLancer.Graphics;

public abstract class Texture : IDisposable
{
    /// <summary>
    /// Unique identifier for the texture. Not used for GL
    /// </summary>
    public uint ID { get; private set; }
    private static uint _unique = 0;
    private RenderContext ctx;

    internal ITexture Backing = null!;

    protected readonly SurfaceFormat RealFormat;

    protected static bool IsS3TC(SurfaceFormat format) =>
        format == SurfaceFormat.Dxt1 ||
        format == SurfaceFormat.Dxt3 ||
        format == SurfaceFormat.Dxt5;

    protected internal Texture(RenderContext ctx, int width, int height,
        SurfaceFormat format, int levelCount, int surfaceCount)
    {
        this.ctx = ctx;
        ID = Interlocked.Increment(ref _unique);
        Format = RealFormat = format;

        if (IsS3TC(format) && !ctx.HasFeature(GraphicsFeature.S3TC))
        {
            // Enable emulation when S3TC hardware not available
            RealFormat = SurfaceFormat.Bgra8;
        }

        EstimatedTextureMemory = CalculateSize(width, height, RealFormat, levelCount)
                                 * surfaceCount;
    }

    protected static void GetMipSize(int level, int inWidth, int inHeight, out int width, out int height)
    {
        width = inWidth;
        height = inHeight;
        int i = 0;
        while (i < level) {
            width /= 2;
            if (width < 1) width = 1;
            height /= 2;
            if (height < 1) height = 1;
            i++;
        }
    }


    // penampung hasil bongkar dipakai ulang; hasilnya langsung diunggah ke GPU,
    // jadi tidak perlu alokasi besar baru (pemicu GC) untuk tiap mip
    [ThreadStatic] private static byte[]? scratch;
    private const int MaxScratch = 1024 * 1024 * 4;

    protected ReadOnlySpan<byte> GetConverted<T>(int texWidth, int texHeight, int level, ReadOnlySpan<T> src) where T : unmanaged
    {
        GetMipSize(level, texWidth, texHeight, out int width, out int height);
        var bytes = MemoryMarshal.Cast<T, byte>(src);
        if (RealFormat != Format)
        {
            int size = width * height * 4;
            byte[] rgba = size > MaxScratch ? new byte[size] : scratch ??= new byte[MaxScratch];
            // tekstur besar dibongkar paralel per baris blok, memakai semua inti CPU
            if (height >= 128 && width % 4 == 0 && height % 4 == 0)
            {
                var format = Format;
                int rowBytes = width / 4 * (format == SurfaceFormat.Dxt1 ? 8 : 16);
                int length = bytes.Length;
                const int BandPixels = 64;
                // dibaca lewat pointer supaya tidak menyalin data tekstur (menambah beban GC)
                unsafe
                {
                    fixed (byte* pinned = bytes)
                    {
                        var address = (IntPtr)pinned;
                        Parallel.For(0, (height + BandPixels - 1) / BandPixels, band =>
                        {
                            int top = band * BandPixels;
                            int offset = top / 4 * rowBytes;
                            Decompress(format, width, Math.Min(BandPixels, height - top),
                                new ReadOnlySpan<byte>((byte*)address + offset, length - offset),
                                rgba.AsSpan(top * width * 4));
                        });
                    }
                }
            }
            else
            {
                Decompress(Format, width, height, bytes, rgba);
            }
            return new ReadOnlySpan<byte>(rgba, 0, size);
        }
        return bytes;
    }

    private static void Decompress(SurfaceFormat format, int width, int height,
        ReadOnlySpan<byte> blocks, Span<byte> rgba)
    {
        switch (format)
        {
            case SurfaceFormat.Dxt1:
                S3TC.BlockDecompressImageDXT1(width, height, blocks, rgba);
                break;
            case SurfaceFormat.Dxt3:
                S3TC.BlockDecompressImageDXT3(width, height, blocks, rgba);
                break;
            case SurfaceFormat.Dxt5:
                S3TC.BlockDecompressImageDXT5(width, height, blocks, rgba);
                break;
            default:
                throw new NotImplementedException();
        }
    }

    static int CalculateSize(int width, int height,
        SurfaceFormat format, int levelCount)
    {
        int imageSize;
        switch (format)
        {
            case SurfaceFormat.Dxt1:
            case SurfaceFormat.Dxt3:
            case SurfaceFormat.Dxt5:
            case SurfaceFormat.Rgtc1:
            case SurfaceFormat.Rgtc2:
                imageSize = ((width + 3) / 4) * ((height + 3) / 4) * format.GetSize();
                break;
            default:
                imageSize = width * height * format.GetSizeEstimate();
                break;
        }
        return levelCount > 1 ? (int)(imageSize * 1.33f) : imageSize;
    }

    protected void SetBacking(ITexture implementation) => Backing = implementation;

    public SurfaceFormat Format { get; private set; }

    public int EstimatedTextureMemory { get; private set; }
    public int LevelCount { get; private set; }

    public bool IsDisposed => Backing.IsDisposed;

    public void Dispose()
    {
        ctx.TextureFreed(this);
        Backing.Dispose();
    }
}
