#include "en.h"
#include <cstdarg>
#include <cstdio>
#ifdef __linux__
#include <sys/stat.h>
#endif
Opts gOpts; Counters gCnt;
static thread_local std::string tErr; static std::mutex logMu; wpath gLogPath;
void setErr(const char* fmt, ...) { char b[2048]; va_list a; va_start(a, fmt); vsnprintf(b, sizeof b, fmt, a); va_end(a); tErr = b; logf("%s", b); }
const std::string& lastErr() { return tErr; }
void logf(const char* fmt, ...)
{
    char b[2048]; va_list a; va_start(a, fmt); vsnprintf(b, sizeof b, fmt, a); va_end(a);
    std::lock_guard<std::mutex> g(logMu);
    if (gLogPath.empty()) return;
#ifdef __linux__
    struct stat st; if (!stat(gLogPath.c_str(), &st) && st.st_size > 1000000) rename(gLogPath.c_str(), (gLogPath + ".old").c_str()); FILE* f = fopen(gLogPath.c_str(), "ab"); if (!f) return; time_t t = time(nullptr); tm s; localtime_r(&t, &s); fprintf(f, "%02d-%02d %02d:%02d:%02d %s\n", s.tm_mon + 1, s.tm_mday, s.tm_hour, s.tm_min, s.tm_sec, b); fclose(f);
#else
    WIN32_FILE_ATTRIBUTE_DATA fa; if (GetFileAttributesExW(gLogPath.c_str(), GetFileExInfoStandard, &fa) && fa.nFileSizeLow > 1000000) MoveFileExW(gLogPath.c_str(), (gLogPath + L".old").c_str(), MOVEFILE_REPLACE_EXISTING);
    FILE* f = _wfsopen(gLogPath.c_str(), L"ab", _SH_DENYNO); if (!f) return;
    SYSTEMTIME s; GetLocalTime(&s); fprintf(f, "%02d-%02d %02d:%02d:%02d.%03d %s\r\n", s.wMonth, s.wDay, s.wHour, s.wMinute, s.wSecond, s.wMilliseconds, b); fclose(f);
#endif
}
std::string averr(int e) { char b[128]; av_strerror(e, b, sizeof b); return b; }
std::string hrStr(HRESULT hr) { char b[32]; snprintf(b, sizeof b, "0x%08lX", (unsigned long)hr); return b; }
#ifdef __linux__
wpath wide(const std::string& s) { return s; }
#else
std::wstring wide(const std::string& s) { int n = MultiByteToWideChar(CP_UTF8, 0, s.data(), (int)s.size(), nullptr, 0); std::wstring w(n, 0); MultiByteToWideChar(CP_UTF8, 0, s.data(), (int)s.size(), &w[0], n); return w; }
std::string utf8(const wchar_t* s) { int n = WideCharToMultiByte(CP_UTF8, 0, s, -1, nullptr, 0, nullptr, nullptr); std::string r(n > 0 ? n - 1 : 0, 0); if (n > 1) WideCharToMultiByte(CP_UTF8, 0, s, -1, &r[0], n, nullptr, nullptr); return r; }
#endif

