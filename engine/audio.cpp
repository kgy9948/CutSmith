// 소리 읽기 · 섞기. 모든 소리는 48 kHz 스테레오 float 로, 타임라인 샘플 위치에 정확히 맞춘다.
#include "en.h"
AudioReader::~AudioReader() { avfilter_graph_free(&graph); swr_free(&swr); avcodec_free_context(&dec); av_packet_free(&pkt); av_frame_free(&frm); if (fmt) avformat_close_input(&fmt); }
bool AudioReader::open(const std::string& p, int stream)
{
    path = p; want = stream; if (avformat_open_input(&fmt, p.c_str(), nullptr, nullptr) < 0) return false; if (avformat_find_stream_info(fmt, nullptr) < 0) return false;
    if (stream >= 0) { int k = 0; for (unsigned i = 0; i < fmt->nb_streams; i++) if (fmt->streams[i]->codecpar->codec_type == AVMEDIA_TYPE_AUDIO && k++ == stream) si = i; }
    if (si < 0) si = av_find_best_stream(fmt, AVMEDIA_TYPE_AUDIO, -1, -1, nullptr, 0); if (si < 0) return false;
    for (unsigned i = 0; i < fmt->nb_streams; i++) if ((int)i != si) fmt->streams[i]->discard = AVDISCARD_ALL;
    auto* st = fmt->streams[si]; startT = fmt->start_time == AV_NOPTS_VALUE ? 0 : av_rescale(fmt->start_time, TPS, AV_TIME_BASE); const AVCodec* c = avcodec_find_decoder(st->codecpar->codec_id); if (!c) return false;
    dec = avcodec_alloc_context3(c); avcodec_parameters_to_context(dec, st->codecpar); dec->pkt_timebase = st->time_base; dec->thread_count = 1; if (avcodec_open2(dec, c, nullptr) < 0) return false;
    pkt = av_packet_alloc(); frm = av_frame_alloc(); return true;
}
bool AudioReader::config(double sp, bool kp, const std::string& fx) { if (sp == speed && kp == pitch && fx == afx) return true; speed = sp; pitch = kp; afx = fx; expect = INT64_MIN; return true; }
bool AudioReader::makeGraph()
{
    avfilter_graph_free(&graph); src = sink = nullptr; fedPts = 0; flushed = false; if (std::fabs(speed - 1) < 1e-6 && afx.empty()) return true;
    std::string ch; char b[96]; auto add = [&](const char* s) { if (!ch.empty()) ch += ","; ch += s; };
    if (std::fabs(speed - 1) >= 1e-6) { if (pitch) { double s = speed; while (s > 2.0001) { add("atempo=2"); s /= 2; } while (s < 0.4999) { add("atempo=0.5"); s *= 2; } snprintf(b, sizeof b, "atempo=%.6f", s); add(b); } else { snprintf(b, sizeof b, "asetrate=%d,aresample=%d", std::max(100, (int)std::lround(SR * speed)), SR); add(b); } }
    if (!afx.empty()) add(afx.c_str()); add("aformat=sample_fmts=flt:sample_rates=48000:channel_layouts=stereo");
    graph = avfilter_graph_alloc(); graph->nb_threads = 1; AVFilterInOut *in = avfilter_inout_alloc(), *out = avfilter_inout_alloc(); int r = avfilter_graph_create_filter(&src, avfilter_get_by_name("abuffer"), "in", "time_base=1/48000:sample_rate=48000:sample_fmt=flt:channel_layout=stereo", nullptr, graph);
    if (r >= 0) r = avfilter_graph_create_filter(&sink, avfilter_get_by_name("abuffersink"), "out", nullptr, nullptr, graph);
    if (r >= 0) { out->name = av_strdup("in"); out->filter_ctx = src; out->pad_idx = 0; out->next = nullptr; in->name = av_strdup("out"); in->filter_ctx = sink; in->pad_idx = 0; in->next = nullptr; r = avfilter_graph_parse_ptr(graph, ch.c_str(), &in, &out, nullptr); }
    if (r >= 0) r = avfilter_graph_config(graph, nullptr); avfilter_inout_free(&in); avfilter_inout_free(&out);
    if (r < 0) { setErr("소리 효과 '%s': %s", ch.c_str(), averr(r).c_str()); avfilter_graph_free(&graph); src = sink = nullptr; if (!afx.empty()) { std::string k = afx; afx.clear(); bool ok = makeGraph(); afx = k; return ok; } return false; } return true;
}
bool AudioReader::rawSeek(tick t)
{
    auto* st = fmt->streams[si]; int64_t ts = av_rescale_q(std::max<tick>(0, t - TPS / 10) + startT, TB_TICK, st->time_base); int r = av_seek_frame(fmt, si, ts, AVSEEK_FLAG_BACKWARD); if (r < 0) r = avformat_seek_file(fmt, si, INT64_MIN, ts, INT64_MAX, 0);
    avcodec_flush_buffers(dec); swr_free(&swr); alignT = t; srcSmp = -1; rawEof = false; return r >= 0;
}
/// 디코드한 소리를 조금 더. 첫 샘플이 정확히 alignT 가 되도록 앞을 자르거나 무음을 채운다
bool AudioReader::raw(std::vector<float>& o)
{
    if (rawEof) return false; int errs = 0;
    for (;;)
    {
        int r = avcodec_receive_frame(dec, frm);
        if (r == 0)
        {
            if (!swr) { AVChannelLayout st = AV_CHANNEL_LAYOUT_STEREO, il; if (frm->ch_layout.order == AV_CHANNEL_ORDER_UNSPEC) av_channel_layout_default(&il, frm->ch_layout.nb_channels); else il = frm->ch_layout; swr_alloc_set_opts2(&swr, &st, AV_SAMPLE_FMT_FLT, SR, &il, (AVSampleFormat)frm->format, frm->sample_rate, 0, nullptr); if (!swr || swr_init(swr) < 0) { rawEof = true; return false; } }
            int64_t ts = frm->best_effort_timestamp; tick p = ts == AV_NOPTS_VALUE ? INT64_MIN : av_rescale_q(ts, fmt->streams[si]->time_base, TB_TICK) - startT; int cap = swr_get_out_samples(swr, frm->nb_samples); size_t at = o.size(); o.resize(at + cap * 2); uint8_t* op = (uint8_t*)(o.data() + at); int n = swr_convert(swr, &op, cap, (const uint8_t**)frm->extended_data, frm->nb_samples); av_frame_unref(frm); if (n < 0) n = 0; o.resize(at + n * 2);
            int64_t smp = p == INT64_MIN ? std::max<int64_t>(srcSmp, 0) : (int64_t)std::floor((double)(p - alignT) / TPSMP + 0.5);   // alignT 기준 위치
            if (srcSmp < 0)
            {
                if (smp + n <= 0) { o.resize(at); continue; }
                if (smp < 0) { o.erase(o.begin() + at, o.begin() + at + (size_t)(-smp) * 2); n += (int)smp; } else if (smp > 0) { smp = std::min<int64_t>(smp, SR * 30); o.insert(o.begin() + at, (size_t)smp * 2, 0.f); n += (int)smp; }
                srcSmp = n;
            }
            else { int64_t gap = smp - srcSmp; if (gap > SR / 20 && gap < (int64_t)SR * 600) { gap = std::min<int64_t>(gap, SR * 30); o.insert(o.begin() + at, (size_t)gap * 2, 0.f); srcSmp += gap; } srcSmp += n; }
            if (o.size() == at) continue; return true;
        }
        if (r == AVERROR_EOF) { rawEof = true; if (swr) { size_t at = o.size(); int c = swr_get_out_samples(swr, 0) + 32; o.resize(at + c * 2); uint8_t* op = (uint8_t*)(o.data() + at); int n = swr_convert(swr, &op, c, nullptr, 0); o.resize(at + std::max(0, n) * 2); return n > 0; } return false; }
        if (r != AVERROR(EAGAIN) && (r != AVERROR_INVALIDDATA || ++errs > 2000)) { rawEof = true; return false; }   // 깨진 조각 하나 때문에 그 뒤가 모두 조용해지지 않게
        for (;;) { r = av_read_frame(fmt, pkt); if (r < 0) { avcodec_send_packet(dec, nullptr); break; } if (pkt->stream_index != si) { av_packet_unref(pkt); continue; } avcodec_send_packet(dec, pkt); av_packet_unref(pkt); break; }
    }
}
bool AudioReader::seek(tick t)
{
    fifo.clear(); head = 0; eof = false; makeGraph(); if (rev) { revPos = t; return true; } return rawSeek(t);
}
bool AudioReader::decodeSome(std::vector<float>& o)
{
    if (!rev) return raw(o);
    if (revPos <= 0) return false; tick s = std::max<tick>(0, revPos - TPS); size_t need = (size_t)((revPos - s) / TPSMP) * 2; rawSeek(s); o.clear(); while (o.size() < need && raw(o)) {} o.resize(need, 0.f);
    for (size_t i = 0, j = need / 2; i + 1 < j; i++) { --j; std::swap(o[i * 2], o[j * 2]); std::swap(o[i * 2 + 1], o[j * 2 + 1]); } revPos = s; return true;
}
void AudioReader::feed(const float* p, int n)
{
    if (!p) { av_buffersrc_add_frame(src, nullptr); return; }
    AVFrame* f = av_frame_alloc(); f->format = AV_SAMPLE_FMT_FLT; f->sample_rate = SR; f->nb_samples = n; f->pts = fedPts; AVChannelLayout st = AV_CHANNEL_LAYOUT_STEREO; av_channel_layout_copy(&f->ch_layout, &st); av_frame_get_buffer(f, 0); memcpy(f->data[0], p, (size_t)n * 8); fedPts += n; av_buffersrc_add_frame(src, f); av_frame_free(&f);
}
bool AudioReader::fill()
{
    if (head > 65536) { fifo.erase(fifo.begin(), fifo.begin() + head); head = 0; }
    if (!graph) { if (rev) { tmp.clear(); if (!decodeSome(tmp)) return false; fifo.insert(fifo.end(), tmp.begin(), tmp.end()); return true; } return raw(fifo); }
    for (;;)
    {
        AVFrame* f = av_frame_alloc(); int r = av_buffersink_get_frame(sink, f);
        if (r >= 0) { size_t at = fifo.size(); fifo.resize(at + (size_t)f->nb_samples * 2); memcpy(fifo.data() + at, f->data[0], (size_t)f->nb_samples * 8); av_frame_free(&f); return true; }
        av_frame_free(&f); if (r != AVERROR(EAGAIN) || flushed) return false;
        tmp.clear(); if (decodeSome(tmp) && !tmp.empty()) { for (size_t i = 0; i < tmp.size() / 2; i += 4096) feed(tmp.data() + i * 2, (int)std::min<size_t>(4096, tmp.size() / 2 - i)); } else { feed(nullptr, 0); flushed = true; }
    }
}
void AudioReader::read(tick t, int n, float* out)
{
    if (expect == INT64_MIN || std::llabs(t - expect) > TPS / 400) { seek(std::max<tick>(0, t)); eof = false; expect = t; }
    int done = 0; if (t < 0 && !rev) { int z = std::min<int64_t>(n, (int64_t)((-t) / TPSMP / speed)); memset(out, 0, (size_t)z * 8); done = z; }
    while (done < n)
    {
        size_t av = (fifo.size() - head) / 2; if (!av) { if (eof || !fill()) { eof = true; break; } continue; }
        int k = (int)std::min<size_t>(av, n - done); memcpy(out + done * 2, fifo.data() + head, (size_t)k * 8); head += (size_t)k * 2; done += k; if (head == fifo.size()) { fifo.clear(); head = 0; }
    }
    if (done < n) memset(out + done * 2, 0, (size_t)(n - done) * 8); double d = n * (double)TPSMP * speed; expect += (tick)std::llround(rev ? -d : d);
}
// ── 트랙 소리 처리 (3밴드 이퀄라이저 · 컴프레서 · 게이트) ──
void Biquad::shelf(bool hi, float f, float db) { float A = std::pow(10.f, db / 40), w = 2 * 3.14159265f * f / SR, c = std::cos(w), s = std::sin(w) / 2 * std::sqrt(2.f), q = 2 * std::sqrt(A) * s, k = hi ? -1.f : 1.f; float a0 = (A + 1) + k * (A - 1) * c + q; b0 = A * ((A + 1) - k * (A - 1) * c + q) / a0; b1 = 2 * k * A * ((A - 1) - k * (A + 1) * c) / a0; b2 = A * ((A + 1) - k * (A - 1) * c - q) / a0; a1 = -2 * k * ((A - 1) + k * (A + 1) * c) / a0; a2 = ((A + 1) + k * (A - 1) * c - q) / a0; }
void Biquad::peak(float f, float Q, float db) { float A = std::pow(10.f, db / 40), w = 2 * 3.14159265f * f / SR, c = std::cos(w), al = std::sin(w) / (2 * Q), a0 = 1 + al / A; b0 = (1 + al * A) / a0; b1 = -2 * c / a0; b2 = (1 - al * A) / a0; a1 = b1; a2 = (1 - al / A) / a0; }
static void busDsp(Mixer::Bus& b, const TrackDsp& d, float* p, int n)
{
    if (!b.init || !(b.cfg == d)) { b.cfg = d; b.init = true; b.lo.shelf(false, 120, d.low); b.md.peak(std::max(50.f, d.midF), 0.9f, d.mid); b.hi.shelf(true, 8000, d.high); }
    float th = std::pow(10.f, (-10 - d.comp * 0.25f) / 20), ratio = 1 + d.comp * 0.05f, mk = std::pow(10.f, d.comp * 0.06f / 20), gt = d.gate > 0 ? std::pow(10.f, (-70 + d.gate * 0.45f) / 20) : 0;
    for (int i = 0; i < n; i++)
    {
        float* s = p + i * 2; for (int c = 0; c < 2; c++) s[c] = b.hi.run(c, b.md.run(c, b.lo.run(c, s[c]))); float pk = std::max(std::fabs(s[0]), std::fabs(s[1])); b.env += (pk - b.env) * (pk > b.env ? 0.01f : 0.0004f); float g = 1;
        if (d.comp > 0 && b.env > th) g = std::pow(b.env / th, 1 / ratio - 1) * mk; else if (d.comp > 0) g = mk; if (gt > 0) { float w = b.env < gt ? 0.f : 1.f; b.gateG += (w - b.gateG) * (w > b.gateG ? 0.01f : 0.0008f); g *= b.gateG; } s[0] *= g; s[1] *= g;
    }
}
std::shared_ptr<AudioReader> Mixer::readerFor(const Clip& c, tick s, int64_t T0)
{
    auto it = readers.find(c.id); if (it != readers.end() && it->second->path == c.src && it->second->rev == c.rev && it->second->want == c.astream) { it->second->config(c.speed, c.pitch, c.afx); it->second->posT = T0; return it->second; }
    if (bad.count(c.src)) return nullptr;
    for (auto i = readers.begin(); i != readers.end(); ++i) { auto& r = i->second; if (r->path == c.src && !c.rev && !r->rev && r->want == c.astream && r->speed == c.speed && r->pitch == c.pitch && r->afx == c.afx && r->expect != INT64_MIN && std::llabs(r->expect - s) < TPS / 400 && r->posT < T0) { auto k = r; readers.erase(i); k->posT = T0; k->expect = s; readers[c.id] = k; return k; } }
    for (auto i = readers.begin(); i != readers.end(); ++i) { auto& r = i->second; if (r->path == c.src && r->rev == c.rev && r->want == c.astream && r->posT < T0) { auto k = r; readers.erase(i); k->config(c.speed, c.pitch, c.afx); k->expect = INT64_MIN; k->posT = T0; readers[c.id] = k; return k; } }   // 쉬는 것을 물려받아 다시 열지 않는다
    auto r = std::make_shared<AudioReader>(); r->rev = c.rev; if (!r->open(c.src, c.astream)) { bad[c.src] = 1; return nullptr; } r->config(c.speed, c.pitch, c.afx); r->posT = T0; readers[c.id] = r; return r;
}
void Mixer::seqRead(const Clip& c, tick st, int n, float* out, int64_t T0, int64_t track)
{
    memset(out, 0, (size_t)n * 8); if (!c.seq || c.rev) return; std::string k = std::to_string(track) + "/" + std::to_string(c.seqId) + "/" + std::to_string(c.aangle); auto& e = subs[k]; if (!e.first) e.first = std::make_shared<Mixer>(); e.second = T0; int64_t a = (int64_t)std::llround((double)st / TPSMP);
    if (std::fabs(c.speed - 1) < 1e-6) { e.first->render(*c.seq, a, n, out, c.aangle); return; }
    int m = (int)std::ceil(n * c.speed) + 2; std::vector<float> b((size_t)m * 2); e.first->render(*c.seq, a, m, b.data(), c.aangle); for (int i = 0; i < n; i++) { double p = i * c.speed; int j = std::min(m - 2, (int)p); float f = (float)(p - j); for (int q = 0; q < 2; q++) out[i * 2 + q] = b[j * 2 + q] * (1 - f) + b[j * 2 + 2 + q] * f; }
}
void Mixer::render(const Timeline& tl, int64_t s0, int n, float* out, int only)
{
    memset(out, 0, (size_t)n * 8); tick T0 = s0 * TPSMP, T1 = T0 + n * TPSMP; tb.resize((size_t)n * 2); cb.resize((size_t)n * 2); std::map<int64_t, std::pair<float, float>> lv;
    int vi = -1; for (auto& tr : tl.tracks)
    {
        if (tr.video) vi++; if (only >= 0 && !(tr.video && vi == only)) continue; bool any = false; auto& cs = tr.clips; size_t i = std::upper_bound(cs.begin(), cs.end(), T1 + TPS * 5, [](tick a, const Clip& b) { return a < b.start; }) - cs.begin(); std::fill(tb.begin(), tb.end(), 0.f);
        for (size_t q = i; q-- > 0;)
        {
            const Clip& c = cs[q]; if (c.end() + TPS * 5 < T0) break; if ((c.type != Clip::VIDEO && c.type != Clip::AUDIO && c.type != Clip::SEQ) || c.mute || c.speed > 16.001 || !c.hasAudio || tr.mute) continue;
            const Clip* pv = q > 0 && cs[q - 1].end() == c.start ? &cs[q - 1] : nullptr; const Clip* nx = q + 1 < cs.size() && cs[q + 1].start == c.end() ? &cs[q + 1] : nullptr; tick xi = c.tin.id.empty() ? 0 : c.tin.dur, xo = nx && !nx->tin.id.empty() ? nx->tin.dur : 0, a = pv && xi ? c.start - xi / 2 : c.start, b = xo ? c.end() + xo / 2 : c.end();
            if (a >= T1) { if (c.type != Clip::SEQ && a < T1 + TPS / 2 && !readers.count(c.id) && !(pv && pv->src == c.src)) readerFor(c, 0, T0); continue; } if (b <= T0) continue;
            int f0 = (int)std::max<int64_t>(0, (a - T0 + TPSMP - 1) / TPSMP), f1 = (int)std::min<int64_t>(n, (b - T0) / TPSMP); if (f1 <= f0) continue; tick t0 = T0 + f0 * TPSMP; double l = (double)(t0 - c.start) * c.speed; tick st = c.in + (tick)std::llround(c.rev ? c.dur * c.speed - l : l);
            if (c.type == Clip::SEQ) { seqRead(c, st, f1 - f0, cb.data(), T0, tr.id); } else { auto r = readerFor(c, st, T0); if (!r) continue; r->read(st, f1 - f0, cb.data()); } any = true;
            auto gain = [&](tick t) { tick lt = t - c.start; double g = c.vol.at(lt); auto cv = [](double x) { return std::sin(std::max(0.0, std::min(1.0, x)) * 1.5707963267949); }; if (c.aIn > 0) g *= cv((double)lt / c.aIn); if (c.aOut > 0) g *= cv((double)(c.dur - lt) / c.aOut); if (xi) g *= pv ? cv((double)(t - a) / xi) : cv((double)lt / xi); if (xo) g *= cv((double)(b - t) / xo); else if (!nx && !c.tout.id.empty() && c.tout.dur > 0) g *= cv((double)(c.dur - lt) / c.tout.dur); return (float)g; };
            float g0 = gain(t0), pn = c.pan.at(t0 - c.start), pl = std::min(1.f, 1 - pn), pr = std::min(1.f, 1 + pn);
            for (int k = f0; k < f1; k += 64) { int e = std::min(f1, k + 64); float g1 = gain(T0 + e * TPSMP), d = (g1 - g0) / (e - k); for (int x = k; x < e; x++) { float g = g0 + d * (x - k); tb[x * 2] += cb[(x - f0) * 2] * g * pl; tb[x * 2 + 1] += cb[(x - f0) * 2 + 1] * g * pr; } g0 = g1; }
        }
        if (!any && !tr.dsp.on) { lv[tr.id] = {0, 0}; continue; } if (tr.dsp.on) busDsp(buses[tr.id], tr.dsp, tb.data(), n);
        float v0 = tr.vol.at(T0), v1 = tr.vol.at(T1), pn = tr.pan.at(T0), pl = std::min(1.f, 1 - pn), pr = std::min(1.f, 1 + pn), L = 0, R = 0; for (int x = 0; x < n; x++) { float g = v0 + (v1 - v0) * x / n; float a = tb[x * 2] * g * pl, b = tb[x * 2 + 1] * g * pr; out[x * 2] += a; out[x * 2 + 1] += b; L = std::max(L, std::fabs(a)); R = std::max(R, std::fabs(b)); } lv[tr.id] = {L, R};
    }
    float L = 0, R = 0; for (int x = 0; x < n; x++) { float a = out[x * 2] * tl.master, b = out[x * 2 + 1] * tl.master; float pk = std::max(std::fabs(a), std::fabs(b)) * limG; if (tl.limiter) { if (pk > 0.98f) limG *= 0.98f / pk; else limG += (1 - limG) * 0.0002f; a *= limG; b *= limG; } out[x * 2] = a; out[x * 2 + 1] = b; L = std::max(L, std::fabs(a)); R = std::max(R, std::fabs(b)); }
    { std::lock_guard<std::mutex> g(lvMu); for (auto& k : lv) { auto& o = levels[k.first]; o.first = std::max(o.first, k.second.first); o.second = std::max(o.second, k.second.second); } mL = std::max(mL, L); mR = std::max(mR, R); }
    for (auto it = subs.begin(); it != subs.end();) if (it->second.second + TPS * 4 < T0 || it->second.second > T0 + TPS * 4) it = subs.erase(it); else ++it;
    for (auto it = readers.begin(); it != readers.end();) if (it->second->posT + TPS * 4 < T0 || it->second->posT > T0 + TPS * 4) it = readers.erase(it); else ++it;
}
