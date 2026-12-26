// Direct3D 11 의 일부를 OpenGL 3.3 위에. 문맥마다 전용 스레드 하나가 명령을 차례로 한다 (엔진은 여러 스레드에서 부른다)
#include "d3d11_4.h"
#include "d3dcompiler.h"
#include <condition_variable>
#include <deque>
#include <dlfcn.h>
#include <fstream>
#include <map>
#include <mutex>
#include <sstream>
#include <thread>
#include <EGL/egl.h>
#include <EGL/eglext.h>
#include <GL/glcorearb.h>
void logf(const char* fmt, ...);
#define GLS(X) X(PFNGLGENTEXTURESPROC,GenTextures) X(PFNGLDELETETEXTURESPROC,DeleteTextures) X(PFNGLBINDTEXTUREPROC,BindTexture) X(PFNGLACTIVETEXTUREPROC,ActiveTexture) X(PFNGLTEXIMAGE2DPROC,TexImage2D) X(PFNGLTEXSUBIMAGE2DPROC,TexSubImage2D) X(PFNGLTEXIMAGE3DPROC,TexImage3D) X(PFNGLTEXPARAMETERIPROC,TexParameteri) X(PFNGLPIXELSTOREIPROC,PixelStorei) \
 X(PFNGLGENFRAMEBUFFERSPROC,GenFramebuffers) X(PFNGLDELETEFRAMEBUFFERSPROC,DeleteFramebuffers) X(PFNGLBINDFRAMEBUFFERPROC,BindFramebuffer) X(PFNGLFRAMEBUFFERTEXTURE2DPROC,FramebufferTexture2D) X(PFNGLCHECKFRAMEBUFFERSTATUSPROC,CheckFramebufferStatus) X(PFNGLREADPIXELSPROC,ReadPixels) X(PFNGLREADBUFFERPROC,ReadBuffer) X(PFNGLCOPYTEXSUBIMAGE2DPROC,CopyTexSubImage2D) X(PFNGLVIEWPORTPROC,Viewport) X(PFNGLCLEARCOLORPROC,ClearColor) X(PFNGLCLEARPROC,Clear) X(PFNGLENABLEPROC,Enable) X(PFNGLDISABLEPROC,Disable) X(PFNGLBLENDFUNCPROC,BlendFunc) X(PFNGLCOLORMASKPROC,ColorMask) X(PFNGLDRAWARRAYSPROC,DrawArrays) X(PFNGLFLUSHPROC,Flush) X(PFNGLGETSTRINGPROC,GetString) X(PFNGLGETERRORPROC,GetError) X(PFNGLGETINTEGERVPROC,GetIntegerv) \
 X(PFNGLGENBUFFERSPROC,GenBuffers) X(PFNGLDELETEBUFFERSPROC,DeleteBuffers) X(PFNGLBINDBUFFERPROC,BindBuffer) X(PFNGLBUFFERDATAPROC,BufferData) X(PFNGLMAPBUFFERRANGEPROC,MapBufferRange) X(PFNGLUNMAPBUFFERPROC,UnmapBuffer) X(PFNGLBINDBUFFERBASEPROC,BindBufferBase) X(PFNGLGENVERTEXARRAYSPROC,GenVertexArrays) X(PFNGLBINDVERTEXARRAYPROC,BindVertexArray) X(PFNGLGENSAMPLERSPROC,GenSamplers) X(PFNGLDELETESAMPLERSPROC,DeleteSamplers) X(PFNGLBINDSAMPLERPROC,BindSampler) X(PFNGLSAMPLERPARAMETERIPROC,SamplerParameteri) \
 X(PFNGLCREATESHADERPROC,CreateShader) X(PFNGLSHADERSOURCEPROC,ShaderSource) X(PFNGLCOMPILESHADERPROC,CompileShader) X(PFNGLGETSHADERIVPROC,GetShaderiv) X(PFNGLGETSHADERINFOLOGPROC,GetShaderInfoLog) X(PFNGLDELETESHADERPROC,DeleteShader) X(PFNGLCREATEPROGRAMPROC,CreateProgram) X(PFNGLATTACHSHADERPROC,AttachShader) X(PFNGLLINKPROGRAMPROC,LinkProgram) X(PFNGLGETPROGRAMIVPROC,GetProgramiv) X(PFNGLGETPROGRAMINFOLOGPROC,GetProgramInfoLog) X(PFNGLDELETEPROGRAMPROC,DeleteProgram) X(PFNGLUSEPROGRAMPROC,UseProgram) X(PFNGLGETACTIVEUNIFORMPROC,GetActiveUniform) X(PFNGLGETUNIFORMLOCATIONPROC,GetUniformLocation) X(PFNGLUNIFORM1IPROC,Uniform1i) X(PFNGLGETUNIFORMBLOCKINDEXPROC,GetUniformBlockIndex) X(PFNGLUNIFORMBLOCKBINDINGPROC,UniformBlockBinding)
