// EditNow 엔진 공통 선언. 시간 단위는 틱(1초 = 705,600,000): 24 · 25 · 29.97 · 30 · 60 · 120 fps 와 44.1 · 48 kHz 가 모두 정수로 떨어진다.
#pragma once
#ifndef NOMINMAX
#define NOMINMAX
#endif
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <d3d11_4.h>
#include <dxgi1_6.h>
#include <d3dcompiler.h>
#include <wrl/client.h>
#include <atomic>
#include <condition_variable>
#include <chrono>
#include <cmath>
#include <cstdint>
#include <deque>
#include <functional>
#include <list>
#include <map>
#include <memory>
#include <mutex>
#include <string>
#include <thread>
#include <unordered_map>
#include <vector>
#include <algorithm>
#pragma warning(push)
#pragma warning(disable : 4244 4819 4996 5105)
extern "C" {
#include <libavcodec/avcodec.h>
#include <libavcodec/bsf.h>
#include <libavfilter/avfilter.h>
#include <libavfilter/buffersink.h>
#include <libavfilter/buffersrc.h>
#include <libavformat/avformat.h>
#include <libavutil/avstring.h>
#include <libavutil/channel_layout.h>
#include <libavutil/display.h>
#include <libavutil/hwcontext.h>
#include <libavutil/hwcontext_d3d11va.h>
#include <libavutil/imgutils.h>
#include <libavutil/opt.h>
#include <libavutil/pixdesc.h>
#include <libswresample/swresample.h>
#include <libswscale/swscale.h>
}
#pragma warning(pop)
using Microsoft::WRL::ComPtr;

typedef int64_t tick;
constexpr tick TPS = 705600000;
constexpr AVRational TB_TICK = {1, (int)TPS};
constexpr int SR = 48000;                 // 엔진 안의 소리는 모두 48 kHz 스테레오 float
constexpr tick TPSMP = TPS / SR;
inline double nowS() { return std::chrono::duration<double>(std::chrono::steady_clock::now().time_since_epoch()).count(); }
inline double sec(tick t) { return (double)t / (double)TPS; }

// ── 오류 · 기록 ──
void setErr(const char* fmt, ...);
const std::string& lastErr();
void logf(const char* fmt, ...);
std::string averr(int e);
std::string hrStr(HRESULT hr);
// 파일 이름: Windows 는 UTF-16, 리눅스는 UTF-8 그대로 (리눅스판은 linux/engine 의 윗부분 위에서 이 소스를 그대로 쓴다)
#ifdef __linux__
typedef std::string wpath;
#define WL(x) x
#define SEP "/"
#else
typedef std::wstring wpath;
#define WL(x) L##x
#define SEP "\\"
#endif
wpath wide(const std::string& s);
std::string utf8(const wchar_t* s);

// ── 작은 JSON (읽기 전용) ──
struct J
{
    enum T { NUL, BOOL, NUM, STR, ARR, OBJ } t = NUL;
    double d = 0; std::string s; std::vector<J> a; std::vector<std::pair<std::string, J>> o;
    static bool parse(const char* p, J& out);
    const J& operator[](const char* k) const;
    double num(const char* k, double def = 0) const { const J& v = (*this)[k]; return v.t == NUM || v.t == BOOL ? v.d : def; }
    tick tk(const char* k, tick def = 0) const { const J& v = (*this)[k]; return v.t == NUM ? (tick)std::llround(v.d) : def; }
    bool b(const char* k, bool def = false) const { const J& v = (*this)[k]; return v.t == BOOL || v.t == NUM ? v.d != 0 : def; }
    std::string str(const char* k, const char* def = "") const { const J& v = (*this)[k]; return v.t == STR ? v.s : def; }
};
std::string jesc(const std::string& s);

