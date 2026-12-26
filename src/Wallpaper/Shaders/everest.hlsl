// Эверест с Кала-Паттар. Каждая гора: силуэт по опорным точкам + рёбра-складки + размытый эрозией рельеф с настоящей нормалью и боковым светом.
// Слои считаются спереди назад, закрытое не красится. Около 30 вызовов noise на точку, на краях гор до 40.
#include "common.hlsl"

// Силуэты по 14 точек: Нупцзе, Западное плечо, Эверест, Лхоцзе, дальний хребет.
static const float2 PT[70]={
float2(-.15,-.30),float2(.02,-.13),float2(.10,-.03),float2(.17,.055),float2(.235,.105),float2(.29,.165),float2(.335,.225),float2(.375,.285),float2(.41,.262),float2(.455,.212),float2(.53,.198),float2(.63,.150),float2(.78,.105),float2(1.8,-.10),
float2(-1.8,-.15),float2(-.95,0.),float2(-.84,.045),float2(-.74,.10),float2(-.645,.158),float2(-.56,.192),float2(-.49,.20),float2(-.42,.186),float2(-.35,.15),float2(-.28,.108),float2(-.20,.05),float2(-.10,-.02),float2(.05,-.12),float2(.30,-.30),
float2(-1.,-.2),float2(-.60,.03),float2(-.46,.115),float2(-.37,.178),float2(-.30,.232),float2(-.235,.285),float2(-.185,.325),float2(-.15,.352),float2(-.122,.343),float2(-.095,.322),float2(-.04,.272),float2(.03,.215),float2(.10,.172),float2(.40,.05),
float2(-.3,-.1),float2(0.,.10),float2(.09,.165),float2(.13,.195),float2(.165,.212),float2(.195,.238),float2(.215,.25),float2(.24,.236),float2(.27,.228),float2(.30,.205),float2(.40,.15),float2(.50,.10),float2(.60,0.),float2(.90,-.2),
float2(-1.8,.02),float2(-.98,.06),float2(-.90,.10),float2(-.83,.085),float2(-.77,.13),float2(-.72,.155),float2(-.68,.135),float2(-.60,.10),float2(-.40,0.),float2(.50,.02),float2(.68,.12),float2(.78,.17),float2(.86,.135),float2(1.8,.05)};
// Рёбра, что спускаются к зрителю: верх xy, низ zw. По 5 на гору.
static const float4 SP[25]={
float4(.375,.285,.33,-.12),float4(.29,.165,.19,-.2),float4(.455,.212,.48,-.2),float4(.61,.16,.66,-.2),float4(.80,.10,.87,-.2),
float4(-.49,.20,-.41,-.2),float4(-.645,.158,-.63,-.2),float4(-.84,.045,-.87,-.2),float4(-.34,.145,-.23,-.12),float4(-.20,.05,-.06,-.2),
float4(-.15,.352,-.245,.10),float4(-.105,.33,-.075,.05),float4(-.01,.25,.06,.0),float4(-.27,.255,-.40,.05),float4(-.16,.20,-.165,-.05),
float4(.215,.25,.20,0.),float4(.13,.195,.07,0.),float4(.27,.228,.31,0.),float4(.40,.15,.45,0.),float4(0.,.10,-.05,-.1),
float4(-.72,.155,-.70,-.1),float4(-.90,.10,-.94,-.1),float4(.78,.17,.76,-.1),float4(.66,.11,.60,-.1),float4(-.60,.10,-.55,-.1)};
float3 tone(float t){t=clamp(t,0.,1.)*4.;float3 s=((float3)(0));float n=0.;for(int i=0;i<5;i++){float d=t-float(i),w=exp(-d*d*2.3);s+=uPal[i]*w;n+=w;}return s/n;}
// Шум вместе с производными: один вызов вместо трёх.
float3 nd(float2 p){float2 i=floor(p),f=frac(p),u=f*f*f*(f*(f*6.-15.)+10.),g=30.*f*f*(f*(f-2.)+1.);
  float a=hash(i),b=hash(i+float2(1,0)),c=hash(i+float2(0,1)),d=hash(i+float2(1,1)),k=a-b-c+d;
  return float3(a+(b-a)*u.x+(c-a)*u.y+k*u.x*u.y,g.x*(b-a+k*u.y),g.y*(c-a+k*u.x));}
