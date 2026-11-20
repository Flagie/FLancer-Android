using System;

namespace LibreLancer.Graphics.Backends;

internal interface IElementBuffer : IDisposable
{
    int IndexCount { get; }
    void SetData(ReadOnlySpan<ushort> data, int start);
    void Expand(int newSize);
}
