// «Винил»: вертушка сверху. Свет: 0 - большое окно-софтбокс сбоку, 1 - свет из-под корпуса и диска (красит обложка), 2 - день.
#include "../../src/Wallpaper/Shaders/deck.hlsli"
#define ROOM_LO float3(-15, -11, 0)
#define ROOM_HI float3(15, 12, 22)
#define TABLE -1.
#define THINGS_LO float3(-5.8, -3.3, -.01)
#define THINGS_HI float3(8.6, 2.8, 1.62)
#define WIN_LO float2(3.6, 5.)
#define WIN_HI float2(10.8, 16.)
#define M_ARM 18
#define M_TIP 19
#include "trace.hlsli"
#define M_BODY 10
#define M_ALU 11
#define M_VINYL 12
#define M_BLACK 13
#define M_PAPER 14
#define M_TOPS 15
#define M_KEYS 16
#define M_DOT 17
#define M_RAIL 20
// uPad: 0 - вертушка без тонармов, 1 - только тонармы, как их видит камера, 2 - их тень на ровном месте, 3 - без пластинки, обложки и стопки, 4 - пустой стол для соседнего монитора.

float slab(float2 p, float2 b, float r) { float2 q = abs(p) - b + r; return length(max(q, 0.)) + min(max(q.x, q.y), 0.) - r; }
// Два тонарма на общей каретке. Начало - под иглой, вдоль y назад к пазу, z вверх от пластинки.
float2 arms(float3 p)
{
    float2 r = float2(1e5, 0);
    float all = box(p - float3(.17, ARM_Y * .5, .2), float3(.62, ARM_Y * .5 + .55, .42), 0); if (all > .3) return float2(all, 0);
    [unroll] for (int i = 0; i < 2; i++)
    {
        float3 h = p - float3(i * .36, 0, 0); float len = ARM_Y - .30;
        // Прямоугольная трубка с фаской, чуть сужается к игле.
        float thin = lerp(.040, .052, saturate(h.y / ARM_Y));
        near(r, box(h - float3(0, .30 + len * .5, .185), float3(thin, len * .5, .036), .012), M_ARM);
        near(r, box(h - float3(0, .30, .185), float3(.046, .018, .041), .006), M_TIP);      // стык с головкой
        // Головка: чёрный клин с алюминиевой накладкой, у датчика - вся чёрная.
        float3 t = h - float3(0, .13, .155); float nose = box(t, float3(.062 - .018 * saturate(-t.y * 5.), .155, .050), .014);
        near(r, nose, M_TIP);
        if (i == 0) near(r, box(t - float3(0, .035, .050), float3(.040, .085, .008), .006), M_ARM);
        near(r, box(t - float3(.085, .04, .03), float3(.035, .012, .006), .005), i ? M_TIP : M_ARM); // язычок
        near(r, capsule(t, float3(0, -.11, -.05), float3(0, -.13, -.15), .006), M_TIP);
        // Ось и противовес за ней.
        near(r, cyl((h - float3(0, ARM_Y - .02, .19)).yxz, .062, .062, .010), M_ARM);
        near(r, box(h - float3(0, ARM_Y + .20, .19), float3(.062, .12, .055), .016), M_TIP);
    }
    // Каретка: корпус над пазом, ползун внутри него, на боках щёчки осей.
    float3 c = p - float3(.18, ARM_Y + .02, 0);
    near(r, box(c - float3(0, 0, -.03), float3(.37, .29, .115), .030), M_ARM);
    near(r, box(c - float3(0, 0, .088), float3(.30, .20, .012), .008), M_TIP);
    near(r, box(c + float3(0, 0, .24), float3(.24, .13, .12), .02), M_TIP);
    near(r, box(float3(abs(abs(c.x) - .18) - .085, c.y, c.z - .15), float3(.014, .085, .085), .012), M_ARM);
    return r;
}
float2 map(float3 p)
{
    float2 r = float2(1e5, 0);
    if (uPad == 4) return r;
    if (uPad == 1 || uPad == 2) { r = arms(p - float3(DISC.x + ARM_AT, DISC.yz)); if (uPad == 2) return r; }
    float3 q = float3(p.xy - DECK, p.z);
    float far = box(q - float3(0, 0, .5), float3(DECK_H + .05, .62), 0);
    if (far > .4) near(r, far, 0);
    else
    {
        near(r, box(q - float3(0, 0, .09), float3(DECK_H - .45, .10), .01), M_BLACK);   // утопленная ножка: корпус парит
        near(r, box(q - float3(0, 0, .41), float3(DECK_H, .23), .03), M_BODY);
        float2 seam = float2(1.22, 0), key = float2(2.05, -1.12), slot = float2(.45, ARM_Y + DISC.y - DECK.y);
        // Лист алюминия: круг под диск, паз тонармов, вырез под клавиши, шов.
        float lid = box(q - float3(0, 0, .665), float3(DECK_H - .045, .055), .014);
        lid = max(lid, DISC_R + .15 - length(p.xy - DISC.xy));
        lid = max(lid, -slab(q.xy - slot, float2(2.10, .17), .03));
        lid = max(lid, -slab(q.xy - key, float2(.74, 1.02), .02));
        lid = max(lid, .009 - abs(q.x - seam.x));
        near(r, lid, M_TOPS);
        near(r, box(q - float3(0, 0, .60), float3(DECK_H - .07, .03), 0), M_BLACK);
        // В пазу две полированные направляющие, по ним ездит каретка тонармов.
        near(r, capsule(float3(q.x - slot.x, abs(q.y - slot.y) - .085, q.z - .685), float3(-1.88, 0, 0), float3(1.88, 0, 0), .026), M_RAIL);
        // Клавиши: чёрные рёбра внизу, над ними алюминиевая площадка с делениями.
        float3 k = float3(q.xy - key, q.z - .68);
        near(r, box(float3(k.x, k.y + .28 - clamp(round((k.y + .28) / .078), -8., 8.) * .078, k.z), float3(.71, .026, .035), .008), M_KEYS);
        near(r, max(box(k - float3(0, .71, 0), float3(.71, .27, .035), .008), .006 - min(abs(k.x), abs(abs(k.x) - .355))), M_TOPS);
        near(r, cyl((k - float3(.60, .88, .04)).xzy, .008, .026, .004), M_DOT);
        // Опорный диск: алюминий с чёрными лучами, их концы видны из-под пластинки.
        float3 c = p - DISC; float rad = length(c.xy), a = atan2(c.y, c.x);
        float ray_ = abs(frac(a / (2. * PI) * 48. + .5) - .5) / 48. * 2. * PI * rad;
        near(r, max(cyl(c.xzy + float3(0, .16, 0), .10, DISC_R + .12, .02), min(1., .017 - ray_ + step(rad, 1.0) + step(c.z, -.13)) * .8), M_ALU);
        near(r, cyl(c.xzy + float3(0, .20, 0), .10, DISC_R + .10, .01), M_BLACK);
        if (uPad != 3) near(r, cyl(c.xzy + float3(0, .02, 0), .02, DISC_R, .012), rad < LABEL_R ? M_LABEL : M_VINYL);
        near(r, cyl(c.xzy - float3(0, .05, 0), .06, .045, .015), M_ALU);
    }
    // Обложка и под ней вторая, чуть повёрнутая.
    q = p - COVER; far = box(q, float3(COVER_H + .1, COVER_H + .1, .1), 0);
    if (uPad == 3) { }
    else if (far > .4) near(r, far, 0);
    else near(r, box(q + float3(0, 0, .022), float3(COVER_H, COVER_H, .022), .008), q.z > -.004 ? M_COVER : M_PAPER);
    q = p - STACK; far = box(q + float3(0, 0, .14), float3(2.15, 2.15, .2), 0);
    if (uPad == 3) { }
    else if (far > .4) near(r, far, 0);
    else for (int i = 0; i < 4; i++)
    {
        float t = i ? .139 + .10 * sin(i * 2.7 + .4) : .1396, cs = cos(t), s = sin(t); float2 o = i ? .06 * float2(sin(i * 4.1), cos(i * 3.3)) : 0;
        float3 e = float3(q.xy - o, q.z + .022 + i * .047);
        near(r, box(float3(e.x * cs + e.y * s, -e.x * s + e.y * cs, e.z), float3(STACK_H, STACK_H, .021), .008), i == 0 && q.z > -.004 ? M_TOP : M_PAPER);
    }
    return r;
}