// ── JSON ──
static const J jnul;
const J& J::operator[](const char* k) const { for (auto& p : o) if (p.first == k) return p.second; return jnul; }
struct JP
{
    const char* p; int depth = 0;
    void ws() { while (*p == ' ' || *p == '\n' || *p == '\r' || *p == '\t') p++; }
    static void u8(std::string& s, unsigned c) { if (c < 0x80) s += (char)c; else if (c < 0x800) { s += (char)(0xC0 | c >> 6); s += (char)(0x80 | c & 63); } else if (c < 0x10000) { s += (char)(0xE0 | c >> 12); s += (char)(0x80 | c >> 6 & 63); s += (char)(0x80 | c & 63); } else { s += (char)(0xF0 | c >> 18); s += (char)(0x80 | c >> 12 & 63); s += (char)(0x80 | c >> 6 & 63); s += (char)(0x80 | c & 63); } }
    bool hex4(unsigned& c) { c = 0; for (int i = 0; i < 4; i++) { char h = *p++; int v = h >= '0' && h <= '9' ? h - '0' : (h | 32) >= 'a' && (h | 32) <= 'f' ? (h | 32) - 'a' + 10 : -1; if (v < 0) return false; c = c * 16 + v; } return true; }
    bool str(std::string& s)
    {
        if (*p++ != '"') return false;
        for (; *p != '"'; )
        {
            if (!*p) return false;
            if (*p != '\\') { s += *p++; continue; }
            p++; char c = *p++;
            switch (c) { case 'n': s += '\n'; break; case 't': s += '\t'; break; case 'r': s += '\r'; break; case 'b': s += '\b'; break; case 'f': s += '\f'; break;
            case 'u': { unsigned a; if (!hex4(a)) return false; if (a >= 0xD800 && a < 0xDC00 && p[0] == '\\' && p[1] == 'u') { p += 2; unsigned b; if (!hex4(b)) return false; a = 0x10000 + ((a - 0xD800) << 10) + (b - 0xDC00); } u8(s, a); break; }
            case 0: return false; default: s += c; }
        }
        p++; return true;
    }
    bool val(J& v)
    {
        if (++depth > 64) return false;
        ws(); bool ok = true;
        if (*p == '{')
        {
            v.t = J::OBJ; p++; ws(); if (*p == '}') p++;
            else for (;;) { ws(); v.o.emplace_back(); if (!str(v.o.back().first)) return false; ws(); if (*p++ != ':') return false; if (!val(v.o.back().second)) return false; ws(); if (*p == ',') { p++; continue; } if (*p++ == '}') break; return false; }
        }
        else if (*p == '[')
        {
            v.t = J::ARR; p++; ws(); if (*p == ']') p++;
            else for (;;) { v.a.emplace_back(); if (!val(v.a.back())) return false; ws(); if (*p == ',') { p++; continue; } if (*p++ == ']') break; return false; }
        }
        else if (*p == '"') { v.t = J::STR; ok = str(v.s); }
        else if (!strncmp(p, "true", 4)) { v.t = J::BOOL; v.d = 1; p += 4; }
        else if (!strncmp(p, "false", 5)) { v.t = J::BOOL; p += 5; }
        else if (!strncmp(p, "null", 4)) p += 4;
        else { char* e; v.t = J::NUM; v.d = strtod(p, &e); ok = e != p; p = e; }
        depth--; return ok;
    }
};
bool J::parse(const char* s, J& out) { JP p{s}; if (!p.val(out)) { setErr("JSON"); return false; } return true; }
std::string jesc(const std::string& s) { std::string r = "\""; for (unsigned char c : s) { if (c == '"' || c == '\\') { r += '\\'; r += c; } else if (c == '\n') r += "\\n"; else if (c < 32) { char b[8]; snprintf(b, 8, "\\u%04x", c); r += b; } else r += c; } return r + "\""; }

