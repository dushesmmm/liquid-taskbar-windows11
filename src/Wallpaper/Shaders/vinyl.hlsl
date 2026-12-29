// «Винил»: комната запечена, живые тут обложка, этикетка, блики пластинки, тонармы и свет.
#include "common.hlsl"
#include "deck.hlsli"
#define LAMP float3(.80, .74, .70) // ночью одна настольная лампа
#define THINGS float3(.80, .565, .80) // справа за вертушкой стопка: если она в кадре, там остаётся пустой стол
#include "rooms.hlsli"

float2 on(float2 q, float z) { return q * LENS * (EYE.z - z); }               // точка картины на высоте z

// Тонармы запечены в одном месте, тут картинка ездит вместе с иглой.
Texture2D<float4> uArm : register(t8);
Texture2D<float4> uArmDay : register(t9);
Texture2D<float4> uArmMask : register(t10);
Texture2D<float4> uShade : register(t11);
Texture2D<float4> uShadeDay : register(t12);
Texture2D<float4> uBare : register(t13);     // без пластинки и обложки, пока их меняют
Texture2D<float4> uBareDay : register(t14);
Texture2D<float4> uBareGlow : register(t17);

float span(float a, float b) { float x = saturate((uShow.y - a) / (b - a)); return x * x * x * (x * (x * 6. - 15.) + 10.); }
float3 print_(float2 c, float slice) { return linear_(uArt.SampleLevel(uSmooth, float3(c, slice), clamp(log2(512. / (FINE * 2. * COVER_H / (EYE.z * LENS))), 0., 6.)).rgb); }
float2 turn_(float2 p, float a) { float c = cos(a), s = sin(a); return float2(p.x * c + p.y * s, -p.x * s + p.y * c); }
float square_(float2 p, float h) { float2 d = abs(p) - h; return length(max(d, 0.)) + min(max(d.x, d.y), 0.); }
// Конверт в любом месте: свет берём с запечённого, он там же, где лежал бы на столе. side - насколько уже лежит в стопке, grow - во сколько раз больше.
void shade_(inout float3 colour, float2 q, float3 at, float a, float lift, float grow)
{
    float2 sh = turn_(on(q, max(.02, at.z - lift)) - at.xy - float2(1.25, -.85) * (lift + .02), a);
    colour *= 1. - .62 * smoothstep(.05 + lift * .55, -.03 - lift * .25, square_(sh, COVER_H * grow));
}
void sleeve(inout float3 colour, float2 q, float3 at, float a, float slice, float side, float grow)
{
    float2 p = turn_(on(q, at.z) - at.xy, a) / grow; float pix = LENS * (EYE.z - at.z) / FINE / grow, in_ = saturate(.5 - square_(p, COVER_H) / pix); if (in_ <= 0.) return;
    float2 c = p / (2. * COVER_H); c = float2(c.x + .5, .5 - c.y); p = clamp(p, -COVER_H + .02, COVER_H - .02);
    float3 light = lerp(room(seen(float3(COVER.xy + p, COVER.z))), room(seen(float3(STACK.xy + float2(p.x * STACK_X.x - p.y * STACK_X.y, p.x * STACK_X.y + p.y * STACK_X.x), STACK.z))), side);
    light *= lerp(1., 1.9, side * (1. - uDeck.w)); // ночью в том углу темно, обложек было не разглядеть
    float3 now = light * (print_(c, slice) / PRINT + .035); now *= 1. + .35 * smoothstep(pix * 2.2, 0., -square_(p, COVER_H - .02)) * step(p.x, p.y);
    // Открытый край справа: видна щель, пока конверт поднят.
    now *= 1. - .7 * smoothstep(.022, .006, COVER_H - p.x - .018) * saturate((grow - 1.) * 4.);
    colour = lerp(colour, now, in_);
}
static float pileTurn(float s) { return .14 + .19 * sin(s * 2.4 + .6); }
static float2 pilePlace(float s) { return STACK.xy + .17 * float2(sin(s * 4.1 + 1.), cos(s * 3.3)); }
float3 label_(float2 v, float r, float slice)
{
    float cs = cos(uDeck.x), sn = sin(uDeck.x); float2 l = float2(v.x * cs - v.y * sn, v.x * sn + v.y * cs) / (2. * LABEL_R) * .98; l = float2(l.x + .5, .5 - l.y);
    float3 c = linear_(uArt.SampleLevel(uSmooth, float3(l, slice), clamp(log2(512. / (FINE * 2. * LABEL_R / (EYE.z * LENS))), 0., 6.)).rgb);
    return c * (1. - .5 * smoothstep(.010, .0, abs(r - LABEL_R * .94)) - .75 * smoothstep(.075, .06, r));
}
// Винил. Канавки мельче пикселя, видно только их блик: стенки смотрят вдоль радиуса, поэтому лампа отражается
// там, где половинный вектор лежит в плоскости радиуса. Отсюда два узких луча через весь диск.
float sheen(float2 v, float2 n, float3 lamp, float sway, float width)
{
    float3 h = normalize(normalize(lamp - float3(v, 0.)) + float3(0., 0., 1.));
    float off = dot(h.xy, float2(-n.y, n.x)) + sway;
    return exp(-off * off / (2. * width * width));
}
float3 wax(float2 v, float r)
{
    float2 n = v / max(r, .001); float day = uDeck.w, turn = atan2(v.y, v.x) + uDeck.x, pix = LENS * (EYE.z - DISC.z) / FINE;
    // Песни на стороне: у каждой своя плотность канавок, между ними гладкая полоска.
    static const float GAP[6] = { .985, 1.13, 1.255, 1.40, 1.52, 1.645 };
    float gap = 0., band = 0.; [unroll] for (int i = 0; i < 6; i++) { gap = max(gap, smoothstep(.007 + pix, .0, abs(r - GAP[i]))); band += step(GAP[i], r); }
    float smooth_ = max(smoothstep(.845, .825, r), smoothstep(1.735, 1.75, r)); // у этикетки и по краю канавок нет
    float dense = .82 + .30 * frac(sin(band * 12.99 + 4.) * 43758.5);
    float fine = vnoise(float2(r * 150., band)) * .6 + vnoise(float2(r * 47., band + 9.)) * .4;
    // Диск чуть ведёт, и лучи на ходу покачиваются.
    float sway = .010 * sin(turn) + .006 * sin(turn * 2. + 1.3) + .010 * (vnoise(float2(r * 30., 3.)) - .5);
    float3 lamp = float3(-3.1, 4.4, 5.2), window = float3(-1.2, 6.5, 4.);
    float tight = lerp(.030, .012, max(smooth_, gap));
    float ray_ = sheen(v, n, lamp, sway, tight) * .62 + sheen(v, n, lamp, sway, .085) * .17 + sheen(v, n, lamp, 0., .26) * .022;
    float sky = sheen(v, n, window, sway, tight * 2.4) * .50 + sheen(v, n, window, 0., .22) * .07;
    float grooves = lerp(dense * (.70 + .60 * fine), .55, smooth_) * lerp(1., 1.5, gap);
    float far = .55 + .45 * smoothstep(1.9, -1.9, dot(v, normalize(float2(1., -1.4)))); // дальняя от лампы половина тусклее
    float3 c = float3(1., .86, .70) * lerp(LAMP, .55, day) * ray_ * grooves * far * .40;
    c += float3(.92, .97, 1.) * sky * grooves * day * .26;
    // Канавки раскладывают свет, как решётка, но еле-еле.
    float3 hue = .5 + .5 * cos(6.2832 * (r * 1.7 + dot(n, float2(.8, .3)) + float3(0., .33, .67)));
    c *= lerp(1., .72 + .56 * hue, .16);
    c += float3(.0045, .0044, .0045) * lerp(1., 2.2, day) + tint() * uShow.w * .0035 * (1. + 1.2 * uBass) * smoothstep(1.2, 1.78, r);
    // Кромка скруглена и ловит лампу, у этикетки ступенька.
    float rim = smoothstep(DISC_R - .030, DISC_R - .012, r) * smoothstep(DISC_R + .004, DISC_R - .008, r), toward = saturate(dot(n, normalize(float2(-1., 1.4))) * .5 + .5);
    c += rim * (.012 + .13 * pow(toward, 5.)) * lerp(LAMP, 1.1, day);
    c *= 1. - .55 * smoothstep(.016, .0, abs(r - LABEL_R - .012));
    return c;
}
// Пластинка в дороге. lift - высота над тем, что под ней, mouth - где край конверта: у него темнее, дальше она внутри.
void record(inout float3 colour, float2 q, float3 at, float lift, float slice, float mouth)
{
    float2 p = on(q, at.z), v = p - at.xy; float r = length(v), pix = LENS * (EYE.z - at.z) / FINE;
    float2 sh = v - float2(.9, -.6) * (.10 + lift); colour *= 1. - .55 * smoothstep(DISC_R + .08 + lift * .3, DISC_R - .10 - lift * .1, length(sh)) * step(mouth, p.x);
    float in_ = saturate(.5 + (DISC_R - r) / pix) * step(mouth, p.x); if (in_ <= 0.) return;
    float3 c = r < LABEL_R ? room(seen(float3(DISC.xy + v, DISC.z))) * label_(v, r, slice) / PRINT : wax(v, r);
    colour = lerp(colour, c * lerp(.25, 1., smoothstep(0., .30, p.x - mouth)), in_);
}
// Конверт меньше настоящего, иначе не влез бы на стол. Пока его держат в руках, он в полный размер: пластинка входит в него целиком.
static const float3 HAND = float3(-3.86, 1.16, 1.);
static const float GROW = 1.375, MOUTH = HAND.x + COVER_H * GROW - .03;

