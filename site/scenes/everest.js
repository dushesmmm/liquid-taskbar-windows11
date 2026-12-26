// Эверест с Кала-Паттар. Каждая гора: силуэт по опорным точкам + рёбра-складки + размытый эрозией рельеф с настоящей нормалью и боковым светом.
// Слои считаются спереди назад, закрытое не красится. Около 30 вызовов noise на точку, на краях гор до 40.
export default `
// Силуэты по 14 точек: Нупцзе, Западное плечо, Эверест, Лхоцзе, дальний хребет.
const vec2 PT[70]=vec2[70](
vec2(-.15,-.30),vec2(.02,-.13),vec2(.10,-.03),vec2(.17,.055),vec2(.235,.105),vec2(.29,.165),vec2(.335,.225),vec2(.375,.285),vec2(.41,.262),vec2(.455,.212),vec2(.53,.198),vec2(.63,.150),vec2(.78,.105),vec2(1.8,-.10),
vec2(-1.8,-.15),vec2(-.95,0.),vec2(-.84,.045),vec2(-.74,.10),vec2(-.645,.158),vec2(-.56,.192),vec2(-.49,.20),vec2(-.42,.186),vec2(-.35,.15),vec2(-.28,.108),vec2(-.20,.05),vec2(-.10,-.02),vec2(.05,-.12),vec2(.30,-.30),
vec2(-1.,-.2),vec2(-.60,.03),vec2(-.46,.115),vec2(-.37,.178),vec2(-.30,.232),vec2(-.235,.285),vec2(-.185,.325),vec2(-.15,.352),vec2(-.122,.343),vec2(-.095,.322),vec2(-.04,.272),vec2(.03,.215),vec2(.10,.172),vec2(.40,.05),
vec2(-.3,-.1),vec2(0.,.10),vec2(.09,.165),vec2(.13,.195),vec2(.165,.212),vec2(.195,.238),vec2(.215,.25),vec2(.24,.236),vec2(.27,.228),vec2(.30,.205),vec2(.40,.15),vec2(.50,.10),vec2(.60,0.),vec2(.90,-.2),
vec2(-1.8,.02),vec2(-.98,.06),vec2(-.90,.10),vec2(-.83,.085),vec2(-.77,.13),vec2(-.72,.155),vec2(-.68,.135),vec2(-.60,.10),vec2(-.40,0.),vec2(.50,.02),vec2(.68,.12),vec2(.78,.17),vec2(.86,.135),vec2(1.8,.05));
// Рёбра, что спускаются к зрителю: верх xy, низ zw. По 5 на гору.
const vec4 SP[25]=vec4[25](
vec4(.375,.285,.33,-.12),vec4(.29,.165,.19,-.2),vec4(.455,.212,.48,-.2),vec4(.61,.16,.66,-.2),vec4(.80,.10,.87,-.2),
vec4(-.49,.20,-.41,-.2),vec4(-.645,.158,-.63,-.2),vec4(-.84,.045,-.87,-.2),vec4(-.34,.145,-.23,-.12),vec4(-.20,.05,-.06,-.2),
vec4(-.15,.352,-.245,.10),vec4(-.105,.33,-.075,.05),vec4(-.01,.25,.06,.0),vec4(-.27,.255,-.40,.05),vec4(-.16,.20,-.165,-.05),
vec4(.215,.25,.20,0.),vec4(.13,.195,.07,0.),vec4(.27,.228,.31,0.),vec4(.40,.15,.45,0.),vec4(0.,.10,-.05,-.1),
vec4(-.72,.155,-.70,-.1),vec4(-.90,.10,-.94,-.1),vec4(.78,.17,.76,-.1),vec4(.66,.11,.60,-.1),vec4(-.60,.10,-.55,-.1));
vec3 tone(float t){t=clamp(t,0.,1.)*4.;vec3 s=vec3(0);float n=0.;for(int i=0;i<5;i++){float d=t-float(i),w=exp(-d*d*2.3);s+=uPal[i]*w;n+=w;}return s/n;}
// Шум вместе с производными: один вызов вместо трёх.
vec3 nd(vec2 p){vec2 i=floor(p),f=fract(p),u=f*f*f*(f*(f*6.-15.)+10.),g=30.*f*f*(f*(f-2.)+1.);
  float a=hash(i),b=hash(i+vec2(1,0)),c=hash(i+vec2(0,1)),d=hash(i+vec2(1,1)),k=a-b-c+d;
  return vec3(a+(b-a)*u.x+(c-a)*u.y+k*u.x*u.y,g.x*(b-a+k*u.y),g.y*(c-a+k*u.x));}
float jag(float x,float k){float i=floor(x),f=x-i;return mix(hash(vec2(i,k)),hash(vec2(i+1.,k)),f*f*(3.-2.*f));}
// Острые макушки, седловины мягче.
float crag(float x,float k){return .36-abs(jag(x,k)-.5)-.5*abs(jag(x*2.3+3.1,k)-.5)-.28*abs(jag(x*5.3+1.7,k)-.5)-.15*abs(jag(x*11.7+5.,k)-.5);}
float prof(float x,int s){float y=-1.;for(int i=0;i<13;i++){vec2 a=PT[s+i],b=PT[s+i+1];if(x>=a.x&&x<b.x)y=mix(a.y,b.y,(x-a.x)/(b.x-a.x));}return y;}
// Яркость склона: m - номер слоя (0 и 1 - передние гребни, 2..6 - горы), dep - глубина под гребнем.
float slope(vec2 q,float dep,int m,float sd){
  float px=1./uRes.y,fm=float(m),near=m<2?1.:0.;
  vec2 w=vec2(noise(q*13.+fm*7.),noise(q*31.+fm*3.))-.5;
  float bend=(w.x*.040+w.y*.024)*min(1.,dep*9.);
  float best=9.,side=1.,id=0.,big=0.;
  if(m>1){for(int i=0;i<5;i++){vec4 s=SP[(m-2)*5+i];
    float v=clamp((s.y-q.y)/(s.y-s.w),0.,1.3),d=q.x+bend+(.010*sin(q.y*(31.+3.*float(i))+float(i)*2.4+fm)+.004*sin(q.y*83.+float(i)*5.))*min(1.,v*5.)-mix(s.x,s.z,v),e=abs(d)+max(0.,q.y-s.y)*1.4;
    if(i==0)big=d;if(e<best){best=e;side=d;id=float(i);}}}
  else side=0.;
  float sg=side<0.?-1.:1.,fold=side/(abs(side)+.006);
  // рельеф: гребешки шума, мелкие слабее там, где уже круто
  vec2 fr=m<2?vec2(5.,4.2):(m==4?vec2(15.,8.):vec2(17.,7.));
  float sh=m<2?0.:.36*sg;
  vec2 u=vec2((q.x+bend*.5+sh*q.y)*fr.x,q.y*fr.y)+vec2(id*5.3+sg*2.7+fm*11.+(m<2?sd:0.),fm*4.1),r=vec2(1,0),g=vec2(0),gs=vec2(0);
  float h=0.,a=1.,f=1.;
  for(int i=0;i<6;i++){
    vec3 n=nd(vec2(u.x*r.x-u.y*r.y,u.x*r.y+u.y*r.x)*f+float(i)*3.7);
    float s=n.x*2.-1.,k=-2.*s/sqrt(s*s+(m<2?.09:.006)),z=a/(1.+.45*dot(g,g))*smoothstep(1.6,4.,uRes.y/(f*fr.x));
    vec2 l=vec2(n.y*r.x+n.z*r.y,-n.y*r.y+n.z*r.x)*k*z;
    g+=l;gs+=l*(i<2?1.:(i<4?.45:.12));h+=(1.-abs(s))*z/f;
    a*=.86;f*=2.03;r=vec2(r.x*.88-r.y*.475,r.x*.475+r.y*.88);}
  g=vec2(g.x,g.x*sh+g.y*.55);gs=vec2(gs.x,gs.x*sh+gs.y*.55);
  // главный гребень делит гору на свет и тень, боковые рёбра только гранят
  vec2 base=vec2(-(.85*big/(abs(big)+.005)+.48*fold),-.75);
  vec3 L=normalize(vec3(.80,.38,.42));
  vec3 nr=normalize(vec3(-(base+g*.62),1.)),ns=normalize(vec3(-(base*vec2(.9,1.)+gs*.42),1.));
  float lr=max(0.,dot(nr,L)),ls=max(0.,dot(ns,L));
  // снег держится в кулуарах и на полках, скала - на рёбрах и крутизне
  float bias=m==4?-.20:(m==3?.62:(m==2?.42:(m<2?-.25:.35)));
  float strata=noise(vec2(q.x*(m==4?13.:7.)+3.+q.y*9.,(q.y+q.x*.20+w.x*.045+w.y*.02)*(m==4?92.:38.)));
  float sn=bias+(.95-h)*.75+(nr.y-.35)*1.1+(strata-.5)*(m==4?1.6:.5)-.25*length(g)*.4;
  sn=smoothstep(.02,.34,sn);
  // солнце низко: долины уже в тени
  float sun=smoothstep(-.10,.13,q.y+w.x*.10+(h-.8)*.05+.02*sin(sd));
  if(m<2)sun=.22;
  lr=smoothstep(.12,.95,lr)*sun;ls=smoothstep(.22,.98,ls)*sun;
  float rock=mix(.045,m==4?.54:.56,lr)+(strata-.5)*(m==4?.13:.05)*(.3+lr),snow=mix(m==4?.20:.25,m==4?.90:.98,ls);
  float v=mix(rock,snow,sn);
  v+=exp(-dep*70.)*(.05+.10*uBass)*(sg>0.?1.:.35)*(1.-near);
  return near>.5?mix(.02,.30,v):v;
}
vec3 scene(vec2 p){
  float px=1./uRes.y,sd=floor(uSeed)*11.7,T=1.;
  vec2 glow=vec2(.62+.10*sin(sd),.02);
  vec3 c=vec3(0);
  float hz=.40+.10*exp(-abs(p.x-glow.x)*2.)+.04*uMid;
  // облака в долине
  // каждая октава повёрнута и сдвинута предыдущей, иначе видна клетка шума
  vec2 cq=vec2(p.x*2.3-uTime*.010+sd,p.y*4.6);
  float n1=noise(vec2(cq.x*.92-cq.y*.39,cq.x*.39+cq.y*.92));cq+=(n1-.5)*vec2(.5,.35);
  float n2=noise(vec2(cq.x*1.5+cq.y*1.5,cq.y*1.6-cq.x*1.4)+vec2(-uTime*.012,7.));cq+=(n2-.5)*vec2(.22,-.2);
  float n3=noise(vec2(cq.x*4.1-cq.y*2.2,cq.x*2.1+cq.y*4.3)+vec2(-uTime*.02,3.)),n4=noise(vec2(cq.x*6.+cq.y*7.4,cq.y*7.-cq.x*6.6)+vec2(-uTime*.03,9.));
  float n5=noise(vec2(cq.x*17.-cq.y*9.,cq.x*8.+cq.y*18.)+vec2(-uTime*.04,1.));
  vec2 cu=cq+vec2(.16,.26);
  float cf=n1*.40+n2*.27+n3*.17+n4*.10+n5*.06,up=noise(vec2(cu.x*.92-cu.y*.39,cu.x*.39+cu.y*.92))*.45+noise(vec2(cu.x*1.5+cu.y*1.5,cu.y*1.6-cu.x*1.4)+vec2(-uTime*.012,7.))*.33+.11;
  float sea=smoothstep(-.01,.10,-.150-p.y+(cf-.5)*.75+.05*abs(p.x));
  float seaV=.25+.27*smoothstep(-.20,.24,cf-up)+.12*(cf-.5)+.10*exp(-abs(p.x-glow.x)*1.8)+.05*uMid;
  for(int m=0;m<7;m++){
    if(T<.004)break;
    if(m==2){ // море облаков между передними гребнями и горами
      c+=T*sea*tone(seaV-.16*smoothstep(-.2,-.42,p.y));T*=1.-sea;}
    if(m==4&&p.x>-.17&&T>.01){ // снежный флаг
      vec2 e=p-vec2(-.15,.350);float x=max(e.x,0.),wd=.008+x*.15;
      float cy=.10*x+.018*sin(x*13.-uTime*.5)*min(1.,x*6.);
      vec2 fq=vec2(x*8.-uTime*.55,(e.y-cy)*24.-x*5.);
      float f=noise(fq)*.6+noise(fq*vec2(2.3,2.)+vec2(-uTime*.35,5.))*.4;
      float y=(e.y-cy)/wd+(f-.5)*1.5*min(1.,x*14.);
      float fl=exp(-y*y*1.6)*smoothstep(-.008,.012,e.x)*exp(-x*(3.6-1.2*uBass))*smoothstep(.60,.22,x)*(.40+.85*f);
      fl=clamp(fl*(.95+.35*uBass),0.,.92);
      c+=T*fl*tone(.42+.50*smoothstep(0.,.75,fl)+.08*f);T*=1.-fl;}
    float h=0.,am=0.;
    if(m<2){float b=m==0?-.455:-.335,k=sd+float(m)*5.;
      h=b+(m==0?.20:.13)*pow(abs(p.x+(m==0?.08:-.10)),1.5)+(jag(p.x*2.6+k,k)-.5)*(m==0?.07:.085)+crag(p.x*7.+k,k)*.075;}
    else{h=prof(p.x,(m-2)*14);am=m==4?.016*smoothstep(.0,.10,abs(p.x+.15))+.004:(m==3?.012:.022);h+=crag(p.x*22.+float(m)*9.,float(m))*am;}
    float d=h-p.y,cov=smoothstep(-px,px,d*.75);
    if(cov>0.&&T>.004){
      float v=slope(p,max(d,0.),m,sd),fm=float(m);
      float air=m<2?(m==0?0.:.10):(m==2?.05:(m==3?.08:(m==4?.10:(m==5?.30:.58))));
      if(m>1)air=max(air,smoothstep(.16,-.17,p.y+(cf-.5)*.12)*.78);
      vec3 s=mix(tone(v),tone(hz-(m<2?.12:.06)),air);
      if(m<2)s*=m==0?.62:.85;
      c+=T*cov*s;T*=1.-cov;}
  }
  if(T>.004){ // небо
    float y=clamp((p.y+.05)/.55,0.,1.),ds=length((p-glow)*vec2(.8,1.25));
    float t=mix(.50,.06,pow(y,.80))+.20*exp(-ds*2.6)*(1.+.25*uBass);
    vec2 q=vec2(p.x*1.3-uTime*.006+sd*1.3,p.y*7.-p.x*.9);
    float ci=noise(q)*.5+noise(q*vec2(2.1,2.4)+4.)*.3+noise(q*vec2(4.6,5.7)+vec2(-uTime*.01,1.))*.2;
    ci=smoothstep(.48,.80,ci)*smoothstep(.02,.18,p.y);
    vec3 s=tone(t+ci*.13);
    vec2 g=p*50.,i=floor(g);float sh=hash(i+sd),r=hash(i+91.);
    float st=step(.90,sh)*smoothstep(.07+.05*r,0.,length(fract(g)-.5-(vec2(r,hash(i+37.))-.5)*.7));
    s+=tone(1.)*st*smoothstep(.16,.46,p.y)*(1.-ci)*(.35+.2*sin(uTime*(.5+r)+r*40.)+.4*uHigh);
    c+=T*s;}
  // под плашкой чуть темнее, чтобы белый текст читался
  c*=1.-.20*exp(-pow(abs(p.x)/.30,4.)-pow(abs(p.y)/.16,4.));
  c*=1.-.18*smoothstep(.55,1.05,length(p*vec2(.95,1.15)));
  return c+dither();
}`;
