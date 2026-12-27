// Стекло плашки на обоях: чистое, матовое и толстое. Перевод src/Wallpaper/Shaders/{glass,clear,frost,thick}.hlsl.
export const CARD_GLASS = `#version 300 es
precision highp float;in vec2 vP;out vec4 frag;uniform vec2 uView;uniform sampler2D uTex;
uniform vec4 uPlate;uniform float uRound,uUnit,uTexel,uEdge,uAlpha;uniform int uKind;
// uUnit - точек стола в точке плашки, uTexel - пикселей фона в ней же, uEdge - пикселей экрана.
float sq(float x){return x*x;}
vec2 at(vec2 q){vec2 u=clamp((uPlate.xy+vec2(q.x,-q.y)*uUnit)/uView,.001,.999);return vec2(u.x,1.-u.y);}
vec3 tap(vec2 q,float l){return textureLod(uTex,at(q),max(l,0.)).rgb;}
float box(vec2 q,vec2 h,float r){vec2 d=abs(q)-h+r;return length(max(d,0.))+min(max(d.x,d.y),0.)-r;}
vec4 shape(vec2 q,vec2 h,float r){
  float R=min(r*1.5,min(h.x,h.y)),p=.6931/-log(1.-.2929*min(r/R,1.));
  vec2 a=abs(q)-h+R,s=vec2(q.x<0.?-1.:1.,q.y<0.?-1.:1.);float m=max(a.x,a.y);
  if(m<=0.)return vec4(m-R,a.x>a.y?vec2(s.x,0):vec2(0,s.y),R);
  vec2 w=max(a,1e-5)/m,e=pow(w,vec2(p-1.));float k=dot(e,w);vec2 g=e/pow(k,1.-1./p);float l=length(g);
  return vec4((m*pow(k,1./p)-R)/l,s*g/l,R);}
float bend(float t,float b,float H,float z,float e){
  float u=1.-clamp(t/b,0.,1.),k=max(1.-pow(u,e),.002),y=pow(k,1./e),s=H/b*pow(u,e-1.)*y/k,si=s/sqrt(1.+s*s)/1.5,tr=si/sqrt(1.-si*si);
  return (H*y+z)*(s-tr)/(1.+s*tr);}
float squeeze(float a,float b){return clamp(log2(max(1.,abs(a-b)*uTexel*.8)),0.,4.);}
float luma(vec3 c){return dot(c,vec3(.2126,.7152,.0722));}
vec3 sat(vec3 c,float k){return max(mix(vec3(luma(c)),c,k),0.);}
vec3 calm(vec3 c,float lo,float hi){vec3 g=c/max(max(c.r,max(c.g,c.b)),.01);return c*mix(vec3(lo),hi*mix(vec3(1),g,.5),smoothstep(.3,1.,luma(c)));}
float lineAt(float t,float c,float w){return exp(-sq((t-c)/w));}
vec2 lit(vec2 q,vec2 h,vec2 n){float a=dot(normalize(n+.75*q/h),vec2(-.5523,.8337));return vec2(smoothstep(.15,1.,a),smoothstep(.3,1.,-a));}
float shade(vec2 q,vec2 h,float r,vec2 o,float w){return 1.-smoothstep(-.35*w,w,box(q-o,h,r));}
vec3 under(vec3 c,float a){return c*mix(vec3(1),.25+.6*c,a);}
vec3 split(vec2 q,vec2 n,float s,float ca,float l){return vec3(tap(q-n*s*(1.-ca),l).r,tap(q-n*s,l).g,tap(q-n*s*(1.+ca),l).b);}
vec3 fog(vec2 q,float b){float l=log2(max(1.,b*uTexel*.34)),z=0.;vec3 s=vec3(0);
  for(int i=0;i<16;i++){float x=(float(i)+.5)/16.,a=float(i)*2.39996+.4,g=exp(-1.6*x);s+=g*tap(q+b*sqrt(x)*vec2(cos(a),sin(a)),l);z+=g;}return s/z;}
void main(){
  vec2 q=vec2(vP.x-uPlate.x,uPlate.y-vP.y)/uUnit,h=uPlate.zw;float r=uRound;
  vec4 f=shape(q,h,r);float d=f.x,px=1./uEdge,t=max(-d,0.);vec2 n=f.yz;bool thick=uKind==2,frost=uKind==1;
  vec3 base=tap(q,0.),o=base;
  if(thick){vec2 g=(q-vec2(h.x*.12,-h.y-6.))/vec2(h.x*.55,30.);float u=exp(-dot(g,g));
    vec3 a=under(o,.72*shade(q,h,r,vec2(4,-22),66.)+.35*shade(q,h,r,vec2(0,-3),10.));o=a+(o*.95+.12)*u*.9*(1.1-luma(o));}
  else o=under(o,.55*shade(q,h,r,vec2(0,-12),46.)+.3*shade(q,h,r,vec2(0,-2),9.));
  vec3 c=vec3(0);vec2 k=lit(q,h,n);
  if(d<px){
    if(thick){
      float b=min(min(f.w*.97,h.y*.8),70.),s=bend(t,b,b,34.,2.3),l=squeeze(s,bend(t+px,b,b,34.,2.3));s*=1.-smoothstep(.3,.95,t/b);
      vec2 v=q*.88;c=split(v,n,s,.09*smoothstep(0.,20.,s),l);float x=clamp(t/b,0.,1.),i=1.-x,w=max(1.3,.75*px);
      c=mix(c,tap(v-n*(b*1.5+t*2.2),2.5+uTexel),.5*smoothstep(0.,.12,x)*i*i*i);c=calm(sat(c,1.14),.92,.5);
      c*=1.-.34*exp(-t/12.)*(1.-.7*k.x);vec3 e=mix(tap(q+n*34.,4.5),vec3(1),.6);
      c+=e*((k.x*.95+k.y*.65+.14)*lineAt(t,w,w)+k.x*.22*lineAt(t,b*.19,b*.11)+k.y*.30*lineAt(t,b*.24,b*.14)+(k.x*.10+k.y*.14)*exp(-t/16.));
    }else{
      float b=min(min(f.w*.95,h.y*.6),frost?42.:46.),z=frost?36.:40.,s=bend(t,b,b*.85,z,3.),l=squeeze(s,bend(t+px,b,b*.85,z,3.)),w=max(1.1,.75*px);
      vec3 e=mix(tap(q+n*26.,4.),vec3(1),.62);
      if(frost){float m=smoothstep(0.,b*.32,t);c=mix(split(q,n,s,.07*smoothstep(0.,14.,s),max(l,1.8+uTexel)),fog(q-n*s,mix(10.,44.,m)),m);
        c=calm(sat(c,1.28),.86,.47)+.055;c*=1.-.16*exp(-t/7.)*(1.-.6*k.x);
        c+=e*((k.x*.80+k.y*.50+.17)*lineAt(t,w,w)+(k.x*.12+k.y*.16+.03)*exp(-t/10.));
      }else{c=split(q,n,s,.075*smoothstep(0.,14.,s),l);c=calm(sat(c,1.08),.9,.5);c*=1.-.26*exp(-t/7.)*(1.-.6*k.x);
        c+=e*((k.x*.85+k.y*.55+.13)*lineAt(t,w,w)+(k.x*.10+k.y*.16)*exp(-t/9.)+(k.y*.13+k.x*.05)*lineAt(t,b*.26,b*.10));}
    }
  }
  frag=vec4(clamp(mix(base,mix(o,c,clamp(.5-d*uEdge,0.,1.)),uAlpha),0.,1.),1.);
}`;
