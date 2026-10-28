using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.Intrinsics;

namespace LibreLancer;

public struct BoundingFrustum
{
    private Vector128<float> planesX1;
    private Vector128<float> planesY1;
    private Vector128<float> planesZ1;
    private Vector128<float> planesD1;

    private Vector128<float> planesX2;
    private Vector128<float> planesY2;
    private Vector128<float> planesZ2;
    private Vector128<float> planesD2;

    public BoundingFrustum(Matrix4x4 matrix)
    {
        var plane0 = new Plane(-matrix.M13, -matrix.M23, -matrix.M33, -matrix.M43);
        var plane1 = new Plane(matrix.M13 - matrix.M14, matrix.M23 - matrix.M24, matrix.M33 - matrix.M34,
            matrix.M43 - matrix.M44);
        var plane2 = new Plane(-matrix.M14 - matrix.M11, -matrix.M24 - matrix.M21, -matrix.M34 - matrix.M31,
            -matrix.M44 - matrix.M41);
        var plane3 = new Plane(matrix.M11 - matrix.M14, matrix.M21 - matrix.M24, matrix.M31 - matrix.M34,
            matrix.M41 - matrix.M44);
        var plane4 = new Plane(matrix.M12 - matrix.M14, matrix.M22 - matrix.M24, matrix.M32 - matrix.M34,
            matrix.M42 - matrix.M44);
        var plane5 = new Plane(-matrix.M14 - matrix.M12, -matrix.M24 - matrix.M22, -matrix.M34 - matrix.M32,
            -matrix.M44 - matrix.M42);

        NormalizePlane(ref plane0);
        NormalizePlane(ref plane1);
        NormalizePlane(ref plane2);
        NormalizePlane(ref plane3);
        NormalizePlane(ref plane4);
        NormalizePlane(ref plane5);

        planesX1 = Vector128.Create(plane0.Normal.X, plane1.Normal.X, plane2.Normal.X, plane3.Normal.X);
        planesY1 = Vector128.Create(plane0.Normal.Y, plane1.Normal.Y, plane2.Normal.Y, plane3.Normal.Y);
        planesZ1 = Vector128.Create(plane0.Normal.Z, plane1.Normal.Z, plane2.Normal.Z, plane3.Normal.Z);
        planesD1 = Vector128.Create(plane0.D, plane1.D, plane2.D, plane3.D);

        planesX2 = Vector128.Create(plane4.Normal.X, plane5.Normal.X, 0.0f, 0.0f);
        planesY2 = Vector128.Create(plane4.Normal.Y, plane5.Normal.Y, 0.0f, 0.0f);
        planesZ2 = Vector128.Create(plane4.Normal.Z, plane5.Normal.Z, 0.0f, 0.0f);
        planesD2 = Vector128.Create(plane4.D, plane5.D, -float.MaxValue, -float.MaxValue);
    }

    private static void NormalizePlane(ref Plane p)
    {
        var factor = 1f / p.Normal.Length();
        p.Normal *= factor;
        p.D *= factor;
    }

    public Plane Near => new(planesX1.GetElement(0), planesY1.GetElement(0), planesZ1.GetElement(0),
        planesD1.GetElement(0));

    public Plane Far => new(planesX1.GetElement(1), planesY1.GetElement(1), planesZ1.GetElement(1),
        planesD1.GetElement(1));

    public Plane Left => new(planesX1.GetElement(2), planesY1.GetElement(2), planesZ1.GetElement(2),
        planesD1.GetElement(2));

    public Plane Right => new(planesX1.GetElement(3), planesY1.GetElement(3), planesZ1.GetElement(3),
        planesD1.GetElement(3));

    public Plane Top => new(planesX2.GetElement(0), planesY2.GetElement(0), planesZ2.GetElement(0),
        planesD2.GetElement(0));

    public Plane Bottom => new(planesX2.GetElement(1), planesY2.GetElement(1), planesZ2.GetElement(1),
        planesD2.GetElement(1));