// ── 타임라인 ──
struct Kf { tick t; float v; int ease; };  // ease: 0 직선 · 1 부드럽게 · 2 멈춤(계단) · 3 천천히 시작 · 4 천천히 끝
struct Param
{
    float v = 0; std::vector<Kf> k; Param() {} Param(float d, std::vector<Kf> q) : v(d), k(std::move(q)) {}
    float at(tick t) const;
    void read(const J& j, const char* key, float def);
};
struct Fx { std::string id; bool on = true; std::map<std::string, Param> p; std::map<std::string, std::string> s; };
struct Trans { std::string id; tick dur = 0; int ease = 0; };   // ease: 0 고르게 · 1 부드럽게 · 2 천천히 시작 · 3 천천히 끝
struct Mask { int type = 0; bool inv = false; Param x, y, w, h, rot, feather, round; std::vector<float> pts; };  // 1 네모 · 2 타원 · 3 직선 나누기 · 4 펜 (pts: 화면 0~1 의 x, y 를 차례로, 64점까지)
struct TextStyle
{
    std::string text, font; float size = 6; uint32_t color = 0xFFFFFFFF, outline = 0xFF000000, box = 0, shadow = 0; float outlineW = 0.4f, shadowD = 0, spacing = 0, lineH = 1.2f;
    bool bold = false, italic = false; int align = 1; float boxPad = 1; int valign = 1; float maxW = 90; int anim = 0; float animT = 0; uint32_t color2 = 0xFFFFD84A; int vis = -1; std::vector<std::pair<int, double>> wt;   // wt: 낱말마다 (그 낱말까지의 글자 수, 시작 초)
    // anim: 1 타자기 · 2 노래방(색이 차오름) · 3 낱말마다 · 4 줄마다 · 5 상자가 열리며. vis: 드러난 글자 수 (-1 = 모두), prog: 3~5 가 얼마나 나타났나 (-1 = 다)
    float l2 = 0, prog = -1, animO = 0, barW = 0.7f, boxR = -1; uint32_t color3 = 0xFFFFFFFF, barC = 0xFFFFFFFF; int bar = 0; bool band = false, hold = false;   // l2: 둘째 줄부터의 크기(첫 줄의 몇 배, 0 = 같음), bar: 1 왼쪽 세로줄 · 2 밑줄, band: 상자를 화면 폭 끝까지, hold: 자리가 글자의 왼쪽(오른쪽) 끝을 가리킴 → 글이 길어져도 그쪽 끝은 그대로
    bool fancy() const { return l2 > 0 || bar || band || boxR >= 0 || anim >= 3; }
    std::string key() const; std::string fancyKey() const;
};
struct Timeline;
struct Clip
{
    enum Type { VIDEO, IMAGE, COLOR, TITLE, AUDIO, ADJUST, SEQ } type = VIDEO;
    int64_t id = 0; std::string src, proxy; tick start = 0, dur = 0, in = 0; double speed = 1; bool rev = false, mute = false, pitch = true, hasAudio = true;
    int astream = -1;
    Param opacity, x, y, scale, sx{1, {}}, sy{1, {}}, rot; float crop[4] = {0, 0, 0, 0}; int fit = 0, blend = 0, matte = 0; bool flipH = false, flipV = false;
    Param vol, pan; tick aIn = 0, aOut = 0, vIn = 0, vOut = 0;
    Trans tin, tout; int mIn = 0, mOut = 0; tick mInD = 0, mOutD = 0;   // 나타나고 사라지는 움직임
    std::vector<Fx> fx; std::string afx; uint32_t color = 0xFF000000; TextStyle text; Mask mask;
    std::shared_ptr<Timeline> seq; int64_t seqId = 0; int angle = -1, aangle = -1; tick vo = 0;   // vo: 프레임 간격이 고르지 않은 녹화에서 가장 가까운 장면을 고르려고 영상만 더하는 시간. SEQ: 안에 든 타임라인. angle = 보여 줄 영상 트랙(-1 모두 · -2 격자), aangle = 들려줄 트랙(-1 모두)
    tick end() const { return start + dur; }
};
struct TrackDsp { bool on = false; float low = 0, mid = 0, high = 0, midF = 1000, comp = 0, gate = 0; bool operator==(const TrackDsp& o) const { return on == o.on && low == o.low && mid == o.mid && high == o.high && midF == o.midF && comp == o.comp && gate == o.gate; } };
struct Track { int64_t id = 0; bool video = true, mute = false, hide = false; Param vol, pan; TrackDsp dsp; std::vector<Clip> clips; };
struct Timeline
{
    int w = 1920, h = 1080, fn = 30, fd = 1; uint32_t bg = 0xFF000000; std::vector<Track> tracks; tick dur = 0; float master = 1; bool limiter = true;
    tick frameT(int64_t n) const { return av_rescale(n, TPS * fd, fn); }
    int64_t frameAt(tick t) const { return av_rescale_rnd(t, fn, TPS * fd, AV_ROUND_DOWN); }
    static std::shared_ptr<Timeline> parse(const char* json); static std::shared_ptr<Timeline> parse(const J& j);
    static std::shared_ptr<Timeline> parse(const J& j, const J& seqs, std::map<int64_t, std::shared_ptr<Timeline>>& done, int depth);
};
typedef std::shared_ptr<const Timeline> TLP;

