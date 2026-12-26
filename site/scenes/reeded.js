// Рифлёное стекло: за гранями плывут диски и полоса. Всё считается одним числом - тоном палитры, поэтому цвета не грязнятся.
export default `
float ball(vec2 q,vec2 c,float r,float b){return smoothstep(-b,b,r-length(q-c));}
// тон света за стеклом: 0 - самый тёмный цвет обложки, 1 - самый яркий. b - насколько стекло мутит в этом месте
float behind(vec2 q,float b){
  float t=uTime*.045,s=uSeed*2.399,m=sin(s*1.7)>0.?1.:-1.,n=sin(s*2.9+1.)>0.?1.:-1.; // m, n - зеркальные расстановки для части песен
  q.x*=m;
  vec2 a=vec2(.40+.09*sin(t+s),n*.10+.06*cos(t*.8+s*1.3)),c=vec2(-.52+.08*cos(t*.7+s),-n*.20+.06*sin(t*.9+s*.7));
  float ra=.33+.02*sin(s*2.1)+.006*uBass,rc=.215+.02*cos(s*1.9)+.004*uBass;
  float v=.07+.10*smoothstep(-.6,.6,q.y+q.x*.25);
  vec2 g=q-vec2(-.55+.12*sin(t*.6+s),.42);v+=.26*exp(-dot(g,g)*4.5);
  g=q-vec2(.10+.15*cos(t*.5+s),-.55);v+=.24*exp(-dot(g,g)*6.);
  g=q-a;v+=(.24+.05*uBass)*exp(-max(length(g)-ra,0.)*6.5);     // ореол большого диска
  // широкая наклонная полоса: один край чёткий, другой тает
  float an=.62+.10*sin(t*.5+s),d=dot(q-vec2(-.16+.10*sin(t*.55+s*1.1),0.),vec2(cos(an),sin(an)));
  v+=.34*smoothstep(-b,b,d)*exp(-max(d,0.)*5.5)*(.75+.5*q.y);
  // большой диск: свет сверху справа, низ уходит в тень
  float k=dot(q-a,vec2(.50,.86))/ra;
  v=mix(v,.50+.36*k+.10*k*abs(k),ball(q,a,ra,b));
  // малый диск освещён с другой стороны
  k=dot(q-c,vec2(-.80,.60))/rc;
  v=mix(v,.42+.34*k,ball(q,c,rc,b));
  return v;}
vec3 scene(vec2 p){
  float w=max(floor(uRes.y*.058+.5),8.)/uRes.y;                // грань в целых точках экрана: рёбра одинаковые
  float calm=exp(-dot(p*vec2(2.7,4.),p*vec2(2.7,4.)));
  vec3 col=vec3(0);
  for(int i=0;i<4;i++){                                        // четыре пробы поперёк точки: рёбра и сдвиги без лесенки
    float x=p.x+(float(i)-1.5)*.25/uRes.y,id=floor(x/w),u=(x/w-id)*2.-1.,e=abs(u);
    float bend=u*(.55+.45*u*u);                                // у ребра грань круче и тянет картинку дальше
    vec2 q=vec2((id+.5)*w+bend*w*(1.95+.12*uMid),p.y);
    float v=behind(q,.007+.022*u*u);
    v=min(v,mix(1.,.56,calm));
    float tone=v*(1.+.10*u)-.05*e*e*e;
    vec3 c=pal(tone)*(.80+.42*v);
    c*=1.-.30*pow(max(u,0.),7.)-.10*pow(max(-u,0.),12.);  // тень у правого ребра
    float h1=(u+.86)/.055,h2=(u-.50)/.20,hi=exp(-h1*h1)+.22*exp(-h2*h2);
    c+=pal(v+.30)*hi*(.06+.40*v)*(1.+.35*uHigh)*(1.-.45*calm);
    col+=c*.25;
  }
  col*=1.-.22*dot(p*vec2(.62,1.),p*vec2(.62,1.));
  col=col/(1.+.10*col*col);
  return col+dither();}
`;