float3 direct(float3 p, float3 n)
{
    if (uLight == 0)
    {
        // Низкий свет слева сверху даёт длинные мягкие тени, второй - слабый прямо сверху.
        if (rnd() < .72) return sheet(p, n, float3(-11.5, 7.5, 6.8), normalize(float3(.55, .83, 0)) * 2.1, float3(.25, -.17, .5) * 2.3, normalize(float3(.80, -.52, -.42)), float3(1., .82, .62) * 19.) / .72;
        return sheet(p, n, float3(4., 3., 19.), float3(5, 0, 0), float3(0, 4, 0), float3(0, 0, -1), float3(1., .93, .86) * .42) / .28;
    }
    if (uLight == 1)
    {
        float a = rnd() * 2. * PI;
        if (rnd() < .22) return thread(p, n, DISC + float3(cos(a) * (DISC_R + .06), sin(a) * (DISC_R + .06), -.17), float3(cos(a), sin(a), .5), .55) / .22;
        float2 h = DECK_H - .16; float side = rnd() * 4. * (h.x + h.y); float3 s = float3(DECK, .14);
        if (side < 4. * h.x) s.xy += float2(frac(side / (2. * h.x)) * 2. - 1., side < 2. * h.x ? 1. : -1.) * h;
        else { side -= 4. * h.x; s.xy += float2(side < 2. * h.y ? 1. : -1., frac(side / (2. * h.y)) * 2. - 1.) * h; }
        return thread(p, n, s, float3(0, 0, -1), 7.) / .78;
    }
    return daylight(p, n, float3(-1., .34, .62));
}

