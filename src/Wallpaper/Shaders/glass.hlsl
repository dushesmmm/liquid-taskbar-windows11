// Общее для трёх стёкол: форма плашки, преломление, блики. q - точка от середины плашки, вверх плюс, h - её половины, r - скругление.
#include "common.hlsl"
Texture2D uScene : register(t0);
SamplerState uLinear : register(s0);

float2 at(float2 q) { return clamp((uPlate.xy + float2(q.x, -q.y) * uUnit) / uRes, .001, .999); }
float3 bg(float2 q) { return uScene.SampleLevel(uLinear, at(q), 0.).rgb; }
float box(float2 q, float2 h, float r) { float2 d = abs(q) - h + r; return length(max(d, 0.)) + min(max(d.x, d.y), 0.) - r; }
// Форма: углы как у Apple (дуга плавно входит в прямую). Возврат: x - расстояние до края в точках, yz - нормаль наружу, w - предел ширины фаски.
float4 shape(float2 q,float2 h,float r){
  float R=min(r*1.5,min(h.x,h.y)),p=.6931/-log(1.-.2929*min(r/R,1.));
  float2 a=abs(q)-h+R,s=float2(q.x<0.?-1.:1.,q.y<0.?-1.:1.);float m=max(a.x,a.y);
  if(m<=0.)return float4(m-R,a.x>a.y?float2(s.x,0):float2(0,s.y),R);
  float2 w=max(a,0.)/m,e=pow(w,((float2)(p-1.)));float k=dot(e,w);
  float2 g=e/pow(k,1.-1./p);float l=length(g);
  return float4((m*pow(k,1./p)-R)/l,s*g/l,R);}
// Сдвиг луча на глубине t от края: фаска шириной b и высотой H на пластине толщиной z, закон Снелла. e - полнота фаски (2 - круг, 4 - сквиркл).
float bend(float t,float b,float H,float z,float e){
  float u=1.-clamp(t/b,0.,1.),k=max(1.-pow(u,e),.002),y=pow(k,1./e),s=H/b*pow(u,e-1.)*y/k;
  float si=s/sqrt(1.+s*s)/1.5,tr=si/sqrt(1.-si*si);
  return (H*y+z)*(s-tr)/(1.+s*tr);}
float3 tap(float2 q,float l){return uScene.SampleLevel(uLinear,at(q),l).rgb;}
// Уровень мипа там, где стекло сжимает картинку: без него край мерцает.
float squeeze(float a,float b){return clamp(log2(max(1.,abs(a-b)*uUnit*.8)),0.,4.);}
float luma(float3 c){return dot(c,float3(.2126,.7152,.0722));}
float3 sat(float3 c,float k){return max(lerp(((float3)(luma(c))),c,k),0.);}
// Света прижаты ровной кривой, чтобы белый текст читался на любом фоне. Цветное при этом густеет, а не сереет.
float3 calm(float3 c,float lo,float hi){
  float3 g=c/max(max(c.r,max(c.g,c.b)),.01);
  return c*lerp(((float3)(lo)),hi*lerp(((float3)(1)),g,.5),smoothstep(.3,1.,luma(c)));}
float lineAt(float t,float c,float w){float x=(t-c)/w;return exp(-x*x);}
static const float2 SUN=float2(-.5523,.8337);
// x - сторона к свету, y - сторона отсвета. Точка на плашке подмешана, чтобы блик менялся вдоль прямого края.
float2 litSide(float2 q,float2 h,float2 n){float a=dot(normalize(n+.75*q/h),SUN);return float2(smoothstep(.15,1.,a),smoothstep(.3,1.,-a));}
float shade(float2 q,float2 h,float r,float2 o,float w){return 1.-smoothstep(-.35*w,w,box(q-o,h,r));}
float3 under(float3 c,float a){return c*lerp(((float3)(1)),.25+.6*c,a);}
