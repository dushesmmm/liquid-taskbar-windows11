// Капли без raymarching: z*z = s*ln(сумма exp((r*r-d*d)/s)). Одинокая капля - точный шар, рядом стоящие плавно слипаются,
// а нормаль равна (p - взвешенный центр, z). Поэтому поле, высота и нормаль стоят один проход по восьми каплям.
#include "common.hlsl"

float rnd(float i){return hash(float2(i*7.13+1.7,fmod(uSeed,977.)*3.71+.3));}
// Капля i: xy - центр, z - радиус, w - место в палитре
float4 drop(int i){
  float f=float(i),a=rnd(f),b=rnd(f+20.),T=uTime;
  if(i<6){
    float an=f*1.0472+rnd(50.)*6.283+T*.021+.34*sin(T*(.055+.03*a)+b*6.283);
    float k=1.+.13*sin(T*(.047+.03*b)+a*6.283);
    float r=i==0?.235:i==1?.135:i==2?.2:i==3?.165:i==4?.215:.115;
    return float4(float2(.62*cos(an),.345*sin(an))*k,r*(1.+.022*uBass+.02*sin(T*.13+f*2.)),.38+.34*frac(f*.382+a*.25));
  }
  float an=(f-6.)*2.7+rnd(51.)*6.283-T*.034;
  return float4(float2(.66*cos(an),.37*sin(an))*(1.+.16*sin(T*.06+b*6.283)),(i==6?.058:.04)*(1.+.05*uBass),.62);
}
// Дальние капли не в фокусе
float3 room(float2 p){
  float2 q=p-float2(-.42,.34);
  float3 c=lerp(pal(.36),pal(.13),smoothstep(0.,1.25,length(q*float2(.8,1.))));
  c=lerp(c,pal(.44),.5*exp(-2.6*dot(p-float2(.75,-.5),p-float2(.75,-.5))));
  for(int i=0;i<3;i++){
    float f=float(i),r=.15+.05*f,a=f*2.1+rnd(70.)*6.283+uTime*.013;
    float2 d=p-float2(.74*cos(a),.36*sin(a)+.03*sin(uTime*.05+f));
    float m=smoothstep(r+.05,r-.05,length(d));
    float3 g=lerp(pal(.2),pal(.55),smoothstep(-r,r,dot(d,float2(-.6,.8))));
    c=lerp(c,g,m*.5);
  }
  return c;
}
float softbox(float3 r,float3 a,float2 h,float e){
  float z=dot(r,a);if(z<.05)return 0.;
  float3 u=normalize(cross(float3(0,1,0),a)),v=cross(a,u);
  float2 d=abs(float2(dot(r,u),dot(r,v))/z)-h+.22;
  return smoothstep(e,-e,length(max(d,0.))+min(max(d.x,d.y),0.)-.22);
}
float3 scene(float2 p){
  const float S=.016;
  float w=0.,sh=0.,hw=0.,hue=0.,V=0.;float2 C=((float2)(0));
  float2 ps=p-float2(.04,-.075);
  for(int i=0;i<8;i++){
    float4 b=drop(i);float2 d=p-b.xy,e=ps-b.xy;
    float h=b.z*b.z-dot(d,d),g=exp(h/S);w+=g;C+=g*b.xy;V+=g*dot(b.xy,b.xy);
    g=exp(h/.055);hw+=g;hue+=g*b.w; // цвет перетекает шире, чем форма
    sh+=exp((b.z*b.z-dot(e,e))/.036);
  }
  C/=w;hue/=hw;
  V=max(0.,V/w-dot(C,C))/S; // разброс центров: на узкой перемычке велик, там блик дробится, гасим
  float H=S*log(w);float2 g=p-C;
  float3 c=room(p);
  c=lerp(c,c*lerp(pal(.12),((float3)(1)),.25),.7*smoothstep(-.075,.04,.036*log(sh)));
  // H меняется на 2|g| на единицу длины: из этого точная ширина сглаженного края
  float px=1./uRes.y,cov=smoothstep(-1.,1.,H/(max(2.*length(g),.04)*px*1.1));
  if(cov>0.){
    float z=sqrt(max(H,0.));float3 N=normalize(float3(g,z+1e-4));
    float3 L=normalize(float3(-.5,.72,.52)),B=normalize(float3(.55,-.76,.30));
    float calm=smoothstep(.75,1.25,length(p/float2(.30,.17))); // под плашкой блики тише
    float fr=1.-N.z,lit=.5+.5*dot(N,L),low=max(0.,dot(N,B));
    // Тело: преломлённый фон и гель, от света к глубокой тени
    float3 back=room(p-N.xy*(.10+z*.9));
    float3 gel=lerp(pal(hue-.34),pal(hue+.06),smoothstep(.18,.95,lit));
    float3 o=lerp(back,gel,.72);
    // Свет прошёл каплю насквозь и собрался у нижнего края
    float ca=low*low;ca*=ca;
    o=lerp(o,pal(hue+.32),(.86+.12*uMid)*ca);
    // Отражения студии: небо, большая мягкая панель сверху-слева, цветной контровой справа
    float3 R=float3(2.*N.z*N.xy,2.*N.z*N.z-1.);
    float F=fr*fr*sqrt(fr);
    float sky=smoothstep(.1,1.,dot(N,normalize(float3(-.35,.9,.25))));
    o=lerp(o,pal(hue+.2),sky*sky*.45);
    o=lerp(o,pal(.9),F*smoothstep(.1,.95,dot(normalize(g+1e-5),normalize(float2(-.5,.8))))*.75);
    o=lerp(o,pal(.82),F*smoothstep(.2,1.,dot(normalize(g+1e-5),normalize(float2(.8,-.6))))*.8);
    float3 hi=lerp(((float3)(1)),pal(.94),.15+.4*uBass);
    float top=softbox(R,L,float2(.54,.36),.05)*(1.-smoothstep(.9,1.9,V));
    float fade=lerp(.35,1.,smoothstep(-.45,.75,dot(R-L,float3(-.45,.75,-.3))+.25));
    float halo=pow(max(dot(R,L),0.),5.);
    o=lerp(o,hi,halo*.20*lerp(.4,1.,calm));
    o=lerp(o,hi,top*fade*(.90+.08*uHigh)*lerp(.25,1.,calm));
    c=lerp(c,o*lerp(.94,1.,calm),cov);
  }
  return c+dither();
}

float4 main(float4 at : SV_Position) : SV_Target
{
    gPixel = at.xy;
    float2 p = float2(at.x - .5 * uRes.x, .5 * uRes.y - at.y) / uRes.y; // от середины экрана, вверх плюс, высота экрана 1
    return float4(saturate(scene(p)), 1.);
}
