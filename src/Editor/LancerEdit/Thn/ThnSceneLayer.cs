using System.Collections.Generic;
using System.IO;
using System.Numerics;
using LibreLancer.Thn;

namespace LancerEdit.Thn;

public class ThnSceneLayer
{
    public required FileInfo File;
    public required string FriendlyName;
    public required ThnScript Script;
    public required bool IsActiveLayer;
    public required string Decompiled;
    public required List<ThnEntity> Cameras;
    public required List<ThnEntity> Deformables;
    public required List<List<Vector3>> Paths;
}
