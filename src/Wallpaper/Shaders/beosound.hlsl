// «BeoSound»: чейнджер на бетоне запечён, живые тут диски, каретка, подсветка и дисплей. Повадки настоящего BeoSound 9000: см. Room.cs.
#include "common.hlsl"
#include "beo.hlsli"
#define LAMP float3(.33, .36, .42) // ночью верхний свет почти погашен и холодный: видно подсветку и дисплей
#include "rooms.hlsli"

float2 on(float2 q, float z) { float2 p = q * LENS * (EYE.z - z); p.y -= MID; return p; }            // точка картины на плоскости z, от середины стекла
float slab(float2 p, float2 b, float r) { float2 q = abs(p) - b + r; return length(max(q, 0.)) + min(max(q.x, q.y), 0.) - r; }
// Точечный дисплей, знак 5 на 7: цифры, двоеточие, C, D.
static const int GLYPH[91] = {
    14,17,19,21,25,17,14, 4,12,4,4,4,4,14, 14,17,1,2,4,8,31, 31,2,4,2,1,17,14, 2,6,10,18,31,2,2, 31,16,30,1,1,17,14, 6,8,16,30,17,17,14,
    31,1,2,4,8,8,8, 14,17,17,14,17,17,14, 14,17,17,15,1,2,12, 0,4,4,0,4,4,0, 14,17,16,16,16,17,14, 28,18,17,17,17,18,28 };
float dots(float2 p, int n)     // p в точках от левого верхнего угла знака
{
    int2 c = int2(floor(p)); if (n < 0 || c.x < 0 || c.x > 4 || c.y < 0 || c.y > 6) return 0.;
    float2 f = frac(p) - .5; return ((GLYPH[n * 7 + c.y] >> (4 - c.x)) & 1) * smoothstep(.46, .24, length(f));
}

