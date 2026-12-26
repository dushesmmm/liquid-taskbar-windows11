// Дюны: шесть песчаных гор слоями. У каждой силуэт и S-образный гребень от вершины к подножию; слева от гребня свет, справа тень.
#include "common.hlsl"

static const int N=6;
// вершина x,y, ширина левого и правого склона; от дальней к ближней
static const float4 DA[6]={float4(-.16,.015,.34,.40),float4(.80,.125,.42,.40),float4(-.70,.015,.40,.36),float4(.25,.225,.46,.40),float4(-.60,-.135,.50,.62),float4(.66,-.235,.62,.60)};
// высота, размах гребня, частота изгиба, фаза
static const float4 DB[6]={float4(.12,.20,3.4,2.9),float4(.30,.26,3.1,3.0),float4(.22,.24,3.2,.2),float4(.50,.34,3.3,3.0),float4(.36,.42,3.0,.1),float4(.34,.62,2.7,3.1)};
float3 tone(float t){t=clamp(t,0.,1.)*4.;float3 s=((float3)(0));float n=0.;for(int i=0;i<5;i++){float d=t-float(i),w=exp(-d*d*2.3);s+=uPal[i]*w;n+=w;}return s/n;}
float2 top(int i){float f=float(i);return DA[i].xy+float2(.075*sin(uTime*.07),0.)*(f+.5)/5.5+float2(.045*sin(uSeed*2.3+f*1.9),.014*sin(uSeed*1.7+f*2.7));}
float crest(float x,int i){ // силуэт
  float4 a=DA[i],b=DB[i];float2 c=top(i);float e=x-c.x,d=sqrt(e*e+.00006)-.0077,w=e<0.?a.z:a.w;
  return c.y-b.x*(1.-exp(-pow(max(d,0.)/w,1.18)))+.016*sin(e*5.2+b.w+uSeed)*smoothstep(.05,.45,abs(e));}
float spine(float dep,int i){ // x гребня на глубине dep под вершиной
  float4 b=DB[i];float s=log(1.+7.*max(dep,0.));
  return top(i).x+b.y*1.25*s*s/(s+.40)*sin(b.z*s+b.w+.35*sin(uSeed*1.3+float(i)*2.));}
