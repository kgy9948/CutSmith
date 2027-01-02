// 화면 합성: 클립 → (효과) → 마스크 · 투명도 · 섞기 → 전환 → 배경 위에. 모두 픽셀 셰이더라 어느 회사 GPU 에서나 같고, GPU 가 없으면 WARP 로 돈다.
#include "en.h"
#include <fstream>
#include <sstream>
#include <set>
#pragma comment(lib, "d3d11.lib")
#pragma comment(lib, "dxgi.lib")
#pragma comment(lib, "dxguid.lib")
#pragma comment(lib, "d3dcompiler.lib")
static const char* VS = "void main(uint i:SV_VertexID,out float4 p:SV_Position,out float2 uv:TEXCOORD0){uv=float2((i<<1)&2,i&2);p=float4(uv*float2(2,-2)+float2(-1,1),0,1);}";
struct CB
{
    float m0[4], m1[4];      // 출력 uv → 원본 uv
    float crop[4];           // 왼 · 위 · 오른 · 아래 (원본 uv)
    float csc[3][4];         // YUV → RGB
    float uvs[4];            // 텍스처 안 유효 크기 비율(밝기 xy, 색차 xy)
    float px[4];             // 원본 1px(uv) xy · 출력 크기 xy
    float a[4];              // 불투명도 · 층 종류 · HDR 종류 · 샘플 수
    float b[4];              // 섞기 · 마스크 종류 · 마스크 반전 · 둥글기
    float mk[4], mr[4];      // 마스크 중심/크기 · 회전(cos, sin), 번짐, 화면비
    float bg[4];
    float pt[32][4];         // 펜 마스크의 점 (한 칸에 두 점), 개수는 bg[0]
};
static const char* COMMON = R"(
cbuffer C:register(b0){float4 m0,m1,crop,c0,c1,c2,uvs,px,a,b,mk,mr,bg;float4 pt[32];}
Texture2D t0:register(t0);Texture2D t1:register(t1);Texture2D t2:register(t2);SamplerState s0:register(s0);SamplerState sp:register(s1);
float maskA(float2 uv){
 if(b.y<0.5)return 1;
 float2 d=(uv-0.5-mk.xy)*float2(mr.w,1);d=float2(d.x*mr.x+d.y*mr.y,-d.x*mr.y+d.y*mr.x);
 float2 h=mk.zw*float2(mr.w,1);float f=max(mr.z,0.0008);float s;
 if(b.y<1.5){float r=b.w*min(h.x,h.y);float2 q=abs(d)-h+r;s=length(max(q,0))+min(max(q.x,q.y),0)-r;}
 else if(b.y<2.5){float2 n=d/max(h,1e-4);float l=length(n);s=(l-1)*min(h.x,h.y);}
 else if(b.y<3.5)s=d.x;
 else{ // 펜: 다각형까지의 거리 (안쪽이 음수)
  float2 q=d/float2(max(h.x*2/mr.w,1e-3),max(h.y*2,1e-3))/float2(mr.w,1)+0.5;int n=(int)bg.x;float2 A=float2(mr.w,1);q*=A;float m2=1e9;float sg=1;
  [loop]for(int i=0,j=n-1;i<n;j=i,i++){float2 pi=((i&1)?pt[i>>1].zw:pt[i>>1].xy)*A,pj=((j&1)?pt[j>>1].zw:pt[j>>1].xy)*A;float2 e=pj-pi,w=q-pi,z=w-e*saturate(dot(w,e)/max(dot(e,e),1e-9));m2=min(m2,dot(z,z));bool3 c=bool3(q.y>=pi.y,q.y<pj.y,e.x*w.y>e.y*w.x);if(all(c)||all(!c))sg=-sg;}
  s=sg*sqrt(m2)*max(h.y*2,1e-3);}
 float m=1-smoothstep(-f,f,s);return b.z>0.5?1-m:m;}
)";
static const char* PS_SRC = R"(
float3 toneMap(float3 x){ // Reinhard 확장 (흰색 1000nit → 1)
 float l=dot(x,float3(0.2627,0.678,0.0593));float w=4.93;float o=l*(1+l/(w*w))/(1+l);return x*(o/max(l,1e-5));}
float3 hdr(float3 e){float3 l;
 if(a.z<1.5){float3 p=pow(saturate(e),1/78.84375);l=pow(max(p-0.8359375,0)/(18.8515625-18.6875*p),1/0.1593017578125)*10000/203;}
 else{float3 s=e<=0.5?e*e/3:(exp((e-0.55991073)/0.17883277)+0.28466892)/12;float y=dot(s,float3(0.2627,0.678,0.0593));l=s*pow(max(y,1e-6),0.2)*1000/203;}
 l=toneMap(l);
 l=max(0,float3(dot(l,float3(1.6605,-0.5876,-0.0728)),dot(l,float3(-0.1246,1.1329,-0.0083)),dot(l,float3(-0.0182,-0.1006,1.1187))));
 return saturate(l<0.018?l*4.5:1.099*pow(l,0.45)-0.099);}
float4 fetch(float2 u){
 if(a.y>2.5)return t0.Sample(s0,u*uvs.xy);
 float2 lim=1-0.5*px.xy/1;float2 c=u*uvs.xy;float y=t0.Sample(s0,c).r;float2 cd;t1.GetDimensions(cd.x,cd.y);float2 uc=min(u*uvs.zw,uvs.zw-0.5/cd);
 float2 uv=a.y<1.5?t1.Sample(s0,uc).rg:float2(t1.Sample(s0,uc).r,t2.Sample(s0,uc).r);return float4(y,uv,1);}
