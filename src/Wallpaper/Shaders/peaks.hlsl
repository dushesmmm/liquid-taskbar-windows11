// Горы: шесть хребтов в дымке, светило справа, озеро с отражением, ели по углам. Отражение - тот же пейзаж в перевёрнутой точке, второй раз не считается.
#include "common.hlsl"

static const float WATER=-.29;
// Цвет палитры без ступенек: гладкое взвешивание соседних цветов.
float3 tone(float t){t=clamp(t,0.,1.)*4.;float3 s=((float3)(0));float n=0.;for(int i=0;i<5;i++){float d=t-float(i),w=exp(-d*d*2.3);s+=uPal[i]*w;n+=w;}return s/n;}
float lineAt(float x,float k){float i=floor(x),f=x-i;f=f*f*(3.-2.*f);return lerp(hash(float2(i,k)),hash(float2(i+1.,k)),f);}
// Хребет из отдельных вершин. x - высота, y - смещение от оси вершины, z - насколько точка далека от седловины.
float3 ridge(float x,float k){
  float a=-9.,b=-9.,o=0.,i=floor(x);
  for(int j=-1;j<=1;j++){float c=i+float(j);float2 r=float2(hash(float2(c,k)),hash(float2(c,k+7.3)));
    float e=x-c-.5-(r.x-.5)*.7,d=abs(e),h=.42+.58*r.y-d*1.15/(1.+.55*d);
    if(h>a){b=a;a=h;o=e;}else b=max(b,h);}
  return float3(a,o,smoothstep(0.,.55,a-b));}
float rough(float x,float k){return abs(lineAt(x,k)-.5)+.5*abs(lineAt(x*2.3+3.1,k)-.5)+.25*abs(lineAt(x*5.1+1.7,k)-.5)-.44;}
float firs(float x,float k){float i=floor(x),f=x-i,h=hash(float2(i,k));return (.35+.65*h)*max(0.,1.-abs(f-.5)*2.2);}
// Ель на переднем берегу: зубчатый конус. Больше нуля - внутри.
float fir(float2 p,float n,float k){float v=-1.,i=floor(p.x*n);
  for(int j=-1;j<=1;j++){float c=i+float(j),r=hash(float2(c,k)),x=(c+.5+(hash(float2(c,k+3.))-.5)*.7)/n;
    float g=smoothstep(.42,.78,vnoise(float2(x*1.7+k,k))),top=-.52+g*(.10+.21*r),y=top-p.y;
    if(y>0.&&g>.02){float s=y*(34.+14.*r),w=y*(.13+.05*r)*(.62+.5*frac(s))+.0012;v=max(v,w-abs(p.x-x));}}
  return v;}
