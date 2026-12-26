// Толстое стекло.
#include "glass.hlsl"

float3 glass(float2 q,float2 h,float r){
  float4 f=shape(q,h,r);float d=f.x,px=1./uUnit;float2 n=f.yz;
  float3 o=((float3)(0));
  if(d>-px){
    o=bg(q);if(d>96.)return o;
    float2 g=(q-float2(h.x*.12,-h.y-6.))/float2(h.x*.55,30.);float u=exp(-dot(g,g));
    float3 a=under(o,.72*shade(q,h,r,float2(4,-22),66.)+.35*shade(q,h,r,float2(0,-3),10.));
    o=a+(o*.95+.12)*u*.9*(1.1-luma(o));
    if(d>px)return o;}
  float t=max(-d,0.),b=min(min(f.w*.97,h.y*.8),70.);
  float s=bend(t,b,b,34.,2.3),l=squeeze(s,bend(t+px,b,b,34.,2.3));
  s*=1.-smoothstep(.3,.95,t/b);
  float2 v=q*.88;
  float ca=.09*smoothstep(0.,20.,s);
  float3 c=float3(tap(v-n*s*(1.-ca),l).r,tap(v-n*s,l).g,tap(v-n*s*(1.+ca),l).b);
  float x=clamp(t/b,0.,1.),i=1.-x;
  float3 m=tap(v-n*(b*1.5+t*2.2),2.5+uUnit);
  c=lerp(c,m,.5*smoothstep(.0,.12,x)*i*i*i);
  c=calm(sat(c,1.14),.92,.5);
  float2 k=litSide(q,h,n);float w=max(1.3,.75*px);
  c*=1.-.34*exp(-t/12.)*(1.-.7*k.x);
  float3 e=lerp(tap(q+n*34.,4.5),((float3)(1)),.6);
  c+=e*(k.x*.95+k.y*.65+.14)*lineAt(t,w,w);
  c+=e*k.x*.22*lineAt(t,b*.19,b*.11);
  c+=e*k.y*.30*lineAt(t,b*.24,b*.14);
  c+=e*(k.x*.10+k.y*.14)*exp(-t/16.);
  return lerp(o,c,clamp(.5-d*uUnit,0.,1.));}

float4 main(float4 pos : SV_Position) : SV_Target
{
    gPixel = pos.xy;
    float2 q = float2(pos.x - uPlate.x, uPlate.y - pos.y) / uUnit;
    return float4(saturate(glass(q, uPlate.zw, uRound) + dither()), 1.);
}
