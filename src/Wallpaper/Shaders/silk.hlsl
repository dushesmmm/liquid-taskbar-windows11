// Шёлк: семь больших полотен веером из одного корня. Высота каждого - гладкая функция, свет - по настоящей нормали.
#include "common.hlsl"

static const int N=7;
// угол, длина, ширина, тон; от ближнего к дальнему
static const float4 PET[7]={float4(-.12,.86,.30,.44),float4(.30,.92,.33,.56),float4(.74,.84,.33,.40),float4(1.20,.78,.33,.54),
  float4(1.72,.74,.33,.36),float4(2.25,.72,.34,.48),float4(2.80,.74,.34,.32)};
float2 warp(float2 p,float s){ // плавный изгиб ткани
  float t=uTime*.07;
  p+=.050*float2(sin(p.y*3.1+t+s),sin(p.x*2.7-t*.8+s*1.7));
  p+=.014*float2(sin(p.y*6.3-t*1.1+s*2.3),sin(p.x*5.7+t*.9+s*.6));
  return p;}
// x - глубина от края (внутри > 0), yz - место на лепестке
float3 leaf(float2 p,int i){
  float4 k=PET[i];float f=float(i),s=f*1.3+uSeed*2.4,t=uTime*.05;
  float a=k.x+.07*sin(t+s)+.06*sin(uSeed*3.1+f),l=k.y*(1.+.035*sin(t*.8+s*1.3)+.005*uBass*exp(-f*.3));
  float2 c=float2(cos(a),sin(a)),q=warp(p,s)-float2(-.24,-.56)-c*l*.86;
  q=float2(dot(q,c),dot(q,float2(-c.y,c.x)));q.y+=(.42+.12*sin(s))*q.x*q.x/l-.10;  // общий завиток в одну сторону
  float2 e=q/float2(l,k.z);
  return float3((1.-dot(e,e))*.5*k.z,e);}
float height(float3 m,int i){
  float x=max(m.x,-.02),s=float(i)*2.1+uSeed*1.3,t=uTime*.06;
  float h=.060*(1.-exp(-x/.034))-.36*x;                       // валик по краю и чаша внутрь
  float w=smoothstep(0.,.15,x),v=m.z*(1.2-.3*m.y);
  h+=w*.024*sin(v*3.4+m.y*1.3+s+t);                           // большие складки от корня к краю
  h+=w*.0035*sin(v*8.5-m.y*2.2+s*1.7-t*1.3+1.2*sin(m.y*2.+s))*(.6+.6*uMid);
  return h;}
float3 scene(float2 p){
  float px=1.1/uRes.y;const float E=.0025;
  float3 L=normalize(float3(-.50,.62,.60)),HV=normalize(L+float3(0,0,1));
  float3 col=((float3)(0));float left=1.,sh=1.;
  float calm=exp(-dot(p*float2(2.6,4.2),p*float2(2.6,4.2)));      // в середине без пересвета, там текст
  for(int i=0;i<N;i++){
    float3 m=leaf(p,i),mx=leaf(p+float2(E,0),i),my=leaf(p+float2(0,E),i);
    float g=max(length(float2(mx.x,my.x)-m.x)/E,.2),cov=smoothstep(-px,px,m.x/g);
    if(cov>0.&&left>.004){
      float2 gr=float2(height(mx,i),height(my,i))-height(m,i);
      float3 n=normalize(float3(-gr/E,1.));
      float d=dot(n,L),dif=smoothstep(-.35,1.,d),x=m.x;
      float tone=PET[i].w+.20*m.y;
      float lit=dif*lerp(1.,sh,.9)*(1.-.30*calm);
      float deep=smoothstep(-.75,.35,m.y);                    // к корню ткань уходит в тень
      float3 c=pal((.05+tone*.44+lit*(.20+.52*tone))*lerp(.55,1.,deep)*lerp(.45,1.,smoothstep(0.,.55,lit)))*(.42+.80*lit)*lerp(.60,1.,deep);
      c+=pal(.78)*pow(max(dot(n,HV),0.),18.)*sh*deep*(.13+.12*uHigh)*(1.-.7*calm);
      c+=pal(.70)*pow(1.-n.z,1.6)*max(d+.1,0.)*sh*(.36+.16*uBass);        // шёлковый отлив на скатах
      c+=pal(.88)*exp(-x/.0035)*.42*smoothstep(.25,.9,d)*deep*(1.-.5*calm);
      col+=left*cov*c;left*=1.-cov;
    }
    float o=-leaf(p+float2(.026,-.036),i).x/g;                  // тень на тех, кто дальше
    sh*=1.-.72*exp(-max(o,0.)/.075);
  }
  float r=length(p-float2(-.15,.5));
  col+=left*pal(.34*exp(-r*r*1.6)+.03)*lerp(.5,1.,sh);
  col=col/(1.+.10*col*col);                                   // мягкий верх вместо обрезки
  return col+dither();}

float4 main(float4 at : SV_Position) : SV_Target
{
    gPixel = at.xy;
    float2 p = float2(at.x - .5 * uRes.x, .5 * uRes.y - at.y) / uRes.y; // от середины экрана, вверх плюс, высота экрана 1
    return float4(saturate(scene(p)), 1.);
}