// ── 그래픽 장치 ──
struct GTex   // 재사용하는 텍스처 (YUV 면 한 장짜리 NV12/P010, 면이 나뉜 소프트웨어 프레임은 tex[0..2])
{
    ComPtr<ID3D11Texture2D> tex[3]; ComPtr<ID3D11ShaderResourceView> srv[3]; ComPtr<ID3D11RenderTargetView> rtv[2];
    int w = 0, h = 0, fmt = 0, kind = 0; size_t bytes = 0;
};
struct GFrame
{
    std::shared_ptr<GTex> g; int layout = 0;   // 1 = Y+UV · 2 = Y+U+V · 3 = RGBA (곱하지 않은 알파)
    int w = 0, h = 0;                           // 보이는 크기
    int cw = 2, chh = 2;                        // 색차 축소 비율
    float scale = 1; int csp = 1; bool full = false; int trc = 0; bool premul = false;   // csp: 0 = 601, 1 = 709, 2 = 2020 / trc: 0 SDR · 1 PQ · 2 HLG
    tick pts = 0, dur = 0;
    double gw = 0, gh = 0; bool up = false;     // 훑기 그림: 원본이 보이는 크기, 이미 바로 세워짐
};
typedef std::shared_ptr<GFrame> FrameP;
/// 기다릴 수 있는 만큼만 푼다: floor 가 지난 뒤 gen 이 g 와 달라지거나(새 자리가 옴) until 이 지나면 거기까지의 그림을 준다 (초, nowS). drop: 그만둘 때 그림은 필요 없다 → GPU 로 올리지 않아, 밀린 디코드를 화면이 기다리지 않는다
struct Lim { double floor = 0, until = 1e300; const std::atomic<int>* gen = nullptr; int g = 0; bool drop = false; bool cut() const { double n = nowS(); return n >= until || (n >= floor && gen && *gen != g); } };

struct Gpu : std::enable_shared_from_this<Gpu>
{
    ComPtr<ID3D11Device> dev; ComPtr<ID3D11DeviceContext> ctx; ComPtr<IDXGIAdapter1> adapter; std::recursive_mutex mu; bool warp = false; UINT vendor = 0; std::string name;
    AVBufferRef* avdev = nullptr;
    // 재사용 풀
    std::mutex poolMu; std::list<std::shared_ptr<GTex>> pool; size_t live = 0, pooled = 0, poolCap = 192u << 20;
    static std::shared_ptr<Gpu> create(int adapterIdx, bool forceWarp);
    std::shared_ptr<GTex> get(int kind, int fmt, int w, int h);   // kind: 0 = 샘플용(업로드 · 복사 대상) · 1 = 그릴 수 있는 RGBA · 2 = 면 나뉜 업로드
    void trim();
    ~Gpu();
};
typedef std::shared_ptr<Gpu> GpuP;

// ── 설정 ──
struct Opts
{
    int decode = 0;          // 0 자동(GPU: Quick Sync · VCN · NVDEC 공용 D3D11VA) · 1 소프트웨어 · 2 h264_cuvid 계열 · 3 qsv · 4 amf
    int adapter = -1;        // -1 = 자동
    int maxReaders = 6; size_t frameCache = 256u << 20; int threads = 0;
};
extern Opts gOpts;
struct Counters { std::atomic<int> readers{0}; std::atomic<int64_t> decoded{0}, dropped{0}, seeks{0}, hwFrames{0}; std::atomic<int64_t> vram{0}; };
extern Counters gCnt; extern wpath gLogPath;

