// Матовое стекло.
#include "glass.hlsl"

float3 fog(float2 q,float b){
  float l=log2(max(1.,b*uUnit*.34));float3 s=((float3)(0));float z=0.;
  for(int i=0;i<16;i++){float x=(float(i)+.5)/16.,a=float(i)*2.39996+.4,g=exp(-1.6*x);s+=g*tap(q+b*sqrt(x)*float2(cos(a),sin(a)),l);z+=g;}
  return s/z;}
float3 glass(float2 q,float2 h,float r){
  float4 f=shape(q,h,r);float d=f.x,px=1./uUnit;float2 n=f.yz;
  float3 o=((float3)(0));
  if(d>-px){
    o=bg(q);if(d>64.)return o;
    o=under(o,.55*shade(q,h,r,float2(0,-12),46.)+.3*shade(q,h,r,float2(0,-2),9.));
    if(d>px)return o;}
  float t=max(-d,0.),b=min(min(f.w*.95,h.y*.6),42.);
  float s=bend(t,b,b*.85,36.,3.),l=squeeze(s,bend(t+px,b,b*.85,36.,3.));
  float m=smoothstep(0.,b*.32,t);
  float3 c=((float3)(0));
  if(m<1.){float ca=.07*smoothstep(0.,14.,s);l=max(l,1.8+uUnit);
    c=float3(tap(q-n*s*(1.-ca),l).r,tap(q-n*s,l).g,tap(q-n*s*(1.+ca),l).b);}
  if(m>0.)c=lerp(c,fog(q-n*s,lerp(10.,44.,m)),m);
  c=calm(sat(c,1.28),.86,.47)+.055;
  float2 k=litSide(q,h,n);float w=max(1.1,.75*px);
  c*=1.-.16*exp(-t/7.)*(1.-.6*k.x);
  float3 e=lerp(tap(q+n*26.,4.),((float3)(1)),.62);
  c+=e*(k.x*.80+k.y*.50+.17)*lineAt(t,w,w);
  c+=e*(k.x*.12+k.y*.16+.03)*exp(-t/10.);
  return lerp(o,c,clamp(.5-d*uUnit,0.,1.));}

float4 main(float4 pos : SV_Position) : SV_Target
{
    gPixel = pos.xy;
    float2 q = float2(pos.x - uPlate.x, uPlate.y - pos.y) / uUnit;
    return float4(saturate(glass(q, uPlate.zw, uRound) + dither()), 1.);
}
