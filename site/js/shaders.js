// Все координаты в точках страницы, y вниз. Стекло, тень и кромка - числа из src/Graphics/Island.cs и Baked.cs.
export const FULL = `#version 300 es
void main(){vec2 p=vec2(gl_VertexID==1?3.:-1.,gl_VertexID==2?3.:-1.);gl_Position=vec4(p,0,1);}`;

export const QUAD = `#version 300 es
uniform vec4 uBox;uniform vec2 uView;out vec2 vP;
void main(){vP=uBox.xy+vec2(gl_VertexID&1,gl_VertexID>>1)*uBox.zw;vec2 c=vP/uView*2.-1.;gl_Position=vec4(c.x,-c.y,0,1);}`;

// Заготовка фонов: та же, под которую писались сцены в src/Wallpaper/Shaders.
export const scene = glsl => `#version 300 es
precision highp float;precision highp int;out vec4 frag;
uniform vec2 uRes;uniform float uTime,uBass,uMid,uHigh,uSeed;uniform vec3 uPal[5];uniform vec3 uPart;
float hash(vec2 p){vec3 q=fract(vec3(p.xyx)*.1031);q+=dot(q,q.yzx+33.33);return fract((q.x+q.y)*q.z);}
float noise(vec2 p){vec2 i=floor(p),f=fract(p);f=f*f*f*(f*(f*6.-15.)+10.);return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);}
float fbm(vec2 p){float s=0.,a=.5;for(int i=0;i<4;i++){s+=a*noise(p);p=mat2(1.6,1.2,-1.2,1.6)*p;a*=.5;}return s;}
vec3 pal(float t){t=clamp(t,0.,1.)*4.;int i=int(min(floor(t),3.));return mix(uPal[i],uPal[i+1],smoothstep(0.,1.,t-float(i)));}
float dither(){return (hash(gl_FragCoord.xy+fract(uTime)*61.)-.5)/255.;}
${glsl}
void main(){vec2 p=(gl_FragCoord.xy-.5*uRes)/uRes.y*uPart.z+uPart.xy;frag=vec4(clamp(scene(p),0.,1.),1.);}`;

/** Обычная картинка стола, когда живые обои выключены. */
export const PLAIN = `vec3 scene(vec2 p){float d=length(p-vec2(.25,-.55));vec3 c=mix(vec3(.33,.43,.58),vec3(.10,.13,.21),smoothstep(.1,1.35,d));return c+.05*smoothstep(.02,0.,abs(d-.62))*(1.-d)+dither();}`;

const HEAD = `#version 300 es
precision highp float;in vec2 vP;out vec4 frag;uniform vec2 uView;uniform float uDpr;uniform sampler2D uTex;
float box(vec2 q,vec2 h,float r){vec2 d=abs(q)-h+r;return length(max(d,0.))+min(max(d.x,d.y),0.)-r;}
`;

/** Картинка во весь стол. uFlip=1 - она нарисована видеокартой и лежит вверх ногами. */
export const COPY = HEAD + `uniform float uFlip,uAlpha;
void main(){vec2 u=vP/uView;frag=texture(uTex,uFlip>.5?vec2(u.x,1.-u.y):u)*uAlpha;}`;
/** Картинка в своём прямоугольнике: содержимое плашки. */
export const SPOT = HEAD + `uniform vec4 uSpot;uniform float uAlpha;
void main(){frag=texture(uTex,(vP-uSpot.xy)/uSpot.zw)*uAlpha;}`;

/** Окно с тенью. uClip - островок, в котором окно тонет: ниже его верхней кромки видно только то, что внутри. */
export const WINDOW = HEAD + `uniform vec4 uPane,uClip;uniform float uScale,uAlpha,uClipR,uSink,uRound,uFlip;
void main(){
  vec2 q=vP-uPane.xy;float d=box(q,uPane.zw,uRound*uScale),m=clamp(.5-d*uDpr,0.,1.);
  float s=1.-smoothstep(-16.,38.,box(q-vec2(0,12)*uScale,uPane.zw,uRound*uScale)/uScale);
  vec2 u=clamp(q/uPane.zw*.5+.5,0.,1.);vec3 c=texture(uTex,uFlip>.5?vec2(u.x,1.-u.y):u).rgb;
  c=mix(c,vec3(1),.13*clamp(1.4-abs(d+.7),0.,1.));
  float e=1.;
  if(uSink>0.)e=max(clamp(.5-box(vP-uClip.xy,uClip.zw,uClipR)*uDpr,0.,1.),step(vP.y,uClip.y-uClip.w));
  frag=vec4(c*m,m+.5*s*s*(1.-m)*(1.-uSink))*e*uAlpha;
}`;

export const GLASS = HEAD + `uniform vec4 uPane,uTint;uniform float uRound,uBlur,uAlpha,uShadow;uniform int uTaps;
const vec2 SUN=normalize(vec2(-.55,-.83));
vec3 at(vec2 p,float l){vec2 u=clamp(p/uView,vec2(.001),vec2(.999));return textureLod(uTex,vec2(u.x,1.-u.y),l).rgb;}
void main(){
  vec2 q=vP-uPane.xy,h=uPane.zw;float d=box(q,h,uRound),in_=clamp(.5-d*uDpr,0.,1.);
  // Линза: чем ближе к краю, тем сильнее картинка растянута от середины.
  float k=1.-clamp(-d,0.,16.)/16.;vec2 p=uPane.xy+q*max(1.-22.*k*k/h,0.);
  vec3 c;
  if(uBlur<.5)c=at(p,k*log2(1.+uDpr));
  else{c=vec3(0);float l=log2(max(1.,uBlur*uDpr*.42));for(int i=0;i<uTaps;i++){float a=float(i)*2.39996,r=sqrt((float(i)+.5)/float(uTaps))*uBlur;c+=at(p+r*vec2(cos(a),sin(a)),l);}c/=float(uTaps);}
  c=mix(c,uTint.rgb,uTint.a);
  vec2 e=vec2(.5,0),n=normalize(vec2(box(q+e.xy,h,uRound)-box(q-e.xy,h,uRound),box(q+e.yx,h,uRound)-box(q-e.yx,h,uRound))+1e-6);
  float f=dot(n,SUN),w=.22+.73*pow(max(0.,f),1.6)+.38*pow(max(0.,-f),2.);
  c=mix(c,vec3(1),w*max(clamp(1.3-abs(d+.8)*1.15,0.,1.),d<0.?.3*exp(d/3.2):0.));
  float s=1.-smoothstep(-16.,26.,box(q-vec2(0,7),h,uRound));
  s=min(1.,uShadow*s*s+.12*exp(-max(0.,d)/1.6))*(1.-in_);
  frag=vec4(c*in_,in_+s)*uAlpha;
}`;
