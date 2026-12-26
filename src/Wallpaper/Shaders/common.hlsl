// Общее для фонов и стёкол. Раскладку констант повторяет Canvas.cs.
cbuffer Frame : register(b0)
{
    float2 uRes; float uTime, uBass;
    float uMid, uHigh, uSeed, uUnit;    // uUnit - пикселей в точке экрана 1080p
    float4 uPlate;                      // середина плашки в пикселях и её половины в точках
    float uRound; float3 uPad;
    float3 uPal[5];                     // цвета обложки от тёмного к яркому
};
static float2 gPixel;                   // пиксель, который считаем

float hash(float2 p) { float3 q = frac(p.xyx * .1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
float vnoise(float2 p)
{
    float2 i = floor(p), f = frac(p); f = f * f * f * (f * (f * 6. - 15.) + 10.);
    return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x), lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
}
float fbm(float2 p)
{
    float s = 0., a = .5;
    for (int i = 0; i < 4; i++) { s += a * vnoise(p); p = float2(1.6 * p.x - 1.2 * p.y, 1.2 * p.x + 1.6 * p.y); a *= .5; }
    return s;
}
float3 pal(float t) { t = saturate(t) * 4.; int i = int(min(floor(t), 3.)); return lerp(uPal[i], uPal[i + 1], smoothstep(0., 1., t - float(i))); }
float dither() { return (hash(gPixel + frac(uTime) * 61.) - .5) / 255.; }
