// 내보내는 그림의 시각을 정하고(가변 프레임), 그 시각의 그림을 만든다(화질 · 프레임 올리기)
#pragma once
#include "en.h"
#include <set>
/// 두 그림(한 점 b 바이트)의 차이를 CPU 로
static Diff cpuDiff(const uint8_t* a, const uint8_t* b, int w, int h, int stride, int by, int step)
{
    Diff o; if (!step) step = by; for (int cy = 0; cy < 18; cy++) for (int cx = 0; cx < 32; cx++) { int x0 = cx * w / 32, x1 = (cx + 1) * w / 32, y0 = cy * h / 18, y1 = (cy + 1) * h / 18; double s = 0, ya = 0, yb = 0; int n = 0; for (int y = y0; y < y1; y += 4) for (int x = x0; x < x1; x += 4) { double q = 0; for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++) { size_t k = (size_t)std::min(y + j, h - 1) * stride + (size_t)std::min(x + i, w - 1) * step; if (by == 4) { int m = 0; for (int c = 0; c < 3; c++) m = std::max(m, std::abs(a[k + c] - b[k + c])); q += m; ya += a[k + 1]; yb += b[k + 1]; } else if (by == 1) { q += std::abs(a[k] - b[k]); ya += a[k]; yb += b[k]; } else { double u = *(const uint16_t*)(a + k), v = *(const uint16_t*)(b + k); double z = by == 8 ? 255 / 15360.0 : 1 / 4.0; q += std::fabs(u - v) * z; ya += u * z; yb += v * z; } } q /= 16; s += q; o.fine = std::max(o.fine, q); n++; } if (!n) continue; o.mean += s / n / 576; o.moving += s / n > 2 ? 1 / 576. : 0; o.cell = std::max(o.cell, s / n); o.scene += std::fabs(ya - yb) / n / 16 / 576; } return o;
}
/// 언제 그림을 쓸지. 0 일정하게 · 1 똑같은 화면 빼기 · 2 움직임에 맞춰 · 3 시각 목록대로 (구간마다 · 원본 그대로)
struct Vfr
{
    int mode = 0; tick gap = TPS * 10, lastT = -1; double calm = 1.2, move = 5; int d = 1, maxD = 1, quiet = 0; int64_t lastI = -1, dropped = 0; std::vector<tick> list;
    void init(const J& o, AVRational fps) { std::string m = o.str("mode"); mode = m == "drop" ? 1 : m == "motion" ? 2 : m == "list" ? 3 : 0; gap = (tick)(o.num("gap", 10) * TPS); double mn = std::max(0.5, o.num("min", 10)); maxD = std::max(1, (int)std::floor(av_q2d(fps) / mn + 1e-6)); int s = (int)o.num("sens", 1); calm = s == 0 ? 2.4 : s == 2 ? .6 : 1.2; move = s == 0 ? 9 : s == 2 ? 2.5 : 5; }
    bool need() const { return mode == 1 || mode == 2; }
    /// 이 그림을 쓸까. f: 마지막으로 쓴 그림과의 차이
    bool keep(int64_t i, tick t, const Diff& f)
    {
        if (lastI < 0) { lastI = i; lastT = t; return true; } bool k; if (mode == 1) k = !f.same() || t - lastT >= gap;
        else { int64_t n = i - lastI; double per = f.cell / std::max<int64_t>(1, n); if (f.cell >= move) { k = true; d = 1; quiet = 0; } else if (n >= d) { k = true; quiet = per < calm ? quiet + 1 : 0; if (quiet * d >= 6 || (quiet && d > 1)) { d = std::min(maxD, d * 2); quiet = 0; } } else k = false; }   // 움직이기 시작하면 바로 촘촘하게, 잠잠해지면 반씩 느리게
        if (k) { lastI = i; lastT = t; } else dropped++; return k;
    }
};
/// 영상 파일의 프레임 시각 (풀지 않고 꾸러미만 읽는다), 원본의 처음부터
inline bool frameTimes(const std::string& path, std::vector<tick>& o)
{
    AVFormatContext* f = nullptr; if (avformat_open_input(&f, path.c_str(), nullptr, nullptr) < 0) return false; avformat_find_stream_info(f, nullptr); int si = av_find_best_stream(f, AVMEDIA_TYPE_VIDEO, -1, -1, nullptr, 0); if (si < 0) { avformat_close_input(&f); return false; } for (unsigned i = 0; i < f->nb_streams; i++) if ((int)i != si) f->streams[i]->discard = AVDISCARD_ALL; tick s0 = f->start_time == AV_NOPTS_VALUE ? 0 : av_rescale(f->start_time, TPS, AV_TIME_BASE); AVPacket* p = av_packet_alloc();
    while (av_read_frame(f, p) >= 0) { if (p->stream_index == si && p->pts != AV_NOPTS_VALUE && !(p->flags & AV_PKT_FLAG_DISCARD)) o.push_back(av_rescale_q(p->pts, f->streams[si]->time_base, TB_TICK) - s0); av_packet_unref(p); } av_packet_free(&p); avformat_close_input(&f); std::sort(o.begin(), o.end()); o.erase(std::unique(o.begin(), o.end()), o.end()); return !o.empty();
}
/// 시각 목록: 구간마다 정한 속도(list: a, b, fn, fd) 와, 나머지는 fps. source 면 맨 아래 영상 트랙의 클립이 원본에서 그림을 바꾸는 바로 그때마다
inline bool makeTimes(const J& v, const Timeline& tl, tick T0, tick T1, AVRational fps, std::vector<tick>& o)
{
    std::set<tick> s; auto fill = [&](tick a, tick b, AVRational r) { a = std::max(a, T0); b = std::min(b, T1); if (r.num <= 0 || r.den <= 0) r = fps; for (int64_t i = 0;; i++) { tick t = a + av_rescale(i, TPS * r.den, r.num); if (t >= b) break; s.insert(t); } };
    if (v.str("mode") == "source") { std::map<std::string, std::vector<tick>> ft; tick at = T0; for (auto& tr : tl.tracks) { if (!tr.video || tr.hide) continue; for (auto& c : tr.clips) { if (c.end() <= T0 || c.start >= T1) continue; if (c.start > at) fill(at, c.start, fps); at = std::max(at, c.end()); if (c.type != Clip::VIDEO) { fill(c.start, c.end(), fps); continue; } auto& f = ft[c.src]; if (f.empty() && !frameTimes(c.src, f)) { fill(c.start, c.end(), fps); continue; } s.insert(std::max(T0, c.start)); tick len = (tick)(c.dur * c.speed); for (tick q : f) { if (q <= c.in || q >= c.in + len) continue; double l = c.rev ? (double)(c.in + len - q) : (double)(q - c.in); tick t = c.start + (tick)std::llround(l / c.speed); if (t > T0 && t < std::min(T1, c.end())) s.insert(t); } } break; } if (at < T1) fill(at, T1, fps); }
    else { tick at = T0; std::vector<std::pair<std::pair<tick, tick>, AVRational>> l; for (auto& x : v["list"].a) l.push_back({{x.tk("a"), x.tk("b")}, AVRational{(int)x.num("fn"), (int)x.num("fd", 1)}}); std::sort(l.begin(), l.end(), [](auto& a, auto& b) { return a.first.first < b.first.first; }); for (auto& x : l) { tick a = std::max(at, x.first.first), b = std::min(T1, x.first.second); if (b <= a) continue; if (a > at) fill(at, a, fps); fill(a, b, x.second); at = b; } if (at < T1) fill(at, T1, fps); }
    tick last = T0 - TPS; for (tick t : s) { if (t - last < TPS / 1000) continue; o.push_back(t - T0); last = t; } return !o.empty();   // 1000분의 1초보다 촘촘하면 어떤 형식에서도 겹친다
}
/// 내보낼 시각 → 그림. 원본 격자(rf)의 장을 그리고, 필요하면 사이를 만든다
struct Play
{
    const Timeline& tl; Compositor* c; Enhancer* e; int rw, rh, W, H; tick T0; AVRational rf; int64_t M; bool grid; std::map<int64_t, GP> fr; std::map<int64_t, Diff> df; int64_t made = 0, real = 0, cuts = 0, rep = 0; bool upFirst = true; int64_t hudA = -1, hudB = -1;
    GP shot(tick t) { auto g = c->render(tl, std::min(T0 + t, std::max<tick>(0, tl.dur - 1)), rw, rh); c->useProxy = false; return g; }
    std::map<int64_t, GP> sm;   // 늘리기 전의 장들 (앞뒤로 열 장쯤)
    int span() const { return rw * (double)rh > 4e6 ? 5 : 10; }
    GP src(int64_t i) { i = std::max<int64_t>(0, std::min(M - 1, i)); auto& p = sm[i]; if (!p) { p = shot(av_rescale(i, TPS * rf.den, rf.num)); real++; } return p; }
    GP raw(int64_t i) { i = std::max<int64_t>(0, std::min(M - 1, i)); auto& p = fr[i]; if (!p) { p = src(i); if (p && e && upFirst) p = e->upscale(p, W, H); } return p; }
    void sweep(int64_t i) { auto cut = [&](auto& m, int64_t k) { while (!m.empty() && m.begin()->first < k) m.erase(m.begin()); }; cut(fr, i - 5); cut(sm, i - span() - 1); cut(df, i - span() - 1); }
    bool dif(int64_t i, Diff& o) { auto it = df.find(i); if (it != df.end()) { o = it->second; return true; } if (i < 0 || i + 1 >= M) { o = Diff{}; o.mean = o.fine = 255; return true; } GP a = src(i), b = src(i + 1); if (!a || !b || !e->diff(a, b, o)) return false; df[i] = o; return true; }
    /// 배경이 움직이는 동안의 서로 다른 장들을 a · b 에서 바깥으로 번갈아 고른다 (멈춰 있는 동안은 한 장만)
    bool hud(int64_t a, int64_t b)
    {
        Diff z; if (!e->diff(src(a), src(b), z)) return false; e->hudOn = false; if (e->keep <= 0 || z.mean < 2.5 || z.moving < .5) return true; std::vector<GP> f{src(a), src(b)}; int64_t l = a, r = b; bool L = true, R = true; double ml = 0, mr = 0;
        for (int k = 0; k < span() && f.size() < 8 && (L || R); k++) { Diff d; if (R) { if (r + 1 >= M) R = false; else { if (!dif(r, d)) return false; r++; mr += d.mean; if (d.scene > 30) R = false; else if (mr > 4 && d.mean > 1) { f.push_back(src(r)); mr = 0; } } } if (L && f.size() < 8) { if (l <= 0 || l <= a - span()) L = false; else { if (!dif(l - 1, d)) return false; l--; ml += d.mean; if (d.scene > 30) L = false; else if (ml > 4 && d.mean > 1) { f.push_back(src(l)); ml = 0; } } } }
        return e->hudFind(f, upFirst ? W : rw, upFirst ? H : rh);
    }
    GP fin(GP g) { return g && e && !upFirst ? e->upscale(g, W, H) : g; }
    GP at(tick t)
    {
        if (!e) return shot(t); if (!grid) return fin(upFirst ? e->upscale(shot(t), W, H) : shot(t)); double x = sec(t) * rf.num / rf.den; int64_t i = (int64_t)std::floor(x + 1e-4); double f = x - i; sweep(i); if (i >= M - 1) return fin(raw(M - 1)); if (e->fi.empty() || f < .004) return fin(raw(i)); if (f > .996) return fin(raw(i + 1));
        Diff d; int64_t a = i, b = i + 1; if (!dif(i, d)) return nullptr;
        if (d.same()) { rep++; while (b < M - 1 && b - i < 4) { Diff q; if (!dif(b, q)) return nullptr; if (!q.same()) break; b++; } b++; if (b - i > 4 || b > M - 1) return fin(raw(i)); }   // 되풀이한 장: 다음 새 장까지를 한 간격으로 본다 (애니메이션의 2장 · 3장 찍기)
        { Diff q; while (a > 0 && b - a < 5) { if (!dif(a - 1, q)) return nullptr; if (!q.same()) break; a--; } if (a > 0 && dif(a - 1, q) && q.same()) a = i; }   // 오래 멈춰 있다가 움직이면 마지막 간격에서만 움직인다
        Diff z = d; if (b - a > 1) { if (!e->diff(src(a), src(b), z)) return nullptr; if (z.same()) return fin(raw(i)); }
        if (z.scene > 11) { Diff p, n; double s = 0; if (a > 0 && dif(a - 1, p)) s = std::max(s, p.scene); if (b < M - 1 && dif(b, n)) s = std::max(s, n.scene); if (z.scene > 30 || z.scene > 3.5 * (s + 1)) { cuts++; return fin(raw(i)); } }   // 장면이 바뀌는 곳은 섞지 않는다
        made++; if (a != hudA || b != hudB) { hudA = a; hudB = b; if (!hud(a, b)) return nullptr; } return fin(e->between(raw(a), a, raw(b), b, (float)((x - a) / (b - a)), z));
    }
};
