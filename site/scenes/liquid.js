export default `
// Поле течения: x - фаза складок, y - медленное поле цвета. 3 noise на вызов.
vec2 flow(vec2 p){
  float t=uTime*.036, s=uSeed*7.31;
  vec2 q=p*1.15+vec2(s,-s*.6);
  vec2 n=vec2(noise(q+vec2(t*.7,3.1)),noise(q*1.1+vec2(8.7,-t*.6)))-.5;
  vec2 w=p+n*1.05;
  for(int i=1;i<4;i++){
    float k=float(i);
    w+=.24/k*sin(k*2.3*w.yx+vec2(t*1.7+s,2.1-t*1.3)+k*1.9);
  }
  float c=noise(w*1.25+vec2(-t*.5,s+4.));
  return vec2(w.x*.62+w.y*.95+n.x*.8+t*.35, c);
}
// Складка: долгий подъём и спад шириной w. Узкий спад - край струи, широкий - мягкая волна.
float fold(float x,float w){x=fract(x);return x<1.-w?smoothstep(0.,1.,x/(1.-w)):1.-smoothstep(0.,1.,(x-1.+w)/w);}
vec3 scene(vec2 p){
  const float e=.004;
  vec2 a=flow(p),b=flow(p+vec2(e,0)),d=flow(p+vec2(0,e));
  vec2 g=vec2(b.x-a.x,d.x-a.x)/e;
  float gl=length(g);
  float w=mix(.10,.62,smoothstep(.25,.7,noise(p*1.3+uSeed*3.7+uTime*.02)));
  w=min(sqrt(w*w+gl*gl*.00015),.8);
  float ph=a.x*1.15;
  float f=fold(ph,w);
  float f1=fold(ph+g.x*1.15*e,w),f2=fold(ph+g.y*1.15*e,w);
  vec2 df=vec2(f1-f,f2-f)/e;
  float base=smoothstep(.22,.78,a.y);
  float m=.06+.50*base+.40*f*(.55+.45*base);
  // Свет и тень сдвигают место в палитре, а не умножают цвет: тень оранжевого - красный, а не бурый.
  vec3 n=normalize(vec3(-df*.16,1.));
  vec3 l=normalize(vec3(-.45,.7,.62));
  float dif=clamp(dot(n,l)/l.z,.2,1.6)-1.;
  float mid=1.-smoothstep(.16,.62,length(p*vec2(1.,1.5)));
  m+=dif*(.13+.16*base)-.09*smoothstep(.45,1.1,length(p))+.03*uBass*f;
  m=max(m,0.); m=mix(m,.52*(1.-exp(-m/.44)),mid); // под белым текстом не ярче середины палитры
  vec3 c=pal(m);
  // шёлковый отлив на гребнях
  float sp=pow(max(0.,dot(n,normalize(l+vec3(0,0,1)))),24.);
  float body=smoothstep(.05,.45,m);
  c+=mix(uPal[3],uPal[2],.35)*(sp*(.13+.08*uMid)+pow(f,5.)*(.04+.07*uBass))*body*(1.-.5*mid);
  c+=uPal[4]*pow(sp,5.)*(.05+.06*uHigh)*body*(1.-.6*mid);
  return c+dither();
}`;
