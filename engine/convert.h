// 변환: 합성한 그림을 크기 바꾸기(Lanczos) · 프레임 맞추기(섞기 · 움직임 보간) 필터에 통과시켜 인코더에 넘긴다 + 원본 소리를 다시 압축하지 않고 옮기기
#pragma once
#include "en.h"
#include <deque>
#include <future>
#include <atomic>
extern "C" {
#include <libavfilter/avfilter.h>
#include <libavfilter/buffersink.h>
#include <libavfilter/buffersrc.h>
}
/// 움직임 보간 필터는 코어 하나만 쓴다. 짧은 토막으로 나누어(앞뒤 몇 장을 겹쳐서) 함께 돌리고 차례대로 이어 받는다.
/// 토막 길이는 그림 크기로만 정해져, 코어가 몇 개든 결과가 같다
struct RateChain
{
    AVPixelFormat inF, outF; int iw, ih, ow, oh; AVRational fi, fo; std::string mode; bool lanczos; int64_t N; int C = 24, a = 0, b = 0, T = 1; int64_t m = 0;
    std::deque<AVFrame*> in; int64_t base = 0, got = 0, next = 0, k = 0; bool ended = false; std::string err;   // in[0] 은 원본 base 번째 장, next: 다음 토막이 시작하는 장, k: 다음에 내보낼 장
    struct Part { std::vector<AVFrame*> f; std::string err; }; std::deque<std::future<Part>> work; std::deque<AVFrame*> out; std::atomic<bool> stop{false};
    static AVRational per(AVRational f) { return {f.den, f.num}; } tick at(int64_t i, AVRational f) const { return av_rescale_q(i, per(f), TB_TICK); }
    void init()
    {
        bool deep = av_pix_fmt_desc_get(inF)->comp[0].depth > 8; double ib = iw * (double)ih * (deep ? 3 : 1.5), ob = ow * (double)oh * (av_pix_fmt_desc_get(outF)->comp[0].depth > 8 ? 3 : 1.5); if (mode == "motion") a = 4, b = 3; else if (mode == "blend") a = 2, b = 2; if (ib > 6e6 || mode.empty()) C = 8;
        double one = ib * (C + a + b) + ob * C * std::max(1.0, av_q2d(fo) / av_q2d(fi)); T = std::max(1, std::min({8, (int)std::thread::hardware_concurrency() - 2, (int)(5e8 / one)})); m = av_rescale_q_rnd(a + 1, per(fi), per(fo), AV_ROUND_UP);
    }
    ~RateChain() { stop = true; for (auto& w : work) { auto p = w.get(); for (auto* f : p.f) av_frame_free(&f); } for (auto* f : in) av_frame_free(&f); for (auto* f : out) av_frame_free(&f); }
    std::string chain() const
    {
        std::string s, r = std::to_string(fo.num) + "/" + std::to_string(fo.den), z = ow != iw || oh != ih ? "scale=" + std::to_string(ow) + ":" + std::to_string(oh) + ":flags=" + (lanczos ? "lanczos+accurate_rnd+full_chroma_int" : "bilinear") : ""; bool first = ow * (int64_t)oh < iw * (int64_t)ih; auto add = [&](const std::string& x) { if (!x.empty()) s += (s.empty() ? "" : ",") + x; };
        if (first) add(z); if (mode == "motion") add("format=yuv420p,minterpolate=fps=" + r + ":mi_mode=mci:mc_mode=aobmc:me_mode=bidir:vsbmc=1:scd=fdiff:scd_threshold=8"); else if (mode == "blend") add("framerate=fps=" + r + ":interp_start=0:interp_end=255:scene=8"); if (!first) add(z); add(std::string("format=") + av_get_pix_fmt_name(outF)); return s;
    }
    /// 토막 하나: src 는 원본 from 번째부터의 장들(앞뒤로 겹친 것까지), [k0, k1) 이 이 토막이 만들 장
    Part run(std::vector<AVFrame*> src, int64_t from, int64_t k0, int64_t k1)
    {
        Part p; p.f.assign((size_t)(k1 - k0), nullptr); AVFilterGraph* g = avfilter_graph_alloc(); g->nb_threads = 1; AVFilterContext *s = nullptr, *e = nullptr; char q[320]; snprintf(q, sizeof q, "video_size=%dx%d:pix_fmt=%d:time_base=1/%lld:pixel_aspect=1/1:frame_rate=%d/%d:colorspace=1:range=1", iw, ih, inF, (long long)TPS, fi.num, fi.den);
        int r = avfilter_graph_create_filter(&s, avfilter_get_by_name("buffer"), "in", q, nullptr, g); if (r >= 0) r = avfilter_graph_create_filter(&e, avfilter_get_by_name("buffersink"), "out", nullptr, nullptr, g); AVFilterInOut *i = avfilter_inout_alloc(), *o = avfilter_inout_alloc();
        if (r >= 0) { o->name = av_strdup("in"); o->filter_ctx = s; o->pad_idx = 0; o->next = nullptr; i->name = av_strdup("out"); i->filter_ctx = e; i->pad_idx = 0; i->next = nullptr; r = avfilter_graph_parse_ptr(g, chain().c_str(), &i, &o, nullptr); } if (r >= 0) r = avfilter_graph_config(g, nullptr); avfilter_inout_free(&i); avfilter_inout_free(&o); AVFrame* f = av_frame_alloc();
        auto take = [&] { while (r >= 0) { int z = av_buffersink_get_frame(e, f); if (z == AVERROR(EAGAIN) || z == AVERROR_EOF) return; if (z < 0) { r = z; return; } int64_t n = av_rescale_q(f->pts, av_buffersink_get_time_base(e), per(fo)) - m - k0; if (n >= 0 && n < k1 - k0 && !p.f[(size_t)n]) { p.f[(size_t)n] = av_frame_alloc(); av_frame_move_ref(p.f[(size_t)n], f); } else av_frame_unref(f); } };
        // 섞기 필터는 첫 장의 시각부터 간격을 재므로, 첫 장을 만들 프레임의 눈금 위에 한 번 더 놓는다
        if (mode == "blend" && r >= 0) { tick t0 = at(from, fi) + at(m, fo), g0 = at(av_rescale_q_rnd(t0, TB_TICK, per(fo), AV_ROUND_DOWN), fo); if (t0 - g0 > 1) { AVFrame* z = av_frame_clone(src[0]); z->pts = g0; z->colorspace = AVCOL_SPC_BT709; z->color_range = AVCOL_RANGE_MPEG; r = av_buffersrc_add_frame(s, z); av_frame_free(&z); } }
        for (size_t j = 0; j < src.size() && r >= 0 && !stop; j++) { src[j]->pts = at(from + (int64_t)j, fi) + at(m, fo); src[j]->duration = at(1, fi); src[j]->colorspace = AVCOL_SPC_BT709; src[j]->color_range = AVCOL_RANGE_MPEG; src[j]->pict_type = AV_PICTURE_TYPE_NONE; r = av_buffersrc_add_frame(s, src[j]); take(); }
        if (r >= 0 && !stop) { r = av_buffersrc_add_frame(s, nullptr); take(); } if (r < 0) p.err = "필터: " + averr(r); av_frame_free(&f); avfilter_graph_free(&g); for (auto* x : src) av_frame_free(&x);
        if (p.err.empty() && !stop) { AVFrame* l = nullptr; for (auto*& x : p.f) { if (!x && l) x = av_frame_clone(l); if (x) l = x; } l = nullptr; for (size_t j = p.f.size(); j-- > 0;) { if (!p.f[j] && l) p.f[j] = av_frame_clone(l); if (p.f[j]) l = p.f[j]; } if (!l && k1 > k0) p.err = "필터에서 그림이 나오지 않음"; } return p;
    }
    /// 모인 만큼 토막을 띄운다
    void pump()
    {
        while (next < got && (int)work.size() < T && (ended || got >= next + C + b))
        {
            int64_t c0 = next, c1 = std::min(next + C, got); bool last = ended && c1 == got; int64_t k0 = c0 == 0 ? 0 : std::min(N, av_rescale_q_rnd(c0, per(fi), per(fo), AV_ROUND_UP)), k1 = last ? N : std::min(N, av_rescale_q_rnd(c1, per(fi), per(fo), AV_ROUND_UP)); std::vector<AVFrame*> v; for (int64_t i = c0 - a; i < c1 + b; i++) v.push_back(av_frame_clone(in[(size_t)(std::max(base, std::min(got - 1, std::max<int64_t>(0, i))) - base)]));
            next = c1; if (k1 > k0) work.push_back(std::async(std::launch::async, [this, v = std::move(v), c0, k0, k1] { return run(v, c0 - a, k0, k1); })); else for (auto*& x : v) av_frame_free(&x);
            while (base < next - a && !in.empty()) { av_frame_free(&in.front()); in.pop_front(); base++; }
        }
    }
    void push(AVFrame* f) { in.push_back(f); got++; pump(); } void end() { ended = true; pump(); } bool full() const { return got - next >= C + b && (int)work.size() >= T; } bool busy() const { return !work.empty() || !out.empty() || next < got; }
    /// 다음 장. 아직이면 nullptr. wait: 0.1초까지 기다려 본다
    AVFrame* pop(bool wait)
    {
        if (out.empty() && !work.empty() && work.front().wait_for(std::chrono::milliseconds(wait ? 100 : 0)) == std::future_status::ready) { auto p = work.front().get(); work.pop_front(); if (!p.err.empty() && err.empty()) err = p.err; for (auto* f : p.f) if (f) out.push_back(f); pump(); }
        if (out.empty()) return nullptr; auto* f = out.front(); out.pop_front(); f->pts = k++; f->duration = 0; f->pict_type = AV_PICTURE_TYPE_NONE; return f;
    }
};
/// 원본의 소리 트랙을 모두 그대로 옮긴다. 하나라도 이 형식에 담을 수 없으면 open 이 거짓
struct AudioCopy
{
    AVFormatContext* f = nullptr; std::vector<AVStream*> to; tick s0 = 0, T0 = 0, dur = 0; bool end = false; ~AudioCopy() { if (f) avformat_close_input(&f); }
    bool open(const std::string& src, AVFormatContext* o, tick from, tick d)
    {
        if (avformat_open_input(&f, src.c_str(), nullptr, nullptr) < 0) return false; avformat_find_stream_info(f, nullptr); T0 = from; dur = d; s0 = f->start_time == AV_NOPTS_VALUE ? 0 : av_rescale(f->start_time, TPS, AV_TIME_BASE); to.assign(f->nb_streams, nullptr); int n = 0;
        for (unsigned i = 0; i < f->nb_streams; i++) { auto* p = f->streams[i]->codecpar; if (p->codec_type != AVMEDIA_TYPE_AUDIO) { f->streams[i]->discard = AVDISCARD_ALL; continue; } if (avformat_query_codec(o->oformat, p->codec_id, FF_COMPLIANCE_NORMAL) != 1 || p->sample_rate <= 0) return false; n++; } if (!n) return false;
        for (unsigned i = 0; i < f->nb_streams; i++) { auto* s = f->streams[i]; if (s->codecpar->codec_type != AVMEDIA_TYPE_AUDIO) continue; auto* t = avformat_new_stream(o, nullptr); avcodec_parameters_copy(t->codecpar, s->codecpar); t->codecpar->codec_tag = 0; t->time_base = s->time_base; t->disposition = s->disposition; av_dict_copy(&t->metadata, s->metadata, 0); to[i] = t; }
        av_dict_copy(&o->metadata, f->metadata, 0); if (T0 > 0) avformat_seek_file(f, -1, INT64_MIN, av_rescale(T0 + s0, AV_TIME_BASE, TPS), av_rescale(T0 + s0, AV_TIME_BASE, TPS), 0); return true;
    }
    int push(AVFormatContext* o, AVPacket* k, tick until)
    {
        while (!end) { int r = av_read_frame(f, k); if (r < 0) { end = true; break; } auto* t = k->stream_index < (int)to.size() ? to[(size_t)k->stream_index] : nullptr; auto tb = f->streams[k->stream_index]->time_base; if (!t || k->pts == AV_NOPTS_VALUE) { av_packet_unref(k); continue; } tick p = av_rescale_q(k->pts, tb, TB_TICK) - s0 - T0; if (p >= dur || p + av_rescale_q(k->duration, tb, TB_TICK) <= (T0 > 0 ? 0 : INT64_MIN + 1)) { bool past = p >= dur + TPS; av_packet_unref(k); if (past) end = true; continue; }
            int64_t sh = av_rescale_q(s0 + T0, TB_TICK, tb); k->pts -= sh; k->dts = k->dts == AV_NOPTS_VALUE ? k->pts : k->dts - sh; k->pos = -1; k->stream_index = t->index; av_packet_rescale_ts(k, tb, t->time_base); if ((r = av_interleaved_write_frame(o, k)) < 0) return r; if (p > until) break; } return 0;
    }
};
