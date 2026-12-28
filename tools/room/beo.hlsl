// «BeoSound»: чейнджер на шесть дисков висит на бетоне. Свет: 0 - линия под потолком и мягкий спереди, 1 - лента за корпусом (красит обложка), 2 - день.
#include "../../src/Wallpaper/Shaders/beo.hlsli"
#define ROOM_LO float3(-15, -8, 0)
#define ROOM_HI float3(15, 14, 22)
#define TABLE -1.
#define THINGS_LO float3(-4.9, -.62, -.01)
#define THINGS_HI float3(4.9, 2.75, 1.32)
#define PANE
#define SMOKE float3(.50, .52, .53)
#define WIN_LO float2(6.3, 2.)
#define WIN_HI float2(13., 12.)
#include "trace.hlsli"
#define M_PLATE 10
#define M_BLACK 11
#define M_RIB 12
#define M_WELL 13
#define M_HUB 14
#define M_EDGE 15

float pane(float3 o, float3 d)
{
    float t = (GLASS_Z - o.z) / d.z; if (t < .0005 || uPad == 4) return 1e5;
    float2 p = abs(o.xy + d.xy * t - float2(0, MID)); return all(p < GLASS_H) ? t : 1e5;
}

float slab(float2 p, float2 b, float r) { float2 q = abs(p) - b + r; return length(max(q, 0.)) + min(max(q.x, q.y), 0.) - r; }
// Гнёзда дисков, соединённые перемычкой, с ушками для пальца по краям.
float wells(float2 p)
{
    float i = clamp(round((p.x - CD_0) / CD_STEP), 0., 5.), w = length(p - float2(CD_0 + i * CD_STEP, 0)) - WELL_R;
    float bridge = slab(p, float2(-CD_0 + .2, .36), .02), ear = length(float2(abs(p.x) + CD_0 - .74, p.y)) - .25;
    float a = min(w, ear), b = bridge, h = saturate(.5 + .5 * (b - a) / .06); return lerp(b, a, h) - .06 * h * (1. - h);
}

float2 map(float3 p)
{
    float2 r = float2(1e5, 0);
    if (uPad == 4) return r; // пустая стена для соседнего монитора
    float3 q = p - float3(0, MID, 0);
    float well = wells(q.xy - float2(0, CD_Y));
    float plate = max(box(q - float3(0, 0, PLATE_Z - .06), float3(PLATE_H, .06), .01), -well);
    near(r, plate, M_PLATE);
    near(r, box(q - float3(0, 0, PLATE_Z - .11), float3(PLATE_H - .02, .05), 0), M_WELL);
    float i = clamp(round((p.x - CD_0) / CD_STEP), 0., 5.);
    float3 c = float3(p.x - CD_0 - i * CD_STEP, q.y - CD_Y, p.z - CD_Z); float rad = length(c.xy);
    near(r, max(cyl(c.xzy + float3(0, .006, 0), .006, CD_R, .003), .072 - rad), M_COVER);
    near(r, cyl(c.xzy + float3(0, .05, 0), .03, .16, .01), M_WELL);
    near(r, box(q - BAR, BAR_H, .012), M_BLACK);
    // Верхний блок в горизонтальных рёбрах, посередине стык.
    float3 b = q - RIBS; float wave = .028 * abs(cos(b.y * 3.14159 / .084));
    float ribs = box(b, RIBS_H - float3(0, 0, .03) + float3(0, 0, wave), .008) * .7;
    ribs = max(ribs, .006 - abs(b.x)); near(r, ribs, M_RIB);
    near(r, box(b, RIBS_H - float3(.02, .01, .06), 0), M_BLACK);
    near(r, box(float3(abs(q.x) - 3.9, q.y, p.z - .2), float3(.3, .6, .2), .01), M_WELL);          // крепление к стене
    near(r, box(float3(abs(q.x) - 4.05, q.y + 1.0, p.z - .7), float3(.05, .025, .17), .01), M_WELL); // держатели стекла
    near(r, max(box(q - float3(0, 0, GLASS_Z), float3(GLASS_H, .022), .004), -box(q - float3(0, 0, GLASS_Z), float3(GLASS_H - .014, .1), 0)), M_EDGE);
    return r;
}

float3 direct(float3 p, float3 n)
{
    if (uLight == 0)
    {
        if (rnd() < .55) return sheet(p, n, float3(0, 6.2, 1.5), float3(9., 0, 0), float3(0, 0, .15), float3(0, -1, 0), float3(1., .84, .66) * 5.) / .55;
        return sheet(p, n, float3(-8.5, 8.5, 9.), float3(1.1, 1.1, 0), float3(-.6, .6, .9) * 1.2, normalize(float3(.64, -.58, -.68)), float3(1., .85, .68) * 21.) / .45;
    }
    if (uLight == 1)
    {
        // Лента по контуру алюминия и верхнего блока, светит в стену.
        float2 h = float2(4.1, 1.38), m_ = float2(0, MID + .45); float side = rnd() * 4. * (h.x + h.y); float3 s = float3(m_, .22);
        if (side < 4. * h.x) s.xy += float2(frac(side / (2. * h.x)) * 2. - 1., side < 2. * h.x ? 1. : -1.) * h;
        else { side -= 4. * h.x; s.xy += float2(side < 2. * h.y ? 1. : -1., frac(side / (2. * h.y)) * 2. - 1.) * h; }
        return thread(p, n, s, float3(0, 0, -1), 14.);
    }
    return daylight(p, n, float3(-1., .42, .50));
}