// ── 영상 읽기 ──
struct VideoReader
{
    bool fullPool = false; std::atomic<int> paceUs{0}; std::atomic<int64_t> ready{-1};   // 미리 준비할 때 프레임 사이에 쉬는 시간(재생 중인 화면이 GPU 를 먼저 쓰도록). 0 = 서두름
    int64_t framesTo(tick t);
    GpuP gpu; std::string path; AVFormatContext* fmt = nullptr; AVCodecContext* dec = nullptr; AVStream* st = nullptr; int si = -1; tick startT = 0, frameDur = 0; int rot = 0; double par = 1;
    bool hw = false, eof = false, swOnly = false, draining = false; std::string hwName = "sw"; AVPacket* pkt = nullptr; AVFrame* frm = nullptr; SwsContext* sws = nullptr;
    FrameP cur, next; std::deque<FrameP> hist; size_t histBytes = 0; tick lastWant = 0; uint64_t used = 0; bool busy = false; tick dropBefore = INT64_MIN;
    std::mutex mu; int state = 0; std::string openErr; AVFrame* skipped = nullptr;
    ~VideoReader();
    bool open(GpuP g, const std::string& p, bool forceSw = false);
    const Lim* lim = nullptr; bool part = false; bool has(tick t); bool ahead(tick t) { std::unique_lock<std::mutex> l(mu, std::try_to_lock); return !l || (cur && cur->pts > t && cur->pts < t + TPS / 2); } bool scan(tick a, tick b, const std::function<int(FrameP)>& fn);   // part: 시간이 다 되어 앞의 그림을 줌
    FrameP at(tick t, bool back = false, const Lim* l = nullptr);              // t(원본 시간) 에 보여야 할 프레임. 없으면 nullptr
    tick pos() const { return cur ? cur->pts : 0; }
    FrameP nextFrame() { std::lock_guard<std::mutex> l(mu); return dec ? decode(INT64_MIN / 2) : nullptr; }   // 처음부터 차례로 (프록시 만들기)
    bool ensure(GpuP g, const std::string& p);
private:
    bool openDec(bool sw); FrameP decode(tick want); FrameP upload(AVFrame* f); bool seek(tick t); void keep(FrameP f, bool back); void closeDec(); FrameP step(tick want);
    bool gotAny = false; tick scanEnd = -1; int64_t genPts = 0; int needKey = 0;   // needKey: 첫 키프레임까지 건너뛸 조각 수
};
struct ReaderPool
{
    GpuP gpu; std::mutex mu; std::list<std::pair<int64_t, std::shared_ptr<VideoReader>>> items; uint64_t clock = 0; int cap = 6;
    std::map<std::string, int> bad;
    std::shared_ptr<VideoReader> get(int64_t clip, const std::string& path, tick want); std::shared_ptr<VideoReader> peek(int64_t clip, const std::string& path);
    void clear(); void drop(const std::string& path);
};
bool isImagePath(const std::string& p);
int seekKey(AVFormatContext* f, int si, int64_t ts, bool sure = true);   // ts 를 풀 수 있는 키프레임 앞으로. 2 = 키프레임을 확인함, 1 = 옮기기만 함, 0 = 실패
bool seekGuess(const AVFormatContext* f);

