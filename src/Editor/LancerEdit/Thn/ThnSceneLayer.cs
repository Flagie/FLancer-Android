using System.Collections.Generic;
using System.IO;
using System.Numerics;
using LibreLancer.Thn;

namespace LancerEdit.Thn;

public class ThnSceneLayer(FileInfo file, string friendlyName, ThnScript script, bool isActiveLayer, string decompiled)
{
    public FileInfo File = file;
    public string FriendlyName = friendlyName;
    public ThnScript Script = script;
    public bool IsActiveLayer = isActiveLayer;
    public string Decompiled = decompiled;
}
