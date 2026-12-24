// Обработка кадров ролика: затенение в углах (AO), глубина резкости, лёгкое свечение, цвет.
// Вход: кадры rgb24 + глубина float32 (строки снизу вверх), выход: rgb24 сверху вниз.
// fx W H файл.path от шаг [ao=.8] [dof=8] [bloom=.10] [exp=1.1] [con=.25] [sat=1.08] [vig=.16]
// .path: по строке на кадр: x y z курс наклон угол фокус
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <math.h>
#include <omp.h>
typedef float F;
static int W,H; static float NEAR_=.02f,FAR_=60.f;
static float opt(int c,char**v,const char*k,float d){size_t n=strlen(k);for(int i=6;i<c;i++)if(!strncmp(v[i],k,n)&&v[i][n]=='=')return atof(v[i]+n+1);return d;}
static inline float cl(float x,float a,float b){return x<a?a:x>b?b:x;}
static void blur1(F*a,F*t,int w,int h,int ch,float sig){ // гаусс, раздельный
  int r=(int)ceilf(sig*3);F k[256];F s=0;for(int i=-r;i<=r;i++){k[i+r]=expf(-i*i/(2*sig*sig));s+=k[i+r];}for(int i=0;i<=2*r;i++)k[i]/=s;
  #pragma omp parallel for
  for(int y=0;y<h;y++)for(int x=0;x<w;x++)for(int c=0;c<ch;c++){F v=0;for(int i=-r;i<=r;i++){int q=x+i;q=q<0?0:q>=w?w-1:q;v+=k[i+r]*a[(y*w+q)*ch+c];}t[(y*w+x)*ch+c]=v;}
  #pragma omp parallel for
  for(int y=0;y<h;y++)for(int x=0;x<w;x++)for(int c=0;c<ch;c++){F v=0;for(int i=-r;i<=r;i++){int q=y+i;q=q<0?0:q>=h?h-1:q;v+=k[i+r]*t[(q*w+x)*ch+c];}a[(y*w+x)*ch+c]=v;}
}
int main(int c,char**v){
  W=atoi(v[1]);H=atoi(v[2]);int f0=atoi(v[4]),st=atoi(v[5]);
  float ao=opt(c,v,"ao",.8f),dof=opt(c,v,"dof",8.f)/1000.f,bl=opt(c,v,"bloom",.10f),ex=opt(c,v,"exp",1.1f),con=opt(c,v,"con",.25f),sat=opt(c,v,"sat",1.08f),vig=opt(c,v,"vig",.16f);
  FAR_=opt(c,v,"far",60.f);
  int np=0,cap=8192;float(*P)[7]=malloc(sizeof(float)*7*cap);FILE*pf=fopen(v[3],"r");char ln[512];
  while(pf&&fgets(ln,512,pf)&&np<cap){int n=sscanf(ln,"%f %f %f %f %f %f %f",&P[np][0],&P[np][1],&P[np][2],&P[np][3],&P[np][4],&P[np][5],&P[np][6]);if(n<6)continue;if(n<7)P[np][6]=0;np++;}
  int N=W*H,w2=W/2,h2=H/2,w4=W/4,h4=H/4;
  unsigned char*in=malloc(N*3),*out=malloc(N*3);F*dr=malloc(N*4),*z=malloc(N*4),*L=malloc(N*12),*O=malloc(N*12),*A=malloc(w2*h2*4),*A2=malloc(w2*h2*4),*zh=malloc(w2*h2*4),*nr=malloc(w2*h2*12),*co=malloc(N*4),*B=malloc(w4*h4*12),*B2=malloc(w4*h4*12),*T=malloc(w4*h4*12);
  int tw=(W+15)/16,th=(H+15)/16;F*tm=malloc(tw*th*4),*tm2=malloc(tw*th*4);
  F lut[256];for(int i=0;i<256;i++){F s=i/255.f;lut[i]=s<=.04045f?s/12.92f:powf((s+.055f)/1.055f,2.4f);}
  static unsigned char dummy;static F og[8193];for(int i=0;i<=8192;i++){F l=i/8192.f;og[i]=255.f*(l<=.0031308f?l*12.92f:1.055f*powf(l,1/2.4f)-.055f);}
  (void)dummy;
  F sx[96],sy[96],sr[96];int S=88;for(int i=0;i<S;i++){F r=sqrtf((i+.5f)/S),a=i*2.39996323f;sx[i]=r*cosf(a);sy[i]=r*sinf(a);sr[i]=r;}
  int fi=0;
  while(fread(in,1,N*3,stdin)==(size_t)N*3&&fread(dr,4,N,stdin)==(size_t)N){
    int f=f0+fi*st;if(f>=np)f=np-1;fi++;float fov=P[f][5],zf=P[f][6];float fp=(H*.5f)/tanf(fov*.5f*M_PI/180);
    #pragma omp parallel for
    for(int y=0;y<H;y++){int s=(H-1-y)*W;for(int x=0;x<W;x++){int i=y*W+x,j=s+x;F d=dr[j];z[i]=NEAR_*FAR_/(FAR_-d*(FAR_-NEAR_));for(int k=0;k<3;k++)L[i*3+k]=lut[in[j*3+k]];}}
    if(zf<=0){ // фокус по центру кадра
      F m=1e9;for(int y=H*2/5;y<H*3/5;y+=8)for(int x=W*2/5;x<W*3/5;x+=8)if(z[y*W+x]<m)m=z[y*W+x];zf=m;}
    // ---- AO на половинном размере, два масштаба
    if(ao>0){
      #pragma omp parallel for
      for(int y=0;y<h2;y++)for(int x=0;x<w2;x++)zh[y*w2+x]=z[(y*2)*W+x*2];
      F f2=fp*.5f,cx=w2*.5f,cy=h2*.5f;
      #pragma omp parallel for
      for(int y=0;y<h2;y++)for(int x=0;x<w2;x++){int i=y*w2+x;F Z=zh[i];
        #define PX(q,x_,y_) F q##z=zh[(y_)*w2+(x_)],q##x=((x_)-cx)*q##z/f2,q##y=((y_)-cy)*q##z/f2
        int xa=x>0?x-1:0,xb=x<w2-1?x+1:x,ya=y>0?y-1:0,yb=y<h2-1?y+1:y;
        F px=(x-cx)*Z/f2,py=(y-cy)*Z/f2;PX(a,xa,y);PX(b,xb,y);PX(u,x,ya);PX(d,x,yb);
        F ex_,ey_,ez_,gx,gy,gz;if(fabsf(az-Z)<fabsf(bz-Z)&&xa!=x){ex_=px-ax;ey_=py-ay;ez_=Z-az;}else{ex_=bx-px;ey_=by-py;ez_=bz-Z;}
        if(fabsf(uz-Z)<fabsf(dz-Z)&&ya!=y){gx=px-ux;gy=py-uy;gz=Z-uz;}else{gx=dx-px;gy=dy-py;gz=dz-Z;}
        F nx=ey_*gz-ez_*gy,ny=ez_*gx-ex_*gz,nz=ex_*gy-ey_*gx;F l=1.f/sqrtf(nx*nx+ny*ny+nz*nz+1e-20f);if(nz>0)l=-l;nr[i*3]=nx*l;nr[i*3+1]=ny*l;nr[i*3+2]=nz*l;}
      const F RR[2]={.035f,.22f},ST[2]={.85f,1.0f};
      #pragma omp parallel for schedule(dynamic,8)
      for(int y=0;y<h2;y++)for(int x=0;x<w2;x++){int i=y*w2+x;F Z=zh[i];if(Z>25){A[i]=1;continue;}
        F px=(x-cx)*Z/f2,py=(y-cy)*Z/f2,*n=nr+i*3;F occ=0;int rot=(x&3)*4+(y&3);F ca=cosf(rot*.392699f+.2f),sa=sinf(rot*.392699f+.2f);
        for(int s=0;s<2;s++){F R=RR[s],rp=R*f2/Z;if(rp<1.2f)continue;F lim=1.f;if(rp>90.f){lim=90.f/rp;rp=90.f;R*=lim;}F o=0;const int M=12;
          for(int k=0;k<M;k++){F r=(k+.6f)/M,a=k*2.39996f;F ox=cosf(a)*r,oy=sinf(a)*r;int qx=(int)(x+(ox*ca-oy*sa)*rp+.5f),qy=(int)(y+(ox*sa+oy*ca)*rp+.5f);
            if(qx<0||qy<0||qx>=w2||qy>=h2)continue;F qz=zh[qy*w2+qx],vx=(qx-cx)*qz/f2-px,vy=(qy-cy)*qz/f2-py,vz=qz-Z;F d2=vx*vx+vy*vy+vz*vz;if(d2>R*R*2.2f||d2<1e-10f)continue;
            F dn=(vx*n[0]+vy*n[1]+vz*n[2])/sqrtf(d2)-.10f;if(dn>0)o+=dn*(1.f-d2/(R*R*2.2f));}
          occ+=ST[s]*o*1.9f/M;}
        A[i]=1.f-cl(occ,0,.85f);}
      #pragma omp parallel for   // сглаживание 5×5 с учётом глубины: убирает рисунок поворотов 4×4
      for(int y=0;y<h2;y++)for(int x=0;x<w2;x++){F Z=zh[y*w2+x],s=0,ws=0;for(int j=-2;j<=2;j++)for(int k=-2;k<=2;k++){int qx=x+k,qy=y+j;if(qx<0||qy<0||qx>=w2||qy>=h2)continue;F e=fabsf(zh[qy*w2+qx]-Z)/(Z*.02f);F w=e>1?0:(1-e)*((abs(j)==2?.5f:1)*(abs(k)==2?.5f:1));s+=w*A[qy*w2+qx];ws+=w;}A2[y*w2+x]=ws>0?s/ws:A[y*w2+x];}
      #pragma omp parallel for
      for(int y=0;y<H;y++)for(int x=0;x<W;x++){F fx=(x-.0f)*.5f,fy=y*.5f;int x0=(int)fx,y0=(int)fy;F u=fx-x0,t=fy-y0,Z=z[y*W+x],s=0,ws=0;
        for(int j=0;j<2;j++)for(int k=0;k<2;k++){int qx=x0+k,qy=y0+j;if(qx>=w2)qx=w2-1;if(qy>=h2)qy=h2-1;F e=fabsf(zh[qy*w2+qx]-Z)/(Z*.02f+1e-4f);F w=((k?u:1-u)*(j?t:1-t)+.01f)*(1.f/(1+e*e*8));s+=w*A2[qy*w2+qx];ws+=w;}
        F a=1-ao*(1-s/ws);F*q=L+(y*W+x)*3;q[0]*=a;q[1]*=a;q[2]*=a;}
    }
    // ---- глубина резкости: кружок нерезкости в пикселях (радиус)
    if(dof>0){
      const F RM=17.f;
      #pragma omp parallel for
      for(int i=0;i<N;i++){F r=.5f*dof*fp*fabsf(1.f/zf-1.f/z[i])-.7f;co[i]=cl(r,0,RM);}
      for(int i=0;i<tw*th;i++)tm[i]=0;
      for(int y=0;y<H;y++)for(int x=0;x<W;x++){F*q=tm+(y/16)*tw+x/16;if(co[y*W+x]>*q)*q=co[y*W+x];}
      for(int y=0;y<th;y++)for(int x=0;x<tw;x++){F m=0;for(int j=-2;j<=2;j++)for(int k=-2;k<=2;k++){int a=x+k,b=y+j;if(a<0||b<0||a>=tw||b>=th)continue;if(tm[b*tw+a]>m)m=tm[b*tw+a];}tm2[y*tw+x]=m;}
      #pragma omp parallel for schedule(dynamic,8)
      for(int y=0;y<H;y++)for(int x=0;x<W;x++){int i=y*W+x;F R=tm2[(y/16)*tw+x/16];if(R<.35f){memcpy(O+i*3,L+i*3,12);continue;}
        F cp=co[i],zp=z[i],r0=L[i*3],r1=L[i*3+1],r2=L[i*3+2],ws;F wc=1.f/(1.f+cp*cp*3.14f*.6f);r0*=wc;r1*=wc;r2*=wc;ws=wc;F rs=R+.5f;F ar=3.14f*rs*rs/S;
        for(int k=0;k<S;k++){int qx=(int)(x+sx[k]*rs+.5f),qy=(int)(y+sy[k]*rs+.5f);if(qx<0||qy<0||qx>=W||qy>=H)continue;int j=qy*W+qx;F d=sr[k]*rs,cs=co[j];
          F e=z[j]<zp-zp*.01f?cs:(cs<cp?cs:cp);F w=cl(e-d+1.f,0,1);if(w<=0)continue;w*=ar/(1.f+cs*cs*3.14f);r0+=w*L[j*3];r1+=w*L[j*3+1];r2+=w*L[j*3+2];ws+=w;}
        O[i*3]=r0/ws;O[i*3+1]=r1/ws;O[i*3+2]=r2/ws;}
      F*t=L;L=O;O=t;
    }
    // ---- свечение ярких мест
    #pragma omp parallel for
    for(int y=0;y<h4;y++)for(int x=0;x<w4;x++){F s[3]={0};for(int j=0;j<4;j++)for(int k=0;k<4;k++)for(int q=0;q<3;q++)s[q]+=L[((y*4+j)*W+x*4+k)*3+q];F m=fmaxf(s[0],fmaxf(s[1],s[2]))/16.f;F g=cl((m-.80f)/.20f,0,1);g=g*g/16.f;for(int q=0;q<3;q++)B[(y*w4+x)*3+q]=s[q]*g;}
    memcpy(B2,B,w4*h4*12);blur1(B,T,w4,h4,3,3.5f*W/1920);blur1(B2,T,w4,h4,3,16.f*W/1920);
    #pragma omp parallel for
    for(int y=0;y<H;y++){unsigned sd=y*7919u+f*104729u+1;for(int x=0;x<W;x++){int i=(y*W+x)*3;
      F fx=cl((x+.5f)/4-.5f,0,w4-1.001f),fy=cl((y+.5f)/4-.5f,0,h4-1.001f);int x0=(int)fx,y0=(int)fy;F u=fx-x0,t=fy-y0;F p[3];
      for(int q=0;q<3;q++){
        #define BI(b) ((b[(y0*w4+x0)*3+q]*(1-u)+b[(y0*w4+x0+1)*3+q]*u)*(1-t)+(b[((y0+1)*w4+x0)*3+q]*(1-u)+b[((y0+1)*w4+x0+1)*3+q]*u)*t)
        p[q]=(L[i+q]+bl*(BI(B)+1.2f*BI(B2)))*ex;}
      F vx=(x-W*.5f)/(W*.5f),vy=(y-H*.5f)/(H*.5f),vg=1-vig*cl(vx*vx*.6f+vy*vy*.4f,0,1.f)*cl(vx*vx*.6f+vy*vy*.4f,0,1.f);
      F l=.2126f*p[0]+.7152f*p[1]+.0722f*p[2];
      static const F tl[3]={.975f,1.0f,1.045f},tw_[3]={1.018f,1.0f,.975f};F k=cl(l*1.6f,0,1);
      for(int q=0;q<3;q++){F a=(l+(p[q]-l)*sat)*vg*(tl[q]*(1-k)+tw_[q]*k);if(a<0)a=0;
        a=a<.82f?a:.82f+.18f*(1-expf(-(a-.82f)/.18f));                         // мягкий верх
        F s=og[(int)(cl(a,0,1)*8192)]/255.f;s=s+con*(s-.46f)*s*(1-s)*2.f;      // контраст вокруг середины
        sd=sd*1664525u+1013904223u;F n=((sd>>16)&1023)/1024.f;out[i+q]=(unsigned char)cl(s*255.f+n,0,255);}}}
    if(fwrite(out,1,N*3,stdout)!=(size_t)N*3)return 1;
  }
  return 0;
}
