// Общее для комнат: запечённый свет слоями и обложки. Печёт tools/room.
Texture2D<float4> uKey : register(t1);
Texture2D<float4> uGlow : register(t2);
Texture2D<float4> uDay : register(t3);
Texture2D<float4> uMask : register(t4);
Texture2DArray<float4> uArt : register(t5);
SamplerState uSmooth : register(s0);
float3 unpack(float3 c) { c = min(c * c, .985); return c / (1. - c); }
float3 linear_(float3 c) { return c * c * (.305 * c + .682) + .0125 * c; }
float2 page(float2 q) { return float2(q.x * 27. / 64. + .5, .5 - q.y); }
float4 art(float2 uv, float slice) { return float4(linear_(uArt.Sample(uSmooth, float3(uv, slice)).rgb), 1.); }
// Цвет ореола: яркий цвет обложки, но не чистая краска, иначе похоже на вывеску.
float3 tint() { float3 c = linear_(lerp(uPal[2], uPal[3], .5)); c /= max(.05, dot(c, float3(.25, .6, .15))); return lerp(float3(1., .86, .72), min(c, 3.2), .72); }
float3 room(float2 q)
{
    float2 at = page(q); float day = uDeck.w;
    return unpack(uKey.SampleLevel(uSmooth, at, 0).rgb) * lerp(LAMP, .9, day) + unpack(uGlow.SampleLevel(uSmooth, at, 0).rgb) * tint() * uShow.w * lerp(1.5, 1., day) * (1. + .35 * uBass) * lerp(1.5, .8, day)
        + unpack(uDay.SampleLevel(uSmooth, at, 0).rgb) * 1.7 * day;
}
Texture2D<float4> uWall : register(t15);     // пустая стена
Texture2D<float4> uWallDay : register(t16);
float2 opposite(float2 q) { return float2(uSide.x * (uSide.y - abs(q.x)), q.y); }
// Соседний монитор: та же стена, отражённая от стыка, - свет и рисунок сходятся точно.
float3 beside(float2 q)
{
    float2 at = page(opposite(q)); float day = uDeck.w;
    return unpack(uWall.SampleLevel(uSmooth, at, 0).rgb) * lerp(LAMP, .9, day) + unpack(uWallDay.SampleLevel(uSmooth, at, 0).rgb) * 1.7 * day;
}
float3 film(float3 c)
{
    c = c * (2.51 * c + .03) / (c * (2.43 * c + .59) + .14);
    c = saturate(c); return c <= .0031308 ? c * 12.92 : 1.055 * pow(c, 1. / 2.4) - .055;
}
// Мелкое зерно прячет ступеньки на гладкой стене.
float3 grain(float3 c) { return c + (hash(gPixel + frac(uTime * .37) * 97.) + hash(gPixel.yx + 11. + frac(uTime * .37) * 53.) - 1.) * .011; }
