// MIT License - Copyright (c) Callum McGing
// This file is subject to the terms and conditions defined in
// LICENSE, which is part of this source code package

using System.Collections.Generic;

namespace LibreLancer.Graphics.Backends.OpenGL;

internal class GLExtensions
{
    public List<string> ExtensionList;

    public bool S3TC;
    public bool RGTC;
    public bool DebugInfo;
    public bool Anisotropy;
    public bool BaseVertex;
    public bool Sync;
    public bool BaseInstance;
    public bool InstancedArrays;

    public GLExtensions()
    {
        var v = GL.GetString(GL.GL_VERSION);
        if (GL.GLES)
            GL.VersionInteger = 310;
        else
            GL.VersionInteger =  int.Parse(v[0].ToString()) * 100 + int.Parse(v[2].ToString()) * 10;
        GL.GetIntegerv (GL.GL_NUM_EXTENSIONS, out var n);
        ExtensionList = new List<string> (n);

        for (int i = 0; i < n; i++)
            ExtensionList.Add (GL.GetStringi (GL.GL_EXTENSIONS, i));

        FLLog.Info("GL", "Extensions: \n" + string.Join(", ", ExtensionList));
        S3TC = ExtensionList.Contains("GL_EXT_texture_compression_s3tc");
        // RGTC is supported on all GL4 desktop hardware (at least the extension is not reported on macOS)
        RGTC = (S3TC && GL.DesktopGL4) || ExtensionList.Contains("GL_EXT_texture_compression_rgtc");
        DebugInfo = ExtensionList.Contains("GL_KHR_debug");
        Anisotropy = ExtensionList.Contains("GL_EXT_texture_filter_anisotropic");

        if (DebugInfo)
            FLLog.Info("GL", "KHR_debug supported");

        FLLog.Info("GL", S3TC ? "S3TC extension supported" : "S3TC extension not supported");

        // Check Desktop GL 4.0 version as macOS does not report core extensions
        Sync = GL.DesktopGL4 || GL.GLES || ExtensionList.Contains("GL_ARB_sync");
        if (Sync) FLLog.Info("GL", "Fences available");
        else FLLog.Info("OpenGL", "Fences not available, falling back to synchronous texture download.");

        BaseVertex = GL.DesktopGL4 || GL.GLES || ExtensionList.Contains("GL_ARB_draw_elements_base_vertex");
        if (BaseVertex) FLLog.Info("GL", "drawElementsBaseVertex available");
        else FLLog.Info("GL", "drawElementsBaseVertex unavailable, expect performance degradation.");

        BaseInstance = ExtensionList.Contains("GL_ARB_base_instance");
        if(BaseInstance) FLLog.Info("GL", "GL_ARB_base_instance available");
        else FLLog.Info("GL", "GL_ARB_base_instance unavailable, expect performance degradation.");

        InstancedArrays = ExtensionList.Contains("GL_ARB_instanced_arrays") ||
                          GL.GLES || GL.VersionInteger >= 330;
        if (InstancedArrays && !GL.GLES && GL.VersionInteger < 330)
        {
            GL.UseARBInstanceDivisor();
        }
        if (!InstancedArrays)
        {
            FLLog.Info("GL", "GL version is not at least 3.3 and GL_ARB_instanced_arrays not supported.");
        }
        
        FLLog.Info("GL", RGTC ? "RGTC extension supported" : "RGTC extension not supported");
    }

}
