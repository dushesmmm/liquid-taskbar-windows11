// Строка песни стеклом. Рисуется прямоугольником поверх готовых обоев. В картинке строки: R - буквы, G - когда спета точка, B - размытые буквы (высота стекла), A - широкое размытие.
cbuffer Line : register(b1)
{
    float4 uBox;      // левый верхний угол и размер на экране, пиксели
    float4 uHow;      // какая часть спета, видимость, пикселей в точке, размытие неактивной
    float4 uInk;      // цвет спетого и сила тени
    float4 uGrid;     // размер картинки строки, размер экрана
    float4 uLook;     // 1 - ровные буквы без стекла; насколько горит вся строка, меньше нуля - по времени из картинки; насколько неспетые буквы плотнее обычного
};
Texture2D uLine : register(t6);
Texture2D uBack : register(t7);
SamplerState uSmooth : register(s0);

float4 main(float4 at : SV_Position) : SV_Target
{
    float2 uv = (at.xy - uBox.xy) / uBox.zw, e = 1. / uGrid.xy;
    float4 t = uLine.Sample(uSmooth, uv);
    // Стекло выпуклое: наклон берём из размытых букв.
    float2 n = float2(uLine.Sample(uSmooth, uv + float2(e.x, 0)).b - uLine.Sample(uSmooth, uv - float2(e.x, 0)).b,
                      uLine.Sample(uSmooth, uv + float2(0, e.y)).b - uLine.Sample(uSmooth, uv - float2(0, e.y)).b) * 2.4;
    float sung = saturate((uHow.x - t.g) / .035 + .5) * step(.0001, uHow.x);
    if (uLook.y >= 0.) sung = uLook.y;
    if (uLook.x > .5)
    {
        // Подложки нет, поэтому на светлом фоне буквы держит тень: плотная у самого края и мягкая вокруг.
        float2 down = uv - float2(0, 1.2 * uHow.z) * e;
        float4 under = uLine.Sample(uSmooth, down);
        float ink = t.r * lerp(.62 + uLook.z, 1., sung), dark = max(under.a * 1.5 * uInk.w, under.b * .5);
        return float4(uInk.rgb * ink, ink + min(dark, .75) * (1. - ink)) * uHow.y;
    }
    float3 back = uBack.SampleLevel(uSmooth, (at.xy + n * 26. * uHow.z) / uGrid.zw, 0).rgb;
    float rim = dot(n, normalize(float2(.6, .8)));
    // Не спето: прозрачное стекло с гранями. Спето: молочное, светится.
    float3 clear_ = lerp(back, 1., .42 + uLook.z) + max(rim, 0.) * .95 - max(-rim, 0.) * .30;
    float3 full = uInk.rgb * (1. - .10 * max(-rim, 0.)) + max(rim, 0.) * .12;
    float3 c = lerp(clear_, full, sung);
    float shadow = saturate(uLine.Sample(uSmooth, uv - float2(0, 2.2 * uHow.z) * e).a * 1.7) * uInk.w;
    float3 glow = uInk.rgb * t.a * .16 * sung;
    float a = t.r; // буквы поверх тени, всё с умноженной альфой
    float4 o = float4(c * a + glow * (1. - a), a + shadow * (1. - a));
    return o * uHow.y;
}
