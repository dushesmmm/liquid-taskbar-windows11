#include "common.hlsl"

// Поле течения: x - фаза складок, y - медленное поле цвета. 3 noise на вызов.
float2 flow(float2 p){
  float t=uTime*.036, s=uSeed*7.31;
  float2 q=p*1.15+float2(s,-s*.6);
  float2 n=float2(vnoise(q+float2(t*.7,3.1)),vnoise(q*1.1+float2(8.7,-t*.6)))-.5;
  float2 w=p+n*1.05;
  for(int i=1;i<4;i++){
    float k=float(i);
    w+=.24/k*sin(k*2.3*w.yx+float2(t*1.7+s,2.1-t*1.3)+k*1.9);
  }
  float c=vnoise(w*1.25+float2(-t*.5,s+4.));
  return float2(w.x*.62+w.y*.95+n.x*.8+t*.35, c);
}
// Складка: долгий подъём и спад шириной w. Узкий спад - край струи, широкий - мягкая волна.
float fold(float x,float w){x=frac(x);return x<1.-w?smoothstep(0.,1.,x/(1.-w)):1.-smoothstep(0.,1.,(x-1.+w)/w);}
float3 scene(float2 p){
  const float e=.004;
  float2 a=flow(p),b=flow(p+float2(e,0)),d=flow(p+float2(0,e));
  float2 g=float2(b.x-a.x,d.x-a.x)/e;
  float gl=length(g);
  float w=lerp(.10,.62,smoothstep(.25,.7,vnoise(p*1.3+uSeed*3.7+uTime*.02)));
  w=min(sqrt(w*w+gl*gl*.00015),.8);
  float ph=a.x*1.15;
  float f=fold(ph,w);
  float f1=fold(ph+g.x*1.15*e,w),f2=fold(ph+g.y*1.15*e,w);
  float2 df=float2(f1-f,f2-f)/e;
  float base=smoothstep(.22,.78,a.y);
  float m=.06+.50*base+.40*f*(.55+.45*base);
  // Свет и тень сдвигают место в палитре, а не умножают цвет: тень оранжевого - красный, а не бурый.
  float3 n=normalize(float3(-df*.16,1.));
  float3 l=normalize(float3(-.45,.7,.62));
  float dif=clamp(dot(n,l)/l.z,.2,1.6)-1.;
  float mid=1.-smoothstep(.16,.62,length(p*float2(1.,1.5)));
  m+=dif*(.13+.16*base)-.09*smoothstep(.45,1.1,length(p))+.03*uBass*f;
  m=max(m,0.); m=lerp(m,.52*(1.-exp(-m/.44)),mid); // под белым текстом не ярче середины палитры
  float3 c=pal(m);
  // шёлковый отлив на гребнях
  float sp=pow(max(0.,dot(n,normalize(l+float3(0,0,1)))),24.);
  float body=smoothstep(.05,.45,m);
  c+=lerp(uPal[3],uPal[2],.35)*(sp*(.13+.08*uMid)+pow(f,5.)*(.04+.07*uBass))*body*(1.-.5*mid);
  c+=uPal[4]*pow(sp,5.)*(.05+.06*uHigh)*body*(1.-.6*mid);
  return c+dither();
}

float4 main(float4 at : SV_Position) : SV_Target
{
    gPixel = at.xy;
    float2 p = float2(at.x - .5 * uRes.x, .5 * uRes.y - at.y) / uRes.y; // от середины экрана, вверх плюс, высота экрана 1
    return float4(saturate(scene(p)), 1.);
}