// ── 소리 읽기 ──
struct AudioReader
{
    std::string path, afx; double speed = 1; bool pitch = true, rev = false; int want = -1; AVFormatContext* fmt = nullptr; AVCodecContext* dec = nullptr; int si = -1; tick startT = 0; SwrContext* swr = nullptr; AVPacket* pkt = nullptr; AVFrame* frm = nullptr;
    AVFilterGraph* graph = nullptr; AVFilterContext *src = nullptr, *sink = nullptr; int64_t fedPts = 0; bool flushed = false;
    std::vector<float> fifo; size_t head = 0; tick posT = INT64_MIN; double posF = 0; bool eof = false; tick expect = INT64_MIN; int64_t srcSmp = 0;
    tick revPos = 0; int64_t clip = 0;
    ~AudioReader();
    bool open(const std::string& p, int stream);
    bool config(double sp, bool keepPitch, const std::string& fx);
    /// srcT 부터 타임라인 n 샘플만큼 (속도 · 효과를 적용한 소리)
    void read(tick srcT, int n, float* out);
private:
    bool seek(tick t); bool fill(); bool decodeSome(std::vector<float>& out); bool makeGraph(); bool rawSeek(tick t); bool raw(std::vector<float>& out); void feed(const float* p, int n); std::vector<float> tmp; tick alignT = 0; int64_t outSmp = 0; bool rawEof = false;
};

struct Biquad { float b0 = 1, b1 = 0, b2 = 0, a1 = 0, a2 = 0, z[2][2] = {}; void shelf(bool high, float f, float db); void peak(float f, float q, float db); inline float run(int c, float x) { float y = b0 * x + z[c][0]; z[c][0] = b1 * x - a1 * y + z[c][1]; z[c][1] = b2 * x - a2 * y; return y; } };
struct Mixer
{
    std::map<int64_t, std::shared_ptr<AudioReader>> readers; std::map<std::string, int> bad; std::shared_ptr<AudioReader> readerFor(const Clip& c, tick srcT, int64_t blockT);
    struct Bus { TrackDsp cfg; Biquad lo, md, hi; float env = 0, gateG = 1; bool init = false; };
    std::map<int64_t, Bus> buses; float limG = 1; bool useProxy = false;
    std::vector<float> tb, cb;
    std::mutex lvMu; std::map<int64_t, std::pair<float, float>> levels; float mL = 0, mR = 0;
    std::map<std::string, std::pair<std::shared_ptr<Mixer>, int64_t>> subs; void seqRead(const Clip& c, tick st, int n, float* out, int64_t T0, int64_t track);   // 중첩 타임라인의 소리
    void render(const Timeline& tl, int64_t s0, int n, float* out, int only = -1);   // out: 스테레오 n 샘플
    void reset() { readers.clear(); buses.clear(); subs.clear(); limG = 1; }
};

