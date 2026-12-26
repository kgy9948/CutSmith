// 파일 정보 · 파형 · 키프레임 · 썸네일
#include "en.h"
static std::string num(double v) { char b[40]; snprintf(b, sizeof b, "%.10g", v); return b; }
// 프레임 간격이 흔들리는가: 앞쪽 200장의 시각을 색인(없으면 패킷)에서 읽어 평균 간격과 견준다. MKV 의 1ms 반올림은 봐준다
static bool shaky(AVFormatContext* f, int si)
{
    auto* s = f->streams[si]; std::vector<int64_t> t; int n = avformat_index_get_entries_count(s); if (n >= 60) for (int i = 0; i < std::min(n, 200); i++) t.push_back(avformat_index_get_entry(s, i)->timestamp); double gap = 0; if (n >= 60) for (size_t i = 1; i < t.size(); i++) gap = std::max(gap, (double)(t[i] - t[i - 1]) * av_q2d(s->time_base)); if (n < 60 || gap > 0.3)
    { t.clear(); AVPacket* p = av_packet_alloc(); int all = 0; while (all++ < 900 && (int)t.size() < 200 && av_read_frame(f, p) >= 0) { if (p->stream_index == si && p->pts != AV_NOPTS_VALUE) t.push_back(p->pts); av_packet_unref(p); } av_packet_free(&p); std::sort(t.begin(), t.end()); if (t.size() > 40) t.resize(t.size() - 8); }
    if (t.size() < 30) return false; double tb = av_q2d(s->time_base), mean = (t.back() - t.front()) * tb / (t.size() - 1); int off = 0; for (size_t i = 1; i < t.size(); i++) { double d = (t[i] - t[i - 1]) * tb; if (std::fabs(d - mean) > std::max(0.0021, mean * 0.12)) off++; } return off * 20 > (int)t.size();
}
/// 휴대폰 사진의 방향(EXIF)은 한 장을 풀어 봐야 나온다
static int photoRot(AVFormatContext* f, int si)
{
    auto* cp = f->streams[si]->codecpar; const AVCodec* k = avcodec_find_decoder(cp->codec_id); if (!k) return 0; AVCodecContext* d = avcodec_alloc_context3(k); avcodec_parameters_to_context(d, cp); AVPacket* p = av_packet_alloc(); AVFrame* fr = av_frame_alloc(); int rot = 0;
    if (avcodec_open2(d, k, nullptr) >= 0) for (int n = 0; n < 8; n++) { int r = av_read_frame(f, p); if (r >= 0 && p->stream_index != si) { av_packet_unref(p); continue; } avcodec_send_packet(d, r < 0 ? nullptr : p); av_packet_unref(p); if (avcodec_receive_frame(d, fr) >= 0) { for (int q = 0; q < fr->nb_side_data; q++) if (fr->side_data[q]->type == AV_FRAME_DATA_DISPLAYMATRIX) { double a = -av_display_rotation_get((int32_t*)fr->side_data[q]->data); if (!std::isnan(a)) rot = ((int)std::lround(a / 90) * 90 % 360 + 360) % 360; } break; } if (r < 0) break; }
    av_frame_free(&fr); av_packet_free(&p); avcodec_free_context(&d); return rot;
}
std::string probeJson(const std::string& path)
{
    AVFormatContext* f = nullptr; int r = avformat_open_input(&f, path.c_str(), nullptr, nullptr); if (r < 0) { setErr("%s", averr(r).c_str()); return ""; } if ((r = avformat_find_stream_info(f, nullptr)) < 0) { setErr("%s", averr(r).c_str()); avformat_close_input(&f); return ""; }
    tick st0 = f->start_time == AV_NOPTS_VALUE ? 0 : av_rescale(f->start_time, TPS, AV_TIME_BASE), dur = f->duration > 0 ? av_rescale(f->duration, TPS, AV_TIME_BASE) : 0; std::string o, au; tick vdur = 0; int na = 0; bool img = isImagePath(path);
    for (unsigned i = 0; i < f->nb_streams; i++)
    {
        auto* s = f->streams[i]; auto* c = s->codecpar; tick sd = s->duration > 0 ? av_rescale_q(s->duration, s->time_base, TB_TICK) : 0; auto* lang = av_dict_get(s->metadata, "language", nullptr, 0); auto* ti = av_dict_get(s->metadata, "title", nullptr, 0);
        if (c->codec_type == AVMEDIA_TYPE_VIDEO && !(s->disposition & AV_DISPOSITION_ATTACHED_PIC) && o.empty())
        {
            int rot = 0; for (int k = 0; k < c->nb_coded_side_data; k++) if (c->coded_side_data[k].type == AV_PKT_DATA_DISPLAYMATRIX) { double a = -av_display_rotation_get((int32_t*)c->coded_side_data[k].data); if (!std::isnan(a)) rot = ((int)std::lround(a / 90) * 90 % 360 + 360) % 360; }
            if (img && (c->codec_id == AV_CODEC_ID_MJPEG || c->codec_id == AV_CODEC_ID_WEBP || c->codec_id == AV_CODEC_ID_PNG)) rot = photoRot(f, (int)i);
            AVRational fr = av_guess_frame_rate(f, s, nullptr); double par = c->sample_aspect_ratio.num > 0 && c->sample_aspect_ratio.den > 0 ? av_q2d(c->sample_aspect_ratio) : 1; auto* pd = av_pix_fmt_desc_get((AVPixelFormat)c->format); vdur = sd ? sd + (s->start_time != AV_NOPTS_VALUE ? av_rescale_q(s->start_time, s->time_base, TB_TICK) - st0 : 0) : 0; double af = s->avg_frame_rate.den ? av_q2d(s->avg_frame_rate) : 0, rf = s->r_frame_rate.den ? av_q2d(s->r_frame_rate) : 0;
            o = "\"video\":{\"codec\":\"" + std::string(avcodec_get_name(c->codec_id)) + "\",\"w\":" + num(c->width) + ",\"h\":" + num(c->height) + ",\"rot\":" + num(rot) + ",\"par\":" + num(par) + ",\"fn\":" + num(fr.num) + ",\"fd\":" + num(fr.den > 0 ? fr.den : 1) + ",\"avgFps\":" + num(af) + ",\"vfr\":" + (af > 0 && rf > 0 && (std::fabs(af - rf) / rf > 0.02 || !img && shaky(f, (int)i)) ? "true" : "false") + ",\"pix\":\"" + (pd ? pd->name : "?") + "\",\"bits\":" + num(pd ? pd->comp[0].depth : 8) + ",\"hdr\":" + (c->color_trc == AVCOL_TRC_SMPTE2084 || c->color_trc == AVCOL_TRC_ARIB_STD_B67 ? "true" : "false") + ",\"kbps\":" + num((double)c->bit_rate / 1000) + ",\"start\":" + num(s->start_time != AV_NOPTS_VALUE ? (double)(av_rescale_q(s->start_time, s->time_base, TB_TICK) - st0) : 0) + ",\"frames\":" + num((double)s->nb_frames) + "}";
        }
        else if (c->codec_type == AVMEDIA_TYPE_AUDIO) { if (na++) au += ","; au += "{\"codec\":\"" + std::string(avcodec_get_name(c->codec_id)) + "\",\"rate\":" + num(c->sample_rate) + ",\"ch\":" + num(c->ch_layout.nb_channels) + ",\"kbps\":" + num((double)c->bit_rate / 1000) + ",\"lang\":" + jesc(lang ? lang->value : "") + ",\"title\":" + jesc(ti ? ti->value : "") + "}"; }
    }
    std::string res = "{\"format\":\"" + std::string(f->iformat->name) + "\",\"dur\":" + num((double)(vdur > 0 && na == 0 ? vdur : std::max(dur, vdur))) + ",\"vdur\":" + num((double)vdur) + ",\"kbps\":" + num((double)f->bit_rate / 1000) + ",\"image\":" + (img ? "true" : "false") + (o.empty() ? "" : "," + o) + ",\"audio\":[" + au + "]}"; avformat_close_input(&f); return res;
}
int waveFile(const std::string& path, int stream, const std::string& out, ProgressFn cb, void* user)
{
    AudioReader a; if (!a.open(path, stream)) { setErr("소리 없음"); return -1; } wpath part = wide(out) + WL(".part"); FILE* f = _wfopen(part.c_str(), WL("wb")); if (!f) { setErr("캐시를 쓸 수 없음"); return -1; }
    int hdr[4] = {0x57564E45, 1, 100, 0}; fwrite(hdr, 16, 1, f); double total = a.fmt->duration > 0 ? (double)a.fmt->duration / AV_TIME_BASE : 1; std::vector<float> b(480 * 100 * 2); std::vector<int8_t> o; int64_t n = 0; int ret = 0; a.config(1, true, "");
    for (int64_t k = 0;; k++)
    {
        a.read(k * TPS, SR, b.data()); o.clear(); for (int i = 0; i < 100; i++) { float lo = 0, hi = 0; double sq = 0; for (int j = 0; j < 480; j++) { float x = (b[(i * 480 + j) * 2] + b[(i * 480 + j) * 2 + 1]) * 0.5f; lo = std::min(lo, x); hi = std::max(hi, x); sq += x * x; } o.push_back((int8_t)std::max(-127.f, std::floor(lo * 127))); o.push_back((int8_t)std::min(127.f, std::ceil(hi * 127))); }
        int64_t want = (int64_t)std::ceil(total * 100); int m = a.eof ? (int)std::max<int64_t>(0, std::min<int64_t>(100, want - n)) : 100; n += m; fwrite(o.data(), 1, m * 2, f); if (k % 20 == 0 && cb && cb(std::min(1.0, k / total), "", user)) { ret = 1; break; } if (a.eof || k > 100 * 3600) break;
    }
    hdr[3] = (int)n; fseek(f, 0, SEEK_SET); fwrite(hdr, 16, 1, f); fclose(f); if (ret) { DeleteFileW(part.c_str()); return ret; } MoveFileExW(part.c_str(), wide(out).c_str(), MOVEFILE_REPLACE_EXISTING); return 0;
}
int keyframes(const std::string& path, std::vector<tick>& out, ProgressFn cb, void* user)
{
    AVFormatContext* f = nullptr; if (avformat_open_input(&f, path.c_str(), nullptr, nullptr) < 0) { setErr("열 수 없음"); return -1; } avformat_find_stream_info(f, nullptr); int si = av_find_best_stream(f, AVMEDIA_TYPE_VIDEO, -1, -1, nullptr, 0); if (si < 0) { avformat_close_input(&f); return -1; }
    for (unsigned i = 0; i < f->nb_streams; i++) if ((int)i != si) f->streams[i]->discard = AVDISCARD_ALL; auto* st = f->streams[si]; tick s0 = f->start_time == AV_NOPTS_VALUE ? 0 : av_rescale(f->start_time, TPS, AV_TIME_BASE); AVPacket* p = av_packet_alloc(); int ret = 0; std::vector<int64_t> kf; int n = avformat_index_get_entries_count(st); double total = f->duration > 0 ? (double)f->duration / AV_TIME_BASE : 1;
    bool mov = strstr(f->iformat->name, "mp4") != nullptr; if (mov && n > 0) for (int i = 0; i < n; i++) { auto* e = avformat_index_get_entry(st, i); if (e->flags & AVINDEX_KEYFRAME) kf.push_back(e->timestamp); }
    if (!kf.empty() && kf.size() < (size_t)n / 2 + 2) { int64_t sh = 0; if (av_read_frame(f, p) >= 0) { if (p->pts != AV_NOPTS_VALUE && p->dts != AV_NOPTS_VALUE) sh = p->pts - p->dts; av_packet_unref(p); }   // mov 은 찾기 시각을 PTS 로 본다
        for (size_t i = 0; i < kf.size(); i++) { if (av_seek_frame(f, si, kf[i] + sh, AVSEEK_FLAG_BACKWARD) < 0) continue; while (av_read_frame(f, p) >= 0) { bool ok = p->stream_index == si; if (ok && p->flags & AV_PKT_FLAG_KEY && p->pts != AV_NOPTS_VALUE) out.push_back(av_rescale_q(p->pts, st->time_base, TB_TICK) - s0); av_packet_unref(p); if (ok) break; } if (i % 64 == 0 && cb && cb((double)i / kf.size(), "", user)) { ret = 1; break; } }
        std::sort(out.begin(), out.end()); out.erase(std::unique(out.begin(), out.end()), out.end()); }
    if (!ret && (out.empty() || (!kf.empty() && out.size() < kf.size()))) { out.clear(); if (!seekGuess(f) || av_seek_frame(f, -1, 0, AVSEEK_FLAG_BYTE) < 0) av_seek_frame(f, -1, f->start_time == AV_NOPTS_VALUE ? 0 : f->start_time, AVSEEK_FLAG_BACKWARD); int k = 0; while (av_read_frame(f, p) >= 0) { if (p->stream_index == si && p->flags & AV_PKT_FLAG_KEY && p->pts != AV_NOPTS_VALUE) out.push_back(av_rescale_q(p->pts, st->time_base, TB_TICK) - s0); tick t = p->pts == AV_NOPTS_VALUE ? 0 : av_rescale_q(p->pts, f->streams[p->stream_index]->time_base, TB_TICK) - s0; av_packet_unref(p); if (++k % 2000 == 0 && cb && cb(std::min(1.0, sec(t) / total), "", user)) { ret = 1; break; } } }
    std::sort(out.begin(), out.end()); out.erase(std::unique(out.begin(), out.end()), out.end()); av_packet_free(&p); avformat_close_input(&f); return ret;
}
// ── 썸네일: 가까운 키프레임만 소프트웨어로 풀어 작은 BGRA 로 ──
struct Thumbs
{
    AVFormatContext* f = nullptr; AVCodecContext* d = nullptr; int si = -1, rot = 0; tick s0 = 0; double par = 1; SwsContext* s = nullptr; AVPacket* p = av_packet_alloc(); AVFrame* fr = av_frame_alloc();
    ~Thumbs() { sws_freeContext(s); avcodec_free_context(&d); if (f) avformat_close_input(&f); av_packet_free(&p); av_frame_free(&fr); }
};
extern "C" __declspec(dllexport) void* __stdcall en_thumb_open(const char* path)
{
    auto t = std::make_unique<Thumbs>(); if (avformat_open_input(&t->f, path, nullptr, nullptr) < 0) return nullptr; avformat_find_stream_info(t->f, nullptr); for (unsigned i = 0; i < t->f->nb_streams; i++) { auto* s = t->f->streams[i]; if (t->si < 0 && s->codecpar->codec_type == AVMEDIA_TYPE_VIDEO && !(s->disposition & AV_DISPOSITION_ATTACHED_PIC)) t->si = i; else s->discard = AVDISCARD_ALL; } if (t->si < 0) return nullptr;
    auto* st = t->f->streams[t->si]; auto* c = st->codecpar; const AVCodec* k = avcodec_find_decoder(c->codec_id); if (!k) return nullptr; t->d = avcodec_alloc_context3(k); avcodec_parameters_to_context(t->d, c); t->d->pkt_timebase = st->time_base; t->d->thread_count = 2; t->d->thread_type = FF_THREAD_SLICE; t->d->skip_loop_filter = AVDISCARD_ALL; if (c->codec_id == AV_CODEC_ID_AV1) t->d->thread_type = FF_THREAD_SLICE | FF_THREAD_FRAME;
    if (k->max_lowres > 0 && c->height > 1000) t->d->lowres = std::min<int>(2, k->max_lowres); if (avcodec_open2(t->d, k, nullptr) < 0) return nullptr; t->s0 = t->f->start_time == AV_NOPTS_VALUE ? 0 : av_rescale(t->f->start_time, TPS, AV_TIME_BASE); if (c->sample_aspect_ratio.num > 0) t->par = av_q2d(c->sample_aspect_ratio);
    for (int i = 0; i < c->nb_coded_side_data; i++) if (c->coded_side_data[i].type == AV_PKT_DATA_DISPLAYMATRIX) { double a = -av_display_rotation_get((int32_t*)c->coded_side_data[i].data); if (!std::isnan(a)) t->rot = ((int)std::lround(a / 90) * 90 % 360 + 360) % 360; } return t.release();
}
extern "C" __declspec(dllexport) void __stdcall en_thumb_close(void* h) { delete (Thumbs*)h; }
/// h 높이의 BGRA. 폭을 돌려준다 (0 = 실패). exact 면 정확한 프레임
extern "C" __declspec(dllexport) int __stdcall en_thumb_get(void* hh, int64_t t, int h, uint8_t* out, int cap, int exact)
{
    auto& T = *(Thumbs*)hh; auto* st = T.f->streams[T.si]; int64_t ts = av_rescale_q(std::max<tick>(0, t) + T.s0, TB_TICK, st->time_base); if (T.f->iformat && !isImagePath(T.f->url ? T.f->url : "")) seekKey(T.f, T.si, ts); else av_seek_frame(T.f, T.si, 0, AVSEEK_FLAG_BACKWARD); avcodec_flush_buffers(T.d); T.d->skip_frame = exact ? AVDISCARD_DEFAULT : AVDISCARD_NONKEY;
    bool got = false; int fed = 0; AVFrame* keep = av_frame_alloc();
    for (;;) { int r = av_read_frame(T.f, T.p); if (r >= 0 && T.p->stream_index != T.si) { av_packet_unref(T.p); continue; } avcodec_send_packet(T.d, r < 0 ? nullptr : T.p); av_packet_unref(T.p); fed++; bool stop = r < 0; while (avcodec_receive_frame(T.d, T.fr) >= 0) { if (exact && got && T.fr->best_effort_timestamp > ts + 1) { stop = true; break; } av_frame_unref(keep); av_frame_move_ref(keep, T.fr); got = true; if (!exact) { stop = true; break; } } if (stop || (!exact && fed > 60)) break; if (!exact && !got) { avcodec_send_packet(T.d, nullptr); while (avcodec_receive_frame(T.d, T.fr) >= 0) { av_frame_unref(keep); av_frame_move_ref(keep, T.fr); got = true; } avcodec_flush_buffers(T.d); if (got) break; } }
    int W = 0; if (got)
    {
        double sw = keep->width * T.par, sh = keep->height; bool turn = T.rot % 180 != 0; int iw = turn ? h : std::max(2, (int)std::lround(sw * h / sh)), ih = turn ? std::max(2, (int)std::lround(sw == 0 ? h : h * sw / sh)) : h; if (turn) { iw = std::max(2, (int)std::lround((double)h)); ih = std::max(2, (int)std::lround(h * sh / sw)); }   // 돌리기 전 크기 iw x ih
        W = turn ? ih : iw; if (W * h * 4 <= cap) { AVPixelFormat pf = (AVPixelFormat)keep->format; T.s = sws_getCachedContext(T.s, keep->width, keep->height, pf, iw, ih, AV_PIX_FMT_BGRA, SWS_AREA, nullptr, nullptr, nullptr); if (!T.s) { logf("작은 그림: 크기를 바꿀 수 없음 %dx%d fmt %d → %dx%d", keep->width, keep->height, keep->format, iw, ih); av_frame_free(&keep); return 0; } sws_setColorspaceDetails(T.s, sws_getCoefficients(keep->colorspace == AVCOL_SPC_BT709 || (keep->colorspace == AVCOL_SPC_UNSPECIFIED && keep->height >= 720) ? SWS_CS_ITU709 : SWS_CS_ITU601), keep->color_range == AVCOL_RANGE_JPEG, sws_getCoefficients(SWS_CS_ITU709), 1, 0, 1 << 16, 1 << 16);
            std::vector<uint8_t> tmp; uint8_t* dp[4] = {out}; int ls[4] = {iw * 4}; if (T.rot) { tmp.resize((size_t)iw * ih * 4 + 64); dp[0] = tmp.data(); } sws_scale(T.s, keep->data, keep->linesize, 0, keep->height, dp, ls);
            if (T.rot) { auto* a = (uint32_t*)tmp.data(); auto* b = (uint32_t*)out; int nw = turn ? ih : iw; for (int y = 0; y < ih; y++) for (int x = 0; x < iw; x++) { int X = T.rot == 90 ? ih - 1 - y : T.rot == 180 ? iw - 1 - x : y, Y = T.rot == 90 ? x : T.rot == 180 ? ih - 1 - y : iw - 1 - x; b[(size_t)Y * nw + X] = a[(size_t)y * iw + x]; } } }
        else W = 0;
    }
    av_frame_free(&keep); return W;
}
