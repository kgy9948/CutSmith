// 훑기 파일: 키프레임이 드문 영상에서 선을 옮기면 앞 키프레임부터 백 장 넘게 풀어야 한다. 그래서 작은 그림을 6장 묶음으로 따로 만들어 두고,
// 선이 움직이는 동안에만 쓴다. 멈추면 원본에서 그 장을 다시 푼다. 내보내기 · 캡처 · 재생은 원본(또는 프록시)만 쓴다.
#include "en.h"
#include "maker.h"
#include <functional>
#ifdef __linux__
#include <sys/file.h>
static FILE* openF(const std::string& p, const char* m) { return fopen(p.c_str(), m); }
static FILE* openW(const std::string& p) { FILE* f = fopen(p.c_str(), "r+b"); if (!f) f = fopen(p.c_str(), "w+b"); if (f && flock(fileno(f), LOCK_EX | LOCK_NB)) { fclose(f); return nullptr; } return f; }
static int seek64(FILE* f, int64_t o) { return fseeko(f, o, SEEK_SET); }
static int64_t endOf(FILE* f) { fseeko(f, 0, SEEK_END); return ftello(f); }
static void cutAt(FILE* f, int64_t n) { fflush(f); if (ftruncate(fileno(f), n)) {} }
#else
#include <io.h>
static FILE* openF(const std::string& p, const char* m) { return _wfsopen(wide(p).c_str(), wide(m).c_str(), _SH_DENYNO); }
static FILE* openW(const std::string& p) { FILE* f = _wfsopen(wide(p).c_str(), L"r+b", _SH_DENYWR); if (!f && GetFileAttributesW(wide(p).c_str()) == INVALID_FILE_ATTRIBUTES) f = _wfsopen(wide(p).c_str(), L"w+b", _SH_DENYWR); return f; }
static int seek64(FILE* f, int64_t o) { return _fseeki64(f, o, SEEK_SET); }
static int64_t endOf(FILE* f) { _fseeki64(f, 0, SEEK_END); return _ftelli64(f); }
static void cutAt(FILE* f, int64_t n) { fflush(f); _chsize_s(_fileno(f), n); }
#endif
std::atomic<int> gLive{0};
struct ScrubHead { char id[8]; double gw, gh; int32_t w, h, r0, r1; };
struct ScrubSeg { char id[4]; uint32_t n; int64_t a, b; uint64_t bytes; };
struct ScrubRec { int64_t pts, dur; uint32_t len, key; };
struct Scrub
{
    std::string file; ScrubHead hd{}; std::mutex mu, muDec; FILE* f = nullptr; int64_t end = 0; std::atomic<int64_t> near_{0};
    struct Seg { tick b; int64_t off; std::vector<ScrubRec> r; std::vector<int64_t> at; }; std::map<tick, std::shared_ptr<Seg>> segs;
    AVCodecContext* dec = nullptr; AVPacket* pk = nullptr; AVFrame* fr = nullptr; std::shared_ptr<Seg> lseg; int last = -1; std::vector<uint8_t> buf;
    ~Scrub() { if (f) fclose(f); avcodec_free_context(&dec); av_packet_free(&pk); av_frame_free(&fr); }
    /// 이미 만든 것을 읽는다. 쓰다 만 끝부분은 없는 것으로 친다
    bool load(const std::string& p)
    {
        file = p; FILE* g = openF(p, "rb"); if (!g) return false; int64_t n = endOf(g), o = sizeof hd; seek64(g, 0); bool ok = fread(&hd, 1, sizeof hd, g) == sizeof hd && !memcmp(hd.id, "CSSCRUB1", 8) && hd.w > 0 && hd.w <= 8192 && hd.h > 0 && hd.h <= 8192;
        while (ok) { ScrubSeg s; seek64(g, o); if (fread(&s, 1, sizeof s, g) != sizeof s || memcmp(s.id, "SG01", 4) || s.n == 0 || s.n > 100000 || s.b <= s.a) break; int64_t q = o + (int64_t)sizeof s + (int64_t)s.n * (int64_t)sizeof(ScrubRec); if (q > n || s.bytes > (uint64_t)(n - q)) break; auto x = std::make_shared<Seg>(); x->b = s.b; x->off = q; x->r.resize(s.n); if (fread(x->r.data(), sizeof(ScrubRec), s.n, g) != s.n || !fill(*x, s.bytes)) break; segs[s.a] = x; o = q + (int64_t)s.bytes; }
        end = o; fclose(g); return ok;
    }
    static bool fill(Seg& x, uint64_t bytes) { int64_t o = 0; x.at.clear(); for (auto& r : x.r) { x.at.push_back(o); o += r.len; } return (uint64_t)o == bytes && x.r[0].key; }
    std::shared_ptr<Seg> segOf(tick t) { std::lock_guard<std::mutex> l(mu); auto it = segs.upper_bound(t); if (it == segs.begin()) return nullptr; --it; return t < it->second->b ? it->second : nullptr; }
    FrameP at(Gpu& gpu, tick t)
    {
        t = std::max<tick>(0, t); auto s = segOf(t); if (!s) return nullptr; std::lock_guard<std::mutex> l(muDec); int i = (int)(std::upper_bound(s->r.begin(), s->r.end(), t + TPS / 1000, [](tick a, const ScrubRec& b) { return a < b.pts; }) - s->r.begin()) - 1; i = std::max(0, i); int k = i; while (k > 0 && !s->r[k].key) k--;
        if (!dec) { auto* c = avcodec_find_decoder(AV_CODEC_ID_H264); if (!c) return nullptr; dec = avcodec_alloc_context3(c); dec->thread_count = 1; dec->flags |= AV_CODEC_FLAG_LOW_DELAY; if (avcodec_open2(dec, c, nullptr) < 0) { avcodec_free_context(&dec); return nullptr; } pk = av_packet_alloc(); fr = av_frame_alloc(); }
        if (!f && !(f = openF(file, "rb"))) return nullptr; if (!(lseg == s && last >= k && last <= i && fr->buf[0])) { avcodec_flush_buffers(dec); last = k - 1; } lseg = s;
        if (last < i)
        {
            int64_t a = s->at[last + 1], z = s->at[i] + s->r[i].len; buf.resize((size_t)(z - a)); if (seek64(f, s->off + a) || fread(buf.data(), 1, buf.size(), f) != buf.size()) { last = -1; lseg = nullptr; return nullptr; }
            for (int j = last + 1; j <= i; j++) { if (av_new_packet(pk, s->r[j].len) < 0) return nullptr; memcpy(pk->data, buf.data() + (s->at[j] - a), s->r[j].len); int e = avcodec_send_packet(dec, pk); av_packet_unref(pk); if (e < 0 || avcodec_receive_frame(dec, fr) < 0) { last = -1; lseg = nullptr; return nullptr; } } last = i;
        }
        if (fr->format != AV_PIX_FMT_YUV420P) return nullptr; auto o = std::make_shared<GFrame>(); o->g = gpu.get(2 | 2 << 4 | 2 << 8, DXGI_FORMAT_R8_UNORM, fr->width, fr->height); if (!o->g) return nullptr; o->w = fr->width; o->h = fr->height; o->layout = 2; o->csp = 1; o->gw = hd.gw; o->gh = hd.gh; o->up = true; o->pts = s->r[i].pts; o->dur = s->r[i].dur;
        std::lock_guard<std::recursive_mutex> g(gpu.mu); for (int c = 0; c < 3; c++) { D3D11_BOX bx{0, 0, 0, (UINT)(c ? (fr->width + 1) / 2 : fr->width), (UINT)(c ? (fr->height + 1) / 2 : fr->height), 1}; gpu.ctx->UpdateSubresource(o->g->tex[c].Get(), 0, &bx, fr->data[c], fr->linesize[c], 0); } return o;
    }
    bool add(FILE* w, tick a, tick b, std::vector<ScrubRec>& r, const std::vector<uint8_t>& d)
    {
        ScrubSeg s{{'S', 'G', '0', '1'}, (uint32_t)r.size(), a, b, d.size()}; auto x = std::make_shared<Seg>(); x->b = b; x->off = end + (int64_t)sizeof s + (int64_t)(r.size() * sizeof(ScrubRec)); x->r = r; if (!fill(*x, d.size())) return false;
        if (seek64(w, end) || fwrite(&s, 1, sizeof s, w) != sizeof s || fwrite(r.data(), sizeof(ScrubRec), r.size(), w) != r.size() || fwrite(d.data(), 1, d.size(), w) != d.size() || fflush(w)) { cutAt(w, end); return false; }
        end = x->off + (int64_t)d.size(); std::lock_guard<std::mutex> l(mu); segs[a] = x; return true;
    }
};
static std::mutex muReg; static std::map<std::string, std::shared_ptr<Scrub>> reg;
static std::shared_ptr<Scrub> find(const std::string& src) { std::lock_guard<std::mutex> l(muReg); auto it = reg.find(src); return it == reg.end() ? nullptr : it->second; }
FrameP scrubAt(Gpu& gpu, const std::string& src, tick t) { auto s = find(src); return s ? s->at(gpu, t) : nullptr; }
bool scrubHas(const std::string& src, tick t) { auto s = find(src); return s && s->segOf(t); }
bool scrubUse(const std::string& src, const std::string& file) { if (file.empty()) { std::lock_guard<std::mutex> l(muReg); reg.erase(src); return true; } if (auto s = find(src)) if (s->file == file) return true; auto s = std::make_shared<Scrub>(); if (!s->load(file)) return false; std::lock_guard<std::mutex> l(muReg); reg[src] = s; return true; }
void scrubNear(const std::string& src, tick t) { if (auto s = find(src)) s->near_ = t; }
double scrubShare(const std::string& src, tick a, tick b) { auto s = find(src); if (!s || b <= a) return 0; std::lock_guard<std::mutex> l(s->mu); tick n = 0; for (auto& x : s->segs) n += std::max<tick>(0, std::min(b, x.second->b) - std::max(a, x.first)); return std::min(1.0, (double)n / (double)(b - a)); }
/// span: 지금 선에서 이만큼까지만, rest: 일한 시간의 몇 배를 쉬나
/// 만들기. 0 = 다 됨 · 1 = 그만둠 · 2 = 필요 없는 영상(키프레임이 촘촘함) · 3 = 다른 창이 만드는 중
int makeScrub(const J& job, ProgressFn cb, void* user)
{
    std::string src = job.str("src"), out = job.str("out"); int H = (int)job.num("h", 540); tick A = std::max<tick>(0, job.tk("a")), B = job.tk("b"), stepT = job.tk("step"), span = job.tk("span"); double rest = job.num("rest", 0), tq = nowS(); auto gpu = Gpu::create(gOpts.adapter, false); if (!gpu) return -1;
    VideoReader rd; if (!rd.open(gpu, src)) { setErr("%s", rd.openErr.c_str()); return -1; } rd.state = 1; tick len = rd.fmt->duration > 0 ? av_rescale(rd.fmt->duration, TPS, AV_TIME_BASE) : 0; if (B <= 0 || (len > 0 && B > len)) B = len; if (B <= A) return 2;
    // 만들 조각: 색인이 있으면 키프레임에서 키프레임까지(2초 넘게 묶음), 없으면 3초씩
    std::vector<std::pair<tick, tick>> sl; { std::vector<tick> k; int n = avformat_index_get_entries_count(rd.st); for (int i = 0; i < n; i++) { auto* e = avformat_index_get_entry(rd.st, i); if (e->flags & AVINDEX_KEYFRAME) k.push_back(std::max<tick>(0, av_rescale_q(e->timestamp, rd.st->time_base, TB_TICK) - rd.startT)); } std::sort(k.begin(), k.end()); k.erase(std::unique(k.begin(), k.end()), k.end());
      bool whole = k.size() > 1 && len > 0 && len - k.back() < TPS * 30; if (whole && !job.b("force") && (double)len / k.size() <= 6.5 * rd.frameDur && rd.st->codecpar->height <= 1200) return 2;
      if (whole) { k[0] = 0; tick a = 0; for (size_t i = 1; i <= k.size(); i++) { tick b = i < k.size() ? k[i] : len + TPS * 10; if (b - a >= 2 * TPS || i == k.size()) { sl.push_back({a, b}); a = b; } } } else for (tick a = 0; a < len; a += 3 * TPS) sl.push_back({a, a + 3 * TPS >= len ? len + TPS * 10 : a + 3 * TPS}); }
    auto* cp = rd.st->codecpar; double sw = cp->width * rd.par, sh = cp->height; if (rd.rot % 180) std::swap(sw, sh); int h = std::min(H, (int)sh) & ~1, w = std::max(2, (int)std::lround(sw * h / sh)) & ~1; if (h < 2) return 2;
    std::shared_ptr<Scrub> s = find(src); if (!s || s->file != out) { s = std::make_shared<Scrub>(); if (!s->load(out)) s->segs.clear(); } FILE* W = openW(out); if (!W) return 3; struct Cl { FILE* f; ~Cl() { fclose(f); } } cl{W};
    { std::lock_guard<std::mutex> l(s->mu); if (s->end < (int64_t)sizeof(ScrubHead) || s->hd.w != w || s->hd.h != h) { s->segs.clear(); s->file = out; s->hd = ScrubHead{{'C', 'S', 'S', 'C', 'R', 'U', 'B', '1'}, sw, sh, w, h, 0, 0}; seek64(W, 0); if (fwrite(&s->hd, 1, sizeof s->hd, W) != sizeof s->hd || fflush(W)) return -1; s->end = sizeof s->hd; } cutAt(W, s->end); }
    { std::lock_guard<std::mutex> l(muReg); reg[src] = s; } s->near_ = job.tk("near", A);
    sl.erase(std::remove_if(sl.begin(), sl.end(), [&](auto& x) { return x.second <= A || x.first >= B || s->segOf(x.first); }), sl.end()); if (sl.empty()) { gInfo = "{}"; return 0; }
    Compositor comp; if (!comp.init(gpu)) return -1; const AVCodec* c = avcodec_find_encoder_by_name("libx264"); if (!c) { setErr("libx264"); return -1; } AVCodecContext* e = avcodec_alloc_context3(c); struct Ce { AVCodecContext*& e; AVPacket* p = av_packet_alloc(); ~Ce() { avcodec_free_context(&e); av_packet_free(&p); } } ce{e};
    e->width = w; e->height = h; e->time_base = {1, 60}; e->framerate = {60, 1}; e->pix_fmt = AV_PIX_FMT_YUV420P; e->gop_size = 6; e->keyint_min = 6; e->max_b_frames = 0; e->thread_count = 2; e->colorspace = AVCOL_SPC_BT709; e->color_range = AVCOL_RANGE_MPEG; { AVDictionary* d = nullptr; av_dict_set(&d, "preset", "superfast", 0); av_dict_set(&d, "tune", "zerolatency", 0); av_dict_set_int(&d, "crf", (int)job.num("q", 25), 0); av_dict_set(&d, "forced-idr", "1", 0); int r = avcodec_open2(e, c, &d); av_dict_free(&d); if (r < 0) { setErr("libx264: %s", averr(r).c_str()); return -1; } }
    FrameMaker fm{}; fm.gpu = gpu; fm.comp = &comp; fm.w = w; fm.h = h; fm.ten = false; fm.d3d = false; fm.enc = e; if (!fm.init()) return -1; Clip k; k.opacity.v = 1; k.scale.v = 1; k.fit = 2; int64_t no = 0; size_t total = sl.size();
    while (!sl.empty())
    {
        tick nr = s->near_; size_t bi = 0; double bd = 1e300; for (size_t i = 0; i < sl.size(); i++) { double d = nr < sl[i].first ? (double)(sl[i].first - nr) : nr >= sl[i].second ? (double)(nr - sl[i].second) * 1.5 + 1 : -1; if (d < bd) bd = d, bi = i; } if (span > 0 && bd > (double)span) break; auto g = sl[bi]; sl.erase(sl.begin() + bi);   // 지금 선에서 가까운 조각부터
        std::vector<ScrubRec> recs; std::vector<uint8_t> data; std::map<int64_t, std::pair<tick, tick>> tm; bool first = true, bad = false, stop = false; tick lastT = INT64_MIN / 2; int n = 0;
        auto enc = [&](AVFrame* a) { if (first) { a->pict_type = AV_PICTURE_TYPE_I; first = false; } int r = avcodec_send_frame(e, a); av_frame_free(&a); if (r < 0) { bad = true; return; } while (avcodec_receive_packet(e, ce.p) >= 0) { auto q = tm[ce.p->pts]; recs.push_back({q.first, q.second, (uint32_t)ce.p->size, (uint32_t)(ce.p->flags & AV_PKT_FLAG_KEY ? 1 : 0)}); data.insert(data.end(), ce.p->data, ce.p->data + ce.p->size); av_packet_unref(ce.p); } };
        bool ok = rd.scan(g.first, g.second, [&](FrameP f) { for (int i = 0; gLive > 0 && i < 400; i++) std::this_thread::sleep_for(std::chrono::milliseconds(1)); if (f->pts - lastT < stepT) return 0; lastT = f->pts; auto t = comp.place(f, rd.rot, rd.par, k, 0, w, h, h, nullptr); if (!t) { bad = true; return 1; } tm[no] = {f->pts, f->dur}; if (AVFrame* a = fm.push(*t, no)) enc(a); no++; if (rest > 0 && n % 12 == 0) { double w = std::min(.25, (nowS() - tq) * rest); if (w > 0) std::this_thread::sleep_for(std::chrono::duration<double>(w)); tq = nowS(); } if (++n % 12 == 0 && cb && cb((double)(total - sl.size() - 1) / total, nullptr, user)) { stop = true; return 1; } return bad ? 1 : 0; });
        while (AVFrame* a = fm.pull()) { if (stop) av_frame_free(&a); else enc(a); } if (stop) return 1; if (bad || (!ok && recs.empty())) { logf("훑기 파일: %.1f초 조각을 만들지 못함", sec(g.first)); if (bad) return -1; continue; }
        if (!recs.empty() && !s->add(W, g.first, g.second, recs, data)) { setErr("훑기 파일을 쓸 수 없음"); return -1; } if (cb && cb((double)(total - sl.size()) / total, "seg", user)) return 1;
    }
    gInfo = "{\"segs\":" + std::to_string(total) + "}"; return 0;
}
