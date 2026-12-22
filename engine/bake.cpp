// 원본의 한 구간을 FFmpeg 필터에 통과시켜 새 파일로 굽는다 (흔들림 보정 · 프레임 보간 · 노이즈 제거 · GIF) + 장면이 바뀌는 곳 찾기
#include "en.h"
extern "C" {
#include <libavfilter/avfilter.h>
#include <libavfilter/buffersink.h>
#include <libavfilter/buffersrc.h>
}
namespace {
struct Dec   // 소프트웨어 디코더 (필터는 시스템 메모리의 화면을 쓴다)
{
    AVFormatContext* f = nullptr; AVCodecContext* d = nullptr; int si = -1; tick s0 = 0; AVPacket* p = av_packet_alloc(); bool drain = false;
    ~Dec() { avcodec_free_context(&d); if (f) avformat_close_input(&f); av_packet_free(&p); }
    bool open(const std::string& path, bool fast)
    {
        int r = avformat_open_input(&f, path.c_str(), nullptr, nullptr); if (r < 0) { setErr("열 수 없음: %s", averr(r).c_str()); return false; } avformat_find_stream_info(f, nullptr); for (unsigned i = 0; i < f->nb_streams; i++) { auto* s = f->streams[i]; if (si < 0 && s->codecpar->codec_type == AVMEDIA_TYPE_VIDEO && !(s->disposition & AV_DISPOSITION_ATTACHED_PIC)) si = i; else s->discard = AVDISCARD_ALL; } if (si < 0) { setErr("영상 없음"); return false; }
        auto* c = f->streams[si]->codecpar; const AVCodec* k = c->codec_id == AV_CODEC_ID_AV1 ? avcodec_find_decoder_by_name("libdav1d") : avcodec_find_decoder(c->codec_id); if (!k) k = avcodec_find_decoder(c->codec_id); if (!k) { setErr("디코더 없음"); return false; } d = avcodec_alloc_context3(k); avcodec_parameters_to_context(d, c); d->pkt_timebase = f->streams[si]->time_base; d->thread_count = std::max(2, std::min(8, (int)std::thread::hardware_concurrency() - 2)); if (fast) d->skip_loop_filter = AVDISCARD_ALL; if (avcodec_open2(d, k, nullptr) < 0) { setErr("디코더를 열 수 없음"); return false; } s0 = f->start_time == AV_NOPTS_VALUE ? 0 : av_rescale(f->start_time, TPS, AV_TIME_BASE); return true;
    }
    void seek(tick t) { auto* s = f->streams[si]; if (t > 0) av_seek_frame(f, si, av_rescale_q(t + s0, TB_TICK, s->time_base), AVSEEK_FLAG_BACKWARD); avcodec_flush_buffers(d); drain = false; }
    bool next(AVFrame* o, tick& t) { for (;;) { int r = avcodec_receive_frame(d, o); if (r >= 0) { t = av_rescale_q(o->best_effort_timestamp, f->streams[si]->time_base, TB_TICK) - s0; return true; } if (r != AVERROR(EAGAIN)) return false; r = av_read_frame(f, p); if (r < 0) { if (drain) return false; drain = true; avcodec_send_packet(d, nullptr); continue; } if (p->stream_index == si) avcodec_send_packet(d, p); av_packet_unref(p); } }
};
struct Graph
{
    AVFilterGraph* g = nullptr; AVFilterContext *src = nullptr, *sink = nullptr; ~Graph() { avfilter_graph_free(&g); }
    bool open(const AVFrame* f, AVRational tb, AVRational fr, const std::string& chain)
    {
        g = avfilter_graph_alloc(); g->nb_threads = std::max(2, (int)std::thread::hardware_concurrency() - 2); char a[400]; snprintf(a, sizeof a, "video_size=%dx%d:pix_fmt=%d:time_base=%d/%d:pixel_aspect=%d/%d:frame_rate=%d/%d:colorspace=%d:range=%d", f->width, f->height, f->format, tb.num, tb.den, std::max(1, f->sample_aspect_ratio.num), std::max(1, f->sample_aspect_ratio.den), fr.num, fr.den, f->colorspace, f->color_range);
        int r = avfilter_graph_create_filter(&src, avfilter_get_by_name("buffer"), "in", a, nullptr, g); if (r >= 0) r = avfilter_graph_create_filter(&sink, avfilter_get_by_name("buffersink"), "out", nullptr, nullptr, g); AVFilterInOut *in = avfilter_inout_alloc(), *out = avfilter_inout_alloc();
        if (r >= 0) { out->name = av_strdup("in"); out->filter_ctx = src; out->pad_idx = 0; out->next = nullptr; in->name = av_strdup("out"); in->filter_ctx = sink; in->pad_idx = 0; in->next = nullptr; r = avfilter_graph_parse_ptr(g, chain.c_str(), &in, &out, nullptr); } if (r >= 0) r = avfilter_graph_config(g, nullptr); avfilter_inout_free(&in); avfilter_inout_free(&out); if (r < 0) { setErr("필터 '%s': %s", chain.c_str(), averr(r).c_str()); return false; } return true;
    }
};
const char* transposeOf(int rot) { return rot == 90 ? "transpose=1," : rot == 180 ? "hflip,vflip," : rot == 270 ? "transpose=2," : ""; }
}
int bakeFile(const J& job, ProgressFn cb, void* user)
{
    std::string src = job.str("src"), out = job.str("out"), part = outPart(out), vf = job.str("vf"), detect = job.str("detect"), codec = job.str("codec", "h264"), cont = job.str("container", "mp4"); tick T0 = job.tk("in"), T1 = job.tk("out_", INT64_MAX); int rot = 0; bool gif = codec == "gif" || codec == "apng"; int ret = -1;
    auto run = [&](int pass, const std::string& enc) -> int   // pass 0: 살펴보기(결과 버림), 1: 굽기
    {
        Dec in; if (!in.open(src, pass == 0)) return -1; auto* st = in.f->streams[in.si]; for (int i = 0; i < st->codecpar->nb_coded_side_data; i++) if (st->codecpar->coded_side_data[i].type == AV_PKT_DATA_DISPLAYMATRIX) { double a = -av_display_rotation_get((int32_t*)st->codecpar->coded_side_data[i].data); if (!std::isnan(a)) rot = ((int)std::lround(a / 90) * 90 % 360 + 360) % 360; }
        AVRational fr = av_guess_frame_rate(in.f, st, nullptr); if (fr.num <= 0) fr = {30, 1}; tick end = std::min<tick>(T1, in.f->duration > 0 ? av_rescale(in.f->duration, TPS, AV_TIME_BASE) : T1), total = std::max<tick>(1, end - T0); in.seek(T0); AVFrame *a = av_frame_alloc(), *b = av_frame_alloc(); Graph g; AVFormatContext* o = nullptr; AVCodecContext* e = nullptr; AVStream *vs = nullptr, *as = nullptr; AVPacket* pk = av_packet_alloc(); int rr = 0; int64_t n = 0, wrote = 0; bool cancel = false; AVRational ofr = fr, otb{1, 90000}; int64_t lastPts = -1;
        AVFormatContext* af = nullptr; int ai = -1; tick as0 = 0; bool wantAudio = pass == 1 && !gif && job.b("audio", true);
        auto openOut = [&](AVFrame* f) -> bool
        {
            ofr = av_buffersink_get_frame_rate(g.sink); if (ofr.num <= 0) ofr = fr; const char* mux = gif ? (codec == "gif" ? "gif" : "apng") : cont == "mkv" ? "matroska" : "mp4"; if (avformat_alloc_output_context2(&o, nullptr, mux, part.c_str()) < 0) return false;
            if (gif) { e = avcodec_alloc_context3(avcodec_find_encoder(codec == "gif" ? AV_CODEC_ID_GIF : AV_CODEC_ID_APNG)); e->width = f->width; e->height = f->height; e->pix_fmt = (AVPixelFormat)f->format; otb = codec == "gif" ? AVRational{1, 100} : av_inv_q(ofr); e->time_base = otb; e->framerate = ofr; if (avcodec_open2(e, e->codec, nullptr) < 0) { setErr("GIF 인코더"); return false; } }
            else { J q; q.t = J::OBJ; auto num = [&](const char* k, double v) { J x; x.t = J::NUM; x.d = v; q.o.push_back({k, x}); }; num("q", job.num("q", 14)); num("speed", 1); num("gop", std::max(1.0, std::round(av_q2d(ofr) / 2))); otb = av_inv_q(ofr); e = openVideoEnc(enc, f->width, f->height, ofr, otb, q, false, true, nullptr, false); if (!e) return false; e->sample_aspect_ratio = {1, 1}; }
            vs = avformat_new_stream(o, nullptr); vs->time_base = e->time_base; vs->avg_frame_rate = ofr; avcodec_parameters_from_context(vs->codecpar, e);
            if (wantAudio && avformat_open_input(&af, src.c_str(), nullptr, nullptr) >= 0) { avformat_find_stream_info(af, nullptr); ai = av_find_best_stream(af, AVMEDIA_TYPE_AUDIO, -1, -1, nullptr, 0); if (ai >= 0) { as = avformat_new_stream(o, nullptr); avcodec_parameters_copy(as->codecpar, af->streams[ai]->codecpar); as->codecpar->codec_tag = 0; as->time_base = af->streams[ai]->time_base; for (unsigned i = 0; i < af->nb_streams; i++) if ((int)i != ai) af->streams[i]->discard = AVDISCARD_ALL; as0 = af->start_time == AV_NOPTS_VALUE ? 0 : av_rescale(af->start_time, TPS, AV_TIME_BASE); if (T0 > 0) av_seek_frame(af, ai, av_rescale_q(T0 + as0, TB_TICK, af->streams[ai]->time_base), AVSEEK_FLAG_BACKWARD); } }
            if (avio_open(&o->pb, part.c_str(), AVIO_FLAG_WRITE) < 0) { setErr("파일을 만들 수 없음"); return false; } AVDictionary* mo = nullptr; if (codec == "gif") av_dict_set(&mo, "loop", "0", 0); if (codec == "apng") av_dict_set(&mo, "plays", "0", 0); int q = avformat_write_header(o, &mo); av_dict_free(&mo); if (q < 0) { setErr("머리말: %s", averr(q).c_str()); return false; } return true;
        };
        // 소리는 다시 압축하지 않고 옮긴다. until 까지
        bool aend = false; auto copyAudio = [&](tick until) { while (as && !aend) { int q = av_read_frame(af, pk); if (q < 0) { aend = true; break; } if (pk->stream_index != ai || pk->pts == AV_NOPTS_VALUE) { av_packet_unref(pk); continue; } tick t = av_rescale_q(pk->pts, af->streams[ai]->time_base, TB_TICK) - as0; if (t >= end) { av_packet_unref(pk); aend = true; break; } if (t + av_rescale_q(pk->duration, af->streams[ai]->time_base, TB_TICK) <= T0) { av_packet_unref(pk); continue; } int64_t sh = av_rescale_q(T0 + as0, TB_TICK, af->streams[ai]->time_base); pk->pts -= sh; pk->dts = pk->dts == AV_NOPTS_VALUE ? pk->pts : pk->dts - sh; pk->pos = -1; pk->stream_index = as->index; av_packet_rescale_ts(pk, af->streams[ai]->time_base, as->time_base); av_interleaved_write_frame(o, pk); if (t > until) break; } };
        auto put = [&](AVFrame* f) -> int { int q = avcodec_send_frame(e, f); if (q < 0 && q != AVERROR_EOF) return q; while ((q = avcodec_receive_packet(e, pk)) >= 0) { pk->stream_index = vs->index; if (pk->duration <= 0) pk->duration = av_rescale_q(1, av_inv_q(ofr), e->time_base); av_packet_rescale_ts(pk, e->time_base, vs->time_base); if ((q = av_interleaved_write_frame(o, pk)) < 0) return q; } return q == AVERROR(EAGAIN) || q == AVERROR_EOF ? 0 : q; };
        auto take = [&]() -> int { for (;;) { int q = av_buffersink_get_frame(g.sink, b); if (q == AVERROR(EAGAIN) || q == AVERROR_EOF) return 0; if (q < 0) return q; if (pass == 0) { av_frame_unref(b); continue; } if (!o && !openOut(b)) return -1; tick t = av_rescale_q(b->pts, av_buffersink_get_time_base(g.sink), TB_TICK); int64_t p = av_rescale_q(t, TB_TICK, otb); if (p <= lastPts) { if (!gif) { av_frame_unref(b); continue; } p = lastPts + 1; } lastPts = p; b->pts = p; b->pict_type = AV_PICTURE_TYPE_NONE; b->duration = 0; q = put(b); av_frame_unref(b); if (q < 0) { setErr("%s", averr(q).c_str()); return q; } wrote++; copyAudio(t); } };
        tick t; while (rr >= 0 && in.next(a, t))
        {
            if (t < T0 - TPS / 1000) { av_frame_unref(a); continue; } if (t >= end) { av_frame_unref(a); break; } a->pts = av_rescale_q(t - T0, TB_TICK, {1, 90000}); if (a->colorspace == AVCOL_SPC_UNSPECIFIED) a->colorspace = a->height >= 720 ? AVCOL_SPC_BT709 : AVCOL_SPC_SMPTE170M;
            if (!g.g) { std::string ch = std::string(transposeOf(rot)) + (pass == 0 ? detect : vf); ch += (ch.empty() ? "" : ","); ch += gif ? "null" : pass == 0 ? "null" : "scale=trunc(iw/2)*2:trunc(ih/2)*2:out_color_matrix=bt709:out_range=tv,format=" + std::string(enc.compare(0, 3, "lib") == 0 ? "yuv420p" : "nv12"); if (!g.open(a, {1, 90000}, fr, ch)) { rr = -1; break; } }
            rr = av_buffersrc_add_frame(g.src, a); av_frame_unref(a); if (rr < 0) { setErr("필터: %s", averr(rr).c_str()); break; } rr = take(); if (++n % 8 == 0 && cb && cb(std::min(1.0, (double)(t - T0) / total) * (detect.empty() ? 1 : 0.5) + (pass == 1 && !detect.empty() ? 0.5 : 0), enc.c_str(), user)) { cancel = true; break; }
        }
        if (rr >= 0 && !cancel && g.g) { av_buffersrc_add_frame(g.src, nullptr); rr = take(); } if (pass == 1 && rr >= 0 && !cancel) { if (!o) { setErr("구간에 화면이 없음"); rr = -1; } else { rr = put(nullptr); copyAudio(INT64_MAX); if (rr >= 0) rr = av_write_trailer(o); } }
        av_frame_free(&a); av_frame_free(&b); av_packet_free(&pk); avcodec_free_context(&e); if (af) avformat_close_input(&af); if (o) { avio_closep(&o->pb); avformat_free_context(o); } if (pass == 1 && rr >= 0 && !cancel) gInfo = "{\"encoder\":" + jesc(enc) + ",\"frames\":" + std::to_string(wrote) + "}"; return cancel ? 1 : rr < 0 ? -1 : 0;
    };
    if (!detect.empty()) { ret = run(0, "살펴보기"); if (ret) return ret; }
    if (gif) ret = run(1, codec); else { auto gpu = Gpu::create(gOpts.adapter, false); for (auto& n : encoderOrder("h264", job.str("encoder", "auto"), gpu ? gpu->vendor : 0)) { ret = run(1, n); if (ret >= 0) break; logf("굽기 %s 실패 → 다음 (%s)", n.c_str(), lastErr().c_str()); } }
    if (ret != 0) { DeleteFileW(wide(part).c_str()); return ret; } return outDone(part, out) ? 0 : -1;
}
/// 문제가 있을 만한 구간들: black 검은 화면 · freeze 멈춘 화면 · blur 흐린 화면 · flash 빠른 번쩍임(1초에 세 번 넘게)
static int findSpots(const J& job, const std::string& kind, ProgressFn cb, void* user)
{
    Dec in; if (!in.open(job.str("src"), kind != "blur")) return -1; tick T0 = job.tk("in"), T1 = job.tk("out_", INT64_MAX); in.seek(T0); AVFrame* f = av_frame_alloc(); const int W = 64, H = 36; std::vector<float> cur(W * H), prev; struct S { tick t; float v; }; std::vector<S> v; tick t, end = std::min<tick>(T1, in.f->duration > 0 ? av_rescale(in.f->duration, TPS, AV_TIME_BASE) : T1), last = T0; int64_t n = 0; bool cancel = false;
    while (in.next(f, t))
    {
        if (t < T0) { av_frame_unref(f); continue; } if (t >= T1) break; auto* d = av_pix_fmt_desc_get((AVPixelFormat)f->format); int sh = d->comp[0].depth - 8, st = d->comp[0].step, bw = f->width / W, bh = f->height / H; auto px = [&](int x, int y) { const uint8_t* p = f->data[0] + (size_t)y * f->linesize[0] + (size_t)x * st; return sh > 0 ? (float)(*(const uint16_t*)p >> sh) + (float)(*(const uint16_t*)p & ((1 << sh) - 1)) / (1 << sh) : (float)*p; }; float val = 0;
        if (kind == "blur") { std::vector<float> g; g.reserve(W * H * 4); double s1 = 0, s2 = 0; int o = std::max(1, f->height / 720); for (int y = 1; y < H * 2 - 1; y++) for (int x = 1; x < W * 2 - 1; x++) { int X = x * bw / 2, Y = y * bh / 2; if (X < o || Y < o || X + o >= f->width || Y + o >= f->height) continue; { double c = px(X, Y); s1 += c; s2 += c * c; } g.push_back(std::fabs(4 * px(X, Y) - px(X - o, Y) - px(X + o, Y) - px(X, Y - o) - px(X, Y + o))); } size_t k = g.size() * 95 / 100; std::nth_element(g.begin(), g.begin() + k, g.end()); val = g[k]; double mn = s1 / std::max<size_t>(1, g.size()); if (s2 / std::max<size_t>(1, g.size()) - mn * mn < 36) val = 1e6f; }   // 단색에 가까운 화면은 흐린지 알 수 없다
        else { float mx = 0, sum = 0; for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { float a = 0; for (int j = 0; j < 3; j++) for (int i = 0; i < 3; i++) a += px(x * bw + (i * 2 + 1) * bw / 6, y * bh + (j * 2 + 1) * bh / 6); a /= 9; cur[y * W + x] = a; sum += a; mx = std::max(mx, a); } sum /= W * H; if (kind == "black") val = mx; else if (kind == "flash") val = sum; else { val = 99; if (!prev.empty()) { val = 0; for (int i = 0; i < W * H; i++) val = std::max(val, std::fabs(cur[i] - prev[i])); } prev = cur; } }
        av_frame_unref(f); v.push_back({t, val}); last = t; if (++n % 30 == 0 && cb && cb(std::min(1.0, (double)(t - T0) / std::max<tick>(1, end - T0)), "", user)) { cancel = true; break; }
    }
    av_frame_free(&f); if (cancel) return 1; std::vector<std::pair<tick, tick>> r; tick fd = v.size() > 1 ? (v.back().t - v.front().t) / (tick)(v.size() - 1) : TPS / 30;
    if (kind == "flash") { std::vector<tick> hits; float ext = v.empty() ? 0 : v[0].v; int dir = 0; for (auto& x : v) { if (dir > 0 && x.v > ext) ext = x.v; else if (dir < 0 && x.v < ext) ext = x.v; float df = x.v - ext; if ((dir >= 0 && df < -22) || (dir <= 0 && df > 22)) { hits.push_back(x.t); dir = df > 0 ? 1 : -1; ext = x.v; } } for (size_t i = 6; i < hits.size(); i++) if (hits[i] - hits[i - 6] <= TPS) { tick a = hits[i - 6], b = hits[i] + fd; if (!r.empty() && a <= r.back().second + TPS / 2) r.back().second = b; else r.push_back({a, b}); } }
    else { float lim = kind == "black" ? 34.f : kind == "freeze" ? 0.7f : 0; tick mn = kind == "black" ? TPS / 10 : kind == "freeze" ? TPS / 2 : TPS * 3 / 10; if (kind == "blur" && !v.empty()) { std::vector<float> q; for (auto& x : v) if (x.v < 1e5f) q.push_back(x.v); if (q.empty()) q.push_back(0); std::nth_element(q.begin(), q.begin() + q.size() * 3 / 4, q.end()); lim = q[q.size() * 3 / 4] * 0.4f; } for (size_t i = 0; i < v.size();) { if (v[i].v > lim) { i++; continue; } size_t j = i; while (j < v.size() && v[j].v <= lim) j++; tick a = v[i].t - (kind == "freeze" && i ? fd : 0), b = v[j - 1].t + fd; if (b - a >= mn) r.push_back({a, b}); i = j; } }
    std::string o = "["; for (auto& x : r) o += (o.size() > 1 ? "," : "") + std::string("[") + std::to_string(x.first) + "," + std::to_string(x.second) + "]"; gInfo = "{\"spots\":" + o + "],\"frames\":" + std::to_string(n) + "}"; return 0;
}
/// 소리를 그림으로: 타임라인의 소리를 FFmpeg 의 시각화 필터(showwaves · showfreqs · avectorscope …)에 넣어 영상으로 만든다
int visualFile(const J& job, ProgressFn cb, void* user)
{
    auto tl = Timeline::parse(job["timeline"]); if (!tl) return -1; tick T0 = job.tk("start"), T1 = job.tk("end", tl->dur); if (T1 <= T0) return -1; std::string out = job.str("out"), part = outPart(out), chain = job.str("chain"); int fn = (int)job.num("fn", 30), fd = (int)job.num("fd", 1); int64_t N = av_rescale(T1 - T0, SR, TPS), F = std::max<int64_t>(1, av_rescale_rnd(T1 - T0, fn, TPS * fd, AV_ROUND_NEAR_INF)); int ret = -1;
    for (auto& name : encoderOrder("h264", job.str("encoder", "auto"), 0))
    {
        AVFilterGraph* g = avfilter_graph_alloc(); AVFilterContext *src = nullptr, *sink = nullptr; int r = avfilter_graph_create_filter(&src, avfilter_get_by_name("abuffer"), "in", "sample_rate=48000:sample_fmt=flt:channel_layout=stereo:time_base=1/48000", nullptr, g); if (r >= 0) r = avfilter_graph_create_filter(&sink, avfilter_get_by_name("buffersink"), "out", nullptr, nullptr, g); AVFilterInOut *i1 = avfilter_inout_alloc(), *o1 = avfilter_inout_alloc();
        if (r >= 0) { o1->name = av_strdup("in"); o1->filter_ctx = src; o1->pad_idx = 0; o1->next = nullptr; i1->name = av_strdup("out"); i1->filter_ctx = sink; i1->pad_idx = 0; i1->next = nullptr; std::string c = chain + ",fps=" + std::to_string(fn) + "/" + std::to_string(fd) + ",scale=out_color_matrix=bt709:out_range=tv,format=" + (name.compare(0, 3, "lib") == 0 ? "yuv420p" : "nv12"); r = avfilter_graph_parse_ptr(g, c.c_str(), &i1, &o1, nullptr); } if (r >= 0) r = avfilter_graph_config(g, nullptr); avfilter_inout_free(&i1); avfilter_inout_free(&o1); if (r < 0) { setErr("필터 '%s': %s", chain.c_str(), averr(r).c_str()); avfilter_graph_free(&g); return -1; }
        AVFormatContext* o = nullptr; AVCodecContext* e = nullptr; AVStream* vs = nullptr; AVPacket* pk = av_packet_alloc(); AVFrame* v = av_frame_alloc(); int64_t wrote = 0; bool bad = false, cancel = false; Mixer mix; std::vector<float> b(1600 * 2);
        auto drainE = [&](AVFrame* x) { int q = avcodec_send_frame(e, x); if (q < 0 && q != AVERROR_EOF) return q; while ((q = avcodec_receive_packet(e, pk)) >= 0) { pk->stream_index = 0; if (pk->duration <= 0) pk->duration = 1; av_packet_rescale_ts(pk, e->time_base, vs->time_base); if ((q = av_interleaved_write_frame(o, pk)) < 0) return q; } return 0; };
        auto take = [&] { while (!bad && wrote < F && av_buffersink_get_frame(sink, v) >= 0) { if (!o) { J q; q.t = J::OBJ; J x; x.t = J::NUM; x.d = 16; q.o.push_back({"q", x}); e = openVideoEnc(name, v->width, v->height, {fn, fd}, {fd, fn}, q, false, true, nullptr, false); if (!e || avformat_alloc_output_context2(&o, nullptr, "mp4", part.c_str()) < 0 || !(vs = avformat_new_stream(o, nullptr))) { bad = true; break; } vs->time_base = e->time_base; vs->avg_frame_rate = {fn, fd}; avcodec_parameters_from_context(vs->codecpar, e); if (avio_open(&o->pb, part.c_str(), AVIO_FLAG_WRITE) < 0 || avformat_write_header(o, nullptr) < 0) { setErr("파일을 만들 수 없음"); bad = true; break; } } if (wrote < F) { v->pts = wrote++; v->pict_type = AV_PICTURE_TYPE_NONE; if (drainE(v) < 0) bad = true; } av_frame_unref(v); } };
        for (int64_t s = 0; s < N + SR / 2 && !bad && !cancel && wrote < F; s += 1600) { mix.render(*tl, T0 / TPSMP + s, 1600, b.data()); if (s >= N) std::fill(b.begin(), b.end(), 0.f); AVFrame* a = av_frame_alloc(); a->format = AV_SAMPLE_FMT_FLT; AVChannelLayout st = AV_CHANNEL_LAYOUT_STEREO; av_channel_layout_copy(&a->ch_layout, &st); a->sample_rate = SR; a->nb_samples = 1600; a->pts = s; av_frame_get_buffer(a, 0); memcpy(a->data[0], b.data(), 1600 * 8); if (av_buffersrc_add_frame(src, a) < 0) bad = true; av_frame_free(&a); take(); if (s % 48000 == 0 && cb && cb(std::min(1.0, (double)s / N), "", user)) cancel = true; }
        if (!bad && !cancel) { if (wrote < F) { av_buffersrc_add_frame(src, nullptr); take(); } if (!o) { setErr("그림이 나오지 않음"); bad = true; } else if (drainE(nullptr) < 0 || av_write_trailer(o) < 0) bad = true; }
        av_frame_free(&v); av_packet_free(&pk); avcodec_free_context(&e); if (o) { avio_closep(&o->pb); avformat_free_context(o); } avfilter_graph_free(&g); if (cancel) { ret = 1; break; } if (!bad) { ret = 0; gInfo = "{\"frames\":" + std::to_string(wrote) + "}"; break; }
    }
    if (ret != 0) { DeleteFileW(wide(part).c_str()); return ret; } return outDone(part, out) ? 0 : -1;
}
/// 장면이 바뀌는 시각들. 작은 흑백 그림의 차이가 갑자기 커지는 곳을 찾는다 (천천히 바뀌거나 번쩍이는 곳은 뺀다)
int findScenes(const J& job, ProgressFn cb, void* user)
{
    std::string kd = job.str("kind"); if (!kd.empty()) return findSpots(job, kd, cb, user); Dec in; if (!in.open(job.str("src"), true)) return -1; tick T0 = job.tk("in"), T1 = job.tk("out_", INT64_MAX); double thr = job.num("sens", 50); thr = 34 - thr * 0.26; in.seek(T0); AVFrame* f = av_frame_alloc(); const int W = 48, H = 27; std::vector<float> prev, cur(W * H), prev2; std::vector<double> hist; std::string r = "["; tick t, last = T0; int64_t n = 0; bool cancel = false; tick end = std::min<tick>(T1, in.f->duration > 0 ? av_rescale(in.f->duration, TPS, AV_TIME_BASE) : T1); int cnt = 0; double pd = 0; tick pt = 0;
    while (in.next(f, t))
    {
        if (t < T0) { av_frame_unref(f); continue; } if (t >= T1) break; auto* d = av_pix_fmt_desc_get((AVPixelFormat)f->format); int sh = d->comp[0].depth - 8, st = d->comp[0].step; int bw = f->width / W, bh = f->height / H;
        for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) { int s = 0; for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++) { const uint8_t* p = f->data[0] + (size_t)(y * bh + (j * 2 + 1) * bh / 8) * f->linesize[0] + (size_t)(x * bw + (i * 2 + 1) * bw / 8) * st; s += sh > 0 ? *(const uint16_t*)p >> sh : *p; } cur[y * W + x] = s / 16.f; } av_frame_unref(f);
        if (!prev.empty())
        {
            double df = 0; for (int i = 0; i < W * H; i++) df += std::fabs(cur[i] - prev[i]); df /= W * H; double base = 0; for (double v : hist) base += v; base = hist.empty() ? 0 : base / hist.size();
            if (pd > 0) { double back = 0; for (int i = 0; i < W * H; i++) back += std::fabs(cur[i] - prev2[i]); back /= W * H; if (back > pd * 0.45 && pt - last > TPS / 4) { r += (cnt++ ? "," : "") + std::to_string(pt); last = pt; } pd = 0; }   // 한 장만 번쩍인 것이면 두 장 뒤가 다시 비슷하다
            else if (df > thr && df > base * 3.2 + 2) { pd = df; pt = t; } hist.push_back(std::min(df, thr)); if (hist.size() > 12) hist.erase(hist.begin());
        }
        prev2 = prev; prev = cur; if (++n % 30 == 0 && cb && cb(std::min(1.0, (double)(t - T0) / std::max<tick>(1, end - T0)), "", user)) { cancel = true; break; }
    }
    av_frame_free(&f); if (cancel) return 1; gInfo = "{\"cuts\":" + r + "],\"frames\":" + std::to_string(n) + "}"; return 0;
}