float3 glow(int m, float3 p, float3 n)
{
    if (m == M_ROOM && uLight == 0) return .05 + (n.z < -.5 ? smoothstep(4.5, 3., abs(p.x + 5.)) * smoothstep(2.6, 1.2, abs(p.y - 6.)) * float3(1., .92, .84) * 1.6 : 0.) + .5 * smoothstep(.5, 1., -n.y);
    if (m == M_ROOM && uLight == 2 && n.x > .5) return slats(p.yz) * float3(.80, .90, 1.) * 2.6;
    return 0;
}

// Литой бетон без швов: раковины от пузырей разной величины, редкие крупные, следы заливки.
float pits(float2 p, float scale, float share, float big, float seed)
{
    float2 cell = floor(p * scale); if (h3(float3(cell, seed)) > share) return 0.;
    float2 o = .25 + .5 * float2(h3(float3(cell, seed + 3.)), h3(float3(cell, seed + 5.))), f = frac(p * scale) - o;
    float s = h3(float3(cell, seed + 7.)), w = big * (.25 + .75 * s * s); f += .35 * w * (float2(noise(float3(p * scale * 6., 1.)), noise(float3(p * scale * 6., 5.))) - .5);
    return smoothstep(w, w * .55, length(f * float2(1., 1. + .5 * s))) * (.35 + .65 * s);
}
float relief(float2 p)
{
    float hole = pits(p, 1.1, .20, .055, 4.) * 1.6 + pits(p + 3.7, 2.7, .30, .075, 14.) + pits(p + 9.1, 7., .26, .11, 24.) * .5 + pits(p + 1.3, 17., .20, .16, 34.) * .2;
    float2 w = p + .6 * float2(fbm(float3(p * .5, 3.)), fbm(float3(p * .5, 8.)));
    return -.035 * hole + .055 * fbm(float3(w * .8, 1.)) + .012 * fbm(float3(w.x * 1.4, w.y * 9., 5.)) + .006 * fbm(float3(p * 9., 2.)) + .0016 * noise(float3(p * 90., 2.));
}

Mat material(int m, float3 p, inout float3 n)
{
    Mat a; a.colour = .5; a.spec = .04; a.rough = .5; a.metal = false;
    if (m == M_WALL)
    {
        float2 e = float2(.005, 0); float f = relief(p.xy);
        n = normalize(n + float3(f - relief(p.xy + e.xy), f - relief(p.xy + e.yx), 0) / e.x * .75);
        float2 w = p.xy + 1.3 * float2(fbm(float3(p.xy * .45, 2.)), fbm(float3(p.xy * .45, 6.)));
        float cloud = fbm(float3(w * .55, 2.)), patch_ = smoothstep(.42, .60, fbm(float3(w * 1.3, 12.))), fine = fbm(float3(p.xy * 7., 6.)), drip = fbm(float3(p.x * 2.6, p.y * .16, 9.)), sand = noise(float3(p.xy * 70., 3.));
        float hole = pits(p.xy, 1.1, .20, .055, 4.) + pits(p.xy + 3.7, 2.7, .30, .075, 14.) + .5 * pits(p.xy + 9.1, 7., .26, .11, 24.);
        a.colour = float3(.40, .395, .385) * (.40 + .72 * cloud + .13 * patch_ + .26 * fine + .26 * drip + .10 * sand) * (1. - .45 * saturate(hole));
        a.spec = 0;
    }
    else if (m == M_PLATE)
    {
        float line_ = noise(float3(p.x * 1.1, p.y * 150., 1.)); a.colour = float3(1.5, 1.5, 1.49) * (.98 + .03 * line_); a.spec = .10; a.rough = .14; // белый глянец; светлее единицы, потому что поверх тонированное стекло
        if (n.z > .5) n = normalize(n + float3(0, (line_ - .5) * .012, 0));
    }
    else if (m == M_BLACK) { a.colour = .008; a.spec = .05; a.rough = .16; }
    else if (m == M_RIB) { a.spec = float3(.150, .144, .172); a.rough = .34; a.metal = true; }
    else if (m == M_WELL) { a.colour = .012; a.spec = .04; a.rough = .45; }
    else if (m == M_EDGE) { a.colour = float3(.10, .16, .15); a.spec = .08; a.rough = .2; }
    else if (m == M_COVER) { a.colour = PRINT; a.spec = .05; a.rough = .12; }
    else if (m == M_ROOM) { a.colour = float3(.34, .33, .32); a.spec = 0.; }
    return a;
}
