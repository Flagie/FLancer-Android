#include "includes/Camera.hlsl"
#include "includes/Transforms.hlsl"

struct VSInput
{
    [[vk::location(0)]] float3 position: POSITION;
};

struct Output
{
    float4 position : SV_Position;
};

Output main(VSInput input)
{
    Output output;
    output.position = mul(float4(input.position, 1.0), mul(World, ViewProjection));
    return output;
}
