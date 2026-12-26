// Чистое стекло.
#include "glass.hlsl"

float3 glass(float2 q,float2 h,float r){
  float4 f=shape(q,h,r);float d=f.x,px=1./uUnit;float2 n=f.yz;
  float3 o=((float3)(0));
  if(d>-px){
    o=bg(q);if(d>64.)return o;
    o=under(o,.55*shade(q,h,r,float2(0,-12),46.)+.3*shade(q,h,r,float2(0,-2),9.));
    if(d>px)return o;}
  float t=max(-d,0.),b=min(min(f.w*.95,h.y*.6),46.);
  float s=bend(t,b,b*.85,40.,3.),l=squeeze(s,bend(t+px,b,b*.85,40.,3.));
  float ca=.075*smoothstep(0.,14.,s);
  float3 c=float3(tap(q-n*s*(1.-ca),l).r,tap(q-n*s,l).g,tap(q-n*s*(1.+ca),l).b);
  c=calm(sat(c,1.08),.9,.5);
  float2 k=litSide(q,h,n);float w=max(1.1,.75*px);
  c*=1.-.26*exp(-t/7.)*(1.-.6*k.x);
  float3 e=lerp(tap(q+n*26.,4.),((float3)(1)),.62);
  c+=e*(k.x*.85+k.y*.55+.13)*lineAt(t,w,w);
  c+=e*(k.x*.10+k.y*.16)*exp(-t/9.);
  c+=e*(k.y*.13+k.x*.05)*lineAt(t,b*.26,b*.10);
  return lerp(o,c,clamp(.5-d*uUnit,0.,1.));}

float4 main(float4 pos : SV_Position) : SV_Target
{
    gPixel = pos.xy;
    float2 q = float2(pos.x - uPlate.x, uPlate.y - pos.y) / uUnit;
    return float4(saturate(glass(q, uPlate.zw, uRound) + dither()), 1.);
}
