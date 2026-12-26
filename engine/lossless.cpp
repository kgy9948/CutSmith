// 무손실 자르기 · 이어 붙이기. 압축된 패킷을 그대로 옮긴다.
//  key   : 시작을 앞쪽 키프레임에 맞춘다. 아무것도 다시 인코딩하지 않는다.
//  smart : 자른 자리의 몇 프레임만 같은 규격으로 다시 인코딩하고 나머지는 그대로 (H.264 · HEVC).
#include "en.h"
#include <set>
namespace {
struct Src
{
    AVFormatContext* f = nullptr; int v = -1; std::vector<int> a; tick s0 = 0; tick fdur = TPS / 30; AVBSFContext* bsf = nullptr; std::vector<uint8_t> ps;   // ps = Annex B 매개변수 집합
    ~Src() { av_bsf_free(&bsf); if (f) avformat_close_input(&f); }
    tick T(int64_t ts, int si) const { return av_rescale_q(ts, f->streams[si]->time_base, TB_TICK) - s0; }
};
struct Out
{
    AVFormatContext* o = nullptr; AVStream* v = nullptr; std::vector<AVStream*> a; tick delay = 0; std::multiset<tick> window; std::deque<AVPacket*> q; tick lastD = INT64_MIN; std::vector<tick> aEnd; int64_t bytes = 0; std::string err;
    // 영상 패킷: pts 는 출력 시각(틱). 디코드 순서대로 들어오고, dts 는 '화면 순서로 정렬한 pts' 에서 만든다
    bool video(AVPacket* p) { window.insert(p->pts); q.push_back(p); return q.size() < 40 || emit(); }
    bool emit()
    {
        AVPacket* p = q.front(); q.pop_front(); tick d = *window.begin() - delay; window.erase(window.begin()); if (d > p->pts) d = p->pts; if (lastD != INT64_MIN && d <= lastD) d = lastD + 1; lastD = d; if (p->pts < d) p->pts = d; p->dts = d; p->stream_index = v->index; av_packet_rescale_ts(p, TB_TICK, v->time_base); if (p->pts < p->dts) p->pts = p->dts; bytes += p->size; int r = av_interleaved_write_frame(o, p); av_packet_free(&p); if (r < 0) { err = averr(r); return false; } return true;
    }
    bool flush() { while (!q.empty()) if (!emit()) return false; return true; }
    ~Out() { for (auto* p : q) av_packet_free(&p); if (o) { if (o->pb) avio_closep(&o->pb); avformat_free_context(o); } }
};
}
static bool openSrc(Src& s, const std::string& p)
{
    int r = avformat_open_input(&s.f, p.c_str(), nullptr, nullptr); if (r < 0) { setErr("열 수 없음: %s (%s)", p.c_str(), averr(r).c_str()); return false; } avformat_find_stream_info(s.f, nullptr); s.s0 = s.f->start_time == AV_NOPTS_VALUE ? 0 : av_rescale(s.f->start_time, TPS, AV_TIME_BASE);
    for (unsigned i = 0; i < s.f->nb_streams; i++) { auto* st = s.f->streams[i]; if (st->codecpar->codec_type == AVMEDIA_TYPE_VIDEO && s.v < 0 && !(st->disposition & AV_DISPOSITION_ATTACHED_PIC)) s.v = i; else if (st->codecpar->codec_type == AVMEDIA_TYPE_AUDIO && st->codecpar->codec_id != AV_CODEC_ID_NONE) s.a.push_back(i); else st->discard = AVDISCARD_ALL; }
    if (s.v >= 0) { auto* st = s.f->streams[s.v]; AVRational fr = av_guess_frame_rate(s.f, st, nullptr); if (fr.num > 0 && fr.den > 0) s.fdur = av_rescale(TPS, fr.den, fr.num); auto id = st->codecpar->codec_id; const char* bn = id == AV_CODEC_ID_H264 ? "h264_mp4toannexb" : id == AV_CODEC_ID_HEVC ? "hevc_mp4toannexb" : nullptr; if (bn) { av_bsf_alloc(av_bsf_get_by_name(bn), &s.bsf); avcodec_parameters_copy(s.bsf->par_in, st->codecpar); s.bsf->time_base_in = st->time_base; if (av_bsf_init(s.bsf) < 0) { setErr("bsf"); return false; } auto* e = s.bsf->par_out; if (e->extradata_size > 3 && e->extradata[0] == 0) s.ps.assign(e->extradata, e->extradata + e->extradata_size); } }
    return true;
}
static int nalType(const uint8_t* d, int n, bool hevc)   // Annex B 첫 영상 조각의 종류
{
    for (int i = 0; i + 4 < n; i++) if (!d[i] && !d[i + 1] && d[i + 2] == 1) { int t = hevc ? d[i + 3] >> 1 & 63 : d[i + 3] & 31; if (hevc ? t < 32 : (t >= 1 && t <= 5)) return t; i += 2; } return -1;
}
static bool hasPs(const uint8_t* d, int n, bool hevc) { for (int i = 0; i + 4 < n; i++) if (!d[i] && !d[i + 1] && d[i + 2] == 1) { int t = hevc ? d[i + 3] >> 1 & 63 : d[i + 3] & 31; if (t == (hevc ? 33 : 7)) return true; if (hevc ? t < 32 : (t >= 1 && t <= 5)) return false; i += 2; } return false; }
/// HEVC 이어 붙이기: 열린 GOP 의 CRA(21) 를 BLA_N_LP(18) 로. 표준이 정한 이음매 표시라 앞 구간의 프레임이 순서대로 다 나온 뒤 새로 시작한다
static void cra2bla(uint8_t* d, int n) { for (int i = 0; i + 4 < n; i++) if (!d[i] && !d[i + 1] && d[i + 2] == 1) { if ((d[i + 3] >> 1 & 63) == 21) d[i + 3] = (uint8_t)((d[i + 3] & 0x81) | 18 << 1); i += 2; } }
// ── 다시 인코딩한 조각의 매개변수 집합에 새 번호 ──
// MP4 의 hvc1 · avc1 은 매개변수 집합을 머리말에만 둔다 (iPhone · QuickTime 은 이것만 읽는다). 원본 것과 다시 인코딩한 것이 함께 들어가려면 번호가 달라야 한다.
// 번호 0 은 1비트, 15~30 은 9비트로 적힌다: 바꿔도 뒤의 비트가 꼭 한 바이트 밀리므로 나머지는 읽지 않고 그대로 옮길 수 있다
namespace {
typedef std::vector<uint8_t> Bytes;
struct Bits
{
    const Bytes& d; size_t p; uint32_t get(int n) { uint32_t v = 0; while (n--) { v = v << 1 | (p / 8 < d.size() ? d[p / 8] >> (7 - p % 8) & 1 : 0); p++; } return v; } uint32_t ue() { int z = 0; while (z < 32 && p / 8 < d.size() && !get(1)) z++; return z ? (1u << z) - 1 + get(z) : 0; }
};
void eachNal(const uint8_t* d, size_t n, const std::function<void(const uint8_t*, size_t)>& fn)
{
    size_t s = n, i = 0; for (; i + 2 < n; i++) if (!d[i] && !d[i + 1] && d[i + 2] == 1) { if (s < n) { size_t e = i; while (e > s && !d[e - 1]) e--; fn(d + s, e - s); } s = i + 3; i += 2; } if (s < n) fn(d + s, n - s);
}
Bytes plain(const uint8_t* d, size_t n) { Bytes o; o.reserve(n + 8); int z = 0; for (size_t i = 0; i < n; i++) { if (z >= 2 && d[i] == 3) { z = 0; continue; } o.push_back(d[i]); z = d[i] ? 0 : z + 1; } return o; }
void put(Bytes& out, const Bytes& r) { const uint8_t sc[4] = {0, 0, 0, 1}; out.insert(out.end(), sc, sc + 4); int z = 0; for (uint8_t b : r) { if (z >= 2 && b <= 3) { out.push_back(3); z = 0; } out.push_back(b); z = b ? 0 : z + 1; } }
/// pos 비트의 ue(0) 을 9비트짜리 번호로
bool renum(Bytes& r, size_t pos, int id)
{
    if (pos / 8 >= r.size() || !(r[pos / 8] >> (7 - pos % 8) & 1)) return false; size_t b = pos / 8; int k = pos % 8; uint32_t head = r[b] >> (8 - k) << (8 - k), tail = r[b] & ((1u << (7 - k)) - 1); uint32_t v = head << 8 | (uint32_t)(id + 1) << (7 - k) | tail; r[b] = (uint8_t)(v >> 8); r.insert(r.begin() + b + 1, (uint8_t)v); return true;
}
size_t spsIdAt(const Bytes& r) { Bits b{r, 20}; int msl = b.get(3); b.p = 16 + 8 + 96; bool pr[8], lv[8]; for (int i = 0; i < msl; i++) { pr[i] = b.get(1); lv[i] = b.get(1); } if (msl) b.p += (8 - msl) * 2; for (int i = 0; i < msl; i++) b.p += (pr[i] ? 88 : 0) + (lv[i] ? 8 : 0); return b.p; }
struct Edge { bool on = false; int vps = 15, sps = 15, pps = 15; Bytes ps; };   // ps: 새 번호를 단 매개변수 집합 (Annex B)
}
/// 원본과 같은 규격의 인코더. 머리말을 미리 알아야 하므로 여기 한 곳에서만 연다
static AVCodecContext* openEdge(const Src& s, int w, int h, int fmt, const Edge& g, std::string& err)
{
    auto* st = s.f->streams[s.v]; auto* cp = st->codecpar; bool hevc = cp->codec_id == AV_CODEC_ID_HEVC; const AVCodec* c = avcodec_find_encoder_by_name(hevc ? "libx265" : "libx264"); if (!c) { err = "libx264/libx265"; return nullptr; }
    AVCodecContext* e = avcodec_alloc_context3(c); e->width = w; e->height = h; e->pix_fmt = (AVPixelFormat)fmt; e->time_base = TB_TICK; e->framerate = av_guess_frame_rate(s.f, st, nullptr); e->sample_aspect_ratio = cp->sample_aspect_ratio; e->colorspace = cp->color_space; e->color_primaries = cp->color_primaries; e->color_trc = cp->color_trc; e->color_range = cp->color_range; e->chroma_sample_location = cp->chroma_location; e->max_b_frames = 0; e->gop_size = 600; AVDictionary* o = nullptr; if (g.on) e->flags |= AV_CODEC_FLAG_GLOBAL_HEADER;
    av_dict_set(&o, "preset", hevc ? "fast" : "medium", 0); av_dict_set(&o, "crf", hevc ? "15" : "14", 0); if (hevc) av_dict_set(&o, "x265-params", g.on ? "log-level=none:scenecut=0:info=0" : "log-level=none:repeat-headers=1:scenecut=0:info=0", 0);
    else { av_dict_set(&o, "x264-params", g.on ? ("scenecut=0:force-cfr=1:sps-id=" + std::to_string(g.sps)).c_str() : "scenecut=0:force-cfr=1", 0); const char* pr = cp->profile == AV_PROFILE_H264_MAIN ? "main" : (cp->profile & 0xff) == AV_PROFILE_H264_BASELINE ? "baseline" : nullptr; if (pr) av_dict_set(&o, "profile", pr, 0); }
    int q = avcodec_open2(e, c, &o); av_dict_free(&o); if (q < 0) { err = averr(q); avcodec_free_context(&e); } return e;
}
static bool renumSets(const uint8_t* d, size_t n, bool hevc, const Edge& g, Bytes& out)
{
    bool ok = true; int have = 0; eachNal(d, n, [&](const uint8_t* p, size_t z) { if (z < 3) return; Bytes r = plain(p, z); if (!hevc) { int t = p[0] & 31; if (t == 7 || t == 8) { put(out, r); have |= t == 7 ? 2 : 4; } return; } int t = p[0] >> 1 & 63; if (t < 32 || t > 34) return;
        if (t < 34) r[2] = (uint8_t)(g.vps << 4 | (r[2] & 15)); if (t == 33 && !renum(r, spsIdAt(r), g.sps)) ok = false; if (t == 34 && (!renum(r, 16, g.pps) || !renum(r, 25, g.sps))) ok = false; put(out, r); have |= 1 << (t - 32); }); return ok && have == (hevc ? 7 : 6);
}
/// 원본이 쓰지 않는 번호를 고르고 매개변수 집합을 미리 만든다. 안 되면 on = false (예전처럼 안에 넣는다)
static Edge makeEdge(const Src& s)
{
    Edge g; auto* cp = s.f->streams[s.v]->codecpar; bool hevc = cp->codec_id == AV_CODEC_ID_HEVC; if (s.ps.empty() || cp->width < 16 || cp->format < 0) return g; std::set<int> v, q, p; eachNal(s.ps.data(), s.ps.size(), [&](const uint8_t* d, size_t n) { if (n < 4) return; Bytes r = plain(d, n); if (hevc) { int t = d[0] >> 1 & 63; if (t == 32) v.insert(r[2] >> 4); else if (t == 33) q.insert((int)Bits{r, spsIdAt(r)}.ue()); else if (t == 34) p.insert((int)Bits{r, 16}.ue()); } else { int t = d[0] & 31; if (t == 7) q.insert((int)Bits{r, 32}.ue()); else if (t == 8) p.insert((int)Bits{r, 8}.ue()); } });
    if (hevc) { if (q.count(15)) return g; while (g.vps > 0 && v.count(g.vps)) g.vps--; if (v.count(g.vps)) return g; while (g.pps < 30 && p.count(g.pps)) g.pps++; if (p.count(g.pps)) return g; } else { while (g.sps > 1 && (q.count(g.sps) || p.count(g.sps))) g.sps--; if (q.count(g.sps) || p.count(g.sps)) return g; }
    g.on = true; std::string err; AVCodecContext* e = openEdge(s, cp->width, cp->height, cp->format, g, err); g.on = e && e->extradata_size > 8 && renumSets(e->extradata, e->extradata_size, hevc, g, g.ps); avcodec_free_context(&e); return g;
}
/// 다시 인코딩한 패킷의 영상 조각이 새 번호의 집합을 가리키게
static bool renumSlices(AVPacket* k, const Edge& g)
{
    Bytes out; bool ok = true; eachNal(k->data, k->size, [&](const uint8_t* p, size_t z) { if (z < 3) return; int t = p[0] >> 1 & 63; if (t >= 32 && t <= 34) return; Bytes r = plain(p, z); if (t < 32 && !renum(r, 17 + (t >= 16 && t <= 23 ? 1 : 0), g.pps)) ok = false; put(out, r); }); if (!ok || out.empty()) return false;
    AVPacket* n = av_packet_alloc(); if (av_new_packet(n, (int)out.size()) < 0) { av_packet_free(&n); return false; } memcpy(n->data, out.data(), out.size()); av_packet_copy_props(n, k); av_packet_unref(k); av_packet_move_ref(k, n); av_packet_free(&n); return true;
}
/// [a, b) 의 프레임만 다시 인코딩. 원본과 같은 픽셀 형식 · 색 정보로, 매개변수 집합을 안에 넣어서
static int reencode(const std::string& path, const Src& s, tick a, tick b, tick outAt, Out& o, const Edge& g, std::string& err)
{
    AVFormatContext* f = nullptr; if (avformat_open_input(&f, path.c_str(), nullptr, nullptr) < 0) return -1; avformat_find_stream_info(f, nullptr); for (unsigned i = 0; i < f->nb_streams; i++) if ((int)i != s.v) f->streams[i]->discard = AVDISCARD_ALL; auto* st = f->streams[s.v]; auto* cp = st->codecpar; bool hevc = cp->codec_id == AV_CODEC_ID_HEVC;
    AVCodecContext* d = avcodec_alloc_context3(avcodec_find_decoder(cp->codec_id)); avcodec_parameters_to_context(d, cp); d->pkt_timebase = st->time_base; d->thread_count = std::min(8u, std::thread::hardware_concurrency()); int cnt = 0; AVCodecContext* e = nullptr; AVPacket *p = av_packet_alloc(), *ep = av_packet_alloc(); AVFrame* fr = av_frame_alloc(); int64_t ts = av_rescale_q(std::max<tick>(0, a) + s.s0, TB_TICK, st->time_base); bool bad = avcodec_open2(d, d->codec, nullptr) < 0; seekKey(f, s.v, ts); const tick eps = TPS / 1000;
    auto rx = [&](AVFrame* x) { int r = avcodec_send_frame(e, x); if (r < 0) { bad = true; err = averr(r); return; } while (avcodec_receive_packet(e, ep) >= 0) { AVPacket* q = av_packet_clone(ep); q->pts = outAt + (ep->pts - a); q->duration = s.fdur; q->dts = AV_NOPTS_VALUE; if (g.on && hevc && !renumSlices(q, g)) { bad = true; err = "edge"; av_packet_free(&q); av_packet_unref(ep); return; } if (!o.video(q)) { bad = true; err = o.err; } av_packet_unref(ep); } };
    bool done = false, eof = false; while (!done && !bad)
    {
        int r = eof ? AVERROR_EOF : av_read_frame(f, p); if (r >= 0 && p->stream_index != s.v) { av_packet_unref(p); continue; } if (r < 0) { if (eof) break; eof = true; avcodec_send_packet(d, nullptr); } else { avcodec_send_packet(d, p); av_packet_unref(p); }
        while (!done && !bad && avcodec_receive_frame(d, fr) >= 0)
        {
            tick t = av_rescale_q(fr->best_effort_timestamp, st->time_base, TB_TICK) - s.s0; if (t < a - eps) { av_frame_unref(fr); continue; } if (t >= b - eps) { done = true; av_frame_unref(fr); break; }
            if (!e)
            {
                e = openEdge(s, fr->width, fr->height, fr->format, g, err); if (!e) { bad = true; break; } if (g.on) { Bytes ps; if (!renumSets(e->extradata, e->extradata_size, hevc, g, ps) || ps != g.ps) { err = "edge"; bad = true; break; } }
            }
            fr->pts = t; fr->pict_type = AV_PICTURE_TYPE_NONE; rx(fr); cnt++; av_frame_unref(fr);
        }
    }
    if (e && !bad) rx(nullptr); av_packet_free(&p); av_packet_free(&ep); av_frame_free(&fr); avcodec_free_context(&d); avcodec_free_context(&e); avformat_close_input(&f); return bad ? -1 : cnt;
}
/// mp4 의 영상 꼬리표 hev1 → hvc1 (moov 상자 안의 stsd 첫 항목만)
static void retag(const std::string& path)
{
    HANDLE h = CreateFileW(wide(path).c_str(), GENERIC_READ | GENERIC_WRITE, 0, nullptr, OPEN_EXISTING, 0, nullptr); if (h == INVALID_HANDLE_VALUE) return; uint64_t at = 0; uint8_t b[16]; DWORD n = 0; auto go = [&](uint64_t p) { LARGE_INTEGER l; l.QuadPart = (LONGLONG)p; return SetFilePointerEx(h, l, nullptr, FILE_BEGIN) != 0; };
    auto be = [](const uint8_t* p) { return (uint32_t)p[0] << 24 | p[1] << 16 | p[2] << 8 | p[3]; };
    while (go(at) && ReadFile(h, b, 16, &n, nullptr) && n == 16)
    {
        uint64_t z = be(b); if (z == 1) z = (uint64_t)be(b + 8) << 32 | be(b + 12); if (z < 8) break; if (memcmp(b + 4, "moov", 4)) { at += z; continue; }
        if (z > (1u << 30)) break; std::vector<uint8_t> m((size_t)z); if (!go(at) || !ReadFile(h, m.data(), (DWORD)z, &n, nullptr) || n != z) break;
        for (size_t i = 0; i + 20 <= m.size(); i++) if (!memcmp(&m[i], "stsd", 4) && !memcmp(&m[i + 16], "hev1", 4)) { if (go(at + i + 16)) WriteFile(h, "hvc1", 4, &n, nullptr); break; } break;
    }
    CloseHandle(h);
}
int losslessCut(const J& job, ProgressFn cb, void* user)
{
    auto& segs = job["segs"].a; if (segs.empty()) { setErr("구간이 없음"); return -1; } bool smart = job.str("mode", "key") == "smart"; std::string out = job.str("out"), part = outPart(out), cont = job.str("container", "mp4"); std::map<std::string, std::unique_ptr<Src>> S; const tick eps = TPS / 1000;
    for (auto& g : segs) { auto& u = S[g.str("src")]; if (!u) { u = std::make_unique<Src>(); if (!openSrc(*u, g.str("src"))) return -1; } }
    Src& s0 = *S[segs[0].str("src")]; bool diff = false; size_t na = s0.a.size(); int vd = 0;
    for (auto& kv : S)   // 이어 붙일 수 있는지
    {
        Src& s = *kv.second; const char* why = nullptr; if ((s.v < 0) != (s0.v < 0)) why = "영상 유무"; else if (s.v >= 0) { auto *x = s.f->streams[s.v]->codecpar, *y = s0.f->streams[s0.v]->codecpar; vd = std::max(vd, x->video_delay); if (x->codec_id != y->codec_id) why = "영상 코덱"; else if (x->width != y->width || x->height != y->height) why = "해상도"; else if (x->format != y->format) why = "색 형식"; else if (x->extradata_size != y->extradata_size || (x->extradata_size && memcmp(x->extradata, y->extradata, x->extradata_size))) { diff = true; if (!s.bsf) why = "인코딩 설정"; } }
        na = std::min(na, s.a.size()); for (size_t i = 0; !why && i < std::min(s.a.size(), s0.a.size()); i++) { auto *x = s.f->streams[s.a[i]]->codecpar, *y = s0.f->streams[s0.a[i]]->codecpar; if (x->codec_id != y->codec_id || x->sample_rate != y->sample_rate || x->ch_layout.nb_channels != y->ch_layout.nb_channels) why = "소리 형식"; } if (!why && (s.a.empty() != s0.a.empty())) why = "소리 유무";
        if (why) { setErr("INCOMPAT:%s", why); return -2; }
    }
    if (job.b("noAudio")) na = 0; bool hevc = s0.v >= 0 && s0.f->streams[s0.v]->codecpar->codec_id == AV_CODEC_ID_HEVC; if (s0.v < 0 || !s0.bsf) smart = false; bool annexb = s0.bsf && (smart || diff); Out o; std::string note; int64_t encoded = 0, copied = 0; bool cancel = false; tick total = 0, doneT = 0, outT = 0; for (auto& g : segs) total += g.tk("out") - g.tk("in"); std::vector<std::pair<tick, tick>> real;
    const char* fm = cont == "mkv" ? "matroska" : cont == "mov" ? "mov" : cont == "ts" ? "mpegts" : cont == "webm" ? "webm" : cont == "m4a" ? "ipod" : cont == "mp3" ? "mp3" : cont == "wav" ? "wav" : cont == "flac" ? "flac" : cont == "ogg" || cont == "opus" ? "ogg" : cont == "avi" ? "avi" : "mp4"; if (avformat_alloc_output_context2(&o.o, nullptr, fm, part.c_str()) < 0) { setErr("형식"); return -1; }
    auto add = [&](AVStream* in, const AVCodecParameters* par) { AVStream* st = avformat_new_stream(o.o, nullptr); avcodec_parameters_copy(st->codecpar, par); unsigned tag = st->codecpar->codec_tag; if (av_codec_get_id(o.o->oformat->codec_tag, tag) != par->codec_id) { st->codecpar->codec_tag = 0; if (par->codec_id == AV_CODEC_ID_HEVC && (cont == "mp4" || cont == "mov")) st->codecpar->codec_tag = MKTAG('h', 'v', 'c', '1'); } st->time_base = in->time_base; st->avg_frame_rate = in->avg_frame_rate; st->sample_aspect_ratio = in->sample_aspect_ratio; av_dict_copy(&st->metadata, in->metadata, 0); st->disposition = in->disposition; return st; };
    if (s0.v >= 0) { auto* st = s0.f->streams[s0.v]; o.v = add(st, annexb ? s0.bsf->par_out : st->codecpar); if (st->time_base.den < 1000 || cont == "mp4" || cont == "mov") o.v->time_base = {1, std::max(st->time_base.den, 90000)}; } for (size_t i = 0; i < na; i++) { auto* st = s0.f->streams[s0.a[i]]; o.a.push_back(add(st, st->codecpar)); o.aEnd.push_back(INT64_MIN); }
    // hvc1 · avc1 은 매개변수 집합을 머리말에만 두는 꼴이다. 다시 인코딩한 앞뒤의 것도 다른 번호로 머리말에 함께 넣는다.
    // 그럴 수 없으면(규격이 다른 파일을 이을 때 등) 안에 넣고 hev1 로 쓰고, 다시 인코딩한 곳이 없었으면 끝난 뒤 hvc1 로 되돌린다
    Edge edge; bool mp4 = !strcmp(fm, "mp4") || !strcmp(fm, "mov"); if (smart && mp4 && !diff && o.v && annexb && o.v->codecpar->codec_tag != MKTAG('h', 'e', 'v', '1')) { edge = makeEdge(s0); if (edge.on) { auto* cp = o.v->codecpar; Bytes x(cp->extradata, cp->extradata + cp->extradata_size); x.insert(x.end(), edge.ps.begin(), edge.ps.end()); av_freep(&cp->extradata); cp->extradata = (uint8_t*)av_mallocz(x.size() + AV_INPUT_BUFFER_PADDING_SIZE); memcpy(cp->extradata, x.data(), x.size()); cp->extradata_size = (int)x.size(); } }
    bool wasHvc1 = !edge.on && o.v && hevc && annexb && o.v->codecpar->codec_tag == MKTAG('h', 'v', 'c', '1'); if (wasHvc1) o.v->codecpar->codec_tag = MKTAG('h', 'e', 'v', '1');
    av_dict_copy(&o.o->metadata, s0.f->metadata, 0); av_dict_set(&o.o->metadata, "encoder", nullptr, 0); o.delay = vd * s0.fdur; int r = avio_open(&o.o->pb, part.c_str(), AVIO_FLAG_WRITE); if (r < 0) { setErr("파일을 만들 수 없음: %s", averr(r).c_str()); return -1; } AVDictionary* mo = nullptr; if (!strcmp(fm, "mp4") || !strcmp(fm, "mov")) av_dict_set(&mo, "movflags", "+faststart", 0); r = avformat_write_header(o.o, &mo); av_dict_free(&mo); if (r < 0) { setErr("INCOMPAT:%s", averr(r).c_str()); avio_closep(&o.o->pb); DeleteFileW(wide(part).c_str()); return -2; }
    AVPacket* p = av_packet_alloc(); bool fail = false; std::string err;
    for (size_t gi = 0; gi < segs.size() && !fail && !cancel; gi++)
    {
        std::string path = segs[gi].str("src"); Src& s = *S[path]; tick in = segs[gi].tk("in"), end = segs[gi].tk("out"); if (end <= in) continue; tick copyFrom = in, segIn = in, segOut = end; bool allEnc = false;
        auto seekTo = [&](tick t) { int si = s.v >= 0 ? s.v : s.a[0]; int64_t ts = av_rescale_q(std::max<tick>(0, t) + s.s0, TB_TICK, s.f->streams[si]->time_base); if (s.v >= 0 ? !seekKey(s.f, si, ts) : av_seek_frame(s.f, si, ts, AVSEEK_FLAG_BACKWARD) < 0) avformat_seek_file(s.f, -1, INT64_MIN, 0, INT64_MAX, 0); if (s.bsf) av_bsf_flush(s.bsf); };
        auto annex = [&](AVPacket* k) { if (!annexb) return true; if (av_bsf_send_packet(s.bsf, k) < 0) return false; return av_bsf_receive_packet(s.bsf, k) >= 0; };
        if (s.v >= 0)
        {
            // 시작 키프레임 찾기
            tick k0 = INT64_MIN, k1 = INT64_MIN; seekTo(in); int guard = 0; while (av_read_frame(s.f, p) >= 0) { if (p->stream_index == s.v && p->flags & AV_PKT_FLAG_KEY && p->pts != AV_NOPTS_VALUE) { tick t = s.T(p->pts, s.v); bool ok = true; if (smart) { ok = annex(p); int n = nalType(p->data, p->size, hevc); ok = ok && (hevc ? n >= 16 && n <= 21 : n == 5); } if (t <= in + eps) { if (ok) k0 = t; } else if (ok) { k1 = t; av_packet_unref(p); break; } if (!ok && ++guard > 40) { av_packet_unref(p); break; } } bool past = p->stream_index == s.v && p->pts != AV_NOPTS_VALUE && s.T(p->pts, s.v) > end + 2 * TPS; bool stopKey = !smart && !seekGuess(s.f) && k0 != INT64_MIN && p->stream_index == s.v && !(p->flags & AV_PKT_FLAG_KEY); av_packet_unref(p); if (past || stopKey) break; }
            if (!smart) { if (k0 == INT64_MIN) k0 = k1 == INT64_MIN ? 0 : k1; copyFrom = segIn = k0; }
            else if (k0 != INT64_MIN && in - k0 <= eps) copyFrom = segIn = k0; else if (k1 == INT64_MIN || k1 >= end - eps) allEnc = true; else copyFrom = k1;
        }
        std::vector<std::vector<uint8_t>> dummy; tick base = outT;   // 이 구간의 출력 시작
        if (smart && (allEnc || copyFrom > in + eps)) { int n = reencode(path, s, in, allEnc ? end : copyFrom, base, o, edge, err); if (n < 0) { fail = true; break; } encoded += n; }
        // 패킷 옮기기: '앞부분만으로 닫힌' 묶음이 끝을 덮을 때까지
        std::deque<AVPacket*> look; tick maxP = INT64_MIN, closed = copyFrom; bool vdone = s.v < 0 || allEnc, first = true, eof = false; std::vector<bool> adone(na, false); std::vector<AVPacket*> grp;
        auto flushGrp = [&] { for (auto* k : grp) { if (first && annexb) { first = false; bool ps = !s.ps.empty() && !hasPs(k->data, k->size, hevc); if (hevc && (base > 0 || copyFrom > in + eps)) { av_packet_make_writable(k); cra2bla(k->data, k->size); }
                if (ps) { size_t pn = s.ps.size(); AVPacket* n = av_packet_alloc(); av_new_packet(n, (int)(k->size + pn)); memcpy(n->data, s.ps.data(), pn); memcpy(n->data + pn, k->data, k->size); av_packet_copy_props(n, k); av_packet_free(&k); k = n; } } copied++; if (!o.video(k)) { fail = true; err = o.err; } } grp.clear(); };
        auto consume = [&](bool fin) { while (!vdone && !look.empty() && (look.size() > 32 || fin)) { AVPacket* k = look.front(); look.pop_front(); tick t = k->pts; grp.push_back(k); maxP = std::max(maxP, t); tick mn = INT64_MAX; for (auto* q : look) mn = std::min(mn, q->pts); if (mn > maxP) { tick e2 = mn == INT64_MAX ? maxP + s.fdur : mn; /* 여기까지 닫힘 */ if (smart && e2 > end + eps) { for (auto*& q : grp) av_packet_free(&q); grp.clear(); vdone = true; break; } for (auto* q : grp) { q->pts = base + (q->pts - segIn); q->dts = AV_NOPTS_VALUE; } flushGrp(); closed = e2; if (e2 >= end - eps) vdone = true; } } if (vdone) { for (auto* q : look) av_packet_free(&q); look.clear(); } };
        // 소리는 영상이 실제로 끝나는 자리까지. key 모드는 끝이 몇 프레임 늘 수 있어 그만큼 여유를 두고 모은 뒤 거른다
        std::vector<std::deque<AVPacket*>> aq(na); auto audioOut = [&](tick lim) { for (size_t i = 0; i < na; i++) while (!aq[i].empty()) { AVPacket* k = aq[i].front(); tick t = k->pts, d = k->duration; if (t + d / 2 >= lim) break; aq[i].pop_front(); tick at = base + (t - segIn); if (at < 0) at = 0; tick& le = o.aEnd[i]; if (le != INT64_MIN) { if (at < le - d / 2) { av_packet_free(&k); continue; } if (at < le || at - le < d * 3 / 5) at = le; } le = at + d; k->pts = k->dts = at; k->stream_index = o.a[i]->index; av_packet_rescale_ts(k, TB_TICK, o.a[i]->time_base); int q = av_interleaved_write_frame(o.o, k); av_packet_free(&k); if (q < 0) { fail = true; err = averr(q); } } };
        seekTo(s.v >= 0 ? (allEnc ? in : std::min(copyFrom, segIn)) : in); tick aLimit = smart || s.v < 0 ? end : end + TPS; tick lastSeen = 0; int64_t cnt = 0;
        while (!fail && !cancel)
        {
            bool all = vdone; for (size_t i = 0; i < na; i++) all = all && adone[i]; if (all) break; if (av_read_frame(s.f, p) < 0) { eof = true; break; } int si = p->stream_index; if (p->pts == AV_NOPTS_VALUE) p->pts = p->dts; if (p->pts == AV_NOPTS_VALUE) { av_packet_unref(p); continue; }
            if (si == s.v) { if (!vdone) { tick t = s.T(p->pts, si); if (t < copyFrom - eps) { av_packet_unref(p); continue; } if (!annex(p)) { av_packet_unref(p); continue; } AVPacket* k = av_packet_clone(p); k->pts = t; k->duration = p->duration > 0 ? av_rescale_q(p->duration, s.f->streams[si]->time_base, TB_TICK) : s.fdur; look.push_back(k); consume(false); lastSeen = t; } }
            else for (size_t i = 0; i < na; i++) if (s.a[i] == si && !adone[i]) { tick t = s.T(p->pts, si), d = p->duration > 0 ? av_rescale_q(p->duration, s.f->streams[si]->time_base, TB_TICK) : TPS / 50; if (t + d / 2 < segIn) break; if (t >= aLimit) { adone[i] = true; break; } AVPacket* k = av_packet_clone(p); k->pts = t; k->duration = d; aq[i].push_back(k); if (s.v < 0) lastSeen = t; }
            av_packet_unref(p); audioOut(s.v < 0 ? end : vdone ? (smart ? end : closed) : std::min(closed, end)); if (++cnt % 256 == 0 && cb && cb((sec(doneT) + std::max(0.0, sec(lastSeen - in))) / std::max(0.001, sec(total)), "copy", user)) cancel = true;
        }
        if (eof || (vdone == false)) consume(true); for (auto* q : look) av_packet_free(&q); for (auto*& q : grp) av_packet_free(&q);
        if (s.v >= 0 && !smart) segOut = closed; if (smart && !allEnc && closed < end - eps && !fail && !cancel) { int n = reencode(path, s, closed, end, base + (closed - segIn), o, edge, err); if (n < 0) fail = true; else encoded += n; }
        if (!fail) audioOut(segOut); for (auto& q : aq) for (auto* k : q) av_packet_free(&k); outT = base + (segOut - segIn); real.push_back({segIn, segOut}); doneT += end - in; if (cb && cb(sec(doneT) / std::max(0.001, sec(total)), "copy", user)) cancel = true;
    }
    av_packet_free(&p); if (!fail && !cancel && !o.flush()) { fail = true; err = o.err; } if (!fail && !cancel && (r = av_write_trailer(o.o)) < 0) { fail = true; err = averr(r); } avio_closep(&o.o->pb); if (wasHvc1 && !diff && !encoded && !fail && !cancel) retag(part);
    if (!fail && !cancel && s0.v >= 0 && copied + encoded == 0) { fail = true; err = "영상 프레임을 하나도 읽지 못함"; }
    if (fail || cancel) { DeleteFileW(wide(part).c_str()); if (fail) setErr("무손실 내보내기: %s", err.c_str()); return cancel ? 1 : -1; }
    gInfo = "{\"mode\":\"" + std::string(smart ? "smart" : "key") + "\",\"copied\":" + std::to_string(copied) + ",\"encoded\":" + std::to_string(encoded) + ",\"dur\":" + std::to_string(outT) + ",\"segs\":["; for (size_t i = 0; i < real.size(); i++) gInfo += (i ? ",[" : "[") + std::to_string(real[i].first) + "," + std::to_string(real[i].second) + "]"; gInfo += "]}"; return outDone(part, out) ? 0 : -1;
}