float3 scene(float2 p){
  float px=1./uRes.y,sd=floor(uSeed)*11.7,wet=smoothstep(px,-px,p.y-WATER),deep=max(0.,WATER-p.y);
  float2 sun=float2(.50,.235),q=p;
  float cam=uTime*.022; // летим вдоль хребта, ближнее бежит быстрее
  if(p.y<WATER){ // вода: точка зеркалится, рябь растёт к зрителю
    float r=vnoise(float2(p.x*5.+uTime*.05,log(1.+deep*16.)*26.-uTime*.35))-.5;
    q=float2(p.x+r*(.004+.11*deep),WATER+deep*2.+r*deep*.16);}
  float near=exp(-abs(q.x-sun.x)*2.1),fogT=.55+.17*near+.05*uMid;
  // сначала только контуры: всё, что закрыто ближним хребтом, потом не красим
  float4 lay[6];float cover[6];int first=-1;
  for(int i=0;i<6;i++){
    float n=float(i),X=q.x+cam*(.22+.17*n),k=n*17.+sd,f=1.5+.33*n,am=.27-.034*n,ba=-.115-.036*n;
    float3 r=ridge(X*f+n*3.7+sd*.31,k);
    float h=ba+am*r.x;
    if(i==1){float e=X+.53+.05*sin(sd);e-=2.7*floor(e/2.7+.5);float d=abs(e),g=.235-d*.92/(1.+1.1*d);if(g>h){r=float3(1.,e*f,smoothstep(0.,.13,g-h));h=g;}else r.z*=smoothstep(0.,.13,h-g);}
    float hs=h;h+=rough(X*f*3.2+n*9.,k)*am*.26;
    if(i==4)h+=.0085*max(firs(X*88.,k),firs(X*117.+.4,k+1.))*(.3+.7*lineAt(X*9.,k+3.));
    if(i==5)h=WATER+.012+.05*r.x*r.x+.027*max(firs(X*64.,k),firs(X*83.+.4,k+1.))*(.35+.65*lineAt(X*7.,k+2.));
    float d=h-q.y,w=max(fwidth(d),px)*.75,m=smoothstep(-w,w,d);
    lay[i]=float4(d,hs-q.y,r.y,r.z);cover[i]=m;if(m>=1.)first=i;
  }
  float3 c=((float3)(0));
  if(first<0){
  // небо
  float ds=length(q-sun),up=clamp((q.y+.16)/.66,0.,1.);
  float halo=exp(-ds*ds*26.)*(.62+.10*uBass)+exp(-ds*3.4)*(.42+.06*uBass);
  float t=lerp(.60,.10,pow(up,.72))+.27*halo;
  float cl=fbm(float2(q.x*1.5-uTime*.018+sd,q.y*8.+q.x*.7))*.7+vnoise(float2(q.x*4.-uTime*.03,q.y*22.+sd))*.18;
  cl=smoothstep(.40,.68,cl)*smoothstep(.0,.16,q.y)*smoothstep(.56,.30,q.y);
  c=tone(t+cl*(.06+.10*halo));
  float2 sg=q*46.,si=floor(sg);float sh=hash(si+sd),sr=hash(si+91.);
  float st=step(.90,sh)*smoothstep(.075+.05*sr,.0,length(frac(sg)-.5-(float2(sr,hash(si+37.))-.5)*.7));
  c+=tone(1.)*st*smoothstep(.10,.42,q.y)*max(0.,1.-halo*2.4)*(1.-cl)*(.35+.3*sin(uTime*(.5+sr)+sr*40.)+.45*uHigh)*.9;
  c+=tone(1.)*meteor(q)*(1.-cl)*.9;
  float disc=smoothstep(px,-px,ds-.074);
  c=lerp(c,tone(.93+.07*smoothstep(-.07,.07,q.y-sun.y)),disc*(1.-.35*cl));
  }
  // хребты от дальнего к ближнему
  for(int i=0;i<6;i++){
    float m=cover[i];
    if(i>=first&&m>0.){
      float4 r=lay[i];float n=float(i),k=n*17.+sd,am=.27-.034*n,ba=-.115-.036*n,d=r.x;
      float dep=max(d,0.),far=1.-n/5.;
      float base=lerp(.015,.47,pow(far,1.15))+.10*near*far-(i==1?.045:0.);
      // освещённый склон: граница света ломаной спускается от вершины
      float wob=(lineAt(dep*34.+n*5.,k+4.)-.5)*.5*min(1.,dep*9.)+(lineAt(dep*90.,k+5.)-.5)*.12*min(1.,dep*20.);
      float lit=smoothstep(-.012,.012,r.z+wob*.55)*r.w*exp(-dep*9.)*(i<5?1.:0.);
      float2 fq=float2(q.x*1.7-uTime*(.026+.008*n)+n*7.,q.y*9.+q.x*.6+n*3.);
      float roll=vnoise(fq)*.65+vnoise(fq*float2(2.3,2.1)+float2(-uTime*.03,uTime*.018))*.35-.5;
      float fog=smoothstep(ba+am*.62,ba-am*.10-.015,q.y+roll*am*.55)*smoothstep(-.02,.10,r.y);
      fog*=(.90-.09*n)*(i<5?1.:.25);
      c=lerp(c,lerp(tone(base+lit*(i==1?.15:.10)*(1.+.25*uBass)-.03*r.w*(1.-lit)*exp(-dep*9.)),tone(fogT-.045*n),fog),m);}
  }
  // дымка лежит на воде
  float mist=exp(-abs(q.y-WATER)*30.)*(.30+.30*vnoise(float2(p.x*2.6-uTime*.06,uTime*.03+4.))+.12*uMid);
  c=lerp(c,tone(fogT-.08),mist*.8);
  // вода темнее неба, под солнцем дорожка
  float pw=(q.x-sun.x)/(.05+deep*.30),path=exp(-pw*pw);
  float gl=vnoise(float2(p.x*13.+uTime*.03,log(1.+deep*14.)*38.-uTime*.5));
  c=lerp(c,lerp(c,tone(.07),.30+deep*1.3)+(tone(.85)-tone(.1))*path*smoothstep(.5,.78,gl)*(.40+.20*uBass)*smoothstep(0.,.03,deep),wet);
  // передний берег
  if(p.y<-.15){float2 P=p+float2(cam*1.45,0.);
    float e=max(fir(P,15.,sd+5.),fir(P+float2(.021,.035),21.,sd+9.));
    c=lerp(c,tone(0.)*.62,smoothstep(-px,px,e));}
  c*=1.-.16*smoothstep(.55,1.05,length(p*float2(.95,1.15)));
  return c+dither();
}

float4 main(float4 at : SV_Position) : SV_Target
{
    gPixel = at.xy;
    float2 p = float2(at.x - .5 * uRes.x, .5 * uRes.y - at.y) / uRes.y; // от середины экрана, вверх плюс, высота экрана 1
    return float4(saturate(scene(p)), 1.);
}
