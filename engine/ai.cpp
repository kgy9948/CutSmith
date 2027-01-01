// CutSmith.AI.dll: 신경망으로 그림을 키우고(2배 · 4배) 두 장 사이의 장면을 만든다. ncnn 으로 Vulkan 위에서 돌아 AMD · NVIDIA · Intel 이 같은 길을 쓴다.
// 엔진과 따로 둔 까닭: 이 파일이나 Vulkan 이 없어도 CutSmith 의 나머지는 그대로 돌아야 한다. 밖으로 보내는 것도 받는 것도 없다.
// 그림은 한 점에 4바이트(BGRA) 또는 8바이트(16비트 실수 RGBA). 타일로 나누어 메모리와 한 번에 거는 일의 길이(드라이버가 끊기 전)를 지킨다.
#include <algorithm>
#include <chrono>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <map>
#include <memory>
#include <mutex>
#include <string>
#include <vector>
#include "net.h"
#include "gpu.h"
#include "command.h"
#include "pipeline.h"
#include "datareader.h"
#ifdef _WIN32
#include <windows.h>
#define API extern "C" __declspec(dllexport)
#else
#define API extern "C" __attribute__((visibility("default")))
#endif
using ncnn::Mat; using ncnn::VkMat; typedef std::vector<ncnn::vk_constant_type> Cs; typedef std::vector<VkMat> Bs;
static std::mutex gMu; static bool gOn = false; static int gUse = 0;
static const char* HEAD = "#version 450\n#if NCNN_fp16_storage\n#extension GL_EXT_shader_16bit_storage: require\n#endif\n#if NCNN_fp16_arithmetic\n#extension GL_EXT_shader_explicit_arithmetic_types_float16: require\n#endif\n";
static const char* PIX = R"(
vec3 px(ivec2 q){q=clamp(q,ivec2(0),ivec2(p.sw-1,p.sh-1));int i=q.y*p.sw+q.x;if(p.deep==0){uint v=IN[i];return vec3((v>>16)&255u,(v>>8)&255u,v&255u)/255.0;}vec2 a=unpackHalf2x16(IN[i*2]),b=unpackHalf2x16(IN[i*2+1]);return vec3(a,b.x);}
void put(int i,vec3 c){c=clamp(c,0.0,1.0);if(p.deep==0){uvec3 u=uvec3(c*255.0+0.5);OUT[i]=0xFF000000u|u.r<<16|u.g<<8|u.b;}else{OUT[i*2]=packHalf2x16(c.rg);OUT[i*2+1]=packHalf2x16(vec2(c.b,1));}}
)";
static std::string swap(std::string s, const char* a, const char* b) { for (size_t i = 0; (i = s.find(a, i)) != std::string::npos; i += strlen(b)) s.replace(i, strlen(a), b); return s; }
static std::string pix(const char* in, const char* out) { std::string s = swap(PIX, "IN[", (std::string(in) + "[").c_str()); if (!out) return s.substr(0, s.find("void put")); return swap(s, "OUT[", (std::string(out) + "[").c_str()); }
// 원본 → 신경망이 받는 모양 (타일 하나)
static std::string upPre() { return std::string(HEAD) + R"(layout(binding=0) readonly buffer A{uint src[];};layout(binding=1) writeonly buffer B{sfp dst[];};
layout(push_constant) uniform parameter{int sw;int sh;int deep;int ox;int oy;int w;int h;int cs;int luma;} p;)" + pix("src", nullptr) + R"(
void main(){ivec2 g=ivec2(gl_GlobalInvocationID.xy);if(g.x>=p.w||g.y>=p.h)return;vec3 c=clamp(px(g+ivec2(p.ox,p.oy)),0.0,1.0);int i=g.y*p.w+g.x;
if(p.luma==1){buffer_st1(dst,i,afp(dot(c,vec3(0.2126,0.7152,0.0722))));}else{buffer_st1(dst,i,afp(c.r));buffer_st1(dst,p.cs+i,afp(c.g));buffer_st1(dst,p.cs*2+i,afp(c.b));}})"; }
// 신경망이 준 것 → 결과 그림의 제자리. 밝기만 키우는 모델이면 색은 원본에서 (Catmull-Rom)
static std::string upPost() { return std::string(HEAD) + R"(layout(binding=0) readonly buffer A{sfp net[];};layout(binding=1) readonly buffer B{uint src[];};layout(binding=2) writeonly buffer C{uint dst[];};
layout(push_constant) uniform parameter{int sw;int sh;int deep;int x0;int y0;int w;int h;int px0;int py0;int nw;int nh;int cs;int k;int luma;float mixv;float guard;} p;)" + pix("src", "dst") + R"(
vec4 cw(float t){return vec4(((-0.5*t+1.0)*t-0.5)*t,(1.5*t-2.5)*t*t+1.0,((-1.5*t+2.0)*t+0.5)*t,(0.5*t-0.5)*t*t);}
vec3 rw(ivec2 f,vec4 a){return a.x*px(f+ivec2(-1,0))+a.y*px(f)+a.z*px(f+ivec2(1,0))+a.w*px(f+ivec2(2,0));}
vec3 base(ivec2 o){vec2 s=(vec2(o)+0.5)/float(p.k)-0.5;ivec2 f=ivec2(floor(s));vec2 t=s-vec2(f);vec4 a=cw(t.x),b=cw(t.y);return b.x*rw(f+ivec2(0,-1),a)+b.y*rw(f,a)+b.z*rw(f+ivec2(0,1),a)+b.w*rw(f+ivec2(0,2),a);}
// 글자 지킴이: 다시 줄였을 때 원본과 guard 넘게 다른 만큼만 되돌린다 → 압축 얼룩(작은 차이)은 지우되 글자 획이 다른 모양으로 바뀌지는 않는다
vec3 dn(ivec2 q){q=clamp(q,ivec2(0),ivec2(p.sw-1,p.sh-1));ivec2 a=q*p.k-ivec2(p.x0-p.px0,p.y0-p.py0);if(a.x<0||a.y<0||a.x+p.k>p.nw||a.y+p.k>p.nh)return vec3(0);vec3 s=vec3(0);for(int y=0;y<p.k;y++)for(int x=0;x<p.k;x++){int j=(a.y+y)*p.nw+a.x+x;s+=vec3(buffer_ld1(net,j),buffer_ld1(net,p.cs+j),buffer_ld1(net,p.cs*2+j));}vec3 r=px(q)-s/float(p.k*p.k);return sign(r)*max(abs(r)-p.guard,0.0);}
vec3 dr(ivec2 f,vec4 a){return a.x*dn(f+ivec2(-1,0))+a.y*dn(f)+a.z*dn(f+ivec2(1,0))+a.w*dn(f+ivec2(2,0));}
vec3 back(ivec2 o){vec2 s=(vec2(o)+0.5)/float(p.k)-0.5;ivec2 f=ivec2(floor(s));vec2 t=s-vec2(f);vec4 a=cw(t.x),b=cw(t.y);return b.x*dr(f+ivec2(0,-1),a)+b.y*dr(f,a)+b.z*dr(f+ivec2(0,1),a)+b.w*dr(f+ivec2(0,2),a);}
void main(){ivec2 g=ivec2(gl_GlobalInvocationID.xy);if(g.x>=p.w||g.y>=p.h)return;ivec2 o=g+ivec2(p.x0,p.y0);int i=(g.y+p.py0)*p.nw+g.x+p.px0;vec3 c;
if(p.luma==1){vec3 b=base(o);float y=float(buffer_ld1(net,i));c=b+(y-dot(b,vec3(0.2126,0.7152,0.0722)))*p.mixv;}
else{c=vec3(buffer_ld1(net,i),buffer_ld1(net,p.cs+i),buffer_ld1(net,p.cs*2+i));if(p.guard<0.999)c+=back(o);if(p.mixv<0.999)c=mix(base(o),c,p.mixv);}
put(o.y*p.sw*p.k+o.x,c);})"; }
// 사이 장면: 줄여서(배율 s) 넣고, 움직임과 가림만 받아 원본 크기에서 직접 옮겨 붙인다 → 큰 그림도 또렷하고 빠르다
static std::string fiPre() { return std::string(HEAD) + R"(layout(binding=0) readonly buffer A{uint src[];};layout(binding=1) writeonly buffer B{sfp dst[];};
layout(push_constant) uniform parameter{int sw;int sh;int deep;int s;int w;int h;int cs;} p;)" + pix("src", nullptr) + R"(
void main(){ivec2 g=ivec2(gl_GlobalInvocationID.xy);if(g.x>=p.w||g.y>=p.h)return;vec3 c=vec3(0);for(int j=0;j<p.s;j++)for(int i=0;i<p.s;i++)c+=px(g*p.s+ivec2(i,j));c=clamp(c/float(p.s*p.s),0.0,1.0);int i=g.y*p.w+g.x;buffer_st1(dst,i,afp(c.r));buffer_st1(dst,p.cs+i,afp(c.g));buffer_st1(dst,p.cs*2+i,afp(c.b));})"; }
static std::string fiTime() { return std::string(HEAD) + "layout(binding=0) writeonly buffer A{sfp d[];};layout(push_constant) uniform parameter{int w;int h;float t;} p;void main(){ivec2 g=ivec2(gl_GlobalInvocationID.xy);if(g.x<p.w&&g.y<p.h)buffer_st1(d,g.y*p.w+g.x,afp(p.t));}"; }
static std::string fiPost() { std::string a = pix("ima", "dst"), b = swap(pix("imb", nullptr), "vec3 px(", "vec3 pb("); a = swap(a, "vec3 px(", "vec3 pa("); return std::string(HEAD) + R"(layout(binding=0) readonly buffer A{uint ima[];};layout(binding=1) readonly buffer B{uint imb[];};layout(binding=2) readonly buffer F{sfp fl[];};layout(binding=3) readonly buffer M{sfp mk[];};layout(binding=4) writeonly buffer O{uint dst[];};layout(binding=5) buffer S{uint st[];};layout(binding=6) readonly buffer W{uint wt[];};
layout(push_constant) uniform parameter{int sw;int sh;int deep;int s;int w;int h;int cs;int fixedOn;} p;)" + a + b + R"(
vec4 cw(float t){return vec4(((-0.5*t+1.0)*t-0.5)*t,(1.5*t-2.5)*t*t+1.0,((-1.5*t+2.0)*t+0.5)*t,(0.5*t-0.5)*t*t);}
vec3 rca(ivec2 f,vec4 a){return a.x*pa(f+ivec2(-1,0))+a.y*pa(f)+a.z*pa(f+ivec2(1,0))+a.w*pa(f+ivec2(2,0));}
vec3 ca(vec2 s){ivec2 f=ivec2(floor(s));vec2 t=s-vec2(f);vec4 x=cw(t.x),y=cw(t.y);return y.x*rca(f+ivec2(0,-1),x)+y.y*rca(f,x)+y.z*rca(f+ivec2(0,1),x)+y.w*rca(f+ivec2(0,2),x);}
vec3 rcb(ivec2 f,vec4 a){return a.x*pb(f+ivec2(-1,0))+a.y*pb(f)+a.z*pb(f+ivec2(1,0))+a.w*pb(f+ivec2(2,0));}
vec3 cb(vec2 s){ivec2 f=ivec2(floor(s));vec2 t=s-vec2(f);vec4 x=cw(t.x),y=cw(t.y);return y.x*rcb(f+ivec2(0,-1),x)+y.y*rcb(f,x)+y.z*rcb(f+ivec2(0,1),x)+y.w*rcb(f+ivec2(0,2),x);}
float fv(int c,int x,int y){return float(buffer_ld1(fl,c*p.cs+y*p.w+x));}float mv(int x,int y){return float(buffer_ld1(mk,y*p.w+x));}
// 지운 글자가 있던 자리(메운 색)는 덜 믿고, 다른 장에 보이는 진짜 배경을 쓴다
float wv(vec2 q){ivec2 i=clamp(ivec2(floor(q+0.5)),ivec2(0),ivec2(p.sw-1,p.sh-1));int k=i.y*p.sw+i.x;return float((wt[k>>2]>>uint((k&3)*8))&255u)/255.0;}
void main(){ivec2 g=ivec2(gl_GlobalInvocationID.xy);if(g.x>=p.sw||g.y>=p.sh)return;vec2 q=clamp((vec2(g)+0.5)/float(p.s)-0.5,vec2(0),vec2(p.w-1,p.h-1));ivec2 f=ivec2(floor(q));vec2 t=q-vec2(f);int x1=min(f.x+1,p.w-1),y1=min(f.y+1,p.h-1);vec4 v;
for(int c=0;c<4;c++)v[c]=mix(mix(fv(c,f.x,f.y),fv(c,x1,f.y),t.x),mix(fv(c,f.x,y1),fv(c,x1,y1),t.x),t.y)*float(p.s);float m=1.0/(1.0+exp(-mix(mix(mv(f.x,f.y),mv(x1,f.y),t.x),mix(mv(f.x,y1),mv(x1,y1),t.x),t.y)));
vec3 A=ca(vec2(g)+v.xy),B=cb(vec2(g)+v.zw);if(p.fixedOn==1){float ma=m*(1.02-wv(vec2(g)+v.xy)),mb=(1.0-m)*(1.02-wv(vec2(g)+v.zw));m=(ma+1e-5*m)/(ma+mb+1e-5);}if((g.x&3)==0&&(g.y&3)==0){vec3 d=abs(clamp(A,0.0,1.0)-clamp(B,0.0,1.0));atomicAdd(st[0],uint(max(d.r,max(d.g,d.b))*255.0));}put(g.y*p.sw+g.x,A*m+B*(1.0-m));})"; }
/// RIFE 의 warp 층 (nihui/rife-ncnn-vulkan, MIT 의 것을 다시 씀). 자리 계산은 늘 32비트로 해서 넓은 그림에서도 어긋나지 않는다
struct Warp : ncnn::Layer
{
    ncnn::Pipeline *p1 = nullptr, *p4 = nullptr; Warp() { support_vulkan = true; one_blob_only = false; }
    static std::string code(int n) { std::string s = std::string(HEAD) + "layout(binding=0) readonly buffer A{T im[];};layout(binding=1) readonly buffer B{sfp fl[];};layout(binding=2) writeonly buffer C{T o[];};layout(push_constant) uniform parameter{int w;int h;int c;int cs;int fs;} p;\nvoid main(){ivec3 g=ivec3(gl_GlobalInvocationID);if(g.x>=p.w||g.y>=p.h||g.z>=p.c)return;int i=g.y*p.w+g.x;vec2 s=vec2(g.xy)+vec2(buffer_ld1(fl,i),buffer_ld1(fl,p.fs+i));ivec2 f=ivec2(floor(s));V t=V(0);ivec2 a=clamp(f,ivec2(0),ivec2(p.w-1,p.h-1)),b=clamp(f+1,ivec2(0),ivec2(p.w-1,p.h-1));vec2 k=s-vec2(f);int z=g.z*p.cs;V v0=V(LD(im,z+a.y*p.w+a.x)),v1=V(LD(im,z+a.y*p.w+b.x)),v2=V(LD(im,z+b.y*p.w+a.x)),v3=V(LD(im,z+b.y*p.w+b.x));t=mix(mix(v0,v1,k.x),mix(v2,v3,k.x),k.y);ST(o,z+i,H(t));}"; s = swap(s, "T im", n == 4 ? "sfpvec4 im" : "sfp im"); s = swap(s, "{T o", n == 4 ? "{sfpvec4 o" : "{sfp o"); s = swap(s, "V(", n == 4 ? "vec4(" : "float("); s = swap(s, "V t", n == 4 ? "vec4 t" : "float t"); s = swap(s, "V v", n == 4 ? "vec4 v" : "float v"); s = swap(s, "LD(", n == 4 ? "buffer_ld4(" : "buffer_ld1("); s = swap(s, "ST(", n == 4 ? "buffer_st4(" : "buffer_st1("); return swap(s, "H(", n == 4 ? "afpvec4(" : "afp("); }
    ncnn::Pipeline* mk(int n, const ncnn::Option& o) { std::vector<uint32_t> sp; if (ncnn::compile_spirv_module((code(n) + "\n\n").c_str(), o, sp)) return nullptr; auto* p = new ncnn::Pipeline(vkdev); p->set_optimal_local_size_xyz(8, 8, 1); if (p->create(sp.data(), sp.size() * 4, {})) { delete p; return nullptr; } return p; }
    int create_pipeline(const ncnn::Option& o) override { p1 = mk(1, o); p4 = mk(4, o); return p1 && p4 ? 0 : -1; } int destroy_pipeline(const ncnn::Option&) override { delete p1; delete p4; p1 = p4 = nullptr; return 0; }
    int forward(const std::vector<VkMat>& b, std::vector<VkMat>& t, ncnn::VkCompute& cmd, const ncnn::Option& o) const override { auto &im = b[0], &fl = b[1]; t[0].create(im.w, im.h, im.c, im.elemsize, im.elempack, o.blob_vkallocator); if (t[0].empty()) return -100; Cs c(5); c[0].i = im.w; c[1].i = im.h; c[2].i = im.c; c[3].i = (int)im.cstep; c[4].i = (int)fl.cstep; cmd.record_pipeline(im.elempack == 4 ? p4 : p1, {im, fl, t[0]}, c, t[0]); return 0; }
};
static ncnn::Layer* warpNew(void*) { return new Warp; }
static bool slurp(const std::string& f, std::string& o)
{
#ifdef _WIN32
    wchar_t w[1024]; MultiByteToWideChar(CP_UTF8, 0, f.c_str(), -1, w, 1024); FILE* h = _wfopen(w, L"rb");
#else
    FILE* h = fopen(f.c_str(), "rb");
#endif
    if (!h) return false; fseek(h, 0, SEEK_END); o.resize((size_t)ftell(h)); fseek(h, 0, SEEK_SET); bool ok = fread(&o[0], 1, o.size(), h) == o.size(); fclose(h); return ok;
}
struct Base
{
    ncnn::VulkanDevice* dev = nullptr; ncnn::Net net; ncnn::VkAllocator *ba = nullptr, *sa = nullptr; std::string bin, param, err; bool deep = false; std::map<std::string, ncnn::Pipeline*> ps; bool oom = false, lost = false;
    ~Base() { hold.clear(); for (auto& p : ps) delete p.second; net.clear(); if (ba) { ba->clear(); dev->reclaim_blob_allocator(ba); } if (sa) { sa->clear(); dev->reclaim_staging_allocator(sa); } }
    bool open(int gpu, bool fp16a)
    {
        dev = ncnn::get_gpu_device(gpu); if (!dev) { err = "no Vulkan device"; return false; } auto& o = net.opt; o.use_vulkan_compute = true; o.num_threads = 1; o.use_fp16_packed = o.use_fp16_storage = dev->info.support_fp16_storage(); o.use_fp16_arithmetic = fp16a && dev->info.support_fp16_arithmetic(); o.use_int8_storage = false; o.use_bf16_storage = false; net.set_vulkan_device(dev); ba = dev->acquire_blob_allocator(); sa = dev->acquire_staging_allocator(); return true;
    }
    bool load() { net.register_custom_layer("rife.Warp", warpNew); if (net.load_param_mem(param.c_str())) { err = "model (param)"; return false; } const unsigned char* p = (const unsigned char*)bin.data(); ncnn::DataReaderFromMemory r(p); if (net.load_model(r)) { err = "model (weights)"; return false; } return true; }
    ncnn::Option opt() { auto o = net.opt; o.blob_vkallocator = ba; o.workspace_vkallocator = ba; o.staging_vkallocator = sa; return o; }
    ncnn::Pipeline* pipe(const char* n, const std::string& src) { auto& p = ps[n]; if (p) return p; std::vector<uint32_t> sp; auto o = net.opt; if (ncnn::compile_spirv_module((src + "\n\n").c_str(), o, sp)) { err = std::string("shader ") + n; return nullptr; } p = new ncnn::Pipeline(dev); p->set_optimal_local_size_xyz(8, 8, 1); if (p->create(sp.data(), sp.size() * 4, {})) { delete p; p = nullptr; err = std::string("pipeline ") + n; } return p; }
    /// 그림을 통째로 그래픽 메모리에 (줄 사이 빈칸은 뺀다)
    bool upload(const uint8_t* s, int stride, int w, int h, VkMat& g, ncnn::VkCompute& cmd) { int b = deep ? 8 : 4; VkMat st; st.create(w * (b / 4), h, 4u, sa); if (st.empty()) { oom = true; return false; } for (int y = 0; y < h; y++) memcpy((uint8_t*)st.mapped_ptr() + (size_t)y * w * b, s + (size_t)y * stride, (size_t)w * b); st.allocator->flush(st.data); g.create(w * (b / 4), h, 4u, ba); if (g.empty()) { oom = true; return false; } st.data->access_flags = VK_ACCESS_HOST_WRITE_BIT; st.data->stage_flags = VK_PIPELINE_STAGE_HOST_BIT; auto o = opt(); cmd.record_clone(st, g, o); hold.push_back(st); return true; }
    std::vector<VkMat> hold;   // 올리는 중인 메모리: 일을 걸기 전에 놓으면 다음 그림이 덮어쓴다
    bool go(ncnn::VkCompute& cmd) { bool bad = cmd.submit_and_wait() != 0; hold.clear(); if (bad) { lost = true; err = "device lost"; return false; } cmd.reset(); return true; }
};
// ── 키우기 ──
struct Up : Base
{
    int k = 2; bool luma = false; float mixv = 1, guard = 1; int tile = 192, pad = 32, maxTile = 4096; double perPx = 0;
    /// kind: faithful(밝기 2배) · natural · anime. 4배 모델은 마지막 층의 이웃한 값을 평균해 2배로도 쓴다 (합은 선형이라 4배로 만든 뒤 줄인 것과 똑같다)
    bool init(const std::string& dir, const std::string& kind, int scale, float clean, int gpu)
    {
        k = scale == 4 ? 4 : 2; if (!open(gpu, true)) return false; { int mb = (int)dev->get_heap_budget(); maxTile = mb > 0 && mb < 3500 ? 448 : mb < 7000 ? 704 : 1024; }   // 크게 잡아도 빨라지지 않는데 메모리만 먹는다 (1920 이면 9GB, 1024 면 3GB 안쪽) luma = kind == "faithful"; if (luma) { k = 2; if (!slurp(dir + "/faithful.param", param) || !slurp(dir + "/faithful.bin", bin)) { err = "missing model"; return false; } return load(); }
        std::string b2; if (!slurp(dir + "/" + kind + ".param", param) || !slurp(dir + "/" + kind + ".bin", bin)) { err = "missing model"; return false; } if (kind == "natural" && clean < 0.999f) { if (!slurp(dir + "/natural-keep.bin", b2) || b2.size() != bin.size()) { err = "missing model"; return false; } }
        // 파일은 층 차례대로 [표시 4바이트][가중치 half][치우침 float] · PReLU 는 float. 두 모델을 섞고, 필요하면 마지막 층을 2배용으로 줄인다
        std::string out, pr; size_t at = 0, ls = 0; auto H = [](uint16_t h) { return ncnn::float16_to_float32(h); }; while (ls < param.size()) { size_t le = param.find('\n', ls); if (le == std::string::npos) le = param.size(); std::string ln = param.substr(ls, le - ls); ls = le + 1; auto num = [&](const char* key) { size_t i = ln.find(key); return i == std::string::npos ? 0 : atoi(ln.c_str() + i + strlen(key)); }; bool last = ln.find(" last ") != std::string::npos;
            if (ln.compare(0, 11, "Convolution") == 0) { int no = num(" 0="), nw = num(" 6="); std::vector<float> w((size_t)nw), b((size_t)no); auto* q = (const uint16_t*)(bin.data() + at + 4); auto* q2 = b2.empty() ? nullptr : (const uint16_t*)(b2.data() + at + 4); for (int i = 0; i < nw; i++) w[i] = q2 ? H(q[i]) * clean + H(q2[i]) * (1 - clean) : H(q[i]); size_t wb = ((size_t)nw * 2 + 3) & ~(size_t)3; auto* f = (const float*)(bin.data() + at + 4 + wb); auto* f2 = b2.empty() ? nullptr : (const float*)(b2.data() + at + 4 + wb); for (int i = 0; i < no; i++) b[i] = f2 ? f[i] * clean + f2[i] * (1 - clean) : f[i]; at += 4 + wb + (size_t)no * 4;
                if (last && k == 2) { int per = nw / no, n2 = no / 4; std::vector<float> w2((size_t)n2 * per), c2((size_t)n2); for (int c = 0; c < 3; c++) for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) { int i = c * 16 + y * 4 + x, j = c * 4 + y / 2 * 2 + x / 2; for (int z = 0; z < per; z++) w2[(size_t)j * per + z] += w[(size_t)i * per + z] / 4; c2[j] += b[i] / 4; } w.swap(w2); b.swap(c2); no = n2; nw = (int)w.size(); ln = swap(swap(ln, " 0=48", " 0=12"), " 6=27648", " 6=6912"); }
                uint32_t tag = 0x01306B47; out.append((char*)&tag, 4); std::vector<uint16_t> hv(((size_t)nw + 1) & ~(size_t)1); for (int i = 0; i < nw; i++) hv[i] = ncnn::float32_to_float16(w[i]); out.append((char*)hv.data(), hv.size() * 2); out.append((char*)b.data(), b.size() * 4); }
            else if (ln.compare(0, 5, "PReLU") == 0) { int n = num(" 0="); auto *f = (const float*)(bin.data() + at), *f2 = b2.empty() ? nullptr : (const float*)(b2.data() + at); for (int i = 0; i < n; i++) { float v = f2 ? f[i] * clean + f2[i] * (1 - clean) : f[i]; out.append((char*)&v, 4); } at += (size_t)n * 4; }
            else if (k == 2 && ln.compare(0, 12, "PixelShuffle") == 0) ln = swap(ln, " 0=4", " 0=2"); else if (k == 2 && ln.compare(0, 6, "Interp") == 0) ln = swap(ln, "4.0", "2.0"); pr += ln + "\n"; }
        bin.swap(out); param.swap(pr); return load();
    }
    bool one(const VkMat& src, VkMat& dst, int sw, int sh, int x, int y, int w, int h)
    {
        int lx = std::min(x, pad), ly = std::min(y, pad), rx = std::min(sw - x - w, pad), ry = std::min(sh - y - h, pad), tw = lx + w + rx, th = ly + h + ry; auto o = opt(); ncnn::VkCompute cmd(dev); auto *a = pipe("upPre", upPre()), *b = pipe("upPost", upPost()); if (!a || !b) return false;
        VkMat in, out; in.create(tw, th, luma ? 1 : 3, o.use_fp16_storage ? 2u : 4u, 1, ba); if (in.empty()) { oom = true; return false; } Cs c(9); c[0].i = sw; c[1].i = sh; c[2].i = deep; c[3].i = x - lx; c[4].i = y - ly; c[5].i = tw; c[6].i = th; c[7].i = (int)in.cstep; c[8].i = luma; VkMat ds; ds.w = tw; ds.h = th; ds.c = 1; ds.d = 1; cmd.record_pipeline(a, {src, in}, c, ds);
        { auto ex = net.create_extractor(); ex.set_blob_vkallocator(ba); ex.set_workspace_vkallocator(ba); ex.set_staging_vkallocator(sa); ex.input("in0", in); VkMat r; int q = ex.extract("out0", r, cmd); if (q || r.empty()) { oom = true; return false; } out = r; }
        if (out.elempack != 1) { VkMat u; dev->convert_packing(out, u, 1, cmd, o); out = u; if (out.empty()) { oom = true; return false; } } Cs d(16); d[0].i = sw; d[1].i = sh; d[2].i = deep; d[3].i = x * k; d[4].i = y * k; d[5].i = w * k; d[6].i = h * k; d[7].i = lx * k; d[8].i = ly * k; d[9].i = out.w; d[10].i = out.h; d[11].i = (int)out.cstep; d[12].i = k; d[13].i = luma; d[14].f = mixv; d[15].f = guard; ds.w = w * k; ds.h = h * k; cmd.record_pipeline(b, {out, src, dst}, d, ds); return go(cmd);
    }
    bool run(const uint8_t* s, int ss, int w, int h, uint8_t* o, int os)
    {
        int b = deep ? 8 : 4; VkMat src, dst; { ncnn::VkCompute cmd(dev); if (!upload(s, ss, w, h, src, cmd)) return false; if (!go(cmd)) return false; } dst.create(w * k * (b / 4), h * k, 4u, ba); if (dst.empty()) { oom = true; return false; }
        for (int y = 0; y < h;) { int th = std::min(tile, h - y); if (h - y - th < 32) th = h - y; for (int x = 0; x < w;) { int tw = std::min(tile, w - x); if (w - x - tw < 32) tw = w - x; auto q0 = std::chrono::steady_clock::now(); if (!one(src, dst, w, h, x, y, tw, th)) return false; double t = std::chrono::duration<double>(std::chrono::steady_clock::now() - q0).count(); perPx = t / ((tw + 2.0 * pad) * (th + 2.0 * pad)); x += tw; } y += th; }
        // 한 번에 거는 일이 0.3초를 넘지 않는 가장 큰 타일로 (처음 몇 장에서 자리 잡는다)
        int best = (int)std::sqrt(std::max(1.0, 0.3 / std::max(1e-12, perPx))) - 2 * pad; best = std::max(96, std::min({best, maxTile, tile * 2})); if (best > tile || best < tile * 3 / 4) tile = best / 32 * 32;
        VkMat st; st.create(dst.w, dst.h, 4u, sa); if (st.empty()) { oom = true; return false; } ncnn::VkCompute cmd(dev); auto op = opt(); op.blob_vkallocator = sa; cmd.record_clone(dst, st, op); if (!go(cmd)) return false; st.allocator->invalidate(st.data); for (int y = 0; y < h * k; y++) memcpy(o + (size_t)y * os, (uint8_t*)st.mapped_ptr() + (size_t)y * w * k * b, (size_t)w * k * b); return true;
    }
};
// ── 사이 장면 ──
struct Fi : Base
{
    struct Slot { int64_t id = -1; VkMat full, small; } sl[2]; int s = 1, force = 0, W = 0, H = 0, pw = 0, ph = 0; double resid = 0;
    bool init(const std::string& dir, int gpu) { if (!open(gpu, true)) return false; if (!slurp(dir + "/between.param", param) || !slurp(dir + "/between.bin", bin)) { err = "missing model"; return false; } return load(); }
    int slot(int64_t id, const uint8_t* p, int stride, int keep, ncnn::VkCompute& cmd)
    {
        for (int i = 0; i < 2; i++) if (sl[i].id == id) return i; int i = keep == 0 ? 1 : keep == 1 ? 0 : sl[0].id <= sl[1].id ? 0 : 1; auto& q = sl[i]; q.id = -1; q.full.release(); q.small.release(); if (!upload(p, stride, W, H, q.full, cmd)) return -1; auto* a = pipe("fiPre", fiPre()); if (!a) return -1; q.small.create(pw, ph, 3, net.opt.use_fp16_storage ? 2u : 4u, 1, ba); if (q.small.empty()) { oom = true; return -1; }
        Cs c(7); c[0].i = W; c[1].i = H; c[2].i = deep; c[3].i = s; c[4].i = pw; c[5].i = ph; c[6].i = (int)q.small.cstep; VkMat ds; ds.w = pw; ds.h = ph; ds.c = ds.d = 1; cmd.record_pipeline(a, {q.full, q.small}, c, ds); q.id = id; return i;
    }
    void drop() { for (auto& q : sl) { q.id = -1; q.full.release(); q.small.release(); } }
    bool run(int64_t ia, const uint8_t* a, int64_t ib, const uint8_t* b, int stride, int w, int h, float t, uint8_t* o, int os, int want, const uint8_t* fixed_)
    {
        int ns = want > 0 ? want : w * (double)h > 3.2e6 ? 2 : 1; if (w != W || h != H || ns != s) { drop(); W = w; H = h; s = ns; pw = ((w + s - 1) / s + 31) / 32 * 32; ph = ((h + s - 1) / s + 31) / 32 * 32; } auto op = opt(); int by = deep ? 8 : 4; VkMat dst, st, sta, stat; auto *pt = pipe("fiTime", fiTime()), *pp = pipe("fiPost", fiPost()); if (!pt || !pp) return false;
        { ncnn::VkCompute cmd(dev); int i = slot(ia, a, stride, sl[0].id == ib ? 0 : sl[1].id == ib ? 1 : -1, cmd); if (i < 0) return drop(), false; int j = slot(ib, b, stride, i, cmd); if (j < 0) return drop(), false; VkMat tm; tm.create(pw, ph, 1, op.use_fp16_storage ? 2u : 4u, 1, ba); if (tm.empty()) { oom = true; return false; } Cs c(3); c[0].i = pw; c[1].i = ph; c[2].f = t; VkMat ds; ds.w = pw; ds.h = ph; ds.c = ds.d = 1; cmd.record_pipeline(pt, {tm}, c, ds);
            VkMat fl, mk; { auto ex = net.create_extractor(); ex.set_blob_vkallocator(ba); ex.set_workspace_vkallocator(ba); ex.set_staging_vkallocator(sa); ex.input("in0", sl[i].small); ex.input("in1", sl[j].small); ex.input("in2", tm); if (ex.extract("flow", fl, cmd) || ex.extract("mask", mk, cmd) || fl.empty() || mk.empty()) { oom = true; drop(); return false; } }
            for (auto* m : {&fl, &mk}) if (m->elempack != 1) { VkMat u; dev->convert_packing(*m, u, 1, cmd, op); *m = u; if (u.empty()) { oom = true; drop(); return false; } } dst.create(w * (by / 4), h, 4u, ba); stat.create(16, 4u, sa); if (dst.empty() || stat.empty()) { oom = true; drop(); return false; } memset(stat.mapped_ptr(), 0, 64); stat.allocator->flush(stat.data);
            VkMat wm, ws; wm.create(fixed_ ? (w * h + 3) / 4 : 4, 4u, ba); if (wm.empty()) { oom = true; drop(); return false; } if (fixed_) { ws.create((w * h + 3) / 4, 4u, sa); if (ws.empty()) { oom = true; drop(); return false; } memcpy(ws.mapped_ptr(), fixed_, (size_t)w * h); ws.allocator->flush(ws.data); ws.data->access_flags = VK_ACCESS_HOST_WRITE_BIT; ws.data->stage_flags = VK_PIPELINE_STAGE_HOST_BIT; cmd.record_clone(ws, wm, op); hold.push_back(ws); }
            Cs d(8); d[7].i = fixed_ != nullptr; d[0].i = w; d[1].i = h; d[2].i = deep; d[3].i = s; d[4].i = pw; d[5].i = ph; d[6].i = (int)fl.cstep; ds.w = w; ds.h = h; cmd.record_pipeline(pp, {sl[i].full, sl[j].full, fl, mk, dst, stat, wm}, d, ds); st.create(dst.w, dst.h, 4u, sa); if (st.empty()) { oom = true; drop(); return false; } auto o2 = op; o2.blob_vkallocator = sa; cmd.record_clone(dst, st, o2); if (!go(cmd)) return drop(), false; }
        st.allocator->invalidate(st.data); stat.allocator->invalidate(stat.data); resid = ((uint32_t*)stat.mapped_ptr())[0] / std::max(1.0, std::ceil(w / 4.0) * std::ceil(h / 4.0)); for (int y = 0; y < h; y++) memcpy(o + (size_t)y * os, (uint8_t*)st.mapped_ptr() + (size_t)y * w * by, (size_t)w * by); return true;
    }
};
/// 시험: CS_AI_FAIL=oom(큰 타일은 메모리 모자람) · oomall(늘) · lost(다섯 번째에 한 번 장치 사라짐) · lostall(다섯 번째부터 늘)
static int failNow(int tile) { static const char* e = getenv("CS_AI_FAIL"); if (!e) return 0; static int n = 0; n++; if (!strcmp(e, "oom")) return tile > 96 ? 2 : 0; if (!strcmp(e, "oomall")) return 2; if (!strcmp(e, "lost")) return n == 5 ? 3 : 0; return !strcmp(e, "lostall") && n >= 5 ? 3 : 0; }
static bool start() { std::lock_guard<std::mutex> l(gMu); if (!gOn) gOn = ncnn::create_gpu_instance() == 0 && ncnn::get_gpu_count() > 0; return gOn; }
static int put(const std::string& s, char* out, int cap) { int n = (int)s.size(); if (n + 1 > cap) return -(n + 1); memcpy(out, s.c_str(), (size_t)n + 1); return n; }
static bool real(int i) { return ncnn::get_gpu_info(i).type() != 3 || getenv("CS_AI_CPU"); }
/// 쓸 장치: 그림을 그리는 카드와 같은 것 → 외장 → 내장. 소프트웨어 장치는 시험할 때만. 없으면 -1
static int pick(int vendor, int device) { int n = ncnn::get_gpu_count(), b = -1, s = -1; for (int i = 0; i < n; i++) { if (!real(i)) continue; auto& f = ncnn::get_gpu_info(i); int v = vendor && (int)f.vendor_id() == vendor ? ((int)f.device_id() == device ? 100 : 20) : 0; v += f.type() == 0 ? 10 : f.type() == 1 ? 5 : 1; if (v > s) { s = v; b = i; } } return b; }
API int ai_info(char* out, int cap)
{
    if (!start()) return put("[]", out, cap); std::string r = "["; for (int i = 0; i < ncnn::get_gpu_count(); i++) { if (!real(i)) continue; auto& f = ncnn::get_gpu_info(i); std::string nm; for (const char* c = f.device_name(); *c; c++) if (*c != '"' && *c != '\\') nm += *c; char b[512]; snprintf(b, sizeof b, "%s{\"name\":\"%s\",\"vendor\":%u,\"device\":%u,\"type\":%d,\"fp16\":%s,\"heapMB\":%d}", r.size() > 1 ? "," : "", nm.c_str(), f.vendor_id(), f.device_id(), f.type(), f.support_fp16_arithmetic() ? "true" : "false", ncnn::get_gpu_device(i) ? (int)ncnn::get_gpu_device(i)->get_heap_budget() : 0); r += b; } return put(r + "]", out, cap);
}
/// kind: faithful · natural · anime · between. 실패하면 nullptr, err 에 까닭
API void* ai_open(const char* dir, const char* kind, int scale, float clean, float strength, float guard, int deep, int vendor, int device, char* err, int cap)
{
    if (!start()) { put("no Vulkan", err, cap); return nullptr; } int g = pick(vendor, device); if (g < 0) { put("no Vulkan device", err, cap); return nullptr; } std::string k = kind; Base* b = nullptr; bool ok;
    try { if (k == "between") { auto* f = new Fi; f->deep = deep != 0; f->force = scale; b = f; ok = f->init(dir, g); } else { auto* u = new Up; u->deep = deep != 0; u->mixv = strength; u->guard = guard; b = u; ok = u->init(dir, k, scale, clean, g); } } catch (const std::exception& e) { if (b) b->err = e.what(); ok = false; }
    if (!ok) { put(b ? b->err : "memory", err, cap); delete b; return nullptr; } std::lock_guard<std::mutex> l(gMu); gUse++; return b;
}
static int done(Base* b, bool ok, char* err, int cap) { if (ok) return 0; put(b->oom ? "out of memory" : b->err, err, cap); int r = b->lost ? -3 : b->oom ? -2 : -1; b->oom = false; return r; }
/// 0 끝 · -1 실패 · -2 그래픽 메모리 모자람 (가장 작은 타일로도) · -3 그래픽 장치가 사라짐 (ai_reset 뒤 다시 열 것)
API int ai_up(void* h, const uint8_t* s, int ss, int w, int ht, uint8_t* o, int os, char* err, int cap)
{
    auto* u = (Up*)h; for (;;) { bool ok = false; int fl = failNow(u->tile); if (fl == 2) u->oom = true; else if (fl == 3) { u->lost = true; u->err = "device lost"; } else try { ok = u->run(s, ss, w, ht, o, os); } catch (const std::exception& e) { u->err = e.what(); } if (ok || !u->oom || u->tile <= 64) return done(u, ok, err, cap); u->oom = false; u->ba->clear(); u->sa->clear(); u->tile = std::max(64, u->tile / 2); u->maxTile = u->tile; }
}
/// fixed_: 화면에 붙어 있어 미리 지운 점 (한 점에 1바이트, 없으면 nullptr). resid: 두 장을 옮겨 놓고 견준 어긋남 (0~255). 크면 믿기 어려운 장면
API int ai_between(void* h, int64_t ia, const uint8_t* a, int64_t ib, const uint8_t* b, int ss, int w, int ht, float t, uint8_t* o, int os, double* resid, const uint8_t* fixed_, char* err, int cap)
{
    auto* f = (Fi*)h; for (int want = f->force;;) { bool ok = false; int fl = failNow(f->s < 2 ? 512 : 1); if (fl == 2) f->oom = true; else if (fl == 3) { f->lost = true; f->err = "device lost"; } else try { ok = f->run(ia, a, ib, b, ss, w, ht, t, o, os, want, fixed_); } catch (const std::exception& e) { f->err = e.what(); } if (resid) *resid = f->resid; if (ok || !f->oom || f->s >= 8) return done(f, ok, err, cap); f->oom = false; want = f->s * 2; f->drop(); f->ba->clear(); f->sa->clear(); }
}
API void ai_close(void* h) { if (!h) return; delete (Base*)h; std::lock_guard<std::mutex> l(gMu); gUse--; }
/// 장치가 사라진 뒤: 모두 닫았으면 Vulkan 을 처음부터 다시 연다
API int ai_reset() { std::lock_guard<std::mutex> l(gMu); if (gUse > 0) return 0; if (gOn) { ncnn::destroy_gpu_instance(); gOn = false; } return 1; }
API int ai_memory(void* h) { return h ? (int)((Base*)h)->dev->get_heap_budget() : 0; }
API int ai_tile(void* h) { return h ? ((Up*)h)->tile : 0; }
