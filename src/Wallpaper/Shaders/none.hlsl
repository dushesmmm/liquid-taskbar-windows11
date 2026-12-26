// Без стекла: фон как есть, часы и песня лежат прямо на нём.
#include "common.hlsl"

Texture2D uTex : register(t0);
SamplerState uSmooth : register(s0);

float4 main(float4 at : SV_Position) : SV_Target
{
    return float4(uTex.Sample(uSmooth, at.xy / uRes).rgb, 1.);
}