float3 scene(float2 p){
  float px=1./uRes.y;float2 sun=float2(-.53,.215);
  float ds=length(p-sun),calm=exp(-dot(p*float2(2.7,4.4),p*float2(2.7,4.4)));
  float near=exp(-abs(p.x-sun.x)*1.5),fogT=.40+.16*near+.03*uMid;
  float hs[6];float cv[6];int first=-1;
  for(int i=0;i<N;i++){
    float h=crest(p.x,i),g=(crest(p.x+.002,i)-h)/.002,d=(h-p.y)/sqrt(1.+g*g);
    hs[i]=d;cv[i]=smoothstep(-px,px,d);if(cv[i]>=1.)first=i;
  }
  float3 c=((float3)(0));
  if(first<0){ // небо и луна
    float up=clamp((p.y+.06)/.60,0.,1.);
    float halo=exp(-ds*ds*22.)*(.55+.10*uBass)+exp(-ds*2.7)*(.40+.06*uBass);
    c=tone(lerp(.50,.07,pow(up,.70))+.26*halo);
    c+=tone(1.)*meteor(p)*.8;
    float disc=smoothstep(px,-px,ds-.105),low=smoothstep(-.13,.05,p.y-sun.y);
    c=lerp(c,tone(.74+.24*low),disc*lerp(.55,1.,low));
  }
  for(int i=0;i<N;i++){
    float n=float(i),k=n/5.;
    if(i>=first&&cv[i]>0.){
      float dep=max(top(i).y-p.y,0.),x0=spine(dep,i),g=(spine(dep+.002,i)-x0)/.002;
      float d=(p.x-x0)/sqrt(1.+g*g),a=abs(d),e=max(hs[i],0.);        // d<0 - светлый склон
      float melt=smoothstep(.10,.55,dep/(DB[i].x+.12));              // у подножия гребень растворяется в песке
      float side=smoothstep(-1.,1.,d/(px*1.1+.05*melt*melt));
      float2 sv=float2(d*3.2+n*7.+uSeed*3.,dep*7.+d*2.2+n*3.);
      float sw=vnoise(sv)-.5;                                         // большие плавные волны
      float bright=.66+.34*exp(-a/.13)+.34*sw-.30*melt;
      float shade=.02+.30*(1.-exp(-a/.22))+.22*sw*smoothstep(0.,.12,a);
      // рябь: чаще к вершине, реже к зрителю; мельче трёх точек гаснет
      if(i>2){
        float f0=i==3?760.:(i==4?600.:520.),fr=f0/(1.+3.5*dep),wl=6.2832/(length(float2(fr,48.))*px);
        float bend=vnoise(float2(p.x*3.2+n*5.,dep*6.))*6.+vnoise(float2(p.x*9.,dep*16.+n))*1.3;
        float r=sin(f0*log(1.+3.5*dep)/3.5+(p.x-DA[i].x)*48.+bend-uTime*.45);
        float am=smoothstep(2.6,6.,wl)*smoothstep(.0,.05,a)*smoothstep(0.,.03,e)*(.55+.9*sw);
        bright+=.085*r*am;shade+=.030*r*am;
      }
      // свет ходит полосами, песок стелется струями
      bright+=.42*(vnoise(float2(p.x*2.4-uTime*.08+n*3.,dep*3.+n))-.5);
      float run=vnoise(float2(p.x*2.6-uTime*.38+n*7.,(p.y+.10*p.x)*46.+3.*sw))*.6+vnoise(float2(p.x*7.-uTime*.62+n*3.,(p.y+.10*p.x)*110.))*.4;
      run=smoothstep(.56,.82,run)*(.12+.10*uBass);bright+=run;shade+=run*.5;
      float l=lerp(bright,shade,side);
      float hi=lerp(.50,.74,exp(-n*n*.02))*(1.-.20*calm);
      float t=lerp(.03+.10*(1.-k),hi,clamp(l,0.,1.));
      t+=.10*exp(-e/.004)*(1.-side)+.08*exp(-a/.004)*(1.-melt)*(1.-calm*.5); // кромка света
      float fog=(i<3?.62-.13*n:.10-.05*(n-3.))+(i<4?.62:.22)*smoothstep(.05,DB[i].x*1.1,dep)*(1.-.5*k);
      fog*=.86+.28*vnoise(float2(p.x*2.2-uTime*.05+n*9.,p.y*7.+n));
      c=lerp(c,tone(lerp(t,fogT-.03*n,clamp(fog,0.,.92))),cv[i]);
    }
    // пыль над гребнем, ветер слева направо
    if(i>0&&i>=first&&cv[i]<1.){
      float o=max(-hs[i],0.),e=p.x-top(i).x;
      if(e>-.30&&e<.62){
        float f=vnoise(float2(p.x*5.-uTime*.5+n*11.,p.y*18.-p.x*2.6))*.6+vnoise(float2(p.x*12.-uTime*.9+n*5.,p.y*62.-p.x*9.))*.4;
        float z=max(e,0.),v=(p.y-top(i).y-.13*z)/(.007+.13*z);
        float jet=exp(-v*v)*exp(-z/.13)*smoothstep(-.03,.02,e);      // шлейф с самой вершины
        float hug=exp(-o/.011)*smoothstep(-.30,-.02,e)*smoothstep(.45,.0,e)*.7; // позёмка вдоль силуэта
        float dust=max(jet,hug)*smoothstep(.34,.74,f)*smoothstep(.62,.50,e);
        c=lerp(c,tone(.58+.12*near),dust*(.52+.25*uHigh+.12*uBass)*(1.-.4*calm)*(1.-cv[i]));
      }
    }
  }
  c*=1.-.18*smoothstep(.55,1.05,length(p*float2(.95,1.15)));
  return c+dither();
}

float4 main(float4 at : SV_Position) : SV_Target
{
    gPixel = at.xy;
    float2 p = float2(at.x - .5 * uRes.x, .5 * uRes.y - at.y) / uRes.y; // от середины экрана, вверх плюс, высота экрана 1
    return float4(saturate(scene(p)), 1.);
}
