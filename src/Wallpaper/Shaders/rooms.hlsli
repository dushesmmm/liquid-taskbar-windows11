// Общее для комнат: запечённый свет слоями и обложки. Печёт tools/room.
Texture2D<float4> uKey : register(t1);
Texture2D<float4> uGlow : register(t2);
Texture2D<float4> uDay : register(t3);
Texture2D<float4> uMask : register(t4);
Texture2DArray<float4> uArt : register(t5);
SamplerState uSmooth : register(s0);
float3 unpack(float3 c) { c = min(c * c, .985); return c / (1. - c); }
// Далёкая стена, 3,6 на 2,2: видна на узких и очень широких мониторах. Ещё дальше отражается.
Texture2D<float4> uFarKey : register(t18);
Texture2D<float4> uFarGlow : register(t19);
Texture2D<float4> uFarDay : register(t20);
Texture2D<float4> uFarWall : register(t21);
Texture2D<float4> uFarWallDay : register(t22);
float far_(float2 q) { return max(smoothstep(1.10, 1.17, abs(q.x)), step(1.005, uView.z) * smoothstep(.455, .495, abs(q.y))); } // на обычном мониторе по высоте хватает основной картины
float2 around(float2 q) { float2 p = float2(q.x / 3.6 + .5, .5 - q.y / 2.2); return 1. - abs(1. - abs(p)); }
float3 layer(Texture2D<float4> close, Texture2D<float4> far, float2 q)
{
    float w = far_(q); float3 c = 0;
    [branch] if (w < 1.) c = unpack(close.SampleLevel(uSmooth, float2(q.x * 27. / 64. + .5, .5 - q.y), 0).rgb);
    [branch] if (w > 0.) c = lerp(c, unpack(far.SampleLevel(uSmooth, around(q), 0).rgb), w);
    return c;
}
// Края темнее середины. Считаем от середины монитора, а не картины.
float2 rimAt(float2 q) { return float2((q.x - uView.x) / max(uView.w, .6), (q.y - uView.y) * 2. / uView.z); }
float3 linear_(float3 c) { return c * c * (.305 * c + .682) + .0125 * c; }
float2 page(float2 q) { return float2(q.x * 27. / 64. + .5, .5 - q.y); }
float4 art(float2 uv, float slice) { return float4(linear_(uArt.Sample(uSmooth, float3(uv, slice)).rgb), 1.); }
// Цвет ореола: яркий цвет обложки, но не чистая краска, иначе похоже на вывеску.
float3 tint() { float3 c = linear_(lerp(uPal[2], uPal[3], .5)); c /= max(.05, dot(c, float3(.25, .6, .15))); return lerp(float3(1., .86, .72), min(c, 3.2), .72); }
float3 room(float2 q)
{
    float day = uDeck.w;
    return layer(uKey, uFarKey, q) * lerp(LAMP, .9, day) + layer(uGlow, uFarGlow, q) * tint() * uShow.w * lerp(1.5, 1., day) * (1. + .35 * uBass) * lerp(1.5, .8, day)
        + layer(uDay, uFarDay, q) * 1.7 * day;
}
Texture2D<float4> uWall : register(t15);     // пустая стена
Texture2D<float4> uWallDay : register(t16);
float2 opposite(float2 q) { return float2(uSide.z + uSide.x * (uSide.y - abs(q.x)), q.y); }
float2 rimBeside(float2 q) { return float2((uSide.y - abs(q.x)) / max(uSide.y, .6), q.y * 2. / uView.z); }
// Соседний монитор: та же стена, отражённая от стыка, - свет и рисунок сходятся точно.
// Тень и ореол техники доходят до стыка, поэтому у него берём стену вместе с ними, а к месту, где отразилась бы сама техника, переходим на пустую. THINGS - где она кончается слева и справа.
float3 beside(float2 q)
{
    float2 at = opposite(q); float day = uDeck.w;
    float edge = uSide.y + uSide.x * uSide.z, end = uSide.x < 0. ? THINGS.x : edge < THINGS.z ? THINGS.y : 9.;
    float near_ = smoothstep(end, max(edge, end + .001), uSide.x * at.x);
    float3 empty = layer(uWall, uFarWall, at) * lerp(LAMP, .9, day) + layer(uWallDay, uFarWallDay, at) * 1.7 * day;
    [branch] if (near_ > 0.) empty = lerp(empty, room(at), near_);
    return empty;
}
float3 film(float3 c)
{
    c = c * (2.51 * c + .03) / (c * (2.43 * c + .59) + .14);
    c = saturate(c); return c <= .0031308 ? c * 12.92 : 1.055 * pow(c, 1. / 2.4) - .055;
}
// Мелкое зерно прячет ступеньки на гладкой стене.
float3 grain(float3 c) { return c + (hash(gPixel + frac(uTime * .37) * 97.) + hash(gPixel.yx + 11. + frac(uTime * .37) * 53.) - 1.) * .011; }
