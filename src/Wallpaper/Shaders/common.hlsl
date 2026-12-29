// Общее для фонов и стёкол. Раскладку констант повторяет Canvas.cs.
cbuffer Frame : register(b0)
{
    float2 uRes; float uTime, uBass;
    float uMid, uHigh, uSeed, uUnit;    // uUnit - пикселей в точке экрана 1080p
    float4 uPlate;                      // середина плашки в пикселях и её половины в точках
    float uRound; float3 uPad;
    float3 uPal[5];                     // цвета обложки от тёмного к яркому
    float4 uView;                       // где монитор в картине: сдвиг его середины, масштаб, половина ширины всей картины
    float4 uDeck;                       // комнаты: угол диска, место иглы от середины (в BeoSound яркость дуги), подъём иглы, сколько дня за окном
    float4 uShow;                       // место каретки, насколько проступила новая обложка, секунда песни (меньше нуля - песни нет), яркость ореола
    float4 uDiscs;                   // слои обложек: играет, играла до неё, верх стопки, сколько дисков занято
    float4 uPile;                    // «Винил»: слои последних сыгранных, верхний первым, -1 - нет
    float4 uSide;                    // комната на соседнем мониторе: с какой он стороны (0 - это главный), половина ширины главного и сдвиг его середины
};
static float2 gPixel;                   // пиксель, который считаем
#define FINE (uRes.y / uView.z)         // пикселей в единице картины
// Точка картины под пикселем: от её середины, вверх плюс. На одном мониторе высота экрана 1.
float2 spot(float2 at) { return float2(at.x - .5 * uRes.x, .5 * uRes.y - at.y) / FINE + uView.xy; }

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
// Падающая звезда: раз в несколько секунд, у каждой свой путь.
float meteor(float2 p)
{
    float t = uTime / 11., c = floor(t), s = (t - c) * 11.;
    if (s > 1.1 || hash(float2(c, uSeed)) > .75) return 0.;
    float2 w = normalize(float2(hash(float2(c, 5.)) > .5 ? 1. : -1., -.42)), e = p - float2((hash(float2(c, 2.)) - .5) * 1.3, .47 - .16 * hash(float2(c, 3.))) - w * s * .75;
    float a = -dot(e, w), b = dot(e, float2(-w.y, w.x)) * FINE;
    return step(0., a) * exp(-a * 11.) * exp(-b * b * .5) * smoothstep(0., .12, s) * smoothstep(1.1, .5, s);
}
float dither() { return (hash(gPixel + frac(uTime) * 61.) - .5) / 255.; }
