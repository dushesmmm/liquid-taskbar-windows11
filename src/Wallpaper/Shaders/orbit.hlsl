// Орбита: планета входит в кадр дугой снизу. Сфера считается точно, облака лежат в её широте и долготе, свет падает сзади сверху.
#include "common.hlsl"

static const float2 PC=float2(.30,-1.13);static const float PR=1.17; // центр и радиус планеты
float clouds(float2 u,float s,float fine){ // x - долгота, y - широта; 0..1
  float t=uTime*.014;
  float a=fbm(float2(u.x*1.3+s,u.y*3.4-t)),b=fbm(float2(u.x*2.1-s*1.7+t,u.y*5.+7.3));
  float y=u.y+.16*(a-.47)+.05*(b-.47);
  float band=.62*vnoise(float2(y*8.+s*3.1,u.x*.35))+.38*vnoise(float2(y*19.-s*2.3,u.x*.5+4.));
  float wisp=fbm(float2(u.x*5.5+3.4*a+s,y*14.+3.2*b));
  return clamp(.5+(band-.5)*1.35+(wisp-.47)*.50*fine,0.,1.);}
float stars(float2 p,float n,float rare,float px,float s){ // сетка, в редкой клетке одна звезда
  float2 g=p*n,c=floor(g),k=c+s*17.;float h=hash(k);
  if(h>rare)return 0.;
  float2 o=.2+.6*float2(hash(k+31.7),hash(k+77.1));
  float m=hash(k+5.3),d=length(g-c-o)/n,w=px*(.62+.75*m*m);
  float tw=1.+(.16+.5*uHigh)*sin(uTime*(.7+1.6*m)+h*900.);
  return (.20+.95*m*m*m)*exp(-d*d/(w*w))*tw;}
float3 scene(float2 p){
  float px=1./uRes.y,s=uSeed*1.37;
  float3 L=normalize(float3(-.42+.14*sin(uSeed*2.1),.74,-.46));
  float2 q=p-PC;float r=length(q),d=r-PR;float2 dir=q/r;
  float calm=exp(-dot(p*float2(2.7,4.6),p*float2(2.7,4.6))),thin=1.-.78*smoothstep(.15,.75,calm); // в середине текст, там тише
  float az=smoothstep(.05,.97,dot(dir,normalize(L.xy)));       // где по краю стоит солнце
  float cover=smoothstep(px,-px,d);
  float3 col=((float3)(0));
  if(cover<1.){
    float neb=fbm(float2(dot(p,float2(.88,.47))*1.5+uTime*.008,dot(p,float2(-.47,.88))*3.2)+s*2.),band=dot(p,float2(-.47,.88))-.22+.16*(neb-.47);
    float milk=exp(-band*band*22.)*smoothstep(.05,.95,neb);
    col=pal(.03+.13*milk+.10*exp(-d*3.2)*az)*(.34+.55*milk+.5*exp(-d*3.)*az);
    float st=stars(p,15.,.40,px*1.1,s)+stars(p+3.1,47.,.10+.75*milk,px*.72,s+4.)*.42;
    col+=lerp(pal(.78),((float3)(1)),.35)*st*(1.-.75*exp(-d*7.)*az)*(1.-.5*calm);
    col+=pal(.95)*meteor(p);
    float2 mc=float2(.56+.05*sin(uSeed*4.7),.285+.035*sin(uSeed*3.3));float mr=.047; // луна
    float2 m=(p-mc)/mr;float ml=length(m),mk=smoothstep(px,-px,(ml-1.)*mr);
    if(ml<4.){
      float3 mn=float3(m,sqrt(max(1.-ml*ml,0.)));
      float sea=fbm(m*1.5+s+9.),md=smoothstep(-.08,.70,dot(mn,normalize(float3(L.xy,.02)))+.07*(sea-.47));
      col=lerp(col,pal(.06)*.55+pal(.30+.58*md+.25*(sea-.47))*md*1.05,mk);
      col+=pal(.55)*exp(-max(ml-1.,0.)*1.9)*.07*(1.-mk);
    }
    float b=1.+.25*uBass,o=max(d,0.);                          // воздух снаружи: нить, слой, дымка
    float3 air=pal(.90)*exp(-o/.0035)*.62*thin+pal(.66)*exp(-o/(.013*b))*.55+pal(.48)*exp(-o/(.050*b))*.34+pal(.36)*exp(-o/.17)*.20;
    col+=air*(.07+.93*az)*(1.-.35*calm);
  }
  if(cover>0.){
    float z=sqrt(max(1.-min(r*r/(PR*PR),1.),0.));float3 n=float3(q/PR,z);
    float3 A=normalize(float3(.30,.58,-.76)),X=normalize(cross(A,float3(0,.76,.58))),F=cross(X,A); // ось и лицевая долгота
    float2 u=float2(atan2(dot(n,X),dot(n,F))+uTime*.016,asin(clamp(dot(n,A),-1.,1.)));
    float fine=smoothstep(.04,.40,z),h=clouds(u,s,fine);
    float2 to=float2(dot(L,X),dot(L,A));
    float rel=(h-clouds(u+to*.012,s,fine))*fine;               // бок облаков, обращённый к солнцу
    float nl=dot(n,L),day=smoothstep(-.10,.80,nl+rel*.35*smoothstep(-.2,.2,nl))*(1.-.32*calm);
    float tone=.14+.56*h;
    float3 c=pal(tone*(.10+1.02*day)+rel*.45*day)*(.16+.98*day-.12*day*day)*(1.+rel*1.1*day);
    float f=1.-z,rim=f*f*f;                                    // воздух над краем изнутри
    c=lerp(c,pal(.62),.55*rim*(.10+.90*az));
    c+=pal(.86)*exp(-max(-d,0.)/.0050)*.75*thin*(.08+.92*az)*(1.+.25*uBass);
    c+=pal(.46)*exp(-max(-d,0.)/.050)*.30*(.08+.92*az);
    c*=1.-.12*calm;
    col=lerp(col,c,cover);
  }
  col=col/(1.+.12*col*col);
  return col+dither();}

float4 main(float4 at : SV_Position) : SV_Target
{
    gPixel = at.xy;
    float2 p = float2(at.x - .5 * uRes.x, .5 * uRes.y - at.y) / uRes.y; // от середины экрана, вверх плюс, высота экрана 1
    return float4(saturate(scene(p)), 1.);
}