float jag(float x,float k){float i=floor(x),f=x-i;return lerp(hash(float2(i,k)),hash(float2(i+1.,k)),f*f*(3.-2.*f));}
// Острые макушки, седловины мягче.
float crag(float x,float k){return .36-abs(jag(x,k)-.5)-.5*abs(jag(x*2.3+3.1,k)-.5)-.28*abs(jag(x*5.3+1.7,k)-.5)-.15*abs(jag(x*11.7+5.,k)-.5);}
float prof(float x,int s){float y=-1.;for(int i=0;i<13;i++){float2 a=PT[s+i],b=PT[s+i+1];if(x>=a.x&&x<b.x)y=lerp(a.y,b.y,(x-a.x)/(b.x-a.x));}return y;}
// Яркость склона: m - номер слоя (0 и 1 - передние гребни, 2..6 - горы), dep - глубина под гребнем.
float slope(float2 q,float dep,int m,float sd){
  float px=1./uRes.y,fm=float(m),near=m<2?1.:0.;
  float2 w=float2(vnoise(q*13.+fm*7.),vnoise(q*31.+fm*3.))-.5;
  float bend=(w.x*.040+w.y*.024)*min(1.,dep*9.);
  float best=9.,side=1.,id=0.,big=0.;
  if(m>1){for(int i=0;i<5;i++){float4 s=SP[(m-2)*5+i];
    float v=clamp((s.y-q.y)/(s.y-s.w),0.,1.3),d=q.x+bend+(.010*sin(q.y*(31.+3.*float(i))+float(i)*2.4+fm)+.004*sin(q.y*83.+float(i)*5.))*min(1.,v*5.)-lerp(s.x,s.z,v),e=abs(d)+max(0.,q.y-s.y)*1.4;
    if(i==0)big=d;if(e<best){best=e;side=d;id=float(i);}}}
  else side=0.;
  float sg=side<0.?-1.:1.,fold=side/(abs(side)+.006);
  // рельеф: гребешки шума, мелкие слабее там, где уже круто
  float2 fr=m<2?float2(5.,4.2):(m==4?float2(15.,8.):float2(17.,7.));
  float sh=m<2?0.:.36*sg;
  float2 u=float2((q.x+bend*.5+sh*q.y)*fr.x,q.y*fr.y)+float2(id*5.3+sg*2.7+fm*11.+(m<2?sd:0.),fm*4.1),r=float2(1,0),g=((float2)(0)),gs=((float2)(0));
  float h=0.,a=1.,f=1.;
  for(int i=0;i<6;i++){
    float3 n=nd(float2(u.x*r.x-u.y*r.y,u.x*r.y+u.y*r.x)*f+float(i)*3.7);
    float s=n.x*2.-1.,k=-2.*s/sqrt(s*s+(m<2?.09:.006)),z=a/(1.+.45*dot(g,g))*smoothstep(1.6,4.,uRes.y/(f*fr.x));
    float2 l=float2(n.y*r.x+n.z*r.y,-n.y*r.y+n.z*r.x)*k*z;
    g+=l;gs+=l*(i<2?1.:(i<4?.45:.12));h+=(1.-abs(s))*z/f;
    a*=.86;f*=2.03;r=float2(r.x*.88-r.y*.475,r.x*.475+r.y*.88);}
  g=float2(g.x,g.x*sh+g.y*.55);gs=float2(gs.x,gs.x*sh+gs.y*.55);
  // главный гребень делит гору на свет и тень, боковые рёбра только гранят
  float2 base=float2(-(.85*big/(abs(big)+.005)+.48*fold),-.75);
  float w1=uTime*.03;float3 L=normalize(float3(.85*cos(w1),.38,.42+.26*abs(sin(w1)))); // солнце обходит гору
  float3 nr=normalize(float3(-(base+g*.62),1.)),ns=normalize(float3(-(base*float2(.9,1.)+gs*.42),1.));
  float lr=max(0.,dot(nr,L)),ls=max(0.,dot(ns,L));
  // снег держится в кулуарах и на полках, скала - на рёбрах и крутизне
  float bias=m==4?-.20:(m==3?.62:(m==2?.42:(m<2?-.25:.35)));
  float strata=vnoise(float2(q.x*(m==4?13.:7.)+3.+q.y*9.,(q.y+q.x*.20+w.x*.045+w.y*.02)*(m==4?92.:38.)));
  float sn=bias+(.95-h)*.75+(nr.y-.35)*1.1+(strata-.5)*(m==4?1.6:.5)-.25*length(g)*.4;
  sn=smoothstep(.02,.34,sn);
  // солнце низко: долины уже в тени
  float sun=smoothstep(-.10,.13,q.y+w.x*.10+(h-.8)*.05+.02*sin(sd));
  sun*=.50+.50*smoothstep(.34,.62,vnoise(q*float2(3.,4.5)+float2(9.-uTime*.045,fm*.3))); // тени облаков ползут по склонам
  if(m<2)sun=.22;
  lr=smoothstep(.12,.95,lr)*sun;ls=smoothstep(.22,.98,ls)*sun;
  float rock=lerp(.045,m==4?.54:.56,lr)+(strata-.5)*(m==4?.13:.05)*(.3+lr),snow=lerp(m==4?.20:.25,m==4?.90:.98,ls);
  float v=lerp(rock,snow,sn);
  v+=exp(-dep*70.)*(.05+.08*uBass)*(sg*cos(w1)>0.?1.:.35)*(1.-near);
  return near>.5?lerp(.02,.30,v):v;
}
float3 scene(float2 p){
  float px=1./uRes.y,sd=floor(uSeed)*11.7,T=1.;
  float2 glow=float2(.70*cos(uTime*.03),.02),sway=float2(.055*sin(uTime*.08),.008*sin(uTime*.06)); // камера чуть ходит, слои едут врозь
  float3 c=((float3)(0));
  float hz=.40+.10*exp(-abs(p.x-glow.x)*2.)+.04*uMid;
  // облака в долине
  // каждая октава повёрнута и сдвинута предыдущей, иначе видна клетка шума
  float2 cq=float2(p.x*2.3-uTime*.030+sd,p.y*4.6);
  float n1=vnoise(float2(cq.x*.92-cq.y*.39,cq.x*.39+cq.y*.92));cq+=(n1-.5)*float2(.5,.35);
  float n2=vnoise(float2(cq.x*1.5+cq.y*1.5,cq.y*1.6-cq.x*1.4)+float2(-uTime*.028,7.));cq+=(n2-.5)*float2(.22,-.2);
  float n3=vnoise(float2(cq.x*4.1-cq.y*2.2,cq.x*2.1+cq.y*4.3)+float2(-uTime*.045,3.)),n4=vnoise(float2(cq.x*6.+cq.y*7.4,cq.y*7.-cq.x*6.6)+float2(-uTime*.06,9.));
  float n5=vnoise(float2(cq.x*17.-cq.y*9.,cq.x*8.+cq.y*18.)+float2(-uTime*.08,1.));
  float2 cu=cq+float2(.16,.26);
  float cf=n1*.40+n2*.27+n3*.17+n4*.10+n5*.06,up=vnoise(float2(cu.x*.92-cu.y*.39,cu.x*.39+cu.y*.92))*.45+vnoise(float2(cu.x*1.5+cu.y*1.5,cu.y*1.6-cu.x*1.4)+float2(-uTime*.028,7.))*.33+.11;
  float sea=smoothstep(-.01,.10,-.150-p.y+(cf-.5)*.75+.05*abs(p.x));
  float seaV=.25+.27*smoothstep(-.20,.24,cf-up)+.12*(cf-.5)+.10*exp(-abs(p.x-glow.x)*1.8)+.05*uMid;
  for(int m=0;m<7;m++){
    if(T<.004)break;
    if(m==2){ // море облаков между передними гребнями и горами
      c+=T*sea*tone(seaV-.16*smoothstep(-.2,-.42,p.y));T*=1.-sea;}
    float2 P=p+sway*(m==0?1.:(m==1?.75:.42-.055*float(m)));
    if(m==4&&P.x>-.17&&T>.01){ // снежный флаг
      float2 e=P-float2(-.15,.350);float x=max(e.x,0.),wd=.008+x*.15;
      float cy=.10*x+.018*sin(x*13.-uTime*.6)*min(1.,x*6.);
      float2 fq=float2(x*8.-uTime*.70,(e.y-cy)*24.-x*5.);
      float f=vnoise(fq)*.6+vnoise(fq*float2(2.3,2.)+float2(-uTime*.42,5.))*.4;
      float y=(e.y-cy)/wd+(f-.5)*1.5*min(1.,x*14.);
      float fl=exp(-y*y*1.6)*smoothstep(-.008,.012,e.x)*exp(-x*(3.5-1.*uBass))*smoothstep(.60,.22,x)*(.40+.85*f);
      fl=clamp(fl*(.95+.15*uBass),0.,.92);
      c+=T*fl*tone(.42+.50*smoothstep(0.,.75,fl)+.08*f);T*=1.-fl;}
    float h=0.,am=0.;
    if(m<2){float b=m==0?-.455:-.335,k=sd+float(m)*5.;
      h=b+(m==0?.20:.13)*pow(abs(P.x+(m==0?.08:-.10)),1.5)+(jag(P.x*2.6+k,k)-.5)*(m==0?.07:.085)+crag(P.x*7.+k,k)*.075;}
    else{h=prof(P.x,(m-2)*14);am=m==4?.016*smoothstep(.0,.10,abs(P.x+.15))+.004:(m==3?.012:.022);h+=crag(P.x*22.+float(m)*9.,float(m))*am;}
    float d=h-P.y,cov=smoothstep(-px,px,d*.75);
    if(cov>0.&&T>.004){
      float v=slope(P,max(d,0.),m,sd),fm=float(m);
      float air=m<2?(m==0?0.:.10):(m==2?.05:(m==3?.08:(m==4?.10:(m==5?.30:.58))));
      if(m>1)air=max(air,smoothstep(.16,-.17,p.y+(cf-.5)*.12)*.78);
      float3 s=lerp(tone(v),tone(hz-(m<2?.12:.06)),air);
      if(m<2)s*=m==0?.62:.85;
      c+=T*cov*s;T*=1.-cov;}
  }
  if(T>.004){ // небо
    float y=clamp((p.y+.05)/.55,0.,1.),ds=length((p-glow)*float2(.8,1.25));
    float t=lerp(.50,.06,pow(y,.80))+.20*exp(-ds*2.6)*(1.+.12*uBass);
    float2 q=float2(p.x*1.3-uTime*.03+sd*1.3,p.y*7.-p.x*.9);
    float ci=vnoise(q)*.5+vnoise(q*float2(2.1,2.4)+4.)*.3+vnoise(q*float2(4.6,5.7)+float2(-uTime*.05,1.))*.2;
    ci=smoothstep(.48,.80,ci)*smoothstep(.02,.18,p.y);
    float3 s=tone(t+ci*.13);
    float2 g=p*50.,i=floor(g);float sh=hash(i+sd),r=hash(i+91.);
    float st=step(.90,sh)*smoothstep(.07+.05*r,0.,length(frac(g)-.5-(float2(r,hash(i+37.))-.5)*.7));
    s+=tone(1.)*st*smoothstep(.16,.46,p.y)*(1.-ci)*(.35+.2*sin(uTime*(.5+r)+r*40.)+.4*uHigh);
    c+=T*(s+tone(1.)*meteor(p)*(1.-ci));}
  // под плашкой чуть темнее, чтобы белый текст читался
  c*=1.-.20*exp(-pow(abs(p.x)/.30,4.)-pow(abs(p.y)/.16,4.));
  c*=1.-.18*smoothstep(.55,1.05,length(p*float2(.95,1.15)));
  return c+dither();
}

float4 main(float4 at : SV_Position) : SV_Target
{
    gPixel = at.xy;
    float2 p = float2(at.x - .5 * uRes.x, .5 * uRes.y - at.y) / uRes.y; // от середины экрана, вверх плюс, высота экрана 1
    return float4(saturate(scene(p)), 1.);
}
