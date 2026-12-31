// Волны: полосы цвета с чёрными линиями между ними. Линии - уровни одной гладкой высоты, поэтому не пересекаются, а на крутых местах сами сходятся и тончают.
#include "common.hlsl"

static const float N=13.;                                      // полос на высоту экрана
// Высота: y и сдвиг от трёх волн. По y сдвиг растёт медленнее самого y, иначе линии замкнулись бы в кольца.
float level(float2 p){
  float t=uTime*.16,s=uSeed*2.399;
  // Фазы гуляют суммой несоразмерных синусов: движение не повторяется и иногда идёт назад.
  float a=1.9*sin(t*.61+s)+1.1*sin(t*1.07+s*1.7)-t*.55,b=1.6*sin(t*.47+s*.6)+1.2*sin(t*.83+s*2.3)+t*.4;
  float n=vnoise(p*float2(1.5,1.1)+float2(s+t*.21,t*.17))-.5,m=vnoise(p*float2(2.3,1.3)+float2(-t*.24,s+t*.13))-.5;
  float big=(.092+.05*n)*(1.+.22*uBass);
  float w=big*sin(p.x*9.2-p.y*2.6+a+2.6*m);
  w+=.046*(1.+.25*uMid)*sin(p.x*4.3+p.y*3.4+b);
  w+=.020*sin(p.x*16.5-p.y*4.+b*1.3-a);
  return (p.y+.34*p.x+w+.15*n)*N;}                             // .34 - общий наклон сверху слева вниз направо
float3 scene(float2 p){
  const float e=.0015;float t=uTime*.16;
  float h=level(p);
  float2 g=float2(level(p+float2(e,0))-h,level(p+float2(0,e))-h)/e;
  float slope=max(length(g),1.),px=slope/FINE;                 // сколько высоты в одной точке экрана
  float id=floor(h),u=h-id,d=min(u,1.-u);                      // u - место поперёк полосы, линия лежит на её краях
  float fat=.105+.050*(vnoise(float2(p.x*1.7+t*.3,floor(h+.5)*.7+uSeed))*2.-1.)+.022*uBass;
  float ink=saturate((fat-d)/px+.5);
  // Сияние: по каждой полосе бежит свой свет, соседние почти в ногу, вместе выходит занавес.
  float ray=vnoise(float2(p.x*2.1-t*1.3+id*.16,id*.23+t*.5+uSeed*3.)),far=vnoise(p*1.2+float2(t*.4,-t*.3+uSeed));
  float lit=smoothstep(.42,.88,ray*.65+far*.45);
  float calm=exp(-dot(p*float2(2.6,4.2),p*float2(2.6,4.2)));   // в середине без пересвета, там текст
  lit*=1.-.6*calm;
  float across=(u-.5)*2.;                                      // верх полосы чуть светлее низа
  float tone=.44+.045*across+.19*lit*(1.+.35*uMid)-.13*(1.-smoothstep(.15,.55,far));
  float3 c=pal(tone)*(.90+.14*lit+.05*across);
  float edge=exp(-max(d-fat,0.)/.055);
  c+=pal(.70)*edge*lit*(.10+.22*uHigh)*(1.-.6*calm);           // кромка у линии разгорается от верхних частот
  c*=1.-.20*smoothstep(.45,1.2,length(p*float2(.8,1.1)));
  float3 dark=uPal[0]*.10;
  return lerp(c,dark,ink)+dither();}

float4 main(float4 at : SV_Position) : SV_Target
{
    gPixel = at.xy;
    float2 p = spot(at.xy);
    return float4(saturate(scene(p)), 1.);
}
