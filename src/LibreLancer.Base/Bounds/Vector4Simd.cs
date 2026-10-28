using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

namespace LibreLancer;

struct Matrix4Simd
{
    public Vector4Simd Row0;
    public Vector4Simd Row1;
    public Vector4Simd Row2;
    public Vector4Simd Row3;


    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Broadcast(in Matrix4x4 source, out Matrix4Simd broadcasted)
    {
        Vector4Simd.Broadcast(source.X, out broadcasted.Row0);
        Vector4Simd.Broadcast(source.Y, out broadcasted.Row1);
        Vector4Simd.Broadcast(source.Z, out broadcasted.Row2);
        Vector4Simd.Broadcast(source.W, out broadcasted.Row3);
    }
}

struct Vector4Simd
{
    public Vector128<float> X;
    public Vector128<float> Y;
    public Vector128<float> Z;
    public Vector128<float> W;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void Broadcast(in Vector4 source, out Vector4Simd broadcasted)
    {
        broadcasted.X = Vector128.Create(source.X);
        broadcasted.Y = Vector128.Create(source.Y);
        broadcasted.Z = Vector128.Create(source.Z);
        broadcasted.W = Vector128.Create(source.W);
    }
}