float4 main(float4 at : SV_Position) : SV_Target
{
    gPixel = at.xy;
    float2 q = spot(at.xy);
    if (uSide.x != 0.) { float2 far = float2(opposite(q).x / uSide.y, q.y * 2.); return float4(grain(film(beside(q) * (1. - .13 * dot(far, far)) * 1.35)), 1.); }
    float3 light = room(q), colour = light; float day = uDeck.w, lit = uDeck.y;
    float pix = LENS * (EYE.z - CD_Z) / FINE;
    float3 key = lerp(float3(1., .90, .78), float3(.85, .93, 1.), day);

    // Диски
    float2 p = on(q, CD_Z); p.y -= CD_Y;
    float slot = clamp(round((p.x - CD_0) / CD_STEP), 0., 5.); float2 v = p - float2(CD_0 + slot * CD_STEP, 0.);
    float r = length(v), disc = smoothstep(CD_R + pix * .5, CD_R - pix * .5, r) * smoothstep(.072 - pix * .5, .072 + pix * .5, r);
    float mine = saturate(1. - abs(slot - uDiscs.x)), full = step(slot, uDiscs.w - .5);
    if (disc > 0.)
    {
        float w = step(abs(slot - uDiscs.y), .5) * uDeck.x, cs = cos(w), sn = sin(w); float2 l = float2(v.x * cs - v.y * sn, v.x * sn + v.y * cs) / (2. * CD_R); l = float2(l.x + .5, .5 - l.y);
        float3 print = art(l, slot).rgb;
        if (mine > 0. && uShow.y < 1.) print = lerp(art(l, 6.).rgb, print, smoothstep(0., .3, uShow.y * 1.3 - r / CD_R));
        // Печать кончается у прозрачной серединки и тонкого зеркального края.
        float hub = smoothstep(.122, .114, r), ring = max(smoothstep(.215, .205, r), smoothstep(CD_R - .018, CD_R - .012, r)), a = atan2(v.y, v.x);
        float fan = pow(abs(cos(a - 2.15)), 14.) + .6 * pow(abs(cos(a - .75)), 22.);
        float3 rainbow = .5 + .5 * cos(6.2832 * (r * 2.6 + a * .35 + float3(0., .33, .67)));
        print = lerp(print, .16 + .40 * rainbow * fan, ring);
        float3 c = (light + (1. - day) * full * float3(.125, .115, .105)) * print / PRINT + // ночью у дисков своя тихая подсветка, иначе не видно, что дальше
            light * fan * (.10 + .30 * rainbow) * lerp(.35, 1., ring);
        c *= 1. - .45 * smoothstep(pix * 1.2, 0., abs(r - .21));
        c = lerp(c, light * .05, hub);
        colour = lerp(colour, lerp(light * .02, c, full), disc); // в пустом гнезде видно чёрное дно
    }

    // Каретка: алюминиевый лист с прорезью, снизу дуга из подсвеченного акрила, поверх точёная шайба.
    const float SMOKED = .60, PUCK = .475;
    float2 k = on(q, CD_Z + .12); k.y -= CD_Y; k.x -= CD_0 + uShow.x * CD_STEP;
    const float LOW = 0., HIGH = .97; float2 leaf = float2(k.x, k.y - (LOW + HIGH) * .5);
    float sheet = max(slab(leaf, float2(.635, (HIGH - LOW) * .5), .012), .032 - max(abs(k.x), .42 - k.y));
    float puck = length(k) - PUCK, arc = max(length(k) - .655, k.y - LOW);
    float2 sh = k - float2(.10, -.10); float shade = min(slab(sh - float2(0, (LOW + HIGH) * .5), float2(.635, (HIGH - LOW) * .5), .02), length(sh) - .60);
    float under = step(on(q, CD_Z).y, BAR.y - BAR_H.y + .03);
    colour *= 1. - .72 * under * smoothstep(.10, -.09, shade);
    // Свечение ложится на диск, гнездо и алюминий вокруг.
    float3 amber = float3(1., .47, .24);
    colour += under * amber * lit * (.16 * exp(-max(0., arc) * 9.) + .035 * exp(-max(0., arc) * 2.6)) * (light * 2.2 + .12) * (1. + .25 * uBass);
    float in_ = saturate(.5 - arc / pix);
    if (in_ > 0.)
    {
        // Горят кромки и торцы у листа, сама дуга прозрачная: сквозь неё виден диск.
        float rr = length(k), rimlight = smoothstep(.030, .012, abs(rr - .628)) + .55 * smoothstep(.016, .004, abs(rr - PUCK - .010)) + .95 * smoothstep(.075, .02, LOW - k.y) + .22 * exp(-abs(rr - .628) * 16.);
        float3 c = colour * (.85 + .5 * lit) + amber * lit * (.20 + 1.75 * rimlight) * (1. + .20 * uBass) + key * .05 * exp(-abs(rr - .645) * 90.);
        colour = lerp(colour, c * SMOKED, in_);
    }
    float solid = under * saturate(.5 - sheet / pix);
    if (solid > 0.)
    {
        float line_ = vnoise(float2(k.x * 7., k.y * 260.)), side = smoothstep(-.012, 0., sheet);
        float3 metal = key * (.215 + .07 * smoothstep(-.2, 1., k.y) + .03 * k.x) * (.95 + .10 * line_) + key * .28 * side;
        metal *= 1. - .55 * smoothstep(.09, 0., puck) * step(0., puck) * .8 - .45 * smoothstep(.75, .97, k.y); // тень шайбы и планки
        colour = lerp(colour, (metal * lerp(.5, 1.7, day) + amber * lit * .05 * smoothstep(.25, 0., k.y - LOW)) * SMOKED, solid);
    }
    solid = saturate(.5 - puck / pix);
    if (solid > 0.)
    {
        // Проточка по кругу: веер бликов от середины.
        float a = atan2(k.y, k.x), rr = length(k), fine = vnoise(float2(rr * 330., a * 1.5)), edge = smoothstep(-.016, -.004, puck);
        float fan = pow(abs(cos(a - 1.02)), 60.) + .30 * pow(abs(cos(a - 1.10)), 8.) + .22 * pow(abs(cos(a - 2.6)), 14.);
        float3 metal = key * (.30 + .75 * fan) * (.90 + .20 * fine) + amber * lit * .22 * pow(saturate(-sin(a)), 3.) * smoothstep(.2, PUCK, rr);
        metal += key * edge * .55 * saturate(dot(k / rr, float2(-.5, .86))); metal *= 1. - .4 * smoothstep(.02, .0, rr);
        colour = lerp(colour, metal * lerp(.5, 1.7, day) * SMOKED, solid);
    }

    // Чёрная планка: красные точки над занятыми гнёздами и дисплей, он едет вместе с кареткой.
    float2 b = on(q, BAR.z + BAR_H.z) - BAR.xy;
    if (abs(b.y) < BAR_H.y && abs(b.x) < BAR_H.x)
    {
        float3 red = float3(1., .045, .02); float px = LENS * (EYE.z - BAR.z - BAR_H.z) / FINE;
        float near_ = clamp(round((b.x - CD_0) / CD_STEP), 0., 5.); float2 o = b - float2(CD_0 + near_ * CD_STEP, .115);
        if (near_ < uDiscs.w - .5) colour += red * (1.3 * smoothstep(.013 + px, .013 - px, length(o)) + .10 * exp(-length(o) * 26.));
        if (uShow.z >= 0.)
        {
            const float D = .0165; float2 t = float2(b.x - (CD_0 + uShow.x * CD_STEP) + .55, .045 - b.y) / D; int s = int(uShow.z), m = min(s / 60, 99); s %= 60;
            int text[9] = { 11, 12, -1, int(uDiscs.x) + 1, -1, m > 9 ? m / 10 : -1, m % 10, s / 10, s % 10 };
            float g = 0.; int c = int(floor(t.x / 6.3)); bool after = t.x > 47.5; if (after) t.x -= 3.4;
            c = int(floor(t.x / 6.3)); if (c >= 0 && c < 9 && after == (c > 6)) g = dots(float2(t.x - c * 6.3, t.y), text[c]);
            float2 u = float2(b.x - (CD_0 + uShow.x * CD_STEP) + .55, .045 - b.y) / D - float2(6.3 * 7. - 1.2, 0); g = max(g, dots(u, 10));
            colour += red * 1.5 * g; colour += red * .035 * exp(-max(0., slab(t - float2(29., 3.5), float2(29., 3.5), 1.)) * .22);
        }
    }

    // Стекло: косые блики.
    float2 z = on(q, GLASS_Z); float pane = step(slab(z, GLASS_H, .004), 0.) * step(z.y, BAR.y - BAR_H.y), slope = z.x + z.y * .75;
    colour += pane * key * (.020 * smoothstep(-3.6, -3.2, slope) * smoothstep(-.9, -1.3, slope) + .012 * smoothstep(-.6, -.45, slope) * smoothstep(.1, -.1, slope));

    float2 edge2 = float2(q.x / max(uView.w, .6), q.y * 2.); colour *= 1. - .26 * dot(edge2, edge2) * .5;
    return float4(grain(film(colour * 1.35)), 1.);
}