#define X(t, n) static t gl##n;
GLS(X)
#undef X
#define EGLS(X) X(PFNEGLGETDISPLAYPROC,GetDisplay) X(PFNEGLINITIALIZEPROC,Initialize) X(PFNEGLBINDAPIPROC,BindAPI) X(PFNEGLCHOOSECONFIGPROC,ChooseConfig) X(PFNEGLCREATECONTEXTPROC,CreateContext) X(PFNEGLDESTROYCONTEXTPROC,DestroyContext) X(PFNEGLMAKECURRENTPROC,MakeCurrent) X(PFNEGLGETERRORPROC,GetError) X(PFNEGLCREATEPBUFFERSURFACEPROC,CreatePbufferSurface) X(PFNEGLQUERYSTRINGPROC,QueryString) X(PFNEGLRELEASETHREADPROC,ReleaseThread)
#define X(t, n) static t egl##n##_;
EGLS(X)
#undef X
static PFNEGLGETPROCADDRESSPROC eglProc; static std::mutex eglMu; static EGLDisplay eglDpy = EGL_NO_DISPLAY; static bool eglTried = false; static std::string eglWhy;
static bool eglLoad(bool cpu)
{
    std::lock_guard<std::mutex> l(eglMu); if (eglTried) return eglDpy != EGL_NO_DISPLAY; eglTried = true; if (cpu) { setenv("LIBGL_ALWAYS_SOFTWARE", "1", 1); setenv("GALLIUM_DRIVER", "llvmpipe", 0); for (auto* p : {"/usr/share/glvnd/egl_vendor.d/50_mesa.json", "/etc/glvnd/egl_vendor.d/50_mesa.json"}) if (!access(p, R_OK)) { setenv("__EGL_VENDOR_LIBRARY_FILENAMES", p, 0); break; } }
    void* h = dlopen("libEGL.so.1", RTLD_NOW | RTLD_LOCAL); if (!h) { eglWhy = "libEGL.so.1"; return false; } eglProc = (PFNEGLGETPROCADDRESSPROC)dlsym(h, "eglGetProcAddress");
#define X(t, n) if (!(egl##n##_ = (t)dlsym(h, "egl" #n))) { eglWhy = "egl" #n; return false; }
    EGLS(X)
#undef X
    auto plat = (PFNEGLGETPLATFORMDISPLAYEXTPROC)eglProc("eglGetPlatformDisplayEXT"); auto devs = (PFNEGLQUERYDEVICESEXTPROC)eglProc("eglQueryDevicesEXT"); std::vector<EGLDisplay> c; const char* ce = eglQueryString_(EGL_NO_DISPLAY, EGL_EXTENSIONS); std::string ext = ce ? ce : "";
    if (plat && ext.find("EGL_MESA_platform_surfaceless") != std::string::npos) c.push_back(plat(EGL_PLATFORM_SURFACELESS_MESA, EGL_DEFAULT_DISPLAY, nullptr)); if (plat && devs && ext.find("EGL_EXT_platform_device") != std::string::npos) { EGLDeviceEXT d[8]; EGLint n = 0; if (devs(8, d, &n)) for (int i = 0; i < n; i++) c.push_back(plat(EGL_PLATFORM_DEVICE_EXT, d[i], nullptr)); } c.push_back(eglGetDisplay_(EGL_DEFAULT_DISPLAY));
    for (auto d : c) { EGLint a, b; if (d == EGL_NO_DISPLAY || !eglInitialize_(d, &a, &b) || !eglBindAPI_(EGL_OPENGL_API)) continue; EGLint at[] = {EGL_RENDERABLE_TYPE, EGL_OPENGL_BIT, EGL_SURFACE_TYPE, EGL_PBUFFER_BIT, EGL_NONE}, n = 0; EGLConfig cf; EGLContext x = EGL_NO_CONTEXT; EGLint ca[] = {EGL_CONTEXT_MAJOR_VERSION, 3, EGL_CONTEXT_MINOR_VERSION, 3, EGL_CONTEXT_OPENGL_PROFILE_MASK, EGL_CONTEXT_OPENGL_CORE_PROFILE_BIT, EGL_NONE}; if (!eglChooseConfig_(d, at, &cf, 1, &n) || !n) continue; x = eglCreateContext_(d, cf, EGL_NO_CONTEXT, ca); if (x == EGL_NO_CONTEXT) continue; eglDestroyContext_(d, x); eglDpy = d; return true; }
    eglWhy = "OpenGL 3.3"; return false;
}
struct GlCtx : std::enable_shared_from_this<GlCtx>
{
    std::mutex mu; std::condition_variable cv; std::deque<std::function<void()>> q; bool quit = false, ok = false, dead = false; std::thread::id id; std::string name, err; EGLContext cx = EGL_NO_CONTEXT; EGLSurface sf = EGL_NO_SURFACE; unsigned vs = 0; bool ready = false;
    void post(std::function<void()> f) { { std::lock_guard<std::mutex> l(mu); if (dead) return; q.push_back(std::move(f)); } cv.notify_all(); }
    void stop() { { std::lock_guard<std::mutex> l(mu); quit = true; } cv.notify_all(); }   // 남은 명령을 마치고 스레드가 스스로 끝난다
    void run(const std::function<void()>& f) { if (std::this_thread::get_id() == id) { f(); return; } { std::lock_guard<std::mutex> l(mu); if (dead) return; } bool d = false; std::condition_variable c; std::mutex m; post([&] { f(); std::lock_guard<std::mutex> l(m); d = true; c.notify_one(); }); std::unique_lock<std::mutex> l(m); c.wait(l, [&] { return d; }); }
    bool start()
    {
        if (getenv("CS_SHADER_DUMP")) { dead = true; name = "dump"; return true; }   // 셰이더 소스만 뽑을 때 (linux/build/shaders.py)
        std::thread([this, self = shared_from_this()] {
            id = std::this_thread::get_id(); eglBindAPI_(EGL_OPENGL_API); EGLint at[] = {EGL_RENDERABLE_TYPE, EGL_OPENGL_BIT, EGL_SURFACE_TYPE, EGL_PBUFFER_BIT, EGL_NONE}, n = 0; EGLConfig cf; EGLint ca[] = {EGL_CONTEXT_MAJOR_VERSION, 3, EGL_CONTEXT_MINOR_VERSION, 3, EGL_CONTEXT_OPENGL_PROFILE_MASK, EGL_CONTEXT_OPENGL_CORE_PROFILE_BIT, EGL_NONE};
            if (eglChooseConfig_(eglDpy, at, &cf, 1, &n) && n) cx = eglCreateContext_(eglDpy, cf, EGL_NO_CONTEXT, ca); bool cur = cx != EGL_NO_CONTEXT && eglMakeCurrent_(eglDpy, EGL_NO_SURFACE, EGL_NO_SURFACE, cx); if (cx != EGL_NO_CONTEXT && !cur) { EGLint pa[] = {EGL_WIDTH, 16, EGL_HEIGHT, 16, EGL_NONE}; sf = eglCreatePbufferSurface_(eglDpy, cf, pa); cur = eglMakeCurrent_(eglDpy, sf, sf, cx); }
            if (!cur) err = "eglMakeCurrent"; else { static std::once_flag once; static bool all = true; std::call_once(once, [] {
#define X(t, n) if (!(gl##n = (t)eglProc("gl" #n))) all = false;
                GLS(X)
#undef X
                }); if (!all) err = "gl*"; else { name = (const char*)glGetString(GL_RENDERER); unsigned va; glGenVertexArrays(1, &va); glBindVertexArray(va); glDisable(GL_DITHER); glPixelStorei(GL_UNPACK_ALIGNMENT, 1); glPixelStorei(GL_PACK_ALIGNMENT, 1); ok = true; } }
            { std::lock_guard<std::mutex> l(mu); ready = true; } cv.notify_all();
            for (;;) { std::deque<std::function<void()>> w; { std::unique_lock<std::mutex> l(mu); cv.wait(l, [&] { return quit || !q.empty(); }); if (q.empty()) { dead = true; break; } w.swap(q); } for (auto& f : w) if (ok) f(); w.clear(); }
            if (cx != EGL_NO_CONTEXT) { eglMakeCurrent_(eglDpy, EGL_NO_SURFACE, EGL_NO_SURFACE, EGL_NO_CONTEXT); eglDestroyContext_(eglDpy, cx); } eglReleaseThread_(); }).detach();
        std::unique_lock<std::mutex> l(mu); cv.wait(l, [&] { return ready; }); return ok;
    }
};
struct Fm { GLint in; GLenum f, t; int b; };
static Fm fm(int d, int plane = 0) { switch (d) { case DXGI_FORMAT_R8_UNORM: return {GL_R8, GL_RED, GL_UNSIGNED_BYTE, 1}; case DXGI_FORMAT_R16_UNORM: return {GL_R16, GL_RED, GL_UNSIGNED_SHORT, 2}; case DXGI_FORMAT_R8G8_UNORM: return {GL_RG8, GL_RG, GL_UNSIGNED_BYTE, 2}; case DXGI_FORMAT_R16G16_UNORM: return {GL_RG16, GL_RG, GL_UNSIGNED_SHORT, 4}; case DXGI_FORMAT_R16G16B16A16_FLOAT: return {GL_RGBA16F, GL_RGBA, GL_HALF_FLOAT, 8}; case DXGI_FORMAT_NV12: return fm(plane ? DXGI_FORMAT_R8G8_UNORM : DXGI_FORMAT_R8_UNORM); case DXGI_FORMAT_P010: case DXGI_FORMAT_P016: return fm(plane ? DXGI_FORMAT_R16G16_UNORM : DXGI_FORMAT_R16_UNORM); default: return {GL_RGBA8, GL_BGRA, GL_UNSIGNED_BYTE, 4}; } }
static bool yuv(int d) { return d == DXGI_FORMAT_NV12 || d == DXGI_FORMAT_P010 || d == DXGI_FORMAT_P016; }
// 지우기는 문맥의 스레드에서. 문맥이 끝난 뒤라면 함께 사라졌으므로 할 일이 없다
template <class F> static void later(GlP& g, F f) { g->post(f); } ID3D11Device::~ID3D11Device() { gl->stop(); }
ID3D11Texture2D::~ID3D11Texture2D() { unsigned a = tex[0], b = tex[1], c = fbo[0], d = fbo[1], p = pbo; later(gl, [=] { unsigned t[2] = {a, b}, f[2] = {c, d}; glDeleteFramebuffers(2, f); glDeleteTextures(2, t); if (p) glDeleteBuffers(1, &p); }); }
ID3D11Texture3D::~ID3D11Texture3D() { unsigned t = tex; later(gl, [=] { glDeleteTextures(1, &t); }); } ID3D11Buffer::~ID3D11Buffer() { unsigned b = ubo; later(gl, [=] { glDeleteBuffers(1, &b); }); } ID3D11SamplerState::~ID3D11SamplerState() { unsigned x = s; later(gl, [=] { glDeleteSamplers(1, &x); }); } ID3D11PixelShader::~ID3D11PixelShader() { unsigned p = prog; later(gl, [=] { if (p) glDeleteProgram(p); }); }
HRESULT ID3D11Device::CreateTexture2D(const D3D11_TEXTURE2D_DESC* d, const D3D11_SUBRESOURCE_DATA*, ID3D11Texture2D** o)
{
    auto* t = new ID3D11Texture2D(gl); t->d = *d; bool ok = true; gl->run([&] {
        while (glGetError()) {} int n = yuv(d->Format) ? 2 : 1; if (d->Usage == D3D11_USAGE_STAGING) { size_t z = 0; for (int i = 0; i < n; i++) z += (size_t)(d->Width) * d->Height * fm(d->Format).b / (i ? 2 : 1); glGenBuffers(1, &t->pbo); glBindBuffer(GL_PIXEL_PACK_BUFFER, t->pbo); glBufferData(GL_PIXEL_PACK_BUFFER, (GLsizeiptr)z, nullptr, GL_STREAM_READ); glBindBuffer(GL_PIXEL_PACK_BUFFER, 0); }
        else for (int i = 0; i < n; i++) { Fm f = fm(d->Format, i); glGenTextures(1, &t->tex[i]); glActiveTexture(GL_TEXTURE0); glBindTexture(GL_TEXTURE_2D, t->tex[i]); glTexImage2D(GL_TEXTURE_2D, 0, f.in, d->Width >> i, d->Height >> i, 0, f.f, f.t, nullptr); glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MAX_LEVEL, 0); glTexParameteri(GL_TEXTURE_2D, GL_TEXTURE_MIN_FILTER, GL_LINEAR); }
        ok = glGetError() == 0; });
    if (!ok) { t->Release(); return E_FAIL; } *o = t; return S_OK;
}
HRESULT ID3D11Device::CreateTexture3D(const D3D11_TEXTURE3D_DESC* d, const D3D11_SUBRESOURCE_DATA* s, ID3D11Texture3D** o) { auto* t = new ID3D11Texture3D(gl); gl->run([&] { glGenTextures(1, &t->tex); glActiveTexture(GL_TEXTURE0); glBindTexture(GL_TEXTURE_3D, t->tex); glPixelStorei(GL_UNPACK_ROW_LENGTH, 0); glTexImage3D(GL_TEXTURE_3D, 0, GL_RGBA32F, d->Width, d->Height, d->Depth, 0, GL_RGBA, GL_FLOAT, s->pSysMem); glTexParameteri(GL_TEXTURE_3D, GL_TEXTURE_MAX_LEVEL, 0); }); *o = t; return S_OK; }
HRESULT ID3D11Device::CreateShaderResourceView(ID3D11Resource* r, const D3D11_SHADER_RESOURCE_VIEW_DESC* d, ID3D11ShaderResourceView** o) { auto* v = new ID3D11ShaderResourceView(gl); r->AddRef(); v->res = r; if (auto* t = dynamic_cast<ID3D11Texture2D*>(r)) { v->target = GL_TEXTURE_2D; v->tex = t->tex[yuv(t->d.Format) && d && (d->Format == DXGI_FORMAT_R8G8_UNORM || d->Format == DXGI_FORMAT_R16G16_UNORM) ? 1 : 0]; } else { v->target = GL_TEXTURE_3D; v->tex = ((ID3D11Texture3D*)r)->tex; } *o = v; return S_OK; }
HRESULT ID3D11Device::CreateRenderTargetView(ID3D11Texture2D* t, const D3D11_RENDER_TARGET_VIEW_DESC* d, ID3D11RenderTargetView** o)
{
    int p = yuv(t->d.Format) && d && (d->Format == DXGI_FORMAT_R8G8_UNORM || d->Format == DXGI_FORMAT_R16G16_UNORM) ? 1 : 0; bool ok = true; gl->run([&] { if (t->fbo[p]) return; glGenFramebuffers(1, &t->fbo[p]); glBindFramebuffer(GL_FRAMEBUFFER, t->fbo[p]); glFramebufferTexture2D(GL_FRAMEBUFFER, GL_COLOR_ATTACHMENT0, GL_TEXTURE_2D, t->tex[p], 0); ok = glCheckFramebufferStatus(GL_FRAMEBUFFER) == GL_FRAMEBUFFER_COMPLETE; }); if (!ok) return E_FAIL; auto* v = new ID3D11RenderTargetView(gl); t->AddRef(); v->res = t; v->plane = p; *o = v; return S_OK;
}
static const char* VSRC = "#version 330 core\nout vec2 uv_;void main(){vec2 u=vec2((gl_VertexID<<1)&2,gl_VertexID&2);uv_=u;gl_Position=vec4(u*2.0-1.0,0.0,1.0);}";   // 첫 줄이 위(Direct3D 와 같은 차례)가 되도록 뒤집지 않는다
HRESULT ID3D11Device::CreateVertexShader(const void*, size_t, void*, ID3D11VertexShader** o) { *o = new ID3D11VertexShader(gl); return S_OK; }
HRESULT ID3D11Device::CreatePixelShader(const void* p, size_t n, void*, ID3D11PixelShader** o)
{
    std::string src((const char*)p, n); auto* s = new ID3D11PixelShader(gl); if (src == "DUMP") { *o = s; return S_OK; } std::string er; gl->run([&] {
        auto sh = [&](GLenum k, const char* c) { unsigned x = glCreateShader(k); glShaderSource(x, 1, &c, nullptr); glCompileShader(x); int ok = 0; glGetShaderiv(x, GL_COMPILE_STATUS, &ok); if (!ok) { char b[1500]; glGetShaderInfoLog(x, sizeof b, nullptr, b); er += b; } return x; };
        if (!gl->vs) gl->vs = sh(GL_VERTEX_SHADER, VSRC); unsigned f = sh(GL_FRAGMENT_SHADER, src.c_str()), g = glCreateProgram(); glAttachShader(g, gl->vs); glAttachShader(g, f); glLinkProgram(g); glDeleteShader(f); int ok = 0; glGetProgramiv(g, GL_LINK_STATUS, &ok); if (!ok) { char b[1500]; glGetProgramInfoLog(g, sizeof b, nullptr, b); er += b; glDeleteProgram(g); return; }
        s->prog = g; glUseProgram(g); int k = 0; glGetProgramiv(g, GL_ACTIVE_UNIFORMS, &k); for (int i = 0; i < k; i++) { char nm[128]; GLint z; GLenum t; glGetActiveUniform(g, i, sizeof nm, nullptr, &z, &t, nm); int a, b; if (sscanf(nm, "S_%d_%d", &a, &b) == 2) { int l = glGetUniformLocation(g, nm); glUniform1i(l, (int)s->u.size()); s->u.push_back({l, a, b}); } } unsigned c = glGetUniformBlockIndex(g, "B_C"), d = glGetUniformBlockIndex(g, "B_F"); if (c != GL_INVALID_INDEX) glUniformBlockBinding(g, c, 0); if (d != GL_INVALID_INDEX) glUniformBlockBinding(g, d, 1); });
    if (!s->prog) { logf("셰이더: %s", er.c_str()); s->Release(); return E_FAIL; } *o = s; return S_OK;
}
HRESULT ID3D11Device::CreateSamplerState(const D3D11_SAMPLER_DESC* d, ID3D11SamplerState** o) { auto* s = new ID3D11SamplerState(gl); gl->run([&] { glGenSamplers(1, &s->s); int f = d->Filter == D3D11_FILTER_MIN_MAG_MIP_POINT ? GL_NEAREST : GL_LINEAR, w = d->AddressU == D3D11_TEXTURE_ADDRESS_MIRROR ? GL_MIRRORED_REPEAT : GL_CLAMP_TO_EDGE; glSamplerParameteri(s->s, GL_TEXTURE_MIN_FILTER, f); glSamplerParameteri(s->s, GL_TEXTURE_MAG_FILTER, f); glSamplerParameteri(s->s, GL_TEXTURE_WRAP_S, w); glSamplerParameteri(s->s, GL_TEXTURE_WRAP_T, w); glSamplerParameteri(s->s, GL_TEXTURE_WRAP_R, w); }); *o = s; return S_OK; }
HRESULT ID3D11Device::CreateBuffer(const D3D11_BUFFER_DESC* d, void*, ID3D11Buffer** o) { auto* b = new ID3D11Buffer(gl); b->data.resize(d->ByteWidth); gl->run([&] { glGenBuffers(1, &b->ubo); }); *o = b; return S_OK; } HRESULT ID3D11Device::CreateRasterizerState(const D3D11_RASTERIZER_DESC*, ID3D11RasterizerState** o) { *o = new ID3D11RasterizerState(gl); return S_OK; } HRESULT ID3D11Device::CreateBlendState(const D3D11_BLEND_DESC*, ID3D11BlendState** o) { *o = new ID3D11BlendState(gl); return S_OK; }
// ── 명령 ──
template <class T> struct Ref { T* p; Ref(T* q = nullptr) : p(q) { if (p) p->AddRef(); } Ref(const Ref& o) : p(o.p) { if (p) p->AddRef(); } Ref& operator=(const Ref& o) { if (o.p) o.p->AddRef(); if (p) p->Release(); p = o.p; return *this; } ~Ref() { if (p) p->Release(); } T* operator->() const { return p; } };
struct ID3D11DeviceContext::Pipe { Ref<ID3D11RenderTargetView> rt; Ref<ID3D11PixelShader> ps; Ref<ID3D11SamplerState> sm[4]; Ref<ID3D11Buffer> cb[2]; Ref<ID3D11ShaderResourceView> sv[4]; bool blend = false; D3D11_VIEWPORT vp{}; };
ID3D11DeviceContext::~ID3D11DeviceContext() { delete s; }
void ID3D11DeviceContext::OMSetRenderTargets(UINT, ID3D11RenderTargetView* const* r, void*) { s->rt = Ref<ID3D11RenderTargetView>(r[0]); } void ID3D11DeviceContext::OMSetBlendState(ID3D11BlendState* b, const float*, UINT) { s->blend = b != nullptr; } void ID3D11DeviceContext::RSSetViewports(UINT, const D3D11_VIEWPORT* v) { s->vp = *v; } void ID3D11DeviceContext::PSSetShader(ID3D11PixelShader* p, void*, UINT) { s->ps = Ref<ID3D11PixelShader>(p); }
void ID3D11DeviceContext::PSSetSamplers(UINT a, UINT n, ID3D11SamplerState* const* p) { for (UINT i = 0; i < n; i++) s->sm[a + i] = Ref<ID3D11SamplerState>(p[i]); } void ID3D11DeviceContext::PSSetConstantBuffers(UINT a, UINT n, ID3D11Buffer* const* p) { for (UINT i = 0; i < n; i++) s->cb[a + i] = Ref<ID3D11Buffer>(p[i]); } void ID3D11DeviceContext::PSSetShaderResources(UINT a, UINT n, ID3D11ShaderResourceView* const* p) { for (UINT i = 0; i < n; i++) s->sv[a + i] = Ref<ID3D11ShaderResourceView>(p[i]); }
void ID3D11DeviceContext::Draw(UINT n, UINT)
{
    Pipe k = *s; if (!k.rt.p || !k.ps.p || !k.ps->prog) return; gl->post([k, n] {
        glBindFramebuffer(GL_FRAMEBUFFER, k.rt->res->fbo[k.rt->plane]); glViewport((int)k.vp.x, (int)k.vp.y, (int)k.vp.w, (int)k.vp.h); if (k.blend) { glEnable(GL_BLEND); glBlendFunc(GL_ONE, GL_ONE_MINUS_SRC_ALPHA); } else glDisable(GL_BLEND); glUseProgram(k.ps->prog);
        for (size_t i = 0; i < k.ps->u.size(); i++) { auto& u = k.ps->u[i]; glActiveTexture(GL_TEXTURE0 + (GLenum)i); auto* v = u.t < 4 ? k.sv[u.t].p : nullptr; if (v) glBindTexture(v->target, v->tex); else { glBindTexture(GL_TEXTURE_2D, 0); glBindTexture(GL_TEXTURE_3D, 0); } auto* q = u.s < 4 ? k.sm[u.s].p : k.sm[1].p; glBindSampler((GLuint)i, q ? q->s : 0); }
        for (int i = 0; i < 2; i++) if (k.cb[i].p) glBindBufferBase(GL_UNIFORM_BUFFER, i, k.cb[i]->ubo); glDrawArrays(GL_TRIANGLES, 0, (GLsizei)n); for (size_t i = 0; i < k.ps->u.size(); i++) glBindSampler((GLuint)i, 0); });
}
void ID3D11DeviceContext::ClearRenderTargetView(ID3D11RenderTargetView* v, const float* c) { Ref<ID3D11RenderTargetView> r(v); float a = c[0], b = c[1], d = c[2], e = c[3]; gl->post([=] { glBindFramebuffer(GL_FRAMEBUFFER, r->res->fbo[r->plane]); glClearColor(a, b, d, e); glClear(GL_COLOR_BUFFER_BIT); }); }
void ID3D11DeviceContext::UpdateSubresource(ID3D11Resource* r, UINT, const D3D11_BOX* x, const void* p, UINT pitch, UINT) { auto* t = (ID3D11Texture2D*)r; int w = x ? x->right - x->left : t->d.Width, h = x ? x->bottom - x->top : t->d.Height, X = x ? x->left : 0, Y = x ? x->top : 0; Fm f = fm(t->d.Format); gl->run([&] { glActiveTexture(GL_TEXTURE0); glBindTexture(GL_TEXTURE_2D, t->tex[0]); if (pitch % f.b == 0) { glPixelStorei(GL_UNPACK_ROW_LENGTH, pitch / f.b); glTexSubImage2D(GL_TEXTURE_2D, 0, X, Y, w, h, f.f, f.t, p); } else { glPixelStorei(GL_UNPACK_ROW_LENGTH, 0); for (int y = 0; y < h; y++) glTexSubImage2D(GL_TEXTURE_2D, 0, X, Y + y, w, 1, f.f, f.t, (const char*)p + (size_t)y * pitch); } glPixelStorei(GL_UNPACK_ROW_LENGTH, 0); }); }
static void fboOf(ID3D11Texture2D* t, int p) { if (t->fbo[p]) { glBindFramebuffer(GL_FRAMEBUFFER, t->fbo[p]); return; } glGenFramebuffers(1, &t->fbo[p]); glBindFramebuffer(GL_FRAMEBUFFER, t->fbo[p]); glFramebufferTexture2D(GL_FRAMEBUFFER, GL_COLOR_ATTACHMENT0, GL_TEXTURE_2D, t->tex[p], 0); }
void ID3D11DeviceContext::CopyResource(ID3D11Texture2D* D, ID3D11Texture2D* S)
{
    Ref<ID3D11Texture2D> d(D), s(S); gl->post([=] { int n = yuv(s->d.Format) ? 2 : 1; size_t off = 0; for (int i = 0; i < n; i++) { Fm f = fm(s->d.Format, i); int w = s->d.Width >> i, h = s->d.Height >> i; fboOf(s.p, i); if (d->pbo) { glBindBuffer(GL_PIXEL_PACK_BUFFER, d->pbo); glReadPixels(0, 0, w, h, f.f, f.t, (void*)off); glBindBuffer(GL_PIXEL_PACK_BUFFER, 0); off += (size_t)w * h * f.b; } else { glActiveTexture(GL_TEXTURE0); glBindTexture(GL_TEXTURE_2D, d->tex[i]); glCopyTexSubImage2D(GL_TEXTURE_2D, 0, 0, 0, 0, 0, w, h); } } });
}
HRESULT ID3D11DeviceContext::Map(ID3D11Resource* r, UINT, int, UINT, D3D11_MAPPED_SUBRESOURCE* m) { if (auto* b = dynamic_cast<ID3D11Buffer*>(r)) { m->pData = b->data.data(); return S_OK; } auto* t = (ID3D11Texture2D*)r; m->RowPitch = t->d.Width * fm(t->d.Format).b; m->pData = nullptr; gl->run([&] { glBindBuffer(GL_PIXEL_PACK_BUFFER, t->pbo); size_t z = (size_t)m->RowPitch * t->d.Height; if (yuv(t->d.Format)) z += z / 2; m->pData = glMapBufferRange(GL_PIXEL_PACK_BUFFER, 0, (GLsizeiptr)z, GL_MAP_READ_BIT); glBindBuffer(GL_PIXEL_PACK_BUFFER, 0); }); return m->pData ? S_OK : E_FAIL; }
void ID3D11DeviceContext::Unmap(ID3D11Resource* r, UINT) { if (auto* b = dynamic_cast<ID3D11Buffer*>(r)) { Ref<ID3D11Buffer> k(b); auto d = std::make_shared<std::vector<char>>(b->data); gl->post([=] { glBindBuffer(GL_UNIFORM_BUFFER, k->ubo); glBufferData(GL_UNIFORM_BUFFER, (GLsizeiptr)d->size(), d->data(), GL_STREAM_DRAW); }); return; } auto* t = (ID3D11Texture2D*)r; gl->run([&] { glBindBuffer(GL_PIXEL_PACK_BUFFER, t->pbo); glUnmapBuffer(GL_PIXEL_PACK_BUFFER); glBindBuffer(GL_PIXEL_PACK_BUFFER, 0); }); }
void ID3D11DeviceContext::Flush() { gl->post([] { glFlush(); }); }
bool glDevice(bool cpu, ID3D11Device** dev, ID3D11DeviceContext** ctx, std::string& name, bool& soft, std::string& err)
{
    if (!getenv("CS_SHADER_DUMP") && !eglLoad(cpu)) { err = eglWhy + "). 그래픽 카드가 없어도 되지만 Mesa 의 EGL 꾸러미가 있어야 합니다: libegl1 (Debian · Ubuntu), mesa-libEGL (Fedora), mesa (Arch), Mesa-libEGL1 (openSUSE"; return false; } auto g = std::make_shared<GlCtx>(); if (!g->start()) { err = g->err; g->stop(); return false; } name = g->name; soft = name.find("llvmpipe") != std::string::npos || name.find("softpipe") != std::string::npos || name.find("swrast") != std::string::npos; *dev = new ID3D11Device(g); auto* c = new ID3D11DeviceContext(g); c->s = new ID3D11DeviceContext::Pipe(); *ctx = c; return true;
}
// ── 옮겨 둔 셰이더 ──
static std::map<std::string, std::string>& pack() { static std::map<std::string, std::string> m; static std::once_flag once; std::call_once(once, [] { Dl_info di; std::string dir; if (dladdr((void*)&pack, &di) && di.dli_fname) { dir = di.dli_fname; dir = dir.substr(0, dir.find_last_of('/') + 1); } std::ifstream f(dir + "shaders.pack", std::ios::binary); std::string h; size_t n; while (f >> h >> n) { f.get(); std::string s(n, 0); f.read(&s[0], (std::streamsize)n); f.get(); m[h] = s; } }); return m; }
HRESULT D3DCompile(const void* src, size_t n, const char*, void*, void*, const char*, const char* target, UINT, UINT, ID3DBlob** out, ID3DBlob** err)
{
    *out = nullptr; *err = nullptr; auto blob = [](const std::string& s) { auto* b = new ID3DBlob(); b->s = s; return b; }; if (target[0] == 'v') { *out = blob("VS"); return S_OK; } uint64_t h = 1469598103934665603ull; for (size_t i = 0; i < n; i++) if (((const char*)src)[i] != '\r') h = (h ^ ((const unsigned char*)src)[i]) * 1099511628211ull;   // 줄 끝이 CRLF 든 LF 든 같은 이름
    char nm[24]; snprintf(nm, sizeof nm, "%016llx", (unsigned long long)h);
    if (const char* d = getenv("CS_SHADER_DUMP")) { std::ofstream((std::string(d) + "/" + nm + ".hlsl").c_str(), std::ios::binary).write((const char*)src, (std::streamsize)n); *out = blob("DUMP"); return S_OK; } auto it = pack().find(nm); if (it == pack().end()) { *err = blob("이 효과는 리눅스판에서 쓸 수 없습니다. 직접 만든 효과 파일은 Windows 판에서만 됩니다."); return E_FAIL; } *out = blob(it->second); return S_OK;
}
