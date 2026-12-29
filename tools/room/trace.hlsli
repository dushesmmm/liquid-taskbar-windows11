// Трассировка путей, общая для комнат. Один проход - один источник света (uLight), складывает их уже шейдер обоев.
// Сцена даёт: map (предметы), material, direct (свет в точке), glow (что светится само), границы ROOM_* и THINGS_*.
cbuffer Job : register(b0) { uint2 uRes; uint2 uFrom; uint uPass, uLight, uSpp, uPad; };
RWTexture2D<float4> uSum : register(u0);
static const float PI = 3.14159265;
static uint gSeed;
static bool gBare = false; // свету ничего не мешает
float rnd() { gSeed = gSeed * 747796405u + 2891336453u; uint w = ((gSeed >> ((gSeed >> 28u) + 4u)) ^ gSeed) * 277803737u; return float((w >> 22u) ^ w) / 4294967296.; }
float h3(float3 p) { p = frac(p * float3(.1031, .1030, .0973)); p += dot(p, p.yxz + 33.33); return frac((p.x + p.y) * p.z); }
float noise(float3 p)
{
    float3 i = floor(p), f = frac(p); f = f * f * (3. - 2. * f);
    float4 a = float4(h3(i), h3(i + float3(1, 0, 0)), h3(i + float3(0, 1, 0)), h3(i + float3(1, 1, 0)));
    float4 b = float4(h3(i + float3(0, 0, 1)), h3(i + float3(1, 0, 1)), h3(i + float3(0, 1, 1)), h3(i + float3(1, 1, 1)));
    a = lerp(a, b, f.z); a.xy = lerp(a.xz, a.yw, f.x); return lerp(a.x, a.y, f.y);
}
float fbm(float3 p) { float s = 0., a = .5; for (int i = 0; i < 5; i++) { s += a * noise(p); p = p * 2.03 + 7.1; a *= .5; } return s; }
float box(float3 p, float3 b, float r) { float3 q = abs(p) - b + r; return length(max(q, 0.)) + min(max(q.x, max(q.y, q.z)), 0.) - r; }
float cyl(float3 p, float h, float r, float e) { float2 d = float2(length(p.xz) - r, abs(p.y) - h) + e; return min(max(d.x, d.y), 0.) + length(max(d, 0.)) - e; }
float capsule(float3 p, float3 a, float3 b, float r) { float3 q = p - a, d = b - a; return length(q - d * saturate(dot(q, d) / dot(d, d))) - r; }
void near(inout float2 a, float d, float m) { if (d < a.x) a = float2(d, m); }
float3 sphere() { float z = 1. - 2. * rnd(), a = 2. * PI * rnd(), r = sqrt(1. - z * z); return float3(r * cos(a), r * sin(a), z); }

#define M_WALL 1
#define M_FLOOR 2
#define M_ROOM 3
#define M_COVER 4
#define M_LABEL 5
#define M_TOP 6
struct Mat { float3 colour, spec; float rough; bool metal; };
float2 map(float3 p);
Mat material(int m, float3 p, inout float3 n);
float3 direct(float3 p, float3 n);
float3 glow(int m, float3 p, float3 n);
#ifndef PANE
float pane(float3 o, float3 d) { return 1e5; }  // расстояние до стекла
#define SMOKE 1..xxx
#else
float pane(float3 o, float3 d);
#endif

struct Hit { float t; float3 p, n; int m; };
float3 normal(float3 p) { float2 e = float2(.0012, -.0012); return normalize(e.xyy * map(p + e.xyy).x + e.yyx * map(p + e.yyx).x + e.yxy * map(p + e.yxy).x + e.xxx * map(p + e.xxx).x); }