float4 main(float4 p:SV_Position,float2 uv:TEXCOORD0):SV_Target{
 float2 s=float2(dot(m0.xyz,float3(uv,1)),dot(m1.xyz,float3(uv,1)));
 float2 dx=float2(m0.x,m1.x)/px.z,dy=float2(m0.y,m1.y)/px.w;           // 출력 1px 당 원본 uv
 float2 g=max(sqrt(dx*dx+dy*dy),1e-7);
 float2 e=min(s-crop.xy,crop.zw-s)/g;float cov=saturate(min(e.x,e.y)+0.5);if(cov<=0)return 0;
 s=clamp(s,crop.xy+px.xy*0.5,crop.zw-px.xy*0.5);
 float4 v;
 if(a.w>1.5){v=(fetch(s+dx*0.25+dy*0.125)+fetch(s-dx*0.25-dy*0.125)+fetch(s+dx*0.125-dy*0.25)+fetch(s-dx*0.125+dy*0.25))*0.25;}
 else v=fetch(s);
 float4 c;
 if(a.y>2.5){c=v;if(b.x>0.5)c.rgb=c.a>0?c.rgb/c.a:0;}
 else c=float4(dot(c0,float4(v.xyz,1)),dot(c1,float4(v.xyz,1)),dot(c2,float4(v.xyz,1)),1);
 if(a.z>0.5)c.rgb=hdr(saturate(c.rgb));
 c.rgb=saturate(c.rgb);c.a*=cov*a.x;return float4(c.rgb*c.a,c.a);}
)";
static const char* PS_BLEND = R"(
float3 un(float4 c){return c.a>0?c.rgb/c.a:0;}
float lum(float3 c){return dot(c,float3(0.3,0.59,0.11));}float satv(float3 c){return max(c.r,max(c.g,c.b))-min(c.r,min(c.g,c.b));}
float3 setl(float3 c,float l){c+=l-lum(c);float n=min(c.r,min(c.g,c.b)),x=max(c.r,max(c.g,c.b));if(n<0)c=l+(c-l)*l/max(l-n,1e-4);if(x>1)c=l+(c-l)*(1-l)/max(x-l,1e-4);return c;}
float3 sets(float3 c,float s){float n=min(c.r,min(c.g,c.b)),x=max(c.r,max(c.g,c.b));return x>n?(c-n)*s/(x-n):0;}
float4 main(float4 p:SV_Position,float2 uv:TEXCOORD0):SV_Target{
 float4 s=t0.Sample(s0,uv)*(a.x*maskA(uv));int m=(int)(b.x+0.5);if(m==0)return s;
 float4 d=t1.Sample(s0,uv);float3 S=un(s),D=un(d),R=S;
 if(m==1)R=S*D;else if(m==2)R=1-(1-S)*(1-D);else if(m==3)R=D<0.5?2*S*D:1-2*(1-S)*(1-D);else if(m==4)R=saturate(S+D);else if(m==5)R=min(S,D);else if(m==6)R=max(S,D);else if(m==7)R=abs(S-D);
 else if(m==8)R=S<0.5?D-(1-2*S)*D*(1-D):D+(2*S-1)*(sqrt(D)-D);else if(m==9)R=S<0.5?2*S*D:1-2*(1-S)*(1-D);else if(m==10)R=saturate(D/max(1-S,1e-3));else if(m==11)R=1-saturate((1-D)/max(S,1e-3));else if(m==12)R=saturate(S+D-1);else if(m==13)R=S+D-2*S*D;else if(m==14)R=saturate(D-S);else if(m==15)R=saturate(D/max(S,1e-3));
 else if(m==16)R=setl(sets(S,satv(D)),lum(D));else if(m==17)R=setl(sets(D,satv(S)),lum(D));else if(m==18)R=setl(S,lum(D));else if(m==19)R=setl(D,lum(S));
 float3 o=s.a*lerp(S,R,d.a)+(1-s.a)*d.rgb;return float4(o,s.a+d.a*(1-s.a));}
)";
static const char* PS_MATTE = "float4 main(float4 p:SV_Position,float2 uv:TEXCOORD0):SV_Target{float4 c=t0.Sample(s0,uv),m=t1.Sample(s0,uv);float k=a.x<2.5&&a.x>1.5||a.x>3.5?dot(m.rgb,float3(0.2126,0.7152,0.0722)):m.a;return c*(a.x>2.5?1-k:k);}";
static const char* PS_COPY = "float4 main(float4 p:SV_Position,float2 uv:TEXCOORD0):SV_Target{float2 s=(uv-m0.xy)/m0.zw;if(any(s<0)||any(s>1))return float4(bg.rgb,1);float2 d=1/(m0.zw*px.zw);if(a.w>1.5)return float4((t0.Sample(s0,s+d*float2(.25,.125)).rgb+t0.Sample(s0,s-d*float2(.25,.125)).rgb+t0.Sample(s0,s+d*float2(.125,-.25)).rgb+t0.Sample(s0,s-d*float2(.125,-.25)).rgb)*.25,1);return float4(t0.Sample(s0,s).rgb,1);}";
static const char* PS_Y = "float4 main(float4 p:SV_Position,float2 uv:TEXCOORD0):SV_Target{float3 c=saturate(t0.Load(int3(p.xy,0)).rgb);float y=dot(c,float3(0.2126,0.7152,0.0722));y=(16+219*y)/255*a.x;return y.xxxx;}";
static const char* PS_UV = "float3 at(int2 q){uint w,h;t0.GetDimensions(w,h);return saturate(t0.Load(int3(clamp(q,0,int2(w-1,h-1)),0)).rgb);}\nfloat4 main(float4 p:SV_Position,float2 uv:TEXCOORD0):SV_Target{int2 q=int2(p.xy)*2;float3 c=(at(q)*2+at(q+int2(-1,0))+at(q+int2(1,0))+at(q+int2(0,1))*2+at(q+int2(-1,1))+at(q+int2(1,1)))/8;float y=dot(c,float3(0.2126,0.7152,0.0722));float2 r=float2((c.b-y)/1.8556,(c.r-y)/1.5748);r=(128+224*r)/255*a.x;return float4(r,0,1);}";
static bool compile(ID3D11Device* dev, const std::string& src, const char* target, ComPtr<ID3DBlob>& out, std::string& err)
{
    ComPtr<ID3DBlob> e; HRESULT hr = D3DCompile(src.data(), src.size(), "fx", nullptr, nullptr, "main", target, D3DCOMPILE_OPTIMIZATION_LEVEL3 | D3DCOMPILE_ENABLE_BACKWARDS_COMPATIBILITY, 0, &out, &e);
    if (FAILED(hr)) { err = e ? std::string((char*)e->GetBufferPointer(), e->GetBufferSize()) : hrStr(hr); while (!err.empty() && (err.back() == 0 || err.back() == '\n')) err.pop_back(); return false; } (void)dev; return true;
}
bool Compositor::init(GpuP g)
{
    gpu = g; auto* d = g->dev.Get(); ComPtr<ID3DBlob> bl; std::string err;
    if (!compile(d, VS, "vs_5_0", bl, err)) { setErr("VS %s", err.c_str()); return false; } d->CreateVertexShader(bl->GetBufferPointer(), bl->GetBufferSize(), nullptr, &vs);
    struct { const char* s; ComPtr<ID3D11PixelShader>* o; } L[] = {{PS_SRC, &psSrc}, {PS_BLEND, &psBlend}, {PS_COPY, &psCopy}, {PS_MATTE, &psMatte}, {PS_Y, &psYuvY}, {PS_UV, &psYuvUV}};
    for (auto& x : L) { bl.Reset(); if (!compile(d, std::string(COMMON) + x.s, "ps_5_0", bl, err)) { setErr("PS %s", err.c_str()); return false; } d->CreatePixelShader(bl->GetBufferPointer(), bl->GetBufferSize(), nullptr, x.o->GetAddressOf()); }
    D3D11_SAMPLER_DESC s{}; s.Filter = D3D11_FILTER_MIN_MAG_MIP_LINEAR; s.AddressU = s.AddressV = s.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP; s.MaxLOD = FLT_MAX; d->CreateSamplerState(&s, &smp); s.AddressU = s.AddressV = s.AddressW = D3D11_TEXTURE_ADDRESS_MIRROR; d->CreateSamplerState(&s, &smpWrap); s.Filter = D3D11_FILTER_MIN_MAG_MIP_POINT; d->CreateSamplerState(&s, &smpPoint);
    D3D11_BUFFER_DESC b{(sizeof(CB) + 15) & ~15u, D3D11_USAGE_DYNAMIC, D3D11_BIND_CONSTANT_BUFFER, D3D11_CPU_ACCESS_WRITE, 0, 0}; d->CreateBuffer(&b, nullptr, &cb); b.ByteWidth = 16 * 8; d->CreateBuffer(&b, nullptr, &cbFx);
    D3D11_RASTERIZER_DESC r{}; r.FillMode = D3D11_FILL_SOLID; r.CullMode = D3D11_CULL_NONE; r.DepthClipEnable = TRUE; d->CreateRasterizerState(&r, &rs);
    D3D11_BLEND_DESC bd{}; auto& t = bd.RenderTarget[0]; t.BlendEnable = TRUE; t.SrcBlend = D3D11_BLEND_ONE; t.DestBlend = D3D11_BLEND_INV_SRC_ALPHA; t.BlendOp = D3D11_BLEND_OP_ADD; t.SrcBlendAlpha = D3D11_BLEND_ONE; t.DestBlendAlpha = D3D11_BLEND_INV_SRC_ALPHA; t.BlendOpAlpha = D3D11_BLEND_OP_ADD; t.RenderTargetWriteMask = 15; d->CreateBlendState(&bd, &bsOver);
    pool = std::make_shared<ReaderPool>(); pool->gpu = g; pool->cap = gOpts.maxReaders; return true;
}
std::shared_ptr<GTex> Compositor::rt(int w, int h) { return gpu->get(1, depth > 8 || hq ? DXGI_FORMAT_R16G16B16A16_FLOAT : DXGI_FORMAT_B8G8R8A8_UNORM, w, h); }
void Compositor::draw(ID3D11PixelShader* ps, ID3D11RenderTargetView* rtv, int w, int h, ID3D11ShaderResourceView** srv, int n, ID3D11BlendState* bs)
{
    auto* c = gpu->ctx.Get(); D3D11_VIEWPORT vp{0, 0, (float)w, (float)h, 0, 1}; ID3D11SamplerState* ss[] = {smp.Get(), smpPoint.Get(), smpWrap.Get()}; ID3D11Buffer* bb[] = {cb.Get(), cbFx.Get()};
    c->OMSetRenderTargets(1, &rtv, nullptr); c->OMSetBlendState(bs, nullptr, ~0u); c->RSSetViewports(1, &vp); c->RSSetState(rs.Get()); c->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST); c->IASetInputLayout(nullptr);
    c->VSSetShader(vs.Get(), nullptr, 0); c->PSSetShader(ps, nullptr, 0); c->PSSetSamplers(0, 3, ss); c->PSSetConstantBuffers(0, 2, bb); c->PSSetShaderResources(0, n, srv); c->Draw(3, 0);
    ID3D11ShaderResourceView* z[4] = {}; c->PSSetShaderResources(0, 4, z); ID3D11RenderTargetView* zr = nullptr; c->OMSetRenderTargets(1, &zr, nullptr);
}
template <class X> static void put(ID3D11DeviceContext* c, ID3D11Buffer* b, const X& v) { D3D11_MAPPED_SUBRESOURCE m; if (SUCCEEDED(c->Map(b, 0, D3D11_MAP_WRITE_DISCARD, 0, &m))) { memcpy(m.pData, &v, sizeof v); c->Unmap(b, 0); } }
static tick srcTime(const Clip& c, tick t) { double l = (double)(t - c.start) * c.speed; return c.in + (tick)std::llround(c.rev ? (double)c.dur * c.speed - l - (double)TPS / 400 : l); }
/// 글 안의 {t} {t.1} {left} {left.1} {pct} 를 지금 시각으로 (타이머 · 초읽기)
static std::string clockText(std::string s, double t, double d)
{
    if (s.find('{') == std::string::npos) return s; auto put = [&](const char* k, const std::string& v) { size_t i; while ((i = s.find(k)) != std::string::npos) s.replace(i, strlen(k), v); }; auto fm = [](double x, bool f) { char b[32]; x = std::max(0.0, x); int m = (int)x / 60, h = m / 60; if (f) { x = std::floor(x * 10 + 1e-6) / 10; snprintf(b, sizeof b, "%d:%04.1f", (int)x / 60, x - (int)x / 60 * 60); } else if (h) snprintf(b, sizeof b, "%d:%02d:%02d", h, m % 60, (int)x % 60); else snprintf(b, sizeof b, "%d:%02d", m, (int)x % 60); return std::string(b); };
    double left = std::max(0.0, d - t); put("{t.1}", fm(t, true)); put("{t}", fm(t + 1e-4, false)); put("{left.1}", fm(left, true)); put("{left}", fm(std::ceil(left - 1e-4), false)); put("{sec}", std::to_string((int)std::ceil(left - 1e-4))); put("{pct}", std::to_string((int)std::lround(std::min(1.0, t / std::max(1e-6, d)) * 100))); return s;
}
FrameP Compositor::frameOf(const Clip& c, tick t, int w, int h)
{
    if (c.type == Clip::VIDEO)
    {
        const std::string& p = useProxy && !c.proxy.empty() ? c.proxy : c.src; tick s = std::max<tick>(0, srcTime(c, t) + c.vo);
        if (moving) { auto q = pool->peek(c.id, p); if (!q || !q->has(s)) if (auto f = scrubAt(*gpu, c.src, s)) { rough = mini = true; return f; } }   // 선을 옮기는 동안은 작은 그림으로 바로
        auto r = pool->get(c.id, p, s); if (!r) return nullptr; r->paceUs = 0; r->ready = -1; auto f = r->at(s, c.rev != backHint, lim); if (r->part) rough = true; return f;
    }
    char k[64]; int md = std::min(8192, std::max(w, h) * 2); snprintf(k, sizeof k, "|%d|%d", w, h); TextStyle ts; if (c.type == Clip::TITLE) { ts = c.text; ts.text = clockText(ts.text, sec(t - c.start), sec(c.dur)); if (ts.anim == 2 && !ts.wt.empty()) { double q = sec(t - c.start); int v = 0; for (size_t i = 0; i < ts.wt.size(); i++) { double a = ts.wt[i].second, z = i + 1 < ts.wt.size() ? ts.wt[i + 1].second : std::max(a + 0.05, std::min(a + 0.6, sec(c.dur))); int n0 = i ? ts.wt[i - 1].first : 0; if (q >= a) v = n0 + (int)std::lround((ts.wt[i].first - n0) * std::min(1.0, (q - a) / std::max(0.02, (z - a) * 0.85))); } ts.vis = v; } else if (ts.anim >= 3) { double q = sec(t - c.start), D = sec(c.dur), T = ts.animT > 0 ? ts.animT : std::max(0.05, std::min(0.9, D * 0.35)), p = q / T; if (ts.animO > 0) p = std::min(p, (D - q) / std::min<double>(ts.animO, D * 0.4)); ts.prog = p >= 1 ? -1.f : (float)std::max(0.0, p); } else if (ts.anim) { int n = (int)wide(ts.text).size(); double T = ts.animT > 0 ? ts.animT : std::max(0.05, sec(c.dur) * (ts.anim == 2 ? 0.92 : 0.6)); ts.vis = std::max(0, std::min(n, (int)std::floor(sec(t - c.start) / T * n + 0.0001))); if (ts.anim == 1 && ts.vis >= n) { ts.anim = 0; ts.vis = -1; } } } std::string key = c.type == Clip::IMAGE ? "i" + c.src + k : "t" + ts.key() + k;
    for (auto it = stills.begin(); it != stills.end(); ++it) if (it->first == key) { stills.splice(stills.begin(), stills, it); return stills.front().second; }
    FrameP f = c.type == Clip::IMAGE ? loadImage(*gpu, c.src, md) : renderText(*gpu, ts, h, w);
    stills.emplace_front(key, f); if (f) stillBytes += f->g->bytes;
    while (stills.size() > 1 && (stillBytes > (160u << 20) || stills.size() > 400)) { if (stills.back().second) stillBytes -= stills.back().second->g->bytes; stills.pop_back(); }
    return f;
}
static void yuvMat(const GFrame& f, float m[3][4])
{
    static const float K[3][2] = {{0.299f, 0.114f}, {0.2126f, 0.0722f}, {0.2627f, 0.0593f}}; float kr = K[f.csp][0], kb = K[f.csp][1], kg = 1 - kr - kb;
    float ys = f.full ? 1 : 255.f / 219, cs = f.full ? 1 : 255.f / 224, yo = f.full ? 0 : 16.f / 255, co = 128.f / 255; float sc = f.scale;
    float rv = 2 * (1 - kr), bu = 2 * (1 - kb), gu = -kb * bu / kg, gv = -kr * rv / kg; float r[3][3] = {{ys, 0, rv * cs}, {ys, gu * cs, gv * cs}, {ys, bu * cs, 0}};
    for (int i = 0; i < 3; i++) { for (int j = 0; j < 3; j++) m[i][j] = r[i][j] * sc; m[i][3] = -(r[i][0] * yo + (r[i][1] + r[i][2]) * co); }
}
static bool plain(const Clip& c) { bool fx = false; for (auto& f : c.fx) fx |= f.on; return !fx && !c.blend && !c.mask.type && !c.matte; }
static float easeOf(float p, int e) { p = std::max(0.f, std::min(1.f, p)); return e == 1 ? p * p * (3 - 2 * p) : e == 2 ? p * p * p : e == 3 ? 1 - (1 - p) * (1 - p) * (1 - p) : p; }
/// 나타나고 사라지는 움직임. 자리에 있을 때를 기준으로 옮길 거리(화면 폭 · 높이의 배수) · 크기 · 각도 · 진하기
struct Move { double x = 0, y = 0, s = 1, sx = 1, r = 0, o = 1; bool any = false; };
static void moveBy(Move& m, int k, double u)   // u: 0 = 아직 안 보임, 1 = 제자리
{
    if (k <= 0 || u >= 1) return; u = std::max(0.0, u); m.any = true; double q = 1 - u, e = q * q * q, f = std::min(1.0, u * 1.6);
    switch (k)
    {
    case 1: m.x -= e * 0.07; m.o *= f; break; case 2: m.x += e * 0.07; m.o *= f; break; case 3: m.y += e * 0.09; m.o *= f; break; case 4: m.y -= e * 0.09; m.o *= f; break;
    case 5: m.x -= e; break; case 6: m.x += e; break; case 7: m.y += e; break; case 8: m.y -= e; break;
    case 9: m.s *= 1 - 0.35 * e; m.o *= f; break; case 10: m.s *= 1 + 0.4 * e; m.o *= f; break;
    case 11: { double w = u - 1; m.s *= std::max(0.001, 1 + 2.7 * w * w * w + 1.7 * w * w); m.o *= std::min(1.0, u * 4); break; }   // 조금 넘쳤다가 돌아온다
    case 12: { double v = u, b; if (v < 1 / 2.75) b = 7.5625 * v * v; else if (v < 2 / 2.75) v -= 1.5 / 2.75, b = 7.5625 * v * v + 0.75; else if (v < 2.5 / 2.75) v -= 2.25 / 2.75, b = 7.5625 * v * v + 0.9375; else v -= 2.625 / 2.75, b = 7.5625 * v * v + 0.984375; m.y -= 1 - b; break; }
    case 13: m.r -= 100 * e; m.s *= 1 - 0.7 * e; m.o *= f; break; case 14: m.sx *= std::max(0.001, 1 - e); break;
    }
}
static Move moveOf(const Clip& c, tick l) { Move m; if (c.mIn && c.mInD > 0 && l < c.mInD) moveBy(m, c.mIn, (double)std::max<tick>(0, l) / c.mInD); if (c.mOut && c.mOutD > 0 && c.dur - l < c.mOutD) moveBy(m, c.mOut, (double)std::max<tick>(0, c.dur - l) / c.mOutD); return m; }
static float opacityOf(const Clip& c, tick t)
{
    tick l = t - c.start; float o = std::max(0.f, std::min(1.f, c.opacity.at(l))); if (c.vIn > 0 && l < c.vIn) o *= (float)std::max(0.0, (double)l / c.vIn); if (c.vOut > 0 && c.dur - l < c.vOut) o *= (float)std::max(0.0, (double)(c.dur - l) / c.vOut); if (c.mIn || c.mOut) o *= (float)moveOf(c, l).o; return o;
}
/// 한 클립을 화면 크기 투명 층에 (불투명도 · 마스크 전)
std::shared_ptr<GTex> Compositor::layer(const Timeline& tl, const Clip& c, tick t, int w, int h)
{
    auto out = rt(w, h); if (!out) return nullptr; auto* cx = gpu->ctx.Get(); float z[4] = {0, 0, 0, 0}; tick l = t - c.start;
    if (c.type == Clip::COLOR) { float a = (c.color >> 24) / 255.f, k[4] = {(c.color >> 16 & 255) / 255.f * a, (c.color >> 8 & 255) / 255.f * a, (c.color & 255) / 255.f * a, a}; float sc = c.scale.at(l); if (sc == 1 && !moveOf(c, l).any && c.sx.at(l) == 1 && c.sy.at(l) == 1 && c.x.at(l) == 0 && c.y.at(l) == 0 && c.rot.at(l) == 0) { cx->ClearRenderTargetView(out->rtv[0].Get(), k); return out; } }
    cx->ClearRenderTargetView(out->rtv[0].Get(), z);
    FrameP f; int rot = 0; double par = 1;
    if (c.type == Clip::SEQ)
    {
        if (!c.seq || depthN > 8) return out; tick s = std::max<tick>(0, srcTime(c, t)); int n = 0; for (auto& q : c.seq->tracks) if (q.video) n++;
        auto wrap = [](std::shared_ptr<GTex> g, int gw, int gh) { auto o = std::make_shared<GFrame>(); o->g = g; o->layout = 3; o->w = gw; o->h = gh; o->premul = true; return o; };
        if (c.angle != -2) { float sc = std::max(1.f, std::min(2.f, c.scale.at(l) * std::max(c.sx.at(l), c.sy.at(l)))); int sw = std::min(c.seq->w, (int)(w * sc)) & ~1, sh = std::min(c.seq->h, (int)(h * sc)) & ~1; auto g = render(*c.seq, s, std::max(2, sw), std::max(2, sh), c.angle >= 0 ? c.angle : -1); if (!g) return out; return place(wrap(g, std::max(2, sw), std::max(2, sh)), 0, 1, c, l, w, h, tl.h, out); }
        int k = 1; while (k * k < n) k++; int cw = std::max(16, w / k) & ~1, ch = std::max(16, h / k) & ~1; CB v{}; v.a[0] = 1;   // 격자: 모든 카메라를 한 화면에
        auto stamp = [&](Clip& q) { q.start = c.start; q.dur = c.dur; auto p = layer(tl, q, t, w, h); if (!p) return; std::lock_guard<std::recursive_mutex> lk(gpu->mu); put(cx, cb.Get(), v); ID3D11ShaderResourceView* sv[1] = {p->srv[0].Get()}; draw(psBlend.Get(), out->rtv[0].Get(), w, h, sv, 1, bsOver.Get()); };
        for (int i = 0; i < n; i++)
        {
            float px = ((i % k) + 0.5f) / k - 0.5f, py = ((i / k) + 0.5f) / k - 0.5f; if (i == c.aangle) { Clip e; e.type = Clip::COLOR; e.color = 0xFFEE5A6F; e.scale.v = 1.f / k; e.x.v = px; e.y.v = py; e.opacity.v = 1; stamp(e); }   // 지금 나가는 카메라
            auto g = render(*c.seq, s, cw, ch, i); if (!g) continue; Clip q; q.opacity.v = 1; q.scale.v = 0.972f / k; q.x.v = px; q.y.v = py; auto p = place(wrap(g, cw, ch), 0, 1, q, 0, w, h, tl.h, nullptr); if (!p) continue; std::lock_guard<std::recursive_mutex> lk(gpu->mu); put(cx, cb.Get(), v); ID3D11ShaderResourceView* sv[1] = {p->srv[0].Get()}; draw(psBlend.Get(), out->rtv[0].Get(), w, h, sv, 1, bsOver.Get());
            if (i < 9) { Clip e; e.type = Clip::TITLE; e.text.text = std::to_string(i + 1); e.text.font = "Segoe UI"; e.text.bold = true; e.text.size = 13.f / k; e.text.box = i == c.aangle ? 0xFFEE5A6F : 0xA0000000; e.text.boxPad = 1.2f; e.text.outlineW = 0; e.opacity.v = 1; e.scale.v = 1; e.x.v = px - 0.43f / k; e.y.v = py - 0.38f / k; stamp(e); }
        }
        return out;
    }
    if (c.type == Clip::COLOR) { uint32_t p = c.color; f = loadRgba(*gpu, (uint8_t*)&p, 4, 1, 1, false); if (f) f->w = w, f->h = h; }
    else
    {
        f = frameOf(c, t, w, h);
        if (c.type == Clip::VIDEO) { const std::string& p = useProxy && !c.proxy.empty() ? c.proxy : c.src; if (f && !f->up) if (auto r = pool->get(c.id, p, 0)) rot = r->rot, par = r->par; }
    }
    if (!f) return out; if (f->up) rot = 0, par = 1;
    return place(f, rot, par, c, l, w, h, tl.h, out);
}
std::shared_ptr<GTex> Compositor::place(FrameP f, int rot, double par, const Clip& c, tick l, int w, int h, int projH, std::shared_ptr<GTex> out)
{
    auto* cx = gpu->ctx.Get(); if (!out) { out = rt(w, h); if (!out) return nullptr; }
    double sw = f->gw > 0 ? f->gw : f->w * par, sh = f->gh > 0 ? f->gh : f->h; if (rot % 180) std::swap(sw, sh);
    double bw, bh; int fit = c.type == Clip::TITLE ? 4 : c.fit;
    double cwf = std::max(0.01, 1.0 - c.crop[0] - c.crop[2]), chf = std::max(0.01, 1.0 - c.crop[1] - c.crop[3]);
    double k = fit == 1 ? std::max(w / (sw * cwf), h / (sh * chf)) : fit == 3 ? (double)h / projH : fit == 4 ? 1 : std::min(w / (sw * cwf), h / (sh * chf));
    bw = sw * k; bh = sh * k; if (fit == 2) bw = w / cwf, bh = h / chf;
    Move mv = moveOf(c, l); double s = std::max(0.0001f, c.scale.at(l)) * mv.s; bw *= mv.sx; bw *= s * std::max(0.0001f, c.sx.at(l)); bh *= s * std::max(0.0001f, c.sy.at(l)); double cx0 = w * (0.5 + c.x.at(l) + mv.x), cy0 = h * (0.5 + c.y.at(l) + mv.y), a = (c.rot.at(l) + mv.r) * 3.14159265358979 / 180, ca = std::cos(a), sa = std::sin(a);
    double ocx = (c.crop[0] - c.crop[2]) / 2 * bw, ocy = (c.crop[1] - c.crop[3]) / 2 * bh;   // 잘라 낸 뒤의 가운데
    if (c.type == Clip::TITLE) { ocy = c.text.valign == 0 ? -bh / 2 : c.text.valign == 2 ? bh / 2 : 0; if (c.text.hold) ocx = c.text.align == 0 ? -bw / 2 : c.text.align == 2 ? bw / 2 : 0; }
    // 출력 uv → 화면 px → 가운데 기준 회전 취소 → 원본(회전 전 보이는 모양) uv
    double A = ca * w / bw, B = sa * h / bw, C = (-(cx0 * ca + cy0 * sa) + ocx) / bw + 0.5, D = -sa * w / bh, E = ca * h / bh, F = ((cx0 * sa - cy0 * ca) + ocy) / bh + 0.5;
    if (c.flipH) A = -A, B = -B, C = 1 - C; if (c.flipV) D = -D, E = -E, F = 1 - F;
    CB v{}; float cr[4] = {c.crop[0], c.crop[1], 1 - c.crop[2], 1 - c.crop[3]}; if (c.flipH) { float q = cr[0]; cr[0] = 1 - cr[2]; cr[2] = 1 - q; } if (c.flipV) { float q = cr[1]; cr[1] = 1 - cr[3]; cr[3] = 1 - q; }
    // 휴대폰 영상의 회전 정보: 보이는 uv (x,y) → 저장된 uv
    if (rot == 0) { v.m0[0] = (float)A; v.m0[1] = (float)B; v.m0[2] = (float)C; v.m1[0] = (float)D; v.m1[1] = (float)E; v.m1[2] = (float)F; memcpy(v.crop, cr, 16); }
    else if (rot == 180) { v.m0[0] = (float)-A; v.m0[1] = (float)-B; v.m0[2] = (float)(1 - C); v.m1[0] = (float)-D; v.m1[1] = (float)-E; v.m1[2] = (float)(1 - F); v.crop[0] = 1 - cr[2]; v.crop[1] = 1 - cr[3]; v.crop[2] = 1 - cr[0]; v.crop[3] = 1 - cr[1]; }
    else if (rot == 90) { v.m0[0] = (float)D; v.m0[1] = (float)E; v.m0[2] = (float)F; v.m1[0] = (float)-A; v.m1[1] = (float)-B; v.m1[2] = (float)(1 - C); v.crop[0] = cr[1]; v.crop[2] = cr[3]; v.crop[1] = 1 - cr[2]; v.crop[3] = 1 - cr[0]; }
    else { v.m0[0] = (float)-D; v.m0[1] = (float)-E; v.m0[2] = (float)(1 - F); v.m1[0] = (float)A; v.m1[1] = (float)B; v.m1[2] = (float)C; v.crop[0] = 1 - cr[3]; v.crop[2] = 1 - cr[1]; v.crop[1] = cr[0]; v.crop[3] = cr[2]; }
    v.uvs[0] = f->layout == 3 ? 1 : (float)f->w / f->g->w; v.uvs[1] = f->layout == 3 ? 1 : (float)f->h / f->g->h; v.uvs[2] = v.uvs[0]; v.uvs[3] = v.uvs[1];
    v.px[0] = 1.f / f->w; v.px[1] = 1.f / f->h; v.px[2] = (float)w; v.px[3] = (float)h; if (f->layout != 3) yuvMat(*f, v.csc);
    v.a[0] = 1; v.a[1] = (float)f->layout; v.a[2] = (float)f->trc; v.a[3] = (rot % 180 ? f->h : f->w) * par / bw > 1.35 ? 4.f : 1.f; v.b[0] = f->premul ? 1.f : 0.f;
    std::lock_guard<std::recursive_mutex> lk(gpu->mu); put(cx, cb.Get(), v); ID3D11ShaderResourceView* sv[3] = {f->g->srv[0].Get(), f->g->srv[1].Get(), f->g->srv[2].Get()}; draw(psSrc.Get(), out->rtv[0].Get(), w, h, sv, 3, nullptr); return out;
}
// ── 효과 (내장 · 확장 모두 같은 .enfx 파일) ──
struct FxCB { float size[2], px[2]; float time, progress, pass, lutN; float P[4][4]; float alt[4]; float pad[4]; };
static const char* FX_HEAD = R"(
cbuffer F:register(b1){float2 size;float2 px;float time;float progress;float passNo;float lutN;float4 P_[4];float4 alt_;float4 pad_;}
Texture2D src:register(t0);Texture2D src2:register(t1);Texture3D lut:register(t2);SamplerState smp:register(s0);SamplerState smpPoint:register(s1);SamplerState smpMirror:register(s2);
#define aspect (size.x/size.y)
float luma(float3 c){return dot(c,float3(0.2126,0.7152,0.0722));}
float4 unpre(float4 c){return c.a>0.0001?float4(c.rgb/c.a,c.a):float4(0,0,0,0);}
float4 pre(float4 c){return float4(c.rgb*c.a,c.a);}
float hash(float2 p){float3 q=frac(float3(p.xyx)*0.1031);q+=dot(q,q.yzx+33.33);return frac((q.x+q.y)*q.z);}
float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+float2(1,1)),f.x),f.y);}
float3 rgb2hsv(float3 c){float4 K=float4(0,-1.0/3,2.0/3,-1);float4 p=c.g<c.b?float4(c.bg,K.wz):float4(c.gb,K.xy);float4 q=c.r<p.x?float4(p.xyw,c.r):float4(c.r,p.yzx);float d=q.x-min(q.w,q.y);return float3(abs(q.z+(q.w-q.y)/(6*d+1e-10)),d/(q.x+1e-10),q.x);}
float3 hsv2rgb(float3 c){float3 p=abs(frac(c.xxx+float3(1,2.0/3,1.0/3))*6-3);return c.z*lerp(1,saturate(p-1),c.y);}
)";
std::shared_ptr<FxDef> Compositor::fxOf(const std::string& id, const char* kind)
{
    auto it = fxs.find(id); if (it != fxs.end()) return it->second; auto d = std::make_shared<FxDef>(); fxs[id] = d; d->id = id;
    for (char c : id) if (!isalnum((unsigned char)c) && c != '-' && c != '_' && c != '.') { d->err = "id"; return d; }
    std::vector<std::string> dirs; { std::stringstream s(fxDir); std::string x; while (std::getline(s, x, '|')) dirs.push_back(x); }
    for (auto& dir : dirs) { std::ifstream f(wide(dir + SEP + id + ".enfx"), std::ios::binary); if (!f) continue; std::stringstream b; b << f.rdbuf(); d->body = b.str(); d->file = dir; break; }
    if (d->body.empty()) { d->err = "효과 파일 없음: " + id; logf("%s", d->err.c_str()); return d; }
    if (d->body.size() > 3 && (unsigned char)d->body[0] == 0xEF) d->body.erase(0, 3);
    std::stringstream s(d->body); std::string ln, defs;
    while (std::getline(s, ln))
    {
        if (ln.compare(0, 3, "//@")) continue; std::stringstream l(ln.substr(3)); std::string w, n; l >> w;
        if (w == "param" || w == "color") { float a = 0, b = 0, c = 0; l >> n; if (w == "param") l >> a >> b >> c; else { std::string hx; l >> hx; c = 0; } int i = (int)d->params.size(); if (w == "color") { if (i + 3 > 16) continue; char t[200]; snprintf(t, sizeof t, "#define %s float3(P_[%d][%d],P_[%d][%d],P_[%d][%d])\n", n.c_str(), i / 4, i % 4, (i + 1) / 4, (i + 1) % 4, (i + 2) / 4, (i + 2) % 4); defs += t; d->params.push_back({n + ".r", 0}); d->params.push_back({n + ".g", 0}); d->params.push_back({n + ".b", 0}); } else { if (i >= 16) continue; char t[120]; snprintf(t, sizeof t, "#define %s P_[%d][%d]\n", n.c_str(), i / 4, i % 4); defs += t; d->params.push_back({n, c}); } }
        else if (w == "passes") l >> d->passes; else if (w == "kind") l >> d->kind;
    }
    d->passes = std::max(1, std::min(8, d->passes)); (void)kind;
    ComPtr<ID3DBlob> bl; std::string code = std::string(FX_HEAD) + defs + "#line 1\n" + d->body + "\nfloat4 main(float4 p:SV_Position,float2 uv:TEXCOORD0):SV_Target{return effect(uv);}";
    // 컴파일한 셰이더는 디스크에 두고 다음부터 바로 쓴다 (코드가 바뀌면 이름도 바뀐다)
    wpath cf; if (!cacheDir.empty()) { uint64_t h = 1469598103934665603ull; for (unsigned char c : code) h = (h ^ c) * 1099511628211ull; char nm[40]; snprintf(nm, sizeof nm, SEP "fx-%016llx.cso", (unsigned long long)h); cf = wide(cacheDir + nm); std::ifstream f(cf, std::ios::binary); if (f) { std::stringstream b; b << f.rdbuf(); std::string q = b.str(); if (q.size() > 32 && !memcmp(q.data(), "DXBC", 4) && SUCCEEDED(gpu->dev->CreatePixelShader(q.data(), q.size(), nullptr, &d->sh[0].ps))) return d; } }
    if (!compile(gpu->dev.Get(), code, "ps_5_0", bl, d->err)) { logf("효과 %s: %s", id.c_str(), d->err.c_str()); return d; }
    if (!cf.empty()) { wpath t = cf + WL(".") + wide(std::to_string(GetCurrentProcessId())) + WL(".tmp"); { std::ofstream f(t, std::ios::binary); f.write((char*)bl->GetBufferPointer(), bl->GetBufferSize()); } MoveFileExW(t.c_str(), cf.c_str(), MOVEFILE_REPLACE_EXISTING); }
    gpu->dev->CreatePixelShader(bl->GetBufferPointer(), bl->GetBufferSize(), nullptr, &d->sh[0].ps); return d;
}
ID3D11ShaderResourceView* Compositor::lutOf(const std::string& path, int& n)
{
    auto it = luts.find(path); if (it != luts.end()) { n = it->second.second; return it->second.first.Get(); }
    auto& e = luts[path]; e.second = 0; n = 0; std::ifstream f(wide(path)); if (!f) { setErr("LUT 를 열 수 없음"); return nullptr; }
    std::string ln; int N = 0; std::vector<float> d; float lo[3] = {0, 0, 0}, hi[3] = {1, 1, 1};
    while (std::getline(f, ln)) { const char* p = ln.c_str(); while (*p == ' ' || *p == '\t') p++; if (!strncmp(p, "LUT_3D_SIZE", 11)) { N = atoi(p + 11); if (N < 2 || N > 129) return nullptr; d.reserve((size_t)N * N * N * 4); } else if (!strncmp(p, "DOMAIN_MIN", 10)) sscanf_s(p + 10, "%f %f %f", lo, lo + 1, lo + 2); else if (!strncmp(p, "DOMAIN_MAX", 10)) sscanf_s(p + 10, "%f %f %f", hi, hi + 1, hi + 2); else if (*p == '-' || *p == '.' || (*p >= '0' && *p <= '9')) { float a, b, c; if (sscanf_s(p, "%f %f %f", &a, &b, &c) == 3) { d.push_back(a); d.push_back(b); d.push_back(c); d.push_back(1); } } }
    if (!N || d.size() != (size_t)N * N * N * 4) { setErr("LUT 형식 오류"); return nullptr; }
    D3D11_TEXTURE3D_DESC td{(UINT)N, (UINT)N, (UINT)N, 1, DXGI_FORMAT_R32G32B32A32_FLOAT, D3D11_USAGE_IMMUTABLE, D3D11_BIND_SHADER_RESOURCE, 0, 0}; D3D11_SUBRESOURCE_DATA sd{d.data(), (UINT)N * 16, (UINT)(N * N * 16)}; ComPtr<ID3D11Texture3D> t;
    if (FAILED(gpu->dev->CreateTexture3D(&td, &sd, &t))) return nullptr; gpu->dev->CreateShaderResourceView(t.Get(), nullptr, &e.first); e.second = n = N; return e.first.Get();
}
std::shared_ptr<GTex> Compositor::applyFx(std::shared_ptr<GTex> in, const Clip& c, tick t, int w, int h)
{
    for (auto& f : c.fx)
    {
        if (!f.on || !in) continue; auto d = fxOf(f.id, "video"); if (d->sh.empty() || !d->sh[0].ps) continue;
        FxCB v{}; v.size[0] = (float)w; v.size[1] = (float)h; v.px[0] = 1.f / w; v.px[1] = 1.f / h; v.time = (float)sec(t - c.start); v.progress = (float)((double)(t - c.start) / std::max<tick>(1, c.dur));
        for (size_t i = 0; i < d->params.size(); i++) { auto p = f.p.find(d->params[i].first); v.P[i / 4][i % 4] = p == f.p.end() ? d->params[i].second : p->second.at(t - c.start); }
        ID3D11ShaderResourceView* lv = nullptr; int n = 0; auto lp = f.s.find("file"); if (lp != f.s.end() && !lp->second.empty()) { lv = lutOf(lp->second, n); if (!lv) continue; } v.lutN = (float)n;
        auto orig = in;
        for (int p = 0; p < d->passes; p++) { auto out = rt(w, h); if (!out) return in; v.pass = (float)p; std::lock_guard<std::recursive_mutex> l(gpu->mu); put(gpu->ctx.Get(), cbFx.Get(), v); ID3D11ShaderResourceView* s[3] = {in->srv[0].Get(), orig->srv[0].Get(), lv}; draw(d->sh[0].ps.Get(), out->rtv[0].Get(), w, h, s, 3, nullptr); in = out; }
    }
    return in;
}
std::shared_ptr<GTex> Compositor::transition(std::shared_ptr<GTex> a, std::shared_ptr<GTex> b, const std::string& id, float p, int w, int h)
{
    auto d = fxOf(id, "transition"); if (d->sh.empty() || !d->sh[0].ps) { d = fxOf("t-dissolve", "transition"); if (d->sh.empty() || !d->sh[0].ps) return p < 0.5f ? a : b; }
    auto out = rt(w, h); if (!out) return b; FxCB v{}; v.size[0] = (float)w; v.size[1] = (float)h; v.px[0] = 1.f / w; v.px[1] = 1.f / h; v.progress = p; v.time = p;
    std::lock_guard<std::recursive_mutex> l(gpu->mu); put(gpu->ctx.Get(), cbFx.Get(), v); ID3D11ShaderResourceView* s[2] = {a->srv[0].Get(), b->srv[0].Get()}; draw(d->sh[0].ps.Get(), out->rtv[0].Get(), w, h, s, 2, nullptr); return out;
}
std::shared_ptr<GTex> Compositor::render(const Timeline& tl, tick t, int w, int h, int only)
{
    struct Nest { int& n; Nest(int& x) : n(x) { n++; } ~Nest() { n--; } } nest(depthN); if (depthN == 1) pool->clock++; auto comp = rt(w, h); if (!comp) return nullptr; auto* cx = gpu->ctx.Get(); float ba = (tl.bg >> 24) / 255.f, bg[4] = {(tl.bg >> 16 & 255) / 255.f * ba, (tl.bg >> 8 & 255) / 255.f * ba, (tl.bg & 255) / 255.f * ba, ba}; int vi = -1; cx->ClearRenderTargetView(comp->rtv[0].Get(), bg);
    // 매트: 바로 위 영상 트랙의 지금 클립을 틀로 쓴다. 틀이 된 클립은 따로 그리지 않는다
    std::map<const Clip*, const Clip*> matte; std::set<const Clip*> used; auto curOf = [&](const Track& tr) -> const Clip* { auto& cs = tr.clips; size_t i = std::upper_bound(cs.begin(), cs.end(), t, [](tick a, const Clip& b) { return a < b.start; }) - cs.begin(); return i > 0 && t < cs[i - 1].end() ? &cs[i - 1] : nullptr; };
    if (only < 0) for (size_t i = 0; i < tl.tracks.size(); i++) { if (!tl.tracks[i].video || tl.tracks[i].hide) continue; const Clip* c = curOf(tl.tracks[i]); if (!c || !c->matte) continue; for (size_t j = i + 1; j < tl.tracks.size(); j++) if (tl.tracks[j].video && !tl.tracks[j].hide) { if (const Clip* m = curOf(tl.tracks[j])) { matte[c] = m; used.insert(m); } break; } }
    std::function<std::shared_ptr<GTex>(const Clip&)> solo; auto full = [&](const Clip& c) { auto l = layer(tl, c, t, w, h); l = applyFx(l, c, t, w, h); if (l && c.matte && only < 0) { auto it = matte.find(&c); auto o = rt(w, h); if (!o) return l; if (it == matte.end()) { if (c.matte > 2) return l; float z[4] = {}; cx->ClearRenderTargetView(o->rtv[0].Get(), z); return o; } auto m = solo(*it->second); if (!m) return l; CB v{}; v.a[0] = (float)c.matte; std::lock_guard<std::recursive_mutex> lk(gpu->mu); put(cx, cb.Get(), v); ID3D11ShaderResourceView* sv[2] = {l->srv[0].Get(), m->srv[0].Get()}; draw(psMatte.Get(), o->rtv[0].Get(), w, h, sv, 2, nullptr); return o; } return l; };
    // 층 하나를 합성 결과 위에: 불투명도 · 마스크 · 섞기
    auto over = [&](std::shared_ptr<GTex> s, float op, const Clip& c, ComPtr<ID3D11RenderTargetView>* target, std::shared_ptr<GTex>& dst)
    {
        if (!s || op <= 0.0005f) return; CB v{}; v.a[0] = op; v.b[0] = (float)c.blend; tick l = t - c.start; const Mask& m = c.mask;
        if (m.type) { v.b[1] = (float)m.type; v.b[2] = m.inv; v.b[3] = m.round.at(l) / 100; v.mk[0] = m.x.at(l) / 100; v.mk[1] = m.y.at(l) / 100; v.mk[2] = m.w.at(l) / 200; v.mk[3] = m.h.at(l) / 200; float r = m.rot.at(l) * 3.14159265f / 180; v.mr[0] = std::cos(r); v.mr[1] = std::sin(r); v.mr[2] = m.feather.at(l) / 200; v.mr[3] = (float)w / h; if (m.type == 4) { int n = (int)m.pts.size() / 2; if (n < 3) v.b[1] = 0; v.bg[0] = (float)n; for (int i = 0; i < n * 2; i++) v.pt[i / 4][i % 4] = m.pts[i]; } }
        std::lock_guard<std::recursive_mutex> lk(gpu->mu); (void)target;
        if (!c.blend) { put(cx, cb.Get(), v); ID3D11ShaderResourceView* sv[1] = {s->srv[0].Get()}; draw(psBlend.Get(), dst->rtv[0].Get(), w, h, sv, 1, bsOver.Get()); }
        else { auto o = rt(w, h); if (!o) return; put(cx, cb.Get(), v); ID3D11ShaderResourceView* sv[2] = {s->srv[0].Get(), dst->srv[0].Get()}; draw(psBlend.Get(), o->rtv[0].Get(), w, h, sv, 2, nullptr); dst = o; }
    };
    solo = [&](const Clip& c) -> std::shared_ptr<GTex> { auto l = full(c); if (!l) return l; if (plain(c) && opacityOf(c, t) >= 0.9995f) return l; auto o = rt(w, h); if (!o) return l; float z[4] = {}; cx->ClearRenderTargetView(o->rtv[0].Get(), z); Clip k = c; k.blend = 0; over(l, opacityOf(c, t), k, nullptr, o); return o; };
    for (auto& tr : tl.tracks)
    {
        if (tr.video) vi++; if (!tr.video || tr.hide || tr.clips.empty() || (only >= 0 && vi != only)) continue; auto& cs = tr.clips;
        size_t i = std::upper_bound(cs.begin(), cs.end(), t, [](tick a, const Clip& b) { return a < b.start; }) - cs.begin();
        const Clip* cur = i > 0 && t < cs[i - 1].end() ? &cs[i - 1] : nullptr; const Clip* prev = nullptr; const Clip* nx = i < cs.size() ? &cs[i] : nullptr; if (cur && i > 1) prev = &cs[i - 2];
        const Clip *a = nullptr, *b = nullptr; std::string id; float p = 0; std::shared_ptr<GTex> empty; auto blank = [&] { if (!empty) { empty = rt(w, h); if (empty) { float z[4] = {}; cx->ClearRenderTargetView(empty->rtv[0].Get(), z); } } return empty; };
        if (cur && used.count(cur)) continue;
        if (cur)
        {
            bool adjP = prev && prev->end() == cur->start, adjN = nx && nx->start == cur->end();
            if (cur->tin.dur > 0 && !cur->tin.id.empty() && adjP && t < cur->start + cur->tin.dur / 2) { a = prev; b = cur; id = cur->tin.id; p = 0.5f + (float)((double)(t - cur->start) / cur->tin.dur); }
            else if (cur->tin.dur > 0 && !cur->tin.id.empty() && !adjP && t < cur->start + cur->tin.dur) { b = cur; id = cur->tin.id; p = (float)((double)(t - cur->start) / cur->tin.dur); }
            else if (adjN && nx->tin.dur > 0 && !nx->tin.id.empty() && t >= nx->start - nx->tin.dur / 2) { a = cur; b = nx; id = nx->tin.id; p = (float)((double)(t - (nx->start - nx->tin.dur / 2)) / nx->tin.dur); }
            else if (cur->tout.dur > 0 && !cur->tout.id.empty() && !adjN && t >= cur->end() - cur->tout.dur) { a = cur; id = cur->tout.id; p = (float)((double)(t - (cur->end() - cur->tout.dur)) / cur->tout.dur); }
        }
        if (a || b)
        {
            auto A = a ? solo(*a) : blank(), B = b ? solo(*b) : blank(); if (!A || !B) continue; auto r = transition(A, B, id, easeOf(p, b ? b->tin.ease : a->tout.ease), w, h); Clip k; k.start = t; const Clip& bl = b ? *b : *a; k.blend = bl.blend; over(r, 1, k, nullptr, comp); continue;
        }
        if (!cur || cur->type == Clip::AUDIO) continue; float op = opacityOf(*cur, t);
        if (cur->type == Clip::ADJUST) { auto r = applyFx(comp, *cur, t, w, h); if (r != comp) { auto o = rt(w, h); if (!o) continue; { std::lock_guard<std::recursive_mutex> lk(gpu->mu); cx->CopyResource(o->tex[0].Get(), comp->tex[0].Get()); } comp = o; over(r, op, *cur, nullptr, comp); } continue; }
        over(full(*cur), op, *cur, nullptr, comp);
    }
    return comp;
}
/// 중첩된 타임라인의 s 시각 화면을 미리 풀어 둔다
void Compositor::warm(const Timeline& tl, tick s, int only, int depth)
{
    if (depth > 4) return; int vi = -1; for (auto& tr : tl.tracks) { if (tr.video) vi++; if (!tr.video || tr.hide || (only >= 0 && vi != only)) continue; for (auto& c : tr.clips) if (c.start <= s && c.end() > s) { if (c.type == Clip::SEQ && c.seq) warm(*c.seq, srcTime(c, s), c.angle, depth + 1); else if (c.type == Clip::VIDEO) { const std::string& p = useProxy && !c.proxy.empty() ? c.proxy : c.src; tick q = std::max<tick>(0, srcTime(c, s)); auto r = pool->get(c.id, p, q); if (r && r->ready != q) { r->at(q, c.rev, prepLim); if (!r->part) r->ready = q; } } break; } }
}
/// t 에 보일 원본의 장을 모두 풀어 둔다 (화면을 그리는 스레드는 그동안 작은 그림을 보인다)
void Compositor::settle(const Timeline& tl, tick t, bool back, const Lim* l, int depth)
{
    if (depth > 6) return; for (auto& tr : tl.tracks) { if (!tr.video || tr.hide) continue; for (auto& c : tr.clips)
    {
        if (l->cut()) return; tick m = TPS / 1000 + std::max(c.tin.dur, c.tout.dur) / 2; for (auto& n : tr.clips) if (n.start == c.end()) m = std::max(m, n.tin.dur / 2); if (c.start - m > t || c.end() + m <= t) continue; if (c.type == Clip::SEQ && c.seq) { settle(*c.seq, std::max<tick>(0, srcTime(c, t)), back, l, depth + 1); continue; } if (c.type != Clip::VIDEO) continue;
        const std::string& p = useProxy && !c.proxy.empty() ? c.proxy : c.src; tick s = std::max<tick>(0, srcTime(c, t) + c.vo); auto r = pool->get(c.id, p, s); if (r && !r->has(s)) { r->paceUs = 0; r->at(s, c.rev != back, l); }
    } }
}
void Compositor::prepare(const Timeline& tl, tick t, bool chase)
{
    for (auto& tr : tl.tracks)
    {
        if (!tr.video || tr.hide) continue; auto& cs = tr.clips; size_t i = std::upper_bound(cs.begin(), cs.end(), t, [](tick a, const Clip& b) { return a < b.start; }) - cs.begin();
        if (i > 0 && cs[i - 1].type == Clip::SEQ && cs[i - 1].seq && t < cs[i - 1].end()) prepare(*cs[i - 1].seq, srcTime(cs[i - 1], t));
        if (i < cs.size() && cs[i].type == Clip::SEQ && cs[i].seq && cs[i].start - t < TPS * 3 / 2) { bool same = i > 0 && cs[i - 1].type == Clip::SEQ && cs[i - 1].seqId == cs[i].seqId && cs[i - 1].angle == cs[i].angle; if (!same) warm(*cs[i].seq, srcTime(cs[i], cs[i].start), cs[i].angle, 0); }
        if (chase && i > 0 && cs[i - 1].type == Clip::VIDEO && t < cs[i - 1].end() && !cs[i - 1].rev) { const Clip& c = cs[i - 1]; const std::string& p = useProxy && !c.proxy.empty() ? c.proxy : c.src; tick s = std::max<tick>(0, srcTime(c, t) + c.vo); if (scrubHas(c.src, s)) { auto r = pool->get(c.id, p, s); if (r && !r->has(s) && !r->ahead(s)) r->at(s + (tick)(TPS * 0.12 * c.speed), false, prepLim); } }   // 재생을 막 시작해 훑기 그림을 보이는 동안 원본이 따라잡게
        if (i >= cs.size() || cs[i].type != Clip::VIDEO) continue; const Clip& c = cs[i]; tick lead = c.start - c.tin.dur / 2; if (lead - t > TPS * 2) continue;
        if (i > 0) { const Clip& q = cs[i - 1]; if (q.type == Clip::VIDEO && q.src == c.src && q.end() == c.start && !c.tin.dur && !c.rev && !q.rev && q.speed == c.speed && std::llabs(q.in + (tick)(q.dur * q.speed) - c.in) < TPS / 50) continue; }
        const std::string& p = useProxy && !c.proxy.empty() ? c.proxy : c.src; tick s = std::max<tick>(0, srcTime(c, c.start - c.tin.dur / 2)); auto r = pool->get(c.id, p, s); if (!r) continue; if (r->ready == s) continue; double left = sec(lead - t) * 0.6; r->paceUs = (int)std::max(0.0, std::min(12000.0, left * 1e6 / r->framesTo(s))); r->at(s, c.rev, prepLim); r->paceUs = 0; if (!r->part) r->ready = s;
    }
}
bool Compositor::toYuv(GTex& s, ID3D11RenderTargetView* y, ID3D11RenderTargetView* uv, int w, int h, bool ten)
{
    CB v{}; v.a[0] = ten ? 255.f / 1023 * 4 * (1023 * 64) / 65535 : 1; std::lock_guard<std::recursive_mutex> l(gpu->mu); put(gpu->ctx.Get(), cb.Get(), v); ID3D11ShaderResourceView* sv[1] = {s.srv[0].Get()}; draw(psYuvY.Get(), y, w, h, sv, 1, nullptr); draw(psYuvUV.Get(), uv, w / 2, h / 2, sv, 1, nullptr); return true;
}
void Compositor::copyTo(GTex& s, ID3D11RenderTargetView* rtv, int tw, int th, RECT r, uint32_t back)
{
    CB v{}; v.m0[0] = (float)r.left / tw; v.m0[1] = (float)r.top / th; v.m0[2] = std::max(1.f, (float)(r.right - r.left)) / tw; v.m0[3] = std::max(1.f, (float)(r.bottom - r.top)) / th; v.px[2] = (float)tw; v.px[3] = (float)th; v.a[3] = s.w > (r.right - r.left) * 1.3 ? 4.f : 1.f;
    v.bg[0] = (back >> 16 & 255) / 255.f; v.bg[1] = (back >> 8 & 255) / 255.f; v.bg[2] = (back & 255) / 255.f; std::lock_guard<std::recursive_mutex> l(gpu->mu); put(gpu->ctx.Get(), cb.Get(), v); ID3D11ShaderResourceView* sv[1] = {s.srv[0].Get()}; draw(psCopy.Get(), rtv, tw, th, sv, 1, nullptr);
}