    public readonly bool IntersectsOBB(BoundingBox localBox, in Matrix4x4 worldMatrix)
    {
        Vector3 extents = (localBox.Max - localBox.Min) * 0.5f;
        Vector3 localCenter = (localBox.Min + localBox.Max) * 0.5f;

        Matrix4x4 targetMatrix = worldMatrix;
        if (localCenter != Vector3.Zero)
        {
            targetMatrix = Matrix4x4.CreateTranslation(localCenter) * worldMatrix;
        }

        Matrix4Simd.Broadcast(in targetMatrix, out var simdMatrix);

        var ex = Vector128.Create(extents.X);
        var ey = Vector128.Create(extents.Y);
        var ez = Vector128.Create(extents.Z);

        if (IsOutsideBlock(planesX1, planesY1, planesZ1, planesD1, ex, ey, ez, in simdMatrix))
            return false;

        if (IsOutsideBlock(planesX2, planesY2, planesZ2, planesD2, ex, ey, ez, in simdMatrix))
            return false;

        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsOutsideBlock(
        Vector128<float> px, Vector128<float> py, Vector128<float> pz, Vector128<float> pd,
        Vector128<float> exVec, Vector128<float> eyVec, Vector128<float> ezVec,
        in Matrix4Simd m)
    {
        var nLocalX = Vector128.MultiplyAddEstimate(m.Row0.X, px,
            Vector128.MultiplyAddEstimate(m.Row0.Y, py,
                Vector128.MultiplyAddEstimate(m.Row0.Z, pz,
                    Vector128.Multiply(m.Row0.W, pd))));

        var nLocalY = Vector128.MultiplyAddEstimate(m.Row1.X, px,
            Vector128.MultiplyAddEstimate(m.Row1.Y, py,
                Vector128.MultiplyAddEstimate(m.Row1.Z, pz,
                    Vector128.Multiply(m.Row1.W, pd))));

        var nLocalZ = Vector128.MultiplyAddEstimate(m.Row2.X, px,
            Vector128.MultiplyAddEstimate(m.Row2.Y, py,
                Vector128.MultiplyAddEstimate(m.Row2.Z, pz,
                    Vector128.Multiply(m.Row2.W, pd))));

        var distance = Vector128.MultiplyAddEstimate(m.Row3.X, px,
            Vector128.MultiplyAddEstimate(m.Row3.Y, py,
                Vector128.MultiplyAddEstimate(m.Row3.Z, pz,
                    Vector128.Multiply(m.Row3.W, pd))));

        // Effective Radius (|Nx| * Ex) + (|Ny| * Ey) + (|Nz| * Ez)

        var rEff = Vector128.MultiplyAddEstimate(Vector128.Abs(nLocalX), exVec,
            Vector128.MultiplyAddEstimate(Vector128.Abs(nLocalY), eyVec,
                Vector128.Multiply(Vector128.Abs(nLocalZ), ezVec)));

        // Reject if distance > rEff
        return Vector128.GreaterThan(distance, rEff).ExtractMostSignificantBits() != 0;
    }

    public readonly bool Contains(Vector3 point)
    {
        var cx = Vector128.Create(point.X);
        var cy = Vector128.Create(point.Y);
        var cz = Vector128.Create(point.Z);

        if (IsOutsidePointBlock(planesX1, planesY1, planesZ1, planesD1, cx, cy, cz))
        {
            return false;
        }

        if (IsOutsidePointBlock(planesX2, planesY2, planesZ2, planesD2, cx, cy, cz))
        {
            return false;
        }

        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsOutsidePointBlock(
        Vector128<float> px, Vector128<float> py, Vector128<float> pz, Vector128<float> pd,
        Vector128<float> cx, Vector128<float> cy, Vector128<float> cz)
    {
        var dotX = Vector128.Multiply(px, cx);
        var dotY = Vector128.Multiply(py, cy);
        var dotZ = Vector128.Multiply(pz, cz);

        var distances = Vector128.Add(Vector128.Add(dotX, dotY), Vector128.Add(dotZ, pd));

        return Vector128.GreaterThan(distances, Vector128<float>.Zero).ExtractMostSignificantBits() != 0;
    }

    public readonly bool Intersects(BoundingBox box)
    {
        var minX = Vector128.Create(box.Min.X);
        var maxX = Vector128.Create(box.Max.X);

        var minY = Vector128.Create(box.Min.Y);
        var maxY = Vector128.Create(box.Max.Y);

        var minZ = Vector128.Create(box.Min.Z);
        var maxZ = Vector128.Create(box.Max.Z);

        if (IsOutsideAABBBlock(planesX1, planesY1, planesZ1, planesD1, minX, maxX, minY, maxY, minZ, maxZ))
        {
            return false;
        }

        if (IsOutsideAABBBlock(planesX2, planesY2, planesZ2, planesD2, minX, maxX, minY, maxY, minZ, maxZ))
        {
            return false;
        }

        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsOutsideAABBBlock(
        Vector128<float> px, Vector128<float> py, Vector128<float> pz, Vector128<float> pd,
        Vector128<float> minX, Vector128<float> maxX,
        Vector128<float> minY, Vector128<float> maxY,
        Vector128<float> minZ, Vector128<float> maxZ)
    {
        // Select P-Vertex (Max where Normal >= 0, Min where Normal < 0)
        var pVertexX = Vector128.ConditionalSelect(Vector128.GreaterThanOrEqual(px, Vector128<float>.Zero), maxX, minX);
        var pVertexY = Vector128.ConditionalSelect(Vector128.GreaterThanOrEqual(py, Vector128<float>.Zero), maxY, minY);
        var pVertexZ = Vector128.ConditionalSelect(Vector128.GreaterThanOrEqual(pz, Vector128<float>.Zero), maxZ, minZ);

        // Compute 4x Dot Products: (Nx * Px) + (Ny * Py) + (Nz * Pz) + D
        var dotX = Vector128.Multiply(px, pVertexX);
        var dotY = Vector128.Multiply(py, pVertexY);
        var dotZ = Vector128.Multiply(pz, pVertexZ);

        var distances = Vector128.Add(Vector128.Add(dotX, dotY), Vector128.Add(dotZ, pd));

        return Vector128.GreaterThan(distances, Vector128<float>.Zero).ExtractMostSignificantBits() != 0;
    }


    public readonly bool Intersects(BoundingSphere sphere)
    {
        var cx = Vector128.Create(sphere.Center.X);
        var cy = Vector128.Create(sphere.Center.Y);
        var cz = Vector128.Create(sphere.Center.Z);
        var radiusVec = Vector128.Create(sphere.Radius);

        if (IsOutsideSphereBlock(planesX1, planesY1, planesZ1, planesD1, cx, cy, cz, radiusVec))
        {
            return false;
        }

        if (IsOutsideSphereBlock(planesX2, planesY2, planesZ2, planesD2, cx, cy, cz, radiusVec))
        {
            return false;
        }

        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool IsOutsideSphereBlock(
        Vector128<float> px, Vector128<float> py, Vector128<float> pz, Vector128<float> pd,
        Vector128<float> cx, Vector128<float> cy, Vector128<float> cz,
        Vector128<float> radiusVec)
    {
        var dotX = Vector128.Multiply(px, cx);
        var dotY = Vector128.Multiply(py, cy);
        var dotZ = Vector128.Multiply(pz, cz);

        var distances = Vector128.Add(Vector128.Add(dotX, dotY), Vector128.Add(dotZ, pd));

        return Vector128.GreaterThan(distances, radiusVec).ExtractMostSignificantBits() != 0;
    }


    public override string ToString()
    {
        return $"[Near: {Near}, Far: {Far}, Left: {Left}, Right: {Right}, Top: {Top}, Bottom: {Bottom}]";
    }
}
