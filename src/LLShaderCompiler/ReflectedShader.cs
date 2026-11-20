namespace LLShaderCompiler;

public record struct UniformBuffer(uint Binding, uint SizeInBytes);

public class ReflectedShader
{
    public uint NumSamplers;
    public uint NumStorageTextures;
    public uint NumStorageBuffers;
    public UniformBuffer[] UniformBuffers;
    public string EntryPoint;
    public byte[] Code;

    public ReflectedShader(string entryPoint, UniformBuffer[] uniformBuffers, byte[] code)
    {
        EntryPoint = entryPoint;
        UniformBuffers = uniformBuffers;
        Code = code;
    }
    public ReflectedShader CloneWithCode(byte[] code)
    {
        var n = (ReflectedShader)MemberwiseClone();
        n.Code = code;
        return n;
    }
}