Hit trace(float3 o, float3 d)
{
    Hit h; h.m = M_ROOM;
    float3 lim = (lerp(ROOM_LO, ROOM_HI, step(0., d)) - o) / d;
    h.t = min(lim.x, min(lim.y, lim.z));
    h.n = h.t == lim.x ? float3(-sign(d.x), 0, 0) : h.t == lim.y ? float3(0, -sign(d.y), 0) : float3(0, 0, -sign(d.z));
    h.p = o + d * h.t;
    if (h.n.z > .5) h.m = M_WALL;
    if (h.n.y > .5 && h.p.z < TABLE) h.m = M_FLOOR;
    // Предметы занимают невысокий слой: остальное лучу искать незачем.
    float3 lo = (THINGS_LO - o) / d, hi = (THINGS_HI - o) / d, l = min(lo, hi), u = max(lo, hi);
    float t = max(0., max(l.x, max(l.y, l.z))), end = min(h.t, min(u.x, min(u.y, u.z)));
    [loop] for (int i = 0; i < 170 && t < end; i++)
    {
        float2 m = map(o + d * t);
        if (m.x < .0006 && m.y > 0.) { h.t = t; h.p = o + d * t; h.n = normal(h.p); h.m = int(m.y + .5); break; }
        t += max(m.x, .0006);
    }
    return h;
}

bool blocked(float3 o, float3 d, float far)
{
    if (gBare) return false;
    float3 lo = (THINGS_LO - o) / d, hi = (THINGS_HI - o) / d, l = min(lo, hi), u = max(lo, hi);
    float t = max(.01, max(l.x, max(l.y, l.z))), end = min(far, min(u.x, min(u.y, u.z)));
    [loop] for (int i = 0; i < 110 && t < end; i++) { float2 m = map(o + d * t); if (m.x < .0008) return true; t += max(m.x, .002); }
    return false;
}
float3 seep(float3 o, float3 d, float far) { return pane(o, d) < far ? SMOKE : 1..xxx; }
// Свет прямоугольника с нормалью f; x и y - его полуоси.
float3 sheet(float3 p, float3 n, float3 mid, float3 x, float3 y, float3 f, float3 power)
{
    float3 l = mid + x * (rnd() * 2. - 1.) + y * (rnd() * 2. - 1.) - p; float r2 = dot(l, l); l /= sqrt(r2);
    float c = saturate(dot(n, l)) * saturate(-dot(f, l));
    if (c <= 0. || blocked(p + n * .003, l, sqrt(r2) - .02)) return 0;
    return power * (4. * length(x) * length(y)) * c / r2 * seep(p, l, sqrt(r2));
}
// Точка светящейся нити у стены: светит к стене, немного в стороны.
float3 thread(float3 p, float3 n, float3 s, float3 f, float power)
{
    float3 l = s - p; float r2 = dot(l, l) + .004; l /= sqrt(r2);
    float c = saturate(dot(n, l)) * (.12 + .88 * saturate(-dot(f, l)));
    if (c <= 0. || blocked(p + n * .003, l, sqrt(r2) - .03)) return 0;
    return power * c / r2 * seep(p, l, sqrt(r2));
}
// День: солнце сквозь высокие узкие окна слева и мягкий свет самих окон.
float slats(float2 yz) { if (any(yz < WIN_LO) || any(yz > WIN_HI)) return 0.; return smoothstep(.30, .33, abs(frac(yz.y * .36) - .5) + .02); }
float3 daylight(float3 p, float3 n, float3 sun)
{
    float3 sum = 0; sun = normalize(sun + sphere() * .012);
    float c = dot(n, sun), t = (ROOM_LO.x - p.x) / sun.x;
    if (c > 0.) { float w = slats((p + sun * t).yz); if (w > 0. && !blocked(p + n * .003, sun, t)) sum += float3(1., .84, .64) * 4.4 * w * c * seep(p, sun, t); }
    float2 mid = (WIN_LO + WIN_HI) / 2., half_ = (WIN_HI - WIN_LO) / 2.;
    return sum + sheet(p, n, float3(ROOM_LO.x + .01, mid), float3(0, half_.x, 0), float3(0, 0, half_.y), float3(1, 0, 0), float3(.76, .88, 1.) * 1.7);
}

float3 around(float3 n, float3 v) { float3 t = normalize(cross(abs(n.y) < .9 ? float3(0, 1, 0) : float3(1, 0, 0), n)); return t * v.x + cross(n, t) * v.y + n * v.z; }
float3 ggx(float3 n, float r) { float a = r * r, u = rnd(), f = 2. * PI * rnd(), c = sqrt((1. - u) / (1. + (a * a - 1.) * u)), s = sqrt(1. - c * c); return around(n, float3(s * cos(f), s * sin(f), c)); }