// ── 타임라인 읽기 ──
float Param::at(tick t) const
{
    if (k.empty()) return v;
    if (t <= k.front().t) return k.front().v;
    if (t >= k.back().t) return k.back().v;
    size_t i = std::upper_bound(k.begin(), k.end(), t, [](tick a, const Kf& b) { return a < b.t; }) - k.begin();
    const Kf &a = k[i - 1], &b = k[i]; float u = (float)((double)(t - a.t) / (double)std::max<tick>(1, b.t - a.t));
    switch (a.ease) { case 1: u = u * u * (3 - 2 * u); break; case 2: u = 0; break; case 3: u = u * u; break; case 4: u = 1 - (1 - u) * (1 - u); break; }
    return a.v + (b.v - a.v) * u;
}
void Param::read(const J& j, const char* key, float def)
{
    v = def; k.clear(); const J& x = j[key];
    if (x.t == J::NUM || x.t == J::BOOL) v = (float)x.d;
    else if (x.t == J::ARR) { for (auto& e : x.a) if (e.a.size() >= 2) k.push_back({(tick)std::llround(e.a[0].d), (float)e.a[1].d, e.a.size() > 2 ? (int)e.a[2].d : 0}); std::stable_sort(k.begin(), k.end(), [](const Kf& a, const Kf& b) { return a.t < b.t; }); if (!k.empty()) v = k[0].v; }
}
static uint32_t col(const J& j, const char* k, uint32_t def) { const J& v = j[k]; if (v.t == J::NUM) return (uint32_t)(int64_t)v.d; if (v.t == J::STR && v.s.size() >= 7) { uint32_t c = (uint32_t)strtoul(v.s.c_str() + 1, nullptr, 16); return v.s.size() == 7 ? 0xFF000000 | c : c; } return def; }
std::string TextStyle::key() const { char b[256]; snprintf(b, sizeof b, "|%g|%08x|%08x|%08x|%08x|%g|%g|%g|%g|%d%d%d%d|%g|%g", size, color, outline, box, shadow, outlineW, shadowD, spacing, lineH, bold, italic, align, valign, boxPad, maxW); return text + "|" + font + b + (anim ? "|" + std::to_string(anim) + "|" + std::to_string(vis) + "|" + std::to_string(color2) : "") + (fancy() ? fancyKey() : ""); }
std::string TextStyle::fancyKey() const { char b[160]; snprintf(b, sizeof b, "|F%g|%.4f|%g|%g|%08x|%08x|%d%d", l2, prog, barW, boxR, color3, barC, bar, band); return b; }
void readText(const J& x, TextStyle& s) { s.text = x.str("text"); s.font = x.str("font", "Malgun Gothic"); s.size = (float)x.num("size", 6); s.color = col(x, "color", 0xFFFFFFFF); s.outline = col(x, "outline", 0xFF000000); s.box = col(x, "box", 0); s.shadow = col(x, "shadow", 0); s.outlineW = (float)x.num("outlineW", 0.4); s.shadowD = (float)x.num("shadowD", 0); s.spacing = (float)x.num("spacing"); s.lineH = (float)x.num("lineH", 1.2); s.bold = x.b("bold"); s.italic = x.b("italic"); s.align = (int)x.num("align", 1); s.boxPad = (float)x.num("boxPad", 1); s.valign = (int)x.num("valign", 1); s.maxW = (float)x.num("maxW", 90); s.anim = (int)x.num("anim"); s.animT = (float)x.num("animT"); s.animO = (float)x.num("animO"); s.l2 = (float)std::max(0.0, std::min(4.0, x.num("l2"))); s.color3 = col(x, "color3", s.color); s.bar = (int)x.num("bar"); s.barC = col(x, "barC", 0xFFFFFFFF); s.barW = (float)x.num("barW", 0.7); s.boxR = (float)x.num("boxR", -1); s.band = x.b("band"); s.hold = x.b("hold"); s.color2 = col(x, "color2", 0xFFFFD84A); for (auto& q : x["wt"].a) if (q.a.size() == 2) s.wt.push_back({(int)q.a[0].d, q.a[1].d}); }
std::shared_ptr<Timeline> Timeline::parse(const char* json)
{
    J j; if (!J::parse(json, j)) return nullptr; return parse(j);
}
std::shared_ptr<Timeline> Timeline::parse(const J& j) { std::map<int64_t, std::shared_ptr<Timeline>> done; return parse(j, j["seqs"], done, 0); }
std::shared_ptr<Timeline> Timeline::parse(const J& j, const J& seqs, std::map<int64_t, std::shared_ptr<Timeline>>& done, int depth)
{
    auto tl = std::make_shared<Timeline>();
    tl->w = std::max(16, (int)j.num("w", 1920)); tl->h = std::max(16, (int)j.num("h", 1080)); tl->fn = std::max(1, (int)j.num("fn", 30)); tl->fd = std::max(1, (int)j.num("fd", 1));
    tl->bg = col(j, "bg", 0xFF000000); tl->master = (float)j.num("master", 1); tl->limiter = j.b("limiter", true);
    for (auto& jt : j["tracks"].a)
    {
        tl->tracks.emplace_back(); Track& tr = tl->tracks.back(); tr.id = (int64_t)jt.num("id"); tr.video = jt.b("video", true); tr.mute = jt.b("mute"); tr.hide = jt.b("hide"); tr.vol.read(jt, "vol", 1); tr.pan.read(jt, "pan", 0);
        const J& d = jt["dsp"]; if (d.t == J::OBJ) { tr.dsp.on = d.b("on", true); tr.dsp.low = (float)d.num("low"); tr.dsp.mid = (float)d.num("mid"); tr.dsp.high = (float)d.num("high"); tr.dsp.midF = (float)d.num("midF", 1000); tr.dsp.comp = (float)d.num("comp"); tr.dsp.gate = (float)d.num("gate"); }
        tr.clips.reserve(jt["clips"].a.size());
        for (auto& c : jt["clips"].a)
        {
            tr.clips.emplace_back(); Clip& k = tr.clips.back(); std::string ty = c.str("type", "video");
            k.type = ty == "image" ? Clip::IMAGE : ty == "color" ? Clip::COLOR : ty == "title" ? Clip::TITLE : ty == "audio" ? Clip::AUDIO : ty == "adjust" ? Clip::ADJUST : ty == "seq" ? Clip::SEQ : Clip::VIDEO;
            if (k.type == Clip::SEQ) { k.seqId = (int64_t)c.num("seq"); k.angle = (int)c.num("angle", -1); k.aangle = (int)c.num("aangle", -1); auto it = done.find(k.seqId); if (it != done.end()) k.seq = it->second; else if (depth < 8) for (auto& q : seqs.a) if ((int64_t)q.num("id") == k.seqId) { auto sub = parse(q, seqs, done, depth + 1); sub->w = tl->w; sub->h = tl->h; sub->fn = tl->fn; sub->fd = tl->fd; sub->bg = 0; sub->limiter = false; done[k.seqId] = sub; k.seq = sub; break; } }
            k.id = (int64_t)c.num("id"); k.src = c.str("src"); k.proxy = c.str("proxy"); k.vo = c.tk("vo"); k.start = c.tk("start"); k.dur = c.tk("dur"); k.in = c.tk("in"); k.speed = std::max(0.01, c.num("speed", 1)); k.rev = c.b("rev"); k.mute = c.b("mute"); k.pitch = c.b("pitch", true); k.hasAudio = c.b("audio", true); k.astream = (int)c.num("as", -1);
            k.opacity.read(c, "opacity", 1); k.x.read(c, "x", 0); k.y.read(c, "y", 0); k.scale.read(c, "scale", 1); k.sx.read(c, "sx", 1); k.sy.read(c, "sy", 1); k.rot.read(c, "rot", 0); k.fit = (int)c.num("fit"); k.blend = (int)c.num("blend"); k.flipH = c.b("flipH"); k.flipV = c.b("flipV");
            const J& cr = c["crop"]; for (int i = 0; i < 4 && i < (int)cr.a.size(); i++) k.crop[i] = (float)cr.a[i].d;
            k.vol.read(c, "vol", 1); k.pan.read(c, "pan", 0); k.aIn = c.tk("aIn"); k.aOut = c.tk("aOut"); k.vIn = c.tk("vIn"); k.vOut = c.tk("vOut"); { auto mv = [&](const char* n, int& id, tick& d) { const J& m = c[n]; if (m.a.size() == 2 && k.type != Clip::AUDIO && k.type != Clip::ADJUST) id = (int)m.a[0].d, d = std::max<tick>(0, (tick)m.a[1].d); }; mv("mi", k.mIn, k.mInD); mv("mo", k.mOut, k.mOutD); if (k.mInD + k.mOutD > k.dur && k.dur > 0) { double z = (double)k.dur / (k.mInD + k.mOutD); k.mInD = (tick)(k.mInD * z); k.mOutD = (tick)(k.mOutD * z); } }
            k.tin.id = c["tin"].str("id"); k.tin.dur = c["tin"].tk("dur"); k.tin.ease = (int)c["tin"].num("ease"); k.tout.ease = (int)c["tout"].num("ease"); k.matte = (int)c.num("matte"); k.tout.id = c["tout"].str("id"); k.tout.dur = c["tout"].tk("dur");
            k.afx = c.str("afx"); k.color = col(c, "color", 0xFF000000);
            for (auto& f : c["fx"].a) { Fx x; x.id = f.str("id"); x.on = f.b("on", true); for (auto& p : f["p"].o) { if (p.second.t == J::STR) x.s[p.first] = p.second.s; else x.p[p.first].read(f["p"], p.first.c_str(), 0); } if (!x.id.empty()) k.fx.push_back(std::move(x)); }
            const J& m = c["mask"]; if (m.t == J::OBJ) { k.mask.type = (int)m.num("type"); k.mask.inv = m.b("inv"); k.mask.x.read(m, "x", 0); k.mask.y.read(m, "y", 0); k.mask.w.read(m, "w", 50); k.mask.h.read(m, "h", 50); k.mask.rot.read(m, "rot", 0); k.mask.feather.read(m, "feather", 5); k.mask.round.read(m, "round", 0); for (auto& q : m["pts"].a) if (k.mask.pts.size() < 128) k.mask.pts.push_back((float)q.d); }
            const J& x = c["text"]; if (x.t == J::OBJ) { readText(x, k.text); }
            tl->dur = std::max(tl->dur, k.end());
        }
        std::stable_sort(tr.clips.begin(), tr.clips.end(), [](const Clip& a, const Clip& b) { return a.start < b.start; });
    }
    return tl;
}
