// Сияние: каждая занавесь - лента, сложенная складками. Для столбца экрана ищем все места, где лента его пересекает; на сгибах свет копится сам.
export default `
const float SHORE=-.285;
const int SEG=22;
// сдвиг по высоте, наклон низа, длина лучей, сила
const vec4 CUR[3]=vec4[3](vec4(-.075,.13,.40,1.),vec4(.085,-.10,.34,.55),vec4(-.150,.03,.17,.42));
vec4 wave(int i){                                             // размах и частота двух складок
  if(i==0)return vec4(.330,4.9,.050,10.3);
  if(i==1)return vec4(.270,5.7,.034,11.5);
  return vec4(.085,7.7,.020,12.);}
vec2 phase(int i){float f=float(i),t=uTime;return vec2(uSeed*2.17+f*2.4+.6*sin(t*.031+f)+t*.020,uSeed*3.31+f*1.7-t*.037);}
float ribX(float s,vec4 w,vec2 h){return s+w.x*sin(s*w.y+h.x)+w.z*sin(s*w.w+h.y);}
float ribD(float s,vec4 w,vec2 h){return 1.+w.x*w.y*cos(s*w.y+h.x)+w.z*w.w*cos(s*w.w+h.y);}
vec3 curtain(vec2 p,int i,float soft){
  vec4 w=wave(i),c=CUR[i];vec2 h=phase(i);float f=float(i),t=uTime;
  float R=.5*uRes.x/uRes.y+.42,ds=2.*R/float(SEG),w0=.010+soft;
  float x=p.x*(1.+.34*p.y)-.07*p.y;                           // лучи чуть сходятся кверху
  vec3 col=vec3(0);float s0=-R,x0=ribX(s0,w,h);
  for(int k=0;k<SEG;k++){
    float s1=s0+ds,x1=ribX(s1,w,h);
    float cov=abs(smoothstep(-w0,w0,x1-x)-smoothstep(-w0,w0,x0-x));
    if(cov>.001){
      float g=x1-x0,s=s0+ds*clamp((x-x0)*g/(g*g+1e-5),0.,1.),d=ribD(s,w,h);
      s+=clamp((x-ribX(s,w,h))*d/(d*d+.08),-ds*.5,ds*.5);d=ribD(s,w,h);
      float turn=.85*sin(s*w.y+h.x)-.30*cos(s*w.y+h.x);        // правый сгиб к нам и висит ниже, левый уходит вглубь
      float low=c.x+c.y*s-.060*turn+.020*sin(s*2.3+h.y)+.013*sin(s*w.w+h.y+1.)+.007*sin(s*19.-t*.05+f);
      float y=p.y-low,open=smoothstep(.05,.9,abs(d));
      float big=noise(vec2(s*5.+f*17.+uSeed*7.,t*.05)),ray=noise(vec2(s*30.+t*.05+f*31.,t*.09+uSeed*5.)),rx=noise(vec2(x*25.-t*.045+f*13.+uSeed*9.,t*.07)),fine=noise(vec2(x*72.+t*.06+f*7.,t*.12+uSeed*3.));
      float flat1=smoothstep(.5,1.7,d);ray=mix(ray,rx,flat1*.85); // на растянутых полотнах лучи считаем по экрану, иначе они расплываются
      float gate=.28+.72*smoothstep(.22,.72,noise(vec2(s*1.5+f*5.+uSeed*3.7,t*.022)));
      float len=c.z*(.50+.60*big+(.45+.40*flat1)*(ray-.5)*open)*(1.+.08*uBass);
      float u=max(y,0.)/len;
      float body=smoothstep(-.012-soft,.030+soft,y)*exp(-u*u*1.15)*(1.-.45*smoothstep(0.,.5,u));
      float rays=mix(1.,.36+1.12*ray+.42*(fine-.5),open*(.70+.20*uMid)*smoothstep(0.,.25,u+.10));
      float I=body*rays*gate/sqrt(d*d*.55+.17);I=cov*c.w*1.35*I/(1.+.42*I);
      float hem=exp(-pow(max(y,0.)/.030,1.5))*(1.-smoothstep(0.,.05,soft)*.8);                // яркая кромка снизу
      col+=pal(.74-.50*smoothstep(0.,1.15,u)+.06*(ray-.5)-.07*f)*I*(.80+.55*hem*(1.+.3*uHigh));
    }
    s0=s1;x0=x1;
  }
  return col;}
vec3 stars(vec2 p){
  vec3 c=vec3(0);
  for(int k=0;k<2;k++){
    float z=k==0?26.:58.;vec2 q=p*z+float(k)*37.+uSeed*11.,id=floor(q),o=vec2(hash(id+3.1),hash(id+7.7))*.7+.15;
    float n=hash(id+19.3),r=length(q-id-o)/z*1080.;
    float m=smoothstep(k==0?.80:.74,1.,n);
    float tw=.75+.25*sin(uTime*(.5+n*1.3)+n*90.);
    c+=pal(.80+.2*hash(id+5.))*m*tw*(k==0?exp(-r*r*.45)*.95:exp(-r*r*.9)*.60)*(1.+.3*uHigh);
  }
  return c;}
vec3 sky(vec2 p,float soft){
  float e=p.y-SHORE;
  vec3 c=mix(uPal[0]*.42,mix(uPal[0],uPal[1],.50)*.80,exp(-e*e*7.));
  float air=(p.y-.10-.10*p.x)/.26;c+=pal(.42)*.16*exp(-air*air);        // общий отсвет в воздухе
  c+=pal(.50)*.20*exp(-e*9.);
  if(soft<.001)c+=stars(p)*smoothstep(.02,.32,e)*smoothstep(.0,.05,max(abs(p.x)-.27,abs(p.y)-.17)); // под стеклом звёзд нет: край линзы тянет их в чёрточки
  vec3 a=curtain(p,1,soft*1.3+.010)+curtain(p,2,soft+.004)+curtain(p,0,soft);
  float calm=exp(-dot(p*vec2(2.7,5.),p*vec2(2.7,5.)));
  a*=(1.+.14*uBass)*(1.-.52*calm);
  return c+a*.92;}
float hill(float x,float k){ // высота гряды над водой
  float s=uSeed*5.3+k*23.;
  if(k<.5)return .016+.060*noise(vec2(x*1.9+s,1.))+.018*noise(vec2(x*6.+s,2.))+.005*noise(vec2(x*19.+s,3.));
  return -.022+.058*smoothstep(.25,1.05,abs(x+.10))+.030*noise(vec2(x*3.+s,1.))+.006*noise(vec2(x*17.+s,2.))+.0035*noise(vec2(x*70.+s,3.));}
vec3 land(vec2 p,vec3 c,float px){
  float y=p.y-SHORE;
  if(y<.11){
    float a=hill(p.x,0.),b=hill(p.x,1.);
    vec3 haze=mix(uPal[0]*.62,pal(.30)*.55,.55*exp(-max(y,0.)*34.)+.10);
    c=mix(c,haze,smoothstep(px,-px,y-a));
    c=mix(c,uPal[0]*.30,smoothstep(px,-px,y-b));
  }
  return c;}
vec3 scene(vec2 p){
  float px=1./uRes.y;vec3 col;
  if(p.y>SHORE){col=land(p,sky(p,0.),px);}
  else{
    float d=SHORE-p.y,z=.030/(d+.012);                        // z - даль воды
    vec2 r=vec2(p.x*7.,log(d+.02)*16.);
    float n=noise(r+vec2(uTime*.05,uTime*.10))-.5,m=noise(r*vec2(3.1,2.7)-vec2(uTime*.07,-uTime*.16))-.5;
    float k=smoothstep(0.,.20,d);
    vec2 q=vec2(p.x+(n*.020+m*.008)*k,SHORE+d*1.25+(n*.050+m*.022)*k);
    col=land(q,sky(q,.006+.05*k),px*2.5+.030*k);
    col=mix(uPal[0]*.35,col,.80-.25*k);
    col+=pal(.55)*.16*exp(-d/.006);                           // тонкий свет у берега
  }
  col*=1.-.30*smoothstep(.45,1.05,length(p*vec2(.85,1.1)));
  col=col/(1.+.16*col*col);
  return col+dither();}
`;