float3 path(float3 o, float3 d, out float3 mask)
{
    float3 sum = 0, k = 1; bool sharp = true; mask = 0;
    [loop] for (int i = 0; i < 8; i++)
    {
        Hit h = trace(o, d);
        float w = pane(o, d);
        if (w < h.t)
        {
            float f = .04 + .96 * pow(1. - abs(d.z), 5.); o += d * w;
            if (rnd() < f) { d.z = -d.z; o += d * .002; sharp = true; continue; }
            k *= SMOKE; o += d * .002; h.t -= w + .002;
        }
        if (dot(h.n, d) > 0.) h.n = -h.n;
#ifdef M_ARM
        bool arm_ = h.m == M_ARM || h.m == M_TIP;
        if (i == 0 && uPad == 1) { mask = arm_; if (!arm_) return 0; }
        else
#endif
        if (i == 0) mask = float3(h.m == M_COVER, h.m == M_LABEL, h.m == M_TOP);
        if (sharp) sum += min(k * glow(h.m, h.p, h.n), i ? 6. : 30.);
        float3 g = h.n, n = h.n; Mat a = material(h.m, h.p, n);
        float3 half_ = ggx(n, a.rough); if (dot(half_, d) > 0.) half_ = n;
        float3 f = a.spec + (1. - a.spec) * pow(1. - saturate(dot(half_, -d)), 5.) * (a.metal ? 1. : a.spec.x > 0. ? 1. - a.rough : 0.);
        float chance = a.metal ? 1. : a.spec.x > 0. ? clamp(max(f.x, max(f.y, f.z)), .1, .9) : 0.;
        o = h.p + g * .003;
        if (rnd() < chance)
        {
            d = reflect(d, half_); if (dot(d, g) <= 0.) break;
            k *= f / chance; sharp = true;
        }
        else
        {
            k *= a.colour * (1. - f.x) / (1. - chance);
            float3 e = k * direct(h.p, n) / PI; sum += i ? min(e, 3.) : e;
            d = normalize(n + sphere() * .999); if (dot(d, g) <= 0.) break;
            sharp = false;
        }
        if (i > 2) { float p = min(.95, max(k.x, max(k.y, k.z))); if (rnd() > p) break; k /= p; }
    }
    return sum;
}

#ifdef M_ARM
// Тень тонармов на ровном месте на высоте пластинки: x - со светом сквозь них, y - без них.
float3 shade(float3 d)
{
    float3 p = EYE + d * ((EYE.z - DISC.z) / -d.z), n = float3(0, 0, 1); uint keep = gSeed;
    float a = direct(p, n).y; gSeed = keep; gBare = true; float b = direct(p, n).y; gBare = false; return float3(b, a, 0);
}
#endif

[numthreads(8, 8, 1)]
void main(uint3 id : SV_DispatchThreadID)
{
    uint2 at = id.xy + uFrom; if (any(at >= uRes)) return;
    gSeed = at.x * 1973u + at.y * 9277u + uPass * 26699u + uLight * 7919u + 1u; rnd(); gSeed ^= at.y * 7349u; rnd();
    float4 s = 0; float span = uRes.x * 22 == uRes.y * 36 ? 2.2 : 1.; // широкая картина: стена вокруг, см. around в rooms.hlsli
    float2 mid = abs((float2(at) + .5 - .5 * uRes) / uRes.y * span); if (span > 1. && mid.x < 1.09 && mid.y < .44) { uSum[at] = float4(0, 0, 0, 1); return; }
    for (uint i = 0; i < uSpp; i++)
    {
        float2 j = float2(rnd() + rnd(), rnd() + rnd()) - 1.; // чуть размытый фильтр: ровный край без лесенки
        float2 q = (float2(at) + .5 + j * .75 - .5 * uRes) / uRes.y * span; q.y = -q.y;
        float3 mask = 0, c;
#ifdef M_ARM
        if (uPad == 2) c = shade(normalize(ray(q))); else
#endif
        c = path(EYE, normalize(ray(q)), mask);
        s += uLight == 3 ? float4(mask, 1) : float4(min(c, 25.), 1);
    }
    uSum[at] += s;
}
