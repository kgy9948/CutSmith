// 내보내기: 합성 → (GPU 안에서) YUV → 하드웨어 또는 소프트웨어 인코더 → 파일. 메모리는 프레임 몇 장 분만 쓴다.
#include "maker.h"
#include "convert.h"
thread_local std::string gInfo;
std::string outPart(const std::string& o) { size_t d = o.rfind('.'); return (d == std::string::npos ? o : o.substr(0, d)) + ".enpart" + (d == std::string::npos ? "" : o.substr(d)); }
bool outDone(const std::string& p, const std::string& o, bool fresh)
{
    if (FILE* q = fresh ? _wfopen(wide(o).c_str(), WL("rb")) : nullptr) { fclose(q); setErr("같은 이름의 파일이 이미 있습니다: %s", o.c_str()); DeleteFileW(wide(p).c_str()); return false; }   // 변환은 어떤 파일도 덮어쓰지 않는다
    if (MoveFileExW(wide(p).c_str(), wide(o).c_str(), MOVEFILE_REPLACE_EXISTING | MOVEFILE_WRITE_THROUGH)) return true; setErr("파일을 옮길 수 없음 (%lu)", GetLastError()); return false; }
std::vector<std::string> encoderOrder(const std::string& codec, const std::string& want, UINT vendor)
{
    std::vector<std::string> r; auto hw = [&](const char* s) { std::string n = codec + "_" + s; if (std::find(r.begin(), r.end(), n) == r.end()) r.push_back(n); }; std::string sw = codec == "h264" ? "libx264" : codec == "hevc" ? "libx265" : codec == "av1" ? "libsvtav1" : codec == "prores" ? "prores_ks" : codec;
#ifdef __linux__
    if (codec != "prores" && (want == "auto" || want.empty() || want == "nvenc")) hw("nvenc"); (void)vendor; r.push_back(sw); return r;   // 리눅스: NVENC 아니면 소프트웨어 (VAAPI 는 아직)
#endif
    if (codec == "prores") return {sw}; if (want == "nvenc" || want == "amf" || want == "qsv") hw(want.c_str());
    if (want == "auto" || want.empty()) { if (vendor == 0x10DE) hw("nvenc"); if (vendor == 0x1002) hw("amf"); if (vendor == 0x8086) hw("qsv"); hw("nvenc"); hw("qsv"); hw("amf"); }
    r.push_back(sw); return r;
}
AVCodecContext* openVideoEnc(const std::string& name, int w, int h, AVRational fps, AVRational tb, const J& o, bool ten, bool global, GpuP gpu, bool d3d)
{
    const AVCodec* c = avcodec_find_encoder_by_name(name.c_str()); if (!c) { setErr("인코더 없음: %s", name.c_str()); return nullptr; }
    AVCodecContext* e = avcodec_alloc_context3(c); e->width = w; e->height = h; e->time_base = tb; e->framerate = fps; e->sample_aspect_ratio = {1, 1}; e->colorspace = AVCOL_SPC_BT709; e->color_primaries = AVCOL_PRI_BT709; e->color_trc = AVCOL_TRC_BT709; e->color_range = AVCOL_RANGE_MPEG; e->chroma_sample_location = AVCHROMA_LOC_LEFT;
    double f = av_q2d(fps); e->gop_size = std::max(1, (int)o.num("gop", std::lround(f * 2))); int q = (int)o.num("q", 20); int64_t br = (int64_t)(o.num("kbps", 0) * 1000); bool sw = name.compare(0, 3, "lib") == 0, prores = name == "prores_ks"; int speed = (int)o.num("speed", 1);   // 0 빠르게 · 1 보통 · 2 화질
    AVDictionary* d = nullptr; auto S = [&](const char* k, const std::string& v) { av_dict_set(&d, k, v.c_str(), 0); }; auto I = [&](const char* k, int64_t v) { av_dict_set_int(&d, k, v, 0); };
    bool alpha = prores && o.b("alpha"); e->pix_fmt = alpha ? AV_PIX_FMT_YUVA444P10LE : prores ? AV_PIX_FMT_YUV422P10LE : sw ? (ten ? AV_PIX_FMT_YUV420P10LE : AV_PIX_FMT_YUV420P) : ten ? AV_PIX_FMT_P010LE : AV_PIX_FMT_NV12;
    if (br > 0) { e->bit_rate = br; e->rc_max_rate = br * 3 / 2; e->rc_buffer_size = (int)std::min<int64_t>(INT_MAX, br * 2); }
    if (name == "libx264") { S("preset", speed == 0 ? "veryfast" : speed == 2 ? "slow" : "medium"); if (!br) I("crf", q); }
    else if (name == "libx265") { S("preset", speed == 0 ? "ultrafast" : speed == 2 ? "medium" : "fast"); if (!br) I("crf", q + 2); S("x265-params", "log-level=none"); }
    else if (name == "libsvtav1") { I("preset", speed == 0 ? 9 : speed == 2 ? 6 : 8); if (!br) I("crf", std::min(63, q * 3 / 2 + 2)); }
    else if (prores) { I("profile", alpha ? 4 : (int)o.num("prores", 3)); S("vendor", "apl0"); }
    else if (name.find("_nvenc") != std::string::npos) { S("preset", speed == 0 ? "p3" : speed == 2 ? "p6" : "p5"); S("tune", "hq"); S("rc", "vbr"); if (!br) { I("cq", name[0] == 'a' ? q * 3 / 2 + 2 : q); e->bit_rate = 0; } I("spatial-aq", 1); }
    else if (name.find("_amf") != std::string::npos) { S("usage", "transcoding"); S("quality", speed == 0 ? "speed" : speed == 2 ? "quality" : "balanced"); if (!br) { S("rc", "cqp"); int k = name[0] == 'a' ? q * 5 : q; I("qp_i", k); I("qp_p", k + (name[0] == 'a' ? 10 : 2)); if (name[1] == '2') I("qp_b", k + 4); } else S("rc", "vbr_peak"); if (name[0] == 'h' && name[1] == 'e') S("header_insertion_mode", "gop"); }
    else if (name.find("_qsv") != std::string::npos) { S("preset", speed == 0 ? "veryfast" : speed == 2 ? "slow" : "medium"); if (!br) e->global_quality = q + 2; }
    if (name == "hevc_amf" || name == "libx265" || name == "hevc_nvenc" || name == "hevc_qsv") e->codec_tag = MKTAG('h', 'v', 'c', '1');
    if (ten && c->id == AV_CODEC_ID_HEVC) { e->profile = AV_PROFILE_HEVC_MAIN_10; if (name == "hevc_amf") S("profile", "main10"); }
    if (global) e->flags |= AV_CODEC_FLAG_GLOBAL_HEADER;
    if (o.b("live")) { e->max_b_frames = 0; e->flags |= AV_CODEC_FLAG_CLOSED_GOP; if (name == "libx265") S("x265-params", "log-level=none:bframes=0"); }   // 조각으로 쓰는 녹화 파일에는 편집 목록이 없어, B 프레임이 있으면 그림이 소리보다 그만큼 늦다
    if (d3d && !sw)
    {
        AVBufferRef* fr = av_hwframe_ctx_alloc(gpu->avdev); auto* fc = (AVHWFramesContext*)fr->data; fc->format = AV_PIX_FMT_D3D11; fc->sw_format = e->pix_fmt; fc->width = w; fc->height = h; ((AVD3D11VAFramesContext*)fc->hwctx)->BindFlags = D3D11_BIND_RENDER_TARGET; int r = av_hwframe_ctx_init(fr);
        if (r < 0) { setErr("GPU 프레임 풀: %s", averr(r).c_str()); av_buffer_unref(&fr); av_dict_free(&d); avcodec_free_context(&e); return nullptr; } e->pix_fmt = AV_PIX_FMT_D3D11; e->hw_frames_ctx = fr; e->hw_device_ctx = av_buffer_ref(gpu->avdev);
    }
    int r = avcodec_open2(e, c, &d); av_dict_free(&d); if (r < 0) { setErr("%s: %s", name.c_str(), averr(r).c_str()); avcodec_free_context(&e); return nullptr; } return e;
}
static const char* fmtOf(const std::string& c) { return c == "mkv" ? "matroska" : c == "webm" ? "webm" : c == "mov" ? "mov" : c == "m4a" ? "ipod" : c == "mp3" ? "mp3" : c == "wav" ? "wav" : c == "flac" ? "flac" : c == "ogg" || c == "opus" ? "ogg" : "mp4"; }
// 한 인코더로 한 번. 0 = 끝, 1 = 취소, <0 = 실패 (*early 면 다음 인코더로 다시 해 볼 만함)
static int runOnce(const J& job, const Timeline& tl, const std::string& vname, bool d3d, bool ten, GpuP gpu, const std::string& part, ProgressFn cb, void* user, bool& early)
{
    early = true; std::string cont = job.str("container", "mp4"); bool video = !vname.empty(); std::string ac = job.str("acodec", "aac"); bool audio = ac != "none"; int w = (int)job.num("w", tl.w) & ~1, h = (int)job.num("h", tl.h) & ~1; AVRational fps{(int)job.num("fn", tl.fn), (int)job.num("fd", tl.fd)}; tick T0 = job.tk("start"), T1 = job.tk("end", tl.dur); if (T1 <= T0) T1 = tl.dur; tick dur = T1 - T0; if (dur <= 0) { setErr("내보낼 구간이 비어 있음"); early = false; return -1; }
    int64_t N = std::max<int64_t>(1, av_rescale_rnd(dur, fps.num, TPS * fps.den, AV_ROUND_NEAR_INF)), A = av_rescale(dur, SR, TPS); AVFormatContext* o = nullptr; AVCodecContext *ve = nullptr, *ae = nullptr; AVCodecContext* se = nullptr; AVStream* ss = nullptr; AVStream *vs = nullptr, *as = nullptr; AVPacket* pk = av_packet_alloc(); SwrContext* swr = nullptr; AVFrame* af = nullptr; int ret = -1; std::unique_ptr<Compositor> comp; Mixer mix; FrameMaker fm{};
    const J& cv = job["conv"]; bool conv = video && cv.t == J::OBJ; int rw = conv ? (int)cv.num("w", w) & ~1 : w, rh = conv ? (int)cv.num("h", h) & ~1 : h; AVRational rf = conv ? AVRational{(int)cv.num("fn", fps.num), (int)cv.num("fd", fps.den)} : fps; std::unique_ptr<RateChain> rc; AudioCopy ac2; bool acopy = false; AVCodecContext* raw = nullptr;   // 변환: 먼저 rw×rh · rf 로 그린 뒤 필터로 w×h · fps 를 만든다
    do
    {
        int r = avformat_alloc_output_context2(&o, nullptr, fmtOf(cont), part.c_str()); if (r < 0) { setErr("형식 %s: %s", cont.c_str(), averr(r).c_str()); early = false; break; } bool gh = o->oformat->flags & AVFMT_GLOBALHEADER;
        if (video)
        {
            comp = std::make_unique<Compositor>(); comp->depth = ten ? 10 : 8; comp->hq = job.b("hq") || job.b("alpha"); comp->fxDir = job.str("fxDir"); comp->cacheDir = job.str("cacheDir"); if (!comp->init(gpu)) break; ve = openVideoEnc(vname, w, h, fps, av_inv_q(fps), job, ten || vname == "prores_ks", gh, gpu, d3d); if (!ve) break;
            vs = avformat_new_stream(o, nullptr); vs->time_base = ve->time_base; vs->avg_frame_rate = fps; avcodec_parameters_from_context(vs->codecpar, ve); fm.gpu = gpu; fm.comp = comp.get(); fm.w = rw; fm.h = rh; fm.ten = ten || vname == "prores_ks"; fm.d3d = d3d; fm.enc = ve; fm.alpha = ve->pix_fmt == AV_PIX_FMT_YUVA444P10LE;
            if (conv) { raw = avcodec_alloc_context3(nullptr); raw->pix_fmt = fm.alpha || vname == "prores_ks" ? ve->pix_fmt : ten ? AV_PIX_FMT_YUV420P10LE : AV_PIX_FMT_YUV420P; fm.enc = raw; rc = std::make_unique<RateChain>(); rc->inF = raw->pix_fmt; rc->outF = ve->pix_fmt; rc->iw = rw; rc->ih = rh; rc->ow = w; rc->oh = h; rc->fi = rf; rc->fo = fps; rc->mode = cv.str("mode"); rc->lanczos = cv.b("lanczos"); rc->N = N; rc->init(); } if (!fm.init()) break;
        }
        if (audio && !job.str("acopy").empty()) { acopy = ac2.open(job.str("acopy"), o, job.tk("acopyIn"), job.tk("acopyDur", dur)); if (acopy) audio = false; }
        if (audio)
        {
            const char* an = ac == "mp3" ? "libmp3lame" : ac == "opus" ? "libopus" : ac == "flac" ? "flac" : ac == "pcm" ? "pcm_s16le" : ac == "pcm24" ? "pcm_s24le" : "aac"; const AVCodec* c = avcodec_find_encoder_by_name(an); if (!c) { setErr("인코더 없음: %s", an); early = false; break; }
            ae = avcodec_alloc_context3(c); ae->sample_rate = SR; AVChannelLayout st = AV_CHANNEL_LAYOUT_STEREO; av_channel_layout_copy(&ae->ch_layout, &st); const void* sf = nullptr; int nsf = 0; avcodec_get_supported_config(nullptr, c, AV_CODEC_CONFIG_SAMPLE_FORMAT, 0, &sf, &nsf); ae->sample_fmt = nsf ? ((const AVSampleFormat*)sf)[0] : AV_SAMPLE_FMT_FLTP; ae->bit_rate = (int64_t)(job.num("akbps", 192) * 1000); ae->time_base = {1, SR}; if (gh) ae->flags |= AV_CODEC_FLAG_GLOBAL_HEADER;
            if ((r = avcodec_open2(ae, c, nullptr)) < 0) { setErr("%s: %s", an, averr(r).c_str()); early = false; break; } as = avformat_new_stream(o, nullptr); as->time_base = ae->time_base; avcodec_parameters_from_context(as->codecpar, ae); swr_alloc_set_opts2(&swr, &st, ae->sample_fmt, SR, &st, AV_SAMPLE_FMT_FLT, SR, 0, nullptr); swr_init(swr);
        }
        if (!job["subs"].a.empty() && video)
        {
            const AVCodec* c = avcodec_find_encoder(cont == "mkv" ? AV_CODEC_ID_SUBRIP : cont == "webm" ? AV_CODEC_ID_WEBVTT : AV_CODEC_ID_MOV_TEXT); static const char HD[] = "[Script Info]\r\nScriptType: v4.00+\r\nPlayResX: 384\r\nPlayResY: 288\r\n\r\n[V4+ Styles]\r\nFormat: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding\r\nStyle: Default,Arial,16,&Hffffff,&Hffffff,&H0,&H0,0,0,0,0,100,100,0,0,1,1,0,2,10,10,10,1\r\n\r\n[Events]\r\nFormat: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text\r\n";
            if (c) { se = avcodec_alloc_context3(c); se->time_base = {1, 1000}; se->width = w; se->height = h; se->subtitle_header = (uint8_t*)av_mallocz(sizeof HD); memcpy(se->subtitle_header, HD, sizeof HD); se->subtitle_header_size = sizeof HD - 1; if (avcodec_open2(se, c, nullptr) >= 0) { ss = avformat_new_stream(o, nullptr); ss->time_base = {1, 1000}; avcodec_parameters_from_context(ss->codecpar, se); std::string lg = job.str("subLang"); if (!lg.empty()) av_dict_set(&ss->metadata, "language", lg.c_str(), 0); } else avcodec_free_context(&se); }
        }
        size_t sn = 0; auto pushSubs = [&](tick until) { auto& sb = job["subs"].a; while (ss && sn < sb.size()) { tick a = std::max<tick>(0, sb[sn].tk("a") - T0), b = std::min(dur, sb[sn].tk("b") - T0); if (a > until) break; auto& q = sb[sn++]; if (b <= a) continue; std::string t = q.str("t"), e; for (char ch : t) if (ch == '\n') e += "\\N"; else if (ch != '\r') e += ch; AVSubtitle u{}; AVSubtitleRect rc{}; AVSubtitleRect* rp[1] = {&rc}; std::string as2 = "0,0,Default,,0,0,0,," + e; rc.type = SUBTITLE_ASS; rc.ass = as2.data(); u.num_rects = 1; u.rects = rp; u.end_display_time = (uint32_t)av_rescale(b - a, 1000, TPS); std::vector<uint8_t> bf(65536 + e.size() * 2); int k = avcodec_encode_subtitle(se, bf.data(), (int)bf.size(), &u); if (k <= 0) continue; AVPacket* p = av_packet_alloc(); av_new_packet(p, k); memcpy(p->data, bf.data(), k); p->stream_index = ss->index; p->pts = p->dts = av_rescale(a, 1000, TPS); p->duration = av_rescale(b - a, 1000, TPS); p->flags |= AV_PKT_FLAG_KEY; av_packet_rescale_ts(p, {1, 1000}, ss->time_base); av_interleaved_write_frame(o, p); av_packet_free(&p); } };
        for (auto& m : job["meta"].o) if (!m.second.s.empty()) av_dict_set(&o->metadata, m.first.c_str(), m.second.s.c_str(), 0);
        auto& ch = job["chapters"].a; if (!ch.empty()) { o->chapters = (AVChapter**)av_calloc(ch.size(), sizeof(void*)); for (size_t i = 0; i < ch.size(); i++) { tick a = ch[i].tk("t") - T0, b = i + 1 < ch.size() ? ch[i + 1].tk("t") - T0 : dur; if (a < 0 || a >= dur || b <= a) continue; auto* c = (AVChapter*)av_mallocz(sizeof(AVChapter)); c->id = i; c->time_base = {1, 1000}; c->start = av_rescale(a, 1000, TPS); c->end = av_rescale(std::min(b, dur), 1000, TPS); av_dict_set(&c->metadata, "title", ch[i].str("title").c_str(), 0); o->chapters[o->nb_chapters++] = c; } }
        if ((r = avio_open(&o->pb, part.c_str(), AVIO_FLAG_WRITE)) < 0) { setErr("파일을 만들 수 없음: %s", averr(r).c_str()); early = false; break; }
        AVDictionary* mo = nullptr; if (cont == "mp4" || cont == "mov" || cont == "m4a") av_dict_set(&mo, "movflags", "+faststart", 0); r = avformat_write_header(o, &mo); av_dict_free(&mo); if (r < 0) { setErr("머리말: %s", averr(r).c_str()); break; }
        int fs = ae ? (ae->frame_size > 0 ? ae->frame_size : 1024) : 0; std::vector<float> ab((size_t)fs * 2); int64_t apos = 0, a0 = T0 / TPSMP; bool cancel = false, bad = false;
        auto pushAudio = [&](tick until) { if (acopy) { int q = ac2.push(o, pk, until); if (q < 0) setErr("소리 옮기기: %s", averr(q).c_str()); return q >= 0; } while (ae && apos < A && apos * TPSMP <= until) { int n = (int)std::min<int64_t>(fs, A - apos); mix.render(tl, a0 + apos, n, ab.data()); af = av_frame_alloc(); af->format = ae->sample_fmt; av_channel_layout_copy(&af->ch_layout, &ae->ch_layout); af->sample_rate = SR; af->nb_samples = n; av_frame_get_buffer(af, 0); const uint8_t* ip = (uint8_t*)ab.data(); swr_convert(swr, af->extended_data, n, &ip, n); af->pts = apos; apos += n; int q = drain(ae, af, o, as, pk, 0); av_frame_free(&af); if (q < 0) { setErr("소리 인코딩: %s", averr(q).c_str()); return false; } } return true; };
        LARGE_INTEGER qf, q0, q1; QueryPerformanceFrequency(&qf); QueryPerformanceCounter(&q0); int64_t last = -1;
        auto prog = [&](int64_t i) { QueryPerformanceCounter(&q1); double s = (double)(q1.QuadPart - q0.QuadPart) / qf.QuadPart; if ((int64_t)(s * 5) == last) return false; last = (int64_t)(s * 5); char b[96]; snprintf(b, sizeof b, "%s%s|%.1f", vname.c_str(), d3d ? "+gpu" : "", s > 0 ? i / s : 0); return cb && cb(video ? (double)i / N : (double)apos / std::max<int64_t>(1, A), b, user) != 0; };
        if (!video) { while (apos < A) { if (!pushAudio(apos * TPSMP + TPS / 2)) { bad = true; break; } if (prog(0)) { cancel = true; break; } } }
        else if (conv)
        {
            int64_t M = std::max<int64_t>(1, av_rescale_rnd(dur, rf.num, TPS * rf.den, AV_ROUND_NEAR_INF)), k = 0;
            auto give = [&](bool wait) { for (bool w1 = wait; !bad && !cancel; w1 = false) { AVFrame* f = rc->pop(w1); if (!f) { if (!rc->err.empty()) { setErr("%s", rc->err.c_str()); early = false; bad = true; } else if (prog(k)) cancel = true; return; } r = drain(ve, f, o, vs, pk, 1); av_frame_free(&f); if (r < 0) { setErr("%s: %s", vname.c_str(), averr(r).c_str()); bad = true; return; } tick t = av_rescale(k, TPS * fps.den, fps.num); if (++k > 60) early = false; if (!pushAudio(t)) { bad = true; early = false; return; } } };
            for (int64_t i = 0; i < M && !bad && !cancel; i++) { auto g = comp->render(tl, std::min(T0 + av_rescale(i, TPS * rf.den, rf.num), std::max<tick>(0, tl.dur - 1)), rw, rh); if (!g) { bad = true; break; } comp->useProxy = false; AVFrame* f = fm.push(*g, i); if (!f && fm.alpha) { bad = true; break; } if (f) rc->push(f); while (rc->full() && !bad && !cancel) give(true); give(false); }
            if (!bad && !cancel) { while (AVFrame* f = fm.pull()) rc->push(f); rc->end(); while (rc->busy() && !bad && !cancel) give(true); fm.gpu = nullptr; } if (!bad && !cancel && k != N) { setErr("프레임 수가 맞지 않음 (%lld / %lld)", (long long)k, (long long)N); early = false; bad = true; }
        }
        else for (int64_t i = 0; i < N; i++)
        {
            tick t = T0 + av_rescale(i, TPS * fps.den, fps.num); auto g = comp->render(tl, std::min(t, std::max<tick>(0, tl.dur - 1)), w, h); if (!g) { bad = true; break; } comp->useProxy = false; AVFrame* f = fm.push(*g, i); if (!f && (d3d || fm.alpha)) { bad = true; break; }
            if (f) { if (f->pts == 0) f->pict_type = AV_PICTURE_TYPE_NONE; r = drain(ve, f, o, vs, pk, 1); av_frame_free(&f); if (r < 0) { setErr("%s: %s", vname.c_str(), averr(r).c_str()); bad = true; break; } }
            if (!pushAudio(t - T0)) { bad = true; early = false; break; } pushSubs(t - T0 + TPS); if (i > 60) early = false; if (prog(i + 1)) { cancel = true; break; }
        }
        if (!cancel && !bad) { while (AVFrame* f = fm.gpu ? fm.pull() : nullptr) { r = drain(ve, f, o, vs, pk, 1); av_frame_free(&f); if (r < 0) { bad = true; setErr("%s: %s", vname.c_str(), averr(r).c_str()); break; } } if (!bad && !pushAudio(INT64_MAX)) bad = true; }
        if (!cancel && !bad) { if (ve && (r = drain(ve, nullptr, o, vs, pk, 1)) < 0) bad = true; if (ae && (r = drain(ae, nullptr, o, as, pk, 0)) < 0) bad = true; if (!bad && (r = av_write_trailer(o)) < 0) bad = true; if (bad) setErr("마무리: %s", averr(r).c_str()); }
        if (cancel) { ret = 1; early = false; break; } if (bad) break; QueryPerformanceCounter(&q1); double s = (double)(q1.QuadPart - q0.QuadPart) / qf.QuadPart; char b[256]; snprintf(b, sizeof b, "{\"encoder\":\"%s\",\"zeroCopy\":%s,\"frames\":%lld,\"seconds\":%.3f,\"fps\":%.1f,\"gpu\":", vname.c_str(), d3d ? "true" : "false", (long long)(video ? N : 0), s, video && s > 0 ? N / s : 0); gInfo = b + jesc(gpu ? gpu->name : "") + ",\"audio\":" + jesc(acopy ? "copy" : ae ? ac : "none") + (rc ? ",\"threads\":" + std::to_string(rc->T) : "") + "}"; ret = 0;
    } while (false);
    rc.reset(); avcodec_free_context(&raw); av_packet_free(&pk); swr_free(&swr); avcodec_free_context(&ve); avcodec_free_context(&ae); avcodec_free_context(&se); if (o) { avio_closep(&o->pb); avformat_free_context(o); } return ret;
}
int exportTimeline(const J& job, ProgressFn cb, void* user)
{
    auto tl = Timeline::parse(job["timeline"]); if (!tl) return -1; if (job.b("alpha")) tl->bg = 0; std::string out = job.str("out"), part = outPart(out), vc = job.str("vcodec", "h264"); bool ten = job.b("ten"); int r = -1; bool early = true; std::string first;
    if (vc == "none") { r = runOnce(job, *tl, "", false, false, nullptr, part, cb, user, early); }
    else
    {
        auto gpu = Gpu::create(gOpts.adapter, job.b("warp")); if (!gpu) return -1; gpu->poolCap = 128u << 20; bool done = false;
        for (auto& n : encoderOrder(vc, job.str("encoder", "auto"), gpu->vendor))
        {
            bool sw = n.compare(0, 3, "lib") == 0 || n == "prores_ks"; UINT need = n.find("nvenc") != std::string::npos ? 0x10DE : n.find("amf") != std::string::npos ? 0x1002 : 0;   // 그리는 GPU 와 인코더가 같은 회사일 때만 GPU 안에서 바로 넘긴다. QSV 는 시스템 메모리로
            for (int z = !sw && gpu->avdev && need && gpu->vendor == need && !job.b("noZeroCopy") && job["conv"].t != J::OBJ ? 1 : 0; z >= 0; z--) { r = runOnce(job, *tl, n, z == 1, ten, gpu, part, cb, user, early); if (r >= 0 || !early) { done = true; break; } logf("내보내기: %s%s 실패 → 다음 (%s)", n.c_str(), z ? " (GPU 직결)" : "", lastErr().c_str()); if (first.empty()) first = lastErr(); }
            if (done) break;
        }
        if (r < 0 && !first.empty() && early) setErr("%s", first.c_str());
    }
    if (r != 0) { DeleteFileW(wide(part).c_str()); return r; } return outDone(part, out, job.b("fresh")) ? 0 : -1;
}
int makeProxy(const J& job, ProgressFn cb, void* user)
{
    std::string src = job.str("src"), out = job.str("out"), part = outPart(out); int H = (int)job.num("h", 540); auto gpu = Gpu::create(gOpts.adapter, false); if (!gpu) return -1; Compositor comp; if (!comp.init(gpu)) return -1; int ret = -1;
    for (int attempt = 0; attempt < 6 && ret < 0; attempt++)
    {
        VideoReader rd; if (!rd.open(gpu, src)) { setErr("%s", rd.openErr.c_str()); return -1; } rd.state = 1; auto* cp = rd.st->codecpar; double sw = cp->width * rd.par, sh = cp->height; if (rd.rot % 180) std::swap(sw, sh); int h = std::min(H, (int)sh) & ~1, w = std::max(2, (int)std::lround(sw * h / sh)) & ~1; auto order = encoderOrder("h264", job.str("encoder", "auto"), gpu->vendor); if (attempt >= (int)order.size()) break; std::string n = order[attempt]; bool d3d = gpu->avdev && ((n == "h264_amf" && gpu->vendor == 0x1002) || (n == "h264_nvenc" && gpu->vendor == 0x10DE));
        J o; o.t = J::OBJ; auto num = [&](const char* k, double v) { J x; x.t = J::NUM; x.d = v; o.o.push_back({k, x}); }; num("q", 24); num("speed", 0); num("gop", 12); AVRational fr{(int)std::lround(1000.0 * TPS / rd.frameDur), 1000}, tb{1, 90000};
        AVCodecContext* e = openVideoEnc(n, w, h, fr, tb, o, false, true, gpu, d3d); if (!e) continue; AVFormatContext* f = nullptr; avformat_alloc_output_context2(&f, nullptr, "matroska", part.c_str()); AVStream* st = avformat_new_stream(f, nullptr); st->time_base = tb; avcodec_parameters_from_context(st->codecpar, e); AVPacket* pk = av_packet_alloc(); f->avoid_negative_ts = AVFMT_AVOID_NEG_TS_DISABLED; bool ok = avio_open(&f->pb, part.c_str(), AVIO_FLAG_WRITE) >= 0 && avformat_write_header(f, nullptr) >= 0; bool cancel = false; double total = f && rd.fmt->duration > 0 ? (double)rd.fmt->duration / AV_TIME_BASE : 1;
        FrameMaker fm{}; fm.gpu = gpu; fm.comp = &comp; fm.w = w; fm.h = h; fm.ten = false; fm.d3d = d3d; fm.enc = e; ok = ok && fm.init(); Clip c; c.opacity.v = 1; c.scale.v = 1; c.fit = 2; int64_t cnt = 0, lastPts = INT64_MIN; int r = 0;
        while (ok) { FrameP g = rd.nextFrame(); if (!g) break; int64_t p = av_rescale_q(g->pts, TB_TICK, tb); if (p <= lastPts) p = lastPts + 1; lastPts = p; auto t = comp.place(g, rd.rot, rd.par, c, 0, w, h, h, nullptr); if (!t) { ok = false; break; } AVFrame* a = fm.push(*t, p); if (a) { r = drain(e, a, f, st, pk, 0); av_frame_free(&a); if (r < 0) { ok = false; break; } } else if (d3d) { ok = false; break; } if (++cnt % 30 == 0 && cb && cb(std::min(1.0, sec(g->pts) / total), n.c_str(), user)) { cancel = true; break; } }
        while (ok && !cancel) { AVFrame* a = fm.pull(); if (!a) break; r = drain(e, a, f, st, pk, 0); av_frame_free(&a); if (r < 0) ok = false; } if (ok && !cancel) ok = cnt > 0 && drain(e, nullptr, f, st, pk, 0) >= 0 && av_write_trailer(f) >= 0;
        av_packet_free(&pk); avcodec_free_context(&e); avio_closep(&f->pb); avformat_free_context(f); if (cancel) { ret = 1; break; } if (ok) { ret = 0; gInfo = "{\"encoder\":\"" + n + "\",\"frames\":" + std::to_string(cnt) + "}"; }
    }
    if (ret != 0) { DeleteFileW(wide(part).c_str()); return ret; } return outDone(part, out) ? 0 : -1;
}
// ── 하드웨어 감지: 실제로 몇 장 인코딩하고, 그 결과를 제조사 디코더로 풀어 본다 ──
static bool tryEnc(const std::string& n, bool ten, std::vector<AVPacket*>* keep, AVCodecParameters* par)
{
    J o; o.t = J::OBJ; int w = 1280, h = 720; AVCodecContext* e = openVideoEnc(n, w, h, {30, 1}, {1, 30}, o, ten, keep != nullptr, nullptr, false); if (!e) return false; int got = 0; AVPacket* p = av_packet_alloc();
    auto rx = [&] { while (avcodec_receive_packet(e, p) >= 0) { got++; if (keep) keep->push_back(av_packet_clone(p)); av_packet_unref(p); } }; bool bad = false;
    for (int i = 0; i < 12 && !bad; i++) { AVFrame* f = av_frame_alloc(); f->format = e->pix_fmt; f->width = w; f->height = h; f->pts = i; av_frame_get_buffer(f, 0); int planes = av_pix_fmt_count_planes(e->pix_fmt); for (int k = 0; k < planes; k++) { int rows = k ? h / 2 : h; for (int y = 0; y < rows; y++) memset(f->data[k] + (size_t)y * f->linesize[k], ten && planes == 3 ? 1 : 64 + (y + i * 8) % 64, std::abs(f->linesize[k])); } int r = avcodec_send_frame(e, f); av_frame_free(&f); if (r < 0) bad = true; rx(); }
    if (!bad) { avcodec_send_frame(e, nullptr); rx(); } if (par) avcodec_parameters_from_context(par, e); av_packet_free(&p); avcodec_free_context(&e); return got > 0 && !bad;
}
static bool tryDec(const char* name, const std::vector<AVPacket*>& pk, const AVCodecParameters* par)
{
    const AVCodec* c = avcodec_find_decoder_by_name(name); if (!c || pk.empty()) return false; AVCodecContext* d = avcodec_alloc_context3(c); avcodec_parameters_to_context(d, par); d->pkt_timebase = {1, 30}; d->get_format = [](AVCodecContext*, const AVPixelFormat* f) { for (auto* p = f; *p != AV_PIX_FMT_NONE; p++) if (!(av_pix_fmt_desc_get(*p)->flags & AV_PIX_FMT_FLAG_HWACCEL)) return *p; return f[0]; };
    bool ok = false; if (avcodec_open2(d, c, nullptr) >= 0) { AVFrame* f = av_frame_alloc(); for (size_t i = 0; i <= pk.size() && !ok; i++) { avcodec_send_packet(d, i < pk.size() ? pk[i] : nullptr); while (avcodec_receive_frame(d, f) >= 0) { ok = f->width == 1280 && f->data[0]; av_frame_unref(f); } } av_frame_free(&f); } avcodec_free_context(&d); return ok;
}
std::string detectHw(const J&)
{
    std::string r = "{\"gpus\":" + gpuList() + ",\"enc\":{"; const char* codecs[] = {"h264", "hevc", "av1"}; 
#ifdef __linux__
    const char* v[] = {"nvenc"};
#else
    const char* v[] = {"nvenc", "amf", "qsv"};
#endif
    bool first = true; std::map<std::string, std::vector<AVPacket*>> streams; std::map<std::string, AVCodecParameters*> pars; std::mutex mu; std::map<std::string, bool> res; std::vector<std::thread> th;
    for (auto* x : v) for (auto* c : codecs) th.emplace_back([&, x, c] { { std::string n = std::string(c) + "_" + x; bool ok = tryEnc(n, false, nullptr, nullptr); bool t10 = ok && c[0] != 'h' ? tryEnc(n, true, nullptr, nullptr) : ok && !strcmp(c, "hevc") && tryEnc(n, true, nullptr, nullptr); std::lock_guard<std::mutex> l(mu); res[n] = ok; res[n + "_10"] = t10; } });
    for (auto& t : th) t.join(); for (auto& k : res) { r += (first ? "\"" : ",\"") + k.first + "\":" + (k.second ? "true" : "false"); first = false; } r += "},\"dec\":{"; first = true;
    std::map<std::string, bool> dr; th.clear();
    for (auto* c : codecs) th.emplace_back([&, c] { auto* p = avcodec_parameters_alloc(); std::vector<AVPacket*> k; bool ok = tryEnc(encoderOrder(c, "sw", 0).back(), false, &k, p); for (auto* s : v[0] == v[sizeof v / sizeof *v - 1] ? std::vector<const char*>{"cuvid"} : std::vector<const char*>{"cuvid", "amf", "qsv"}) { std::string n = std::string(c) + "_" + s; bool d = ok && tryDec(n.c_str(), k, p); std::lock_guard<std::mutex> l(mu); dr[n] = d; } for (auto*& q : k) av_packet_free(&q); avcodec_parameters_free(&p); });
    for (auto& t : th) t.join(); for (auto& k : dr) { r += (first ? "\"" : ",\"") + k.first + "\":" + (k.second ? "true" : "false"); first = false; }
    r += "},\"d3d11va\":{"; first = true;
#ifndef __linux__
    auto g = Gpu::create(gOpts.adapter, false); ComPtr<ID3D11VideoDevice> vd; if (g && !g->warp && SUCCEEDED(g->dev.As(&vd)))
    {
        struct { const char* n; GUID g; DXGI_FORMAT f; } P[] = {{"h264", {0x1b81be68, 0xa0c7, 0x11d3, {0xb9, 0x84, 0, 0xc0, 0x4f, 0x2e, 0x73, 0xc5}}, DXGI_FORMAT_NV12}, {"hevc", {0x5b11d51b, 0x2f4c, 0x4452, {0xbc, 0xc3, 0x09, 0xf2, 0xa1, 0x16, 0x0c, 0xc0}}, DXGI_FORMAT_NV12}, {"hevc_10", {0x107af0e0, 0xef1a, 0x4d19, {0xab, 0xa8, 0x67, 0xa1, 0x63, 0x07, 0x3d, 0x13}}, DXGI_FORMAT_P010}, {"vp9", {0x463707f8, 0xa1d0, 0x4585, {0x87, 0x6d, 0x83, 0xaa, 0x6d, 0x60, 0xb8, 0x9e}}, DXGI_FORMAT_NV12}, {"av1", {0xb8be4ccb, 0xcf53, 0x46ba, {0x8d, 0x59, 0xd6, 0xb8, 0xa6, 0xda, 0x5d, 0x2a}}, DXGI_FORMAT_NV12}};
        for (auto& p : P) { BOOL ok = FALSE; vd->CheckVideoDecoderFormat(&p.g, p.f, &ok); r += (first ? "\"" : ",\"") + std::string(p.n) + "\":" + (ok ? "true" : "false"); first = false; }
    }
#endif
    return r + "}}";
}