// ── 화면 합성 ──
struct Shader { ComPtr<ID3D11PixelShader> ps; std::string err; };
struct FxDef { std::string id, file, body, kind; std::vector<std::pair<std::string, float>> params; int passes = 1; std::map<int, Shader> sh; std::string err; bool tried = false; };
struct Compositor
{
    GpuP gpu; std::shared_ptr<ReaderPool> pool; bool useProxy = false, backHint = false; int moving = 0; bool rough = false, mini = false; const Lim *lim = nullptr, *prepLim = nullptr;   // moving: 1 선을 옮기는 중 · 2 재생을 막 시작함. rough: 정확한 원본이 아님, mini: 훑기 그림을 씀
    int depth = 8; bool hq = false; std::string cacheDir, fxDir;
    ComPtr<ID3D11VertexShader> vs; ComPtr<ID3D11PixelShader> psSrc, psBlend, psTrans, psYuvY, psYuvUV, psCopy, psMatte; ComPtr<ID3D11SamplerState> smp, smpWrap, smpPoint; ComPtr<ID3D11Buffer> cb, cbFx; ComPtr<ID3D11RasterizerState> rs; ComPtr<ID3D11BlendState> bsOver, bsNone;
    std::map<std::string, std::shared_ptr<FxDef>> fxs; std::map<std::string, std::pair<ComPtr<ID3D11ShaderResourceView>, int>> luts;
    std::list<std::pair<std::string, FrameP>> stills; size_t stillBytes = 0;
    bool init(GpuP g);
    std::shared_ptr<GTex> render(const Timeline& tl, tick t, int w, int h, int only = -1);   // 결과: RGBA (앞곱 알파, 배경 포함)
    bool toYuv(GTex& rgba, ID3D11RenderTargetView* y, ID3D11RenderTargetView* uv, int w, int h, bool ten);
    void copyTo(GTex& src, ID3D11RenderTargetView* rtv, int tw, int th, RECT dst, uint32_t back);
    std::shared_ptr<GTex> place(FrameP f, int rot, double par, const Clip& c, tick l, int w, int h, int projH, std::shared_ptr<GTex> out);
    void prepare(const Timeline& tl, tick t, bool chase = false); void settle(const Timeline& tl, tick t, bool back, const Lim* l, int depth); void warm(const Timeline& tl, tick s, int only, int depth); int depthN = 0;            // 곧 나올 클립을 미리 열어 둔다
private:
    std::shared_ptr<GTex> layer(const Timeline& tl, const Clip& c, tick t, int w, int h);
    FrameP frameOf(const Clip& c, tick t, int w, int h);
    std::shared_ptr<GTex> applyFx(std::shared_ptr<GTex> in, const Clip& c, tick t, int w, int h);
    std::shared_ptr<GTex> transition(std::shared_ptr<GTex> a, std::shared_ptr<GTex> b, const std::string& id, float p, int w, int h);
    void draw(ID3D11PixelShader* ps, ID3D11RenderTargetView* rtv, int w, int h, ID3D11ShaderResourceView** srv, int n, ID3D11BlendState* bs);
    std::shared_ptr<FxDef> fxOf(const std::string& id, const char* kind); ID3D11ShaderResourceView* lutOf(const std::string& path, int& n);
    std::shared_ptr<GTex> rt(int w, int h);
};
FrameP renderText(Gpu& gpu, const TextStyle& s, int h, int w); void measureText(const TextStyle& s, int h, int w, int* size); void readText(const J& x, TextStyle& s);
FrameP loadImage(Gpu& gpu, const std::string& path, int maxDim);
FrameP loadRgba(Gpu& gpu, const uint8_t* p, int stride, int w, int h, bool premul);

// ── 긴 작업 ──
typedef int(__stdcall* ProgressFn)(double frac, const char* info, void* user);   // 0 이 아니면 취소
std::string probeJson(const std::string& path);
int waveFile(const std::string& path, int stream, const std::string& out, ProgressFn cb, void* user);
int keyframes(const std::string& path, std::vector<tick>& out, ProgressFn cb, void* user);
int exportTimeline(const J& job, ProgressFn cb, void* user);
int makeProxy(const J& job, ProgressFn cb, void* user); int makeScrub(const J& job, ProgressFn cb, void* user);
// 훑기 파일 (scrub.cpp)
extern std::atomic<int> gLive; FrameP scrubAt(Gpu& gpu, const std::string& src, tick t); bool scrubHas(const std::string& src, tick t); bool scrubUse(const std::string& src, const std::string& file); void scrubNear(const std::string& src, tick t); double scrubShare(const std::string& src, tick a, tick b);
int visualFile(const J& job, ProgressFn cb, void* user); int bakeFile(const J& job, ProgressFn cb, void* user); int findScenes(const J& job, ProgressFn cb, void* user);
std::vector<std::string> encoderOrder(const std::string& codec, const std::string& want, UINT vendor); AVCodecContext* openVideoEnc(const std::string& name, int w, int h, AVRational fps, AVRational tb, const J& o, bool ten, bool global, GpuP gpu, bool d3d);
std::string aiInfo(); int enhanceShot(const J& job); int repeatShare(const J& job, ProgressFn cb, void* user);
int losslessCut(const J& job, ProgressFn cb, void* user);
int stabilize(const J& job, ProgressFn cb, void* user);
extern thread_local std::string gInfo;   // 끝난 작업의 결과 (JSON)
std::string outPart(const std::string& out); bool outDone(const std::string& part, const std::string& out, bool fresh = false);
AVCodecContext* openVideoEnc(const std::string& name, int w, int h, AVRational fps, AVRational tb, const J& o, bool ten, bool global, GpuP gpu, bool d3d);
std::vector<std::string> encoderOrder(const std::string& codec, const std::string& want, UINT vendor);
std::string detectHw(const J& opt);
std::string gpuList();