float4 main(float4 at : SV_Position) : SV_Target
{
    gPixel = at.xy;
    float2 q = spot(at.xy);
    if (uSide.x != 0.) { float2 far = rimBeside(q); return float4(grain(film(beside(q) * (1. - .15 * dot(far, far)) * 1.5)), 1.); }
    float3 light = room(q), mask = uMask.SampleLevel(uSmooth, page(q), 0).rgb;

    float2 v = on(q, DISC.z) - DISC.xy; float r = length(v), a = atan2(v.y, v.x);
    float busy = step(uShow.y, .999), old = uDiscs.y, now = uDiscs.x;
    float3 colour = light;
    float2 c = (on(q, COVER.z) - COVER.xy) / (2. * COVER_H); c = float2(c.x + .5, .5 - c.y);
    colour *= lerp(1., print_(c, now) / PRINT + .035, mask.r) * lerp(1., label_(v, r, now) / PRINT, mask.g);
    if (busy > 0.)
    {
        // Смена: пустой стол, на нём всё едет само. В начале и в конце сливается с запечённым.
        float day_ = uDeck.w; float2 at_ = page(q);
        float3 bare = far_(q) >= 1. ? light : unpack(uBare.SampleLevel(uSmooth, at_, 0).rgb) * lerp(LAMP, .9, day_) + unpack(uBareDay.SampleLevel(uSmooth, at_, 0).rgb) * 1.7 * day_ + unpack(uGlow.SampleLevel(uSmooth, at_, 0).rgb) * tint() * uShow.w * (1. + .35 * uBass) * lerp(1.5, .8, day_);
        bare = lerp(bare, light, far_(q));
        colour = lerp(colour, bare, smoothstep(1., .95, uShow.y));
    }
    // Стопка сыгранных, снизу вверх.
    // На запечённом столе она лежит всегда, поэтому сам стол тут берём с картинки без неё.
    float2 at_ = page(q); float day_ = uDeck.w;
    float3 bare = far_(q) >= 1. ? light : unpack(uBare.SampleLevel(uSmooth, at_, 0).rgb) * lerp(LAMP, .9, day_) + unpack(uBareDay.SampleLevel(uSmooth, at_, 0).rgb) * 1.7 * day_ + unpack(uBareGlow.SampleLevel(uSmooth, at_, 0).rgb) * tint() * uShow.w * lerp(1.5, 1., day_) * (1. + .35 * uBass) * lerp(1.5, .8, day_);
    // Смена: пустой стол, на нём всё едет само. В начале и в конце сливается с запечённым.
    bare = lerp(bare, light, far_(q));
    colour = lerp(colour, bare, max(smoothstep(3.98, 4.20, on(q, 0.).x), busy * smoothstep(1., .97, uShow.y)));
    float landed = span(.37, .54), count = dot(step(0., uPile), 1.), fresh = busy * step(landed, .9999) * (uPile.x == old && old != now);
    [unroll] for (int i = 3; i >= 0; i--) if (uPile[i] >= 0. && (i > 0 || fresh == 0.))
    {
        float3 lie = float3(pilePlace(uPile[i]), .05 * (count - i));
        shade_(colour, q, lie, pileTurn(uPile[i]), .04, 1.); sleeve(colour, q, lie, pileTurn(uPile[i]), uPile[i], 1., 1.);
    }
    if (busy > 0.)
    {
        float u = uShow.y;
        if (old != now && u < .54)
        {
            // Прежний конверт берут в руки, пластинка снимается с диска и въезжает в него, конверт летит в стопку.
            float up = span(.10, .21), high = span(.07, .16), y = span(.10, .235), x = span(.215, .36);
            float3 p = lerp(COVER, HAND, up); float grow = lerp(1., GROW, up);
            if (landed <= 0.) shade_(colour, q, p, 0., .02 + .88 * up, grow);
            if (u < .365) record(colour, q, float3(lerp(DISC.x, HAND.x, x), lerp(DISC.y, HAND.y, y), DISC.z + .20 * high * (1. - x)), .20 * high + .6 * x, old, x > 0. ? MOUTH : -100.);
            if (landed <= 0.) sleeve(colour, q, p, 0., old, 0., grow);
        }
        if (u > .46)
        {
            // Новый приезжает слева уже в руках, пластинка выезжает из него и ложится на диск, конверт опускается на стол.
            float come = span(.46, .60), x = span(.60, .745), y = span(.725, .86), low = span(.83, .90), down = span(.75, .89);
            float3 p = lerp(HAND - float3(max(5.2, 6.4 * (uView.w - uView.x) - 1.9) * (1. - come), 0, 0), COVER, down); float grow = lerp(GROW, 1., down), a = -.07 * (1. - come);
            shade_(colour, q, p, a, lerp(.9, .02, down), grow);
            if (u > .60) record(colour, q, float3(lerp(HAND.x, DISC.x, x), lerp(HAND.y, DISC.y, y), DISC.z + .20 * x * (1. - low)), .20 * (1. - low) + .6 * (1. - x), now, x < 1. ? MOUTH : -100.);
            sleeve(colour, q, p, a, now, 0., grow);
        }
        light = colour;
    }

    float disc = smoothstep(DISC_R + .004, DISC_R - .006, r) * smoothstep(LABEL_R - .004, LABEL_R + .006, r);
    if (disc > 0. && busy == 0.) colour = lerp(colour, wax(v, r), disc);

    // Тонармы: тень едет по пластинке, при подъёме отходит дальше от света. Сами они выше, поэтому сдвиг чуть другой.
    float day = uDeck.w, move = uDeck.y - ARM_AT; float2 ground = on(q, DISC.z);
    float rise = uDeck.z * .10 * saturate((DISC.y + ARM_Y - ground.y) / ARM_Y);
    float2 from = seen(float3(ground - float2(move, 0) - float2(1.7, -1.1) * rise, DISC.z));
    float dark = lerp(uShade.SampleLevel(uSmooth, page(from), 0).r, uShadeDay.SampleLevel(uSmooth, page(from), 0).r, day * .7);
    float inside = all(abs(on(q, TOP) - DECK) < DECK_H);
    colour *= lerp(1., .12 + .88 * dark, inside);
    float2 body = page(seen(float3(on(q, ARM_Z) - float2(move, 0), ARM_Z)));
    colour = colour * (1. - uArmMask.SampleLevel(uSmooth, body, 0).r) + unpack(uArm.SampleLevel(uSmooth, body, 0).rgb) * lerp(LAMP, .9, day) + unpack(uArmDay.SampleLevel(uSmooth, body, 0).rgb) * 1.7 * day;

    // В стопку конверт летит над тонармами, поэтому рисуем его после них.
    if (busy > 0. && old != now && landed > 0. && uShow.y < .54)
    {
        float arc = sin(landed * 3.1416), a_ = pileTurn(old) * landed, grow = lerp(GROW, 1., landed);
        float3 p = lerp(HAND, float3(pilePlace(old), .05 * count), landed) + float3(0, .35, .9) * arc;
        shade_(colour, q, p, a_, lerp(.9, .04, landed) + .5 * arc, grow); sleeve(colour, q, p, a_, old, landed, grow);
    }

    float2 edge = rimAt(q); colour *= 1. - .30 * dot(edge, edge) * .5;
    return float4(grain(film(colour * 1.5)), 1.);
}