float3 glow(int m, float3 p, float3 n)
{
    if (m == M_DOT) return uLight == 0 ? float3(3., .10, .05) : 0.;
    if (m != M_ROOM) return 0;
    // В пластинке и алюминии отражается потолок: полосы света, чтобы металл читался металлом.
    if (uLight == 0) return .035 + (n.z < -.5 ? float3(1., .90, .78) * (1.9 * smoothstep(5., .5, length(p.xy - float2(-5., 6.5))) + .22 * smoothstep(9., -9., p.x)) : 0.) + (n.x > .5 ? .7 * smoothstep(6., 2., abs(p.z - 7.)) : 0.);
    if (uLight == 2) return n.x > .5 ? slats(p.yz) * float3(.80, .90, 1.) * 2.6 : n.z < -.5 ? float3(.80, .90, 1.) * .75 * smoothstep(2., -14., p.x) : 0.;
    return 0;
}

Mat material(int m, float3 p, inout float3 n)
{
    Mat a; a.colour = .5; a.spec = .04; a.rough = .5; a.metal = false;
    if (m == M_WALL)
    {
        // Орех одной доской: кольца растянуты вдоль, тёмные прожилки, мелкие поры, масло с мягким блеском.
        float2 w = float2(p.x * .13, p.y * .80) + .75 * float2(fbm(float3(p.x * .20, p.y * .42, 2.)), fbm(float3(p.x * .26, p.y * .50, 6.)));
        float ring = w.y * 9. + 3.0 * fbm(float3(w * float2(1.3, 1.2), 3.)), f = frac(ring), late = smoothstep(.15, .90, f) * smoothstep(1., .93, f);
        float tone = fbm(float3(w * 1.1, 11.)), strand = fbm(float3(p.x * .7, p.y * 34., 8.)), pore = smoothstep(.72, .84, noise(float3(p.x * 4., p.y * 120., 4.))) * (.4 + .6 * late);
        float3 light_ = float3(.150, .082, .046), dark_ = float3(.050, .025, .014);
        a.colour = lerp(light_, dark_, saturate(.20 + .26 * late + 1.1 * (tone - .32) + .60 * (strand - .45))) * (1. - .45 * pore);
        a.spec = .042; a.rough = .36 + .20 * strand + .2 * pore;
        n = normalize(n + float3(0, .05 * (strand - .47) - .06 * pore, 0));
    }
    else if (m == M_ARM || m == M_RAIL)
    {
        float brush = noise(float3(p.x * 160., p.y * 2., 5.)); a.spec = float3(.86, .85, .83) * (.92 + .10 * brush); a.rough = .20; a.metal = true;
        if (n.z > .5) n = normalize(n + float3((rnd() + rnd() - 1.) * .22, 0, 0));
    }
    else if (m == M_TIP) { a.colour = .014; a.spec = .05; a.rough = .28; }
    else if (m == M_BODY) { a.colour = .012; a.spec = .05; a.rough = .25; }
    else if (m == M_BLACK) { a.colour = .010; a.rough = .45; }
    else if (m == M_KEYS) { a.colour = .014; a.rough = .22; a.spec = .05; }
    else if (m == M_DOT) a.colour = 0;
    else if (m == M_ALU)
    {
        // Проточен по кругу.
        float2 c = p.xy - DISC.xy; a.spec = float3(.82, .80, .76); a.rough = .22; a.metal = true;
        if (n.z > .5) n = normalize(n + float3(normalize(c + 1e-4) * (rnd() + rnd() - 1.) * .4, 0));
    }
    else if (m == M_TOPS)
    {
        // Шлифовка вдоль x: блик тянется поперёк рисок.
        float line_ = noise(float3(p.x * .9, p.y * 150., 1.)); a.spec = float3(.80, .755, .685) * (.88 + .18 * line_); a.rough = .26; a.metal = true;
        if (n.z > .5) n = normalize(n + float3(0, (rnd() + rnd() - 1.) * .42 + (line_ - .5) * .06, 0));
    }
    else if (m == M_VINYL)
    {
        float2 q = p.xy - DISC.xy; float r = length(q); a.colour = .006; a.spec = .10; a.rough = .07;
        // Дорожки гнут блик поперёк себя: так у пластинки получаются лучи от середины.
        float gap = smoothstep(.005, .014, min(min(abs(r - .95), abs(r - 1.17)), min(abs(r - 1.41), abs(r - 1.62))));
        float groove = r > .78 && r < 1.845 ? gap : 0.;
        if (n.z > .5) n = normalize(n + float3(q / r * (rnd() + rnd() - 1.) * .62 * groove, 0));
        a.spec *= .7 + .6 * noise(float3(r * 105., 0, 0));
    }
    else if (m == M_COVER || m == M_TOP || m == M_LABEL) { a.colour = PRINT; a.spec = 0.; }
    else if (m == M_PAPER) { float k = h3(floor(float3(3, p.z * 21., 5))); a.colour = k < .4 ? .55 : k < .7 ? .05 : .22; }
    else if (m == M_ROOM) { a.colour = float3(.34, .32, .30); a.spec = 0.; }
    return a;
}
