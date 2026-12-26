// 자막 · 제목 글자 그리기 (DirectWrite + Direct2D, 외곽선 · 그림자 · 배경 상자 · 컬러 이모지)
#include "en.h"
#include <d2d1_3.h>
#include <dwrite_3.h>
#include <wincodec.h>
#pragma comment(lib, "d2d1.lib")
#pragma comment(lib, "dwrite.lib")
#pragma comment(lib, "windowscodecs.lib")
#pragma comment(lib, "ole32.lib")
struct Outliner : IDWriteTextRenderer
{
    ID2D1Factory* f; ID2D1RenderTarget* rt; ID2D1Brush* br; float w; ID2D1StrokeStyle* ss; bool fill, hide = false;   // hide: 표시가 붙은 글자(아직 안 나온 글자)는 외곽선 · 그림자도 그리지 않는다
    HRESULT __stdcall QueryInterface(REFIID i, void** p) override { if (i == __uuidof(IUnknown) || i == __uuidof(IDWritePixelSnapping) || i == __uuidof(IDWriteTextRenderer)) { *p = this; return S_OK; } *p = nullptr; return E_NOINTERFACE; } ULONG __stdcall AddRef() override { return 1; } ULONG __stdcall Release() override { return 1; }
    HRESULT __stdcall IsPixelSnappingDisabled(void*, BOOL* b) override { *b = TRUE; return S_OK; } HRESULT __stdcall GetCurrentTransform(void*, DWRITE_MATRIX* m) override { *m = {1, 0, 0, 1, 0, 0}; return S_OK; } HRESULT __stdcall GetPixelsPerDip(void*, FLOAT* p) override { *p = 1; return S_OK; }
    HRESULT __stdcall DrawGlyphRun(void*, FLOAT x, FLOAT y, DWRITE_MEASURING_MODE, DWRITE_GLYPH_RUN const* r, DWRITE_GLYPH_RUN_DESCRIPTION const*, IUnknown* fx) override
    {
        if (hide && fx) return S_OK;
        ComPtr<ID2D1PathGeometry> g; f->CreatePathGeometry(&g); ComPtr<ID2D1GeometrySink> s; g->Open(&s); r->fontFace->GetGlyphRunOutline(r->fontEmSize, r->glyphIndices, r->glyphAdvances, r->glyphOffsets, r->glyphCount, r->isSideways, r->bidiLevel & 1, s.Get()); s->Close(); ComPtr<ID2D1TransformedGeometry> t; f->CreateTransformedGeometry(g.Get(), D2D1::Matrix3x2F::Translation(x, y), &t);
        if (w > 0) rt->DrawGeometry(t.Get(), br, w, ss); if (fill) rt->FillGeometry(t.Get(), br); return S_OK;
    }
    HRESULT __stdcall DrawUnderline(void*, FLOAT, FLOAT, DWRITE_UNDERLINE const*, IUnknown*) override { return S_OK; } HRESULT __stdcall DrawStrikethrough(void*, FLOAT, FLOAT, DWRITE_STRIKETHROUGH const*, IUnknown*) override { return S_OK; } HRESULT __stdcall DrawInlineObject(void*, FLOAT, FLOAT, IDWriteInlineObject*, BOOL, BOOL, IUnknown*) override { return S_OK; }
};
static D2D1_COLOR_F cf(uint32_t c) { return {(c >> 16 & 255) / 255.f, (c >> 8 & 255) / 255.f, (c & 255) / 255.f, (c >> 24) / 255.f}; }
static ComPtr<ID2D1Factory> d2; static ComPtr<IDWriteFactory> dw;
static void facs() { static std::once_flag once; std::call_once(once, [] { D2D1CreateFactory(D2D1_FACTORY_TYPE_MULTI_THREADED, d2.GetAddressOf()); DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED, __uuidof(IDWriteFactory), (IUnknown**)dw.GetAddressOf()); }); }
/// 둘째 줄의 크기 · 색, 장식 줄, 화면 폭 띠, 낱말 · 줄마다 나타나는 움직임. 글자를 낱말(또는 줄) 조각으로 나눠 하나씩 놓는다
static FrameP renderFancy(Gpu* gpu, const TextStyle& s, int H, int W, ID2D1Factory* d2, IDWriteFactory* dw, int* size = nullptr)
{
    struct Bit { ComPtr<IDWriteTextLayout> tl; float x, y, w, h; int line; bool first; std::wstring z; int c0; float p; }; struct Ln { float w, h, y; }; std::wstring tx = wide(s.text); if (tx.empty()) tx = L" "; std::wstring fn = wide(s.font.empty() ? "Malgun Gothic" : s.font);
    float px = std::max(4.f, s.size / 100 * H), mw = std::max(px, W * s.maxW / 100), ow = s.outline >> 24 ? s.outlineW / 100 * H : 0, sd = s.shadow >> 24 ? s.shadowD / 100 * H : 0, bp = s.box >> 24 ? s.boxPad / 100 * H : 0, bw = s.bar ? std::max(1.f, s.barW / 100 * H) : 0, bg = s.bar ? bw + px * 0.22f : 0;
    auto lay = [&](const std::wstring& z, float p, float width) { ComPtr<IDWriteTextFormat> tf; ComPtr<IDWriteTextLayout> tl; dw->CreateTextFormat(fn.c_str(), nullptr, s.bold ? DWRITE_FONT_WEIGHT_BOLD : DWRITE_FONT_WEIGHT_NORMAL, s.italic ? DWRITE_FONT_STYLE_ITALIC : DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH_NORMAL, p, L"ko-kr", &tf); if (!tf) return tl; if (width <= 0) tf->SetWordWrapping(DWRITE_WORD_WRAPPING_NO_WRAP); dw->CreateTextLayout(z.c_str(), (UINT32)z.size(), tf.Get(), width > 0 ? width : 100000, 100000, &tl); if (tl && s.spacing != 0) { ComPtr<IDWriteTextLayout1> l1; if (SUCCEEDED(tl.As(&l1))) l1->SetCharacterSpacing(0, s.spacing / 100 * p, 0, {0, (UINT32)z.size()}); } return tl; };
    std::vector<Bit> bits; std::vector<Ln> lines; float y = 0; size_t at = 0; bool head = true; bool words = s.anim == 3;
    while (at <= tx.size())
    {
        size_t e = tx.find(L'\n', at); if (e == std::wstring::npos) e = tx.size(); std::wstring para = tx.substr(at, e - at); while (!para.empty() && para.back() == L'\r') para.pop_back(); if (para.empty()) para = L" "; float p = head || s.l2 <= 0 ? px : std::max(3.f, px * s.l2); auto full = lay(para, p, mw); if (!full) return nullptr;
        UINT32 n = 0; full->GetLineMetrics(nullptr, 0, &n); std::vector<DWRITE_LINE_METRICS> lm(std::max<UINT32>(1, n)); full->GetLineMetrics(lm.data(), n, &n); size_t o = 0;
        for (UINT32 i = 0; i < n; i++)
        {
            std::wstring z = para.substr(o, lm[i].length - lm[i].trailingWhitespaceLength); o += lm[i].length; if (z.empty()) z = L" "; auto one = lay(z, p, 0); if (!one) return nullptr; DWRITE_TEXT_METRICS m; one->GetMetrics(&m); float lh = m.height * (s.lineH > 0 ? s.lineH / 1.2f : 1); Ln ln{m.widthIncludingTrailingWhitespace, lh, y}; int li = (int)lines.size();
            if (!words) bits.push_back({one, 0, y + (lh - m.height) / 2, m.width, m.height, li, head, z, (int)(at + o - lm[i].length), p}); else for (size_t a = 0; a < z.size();) { while (a < z.size() && z[a] == L' ') a++; size_t b = a; while (b < z.size() && z[b] != L' ') b++; if (b == a) break; FLOAT hx, hy; DWRITE_HIT_TEST_METRICS hm; one->HitTestTextPosition((UINT32)a, FALSE, &hx, &hy, &hm); auto w1 = lay(z.substr(a, b - a), p, 0); if (!w1) return nullptr; DWRITE_TEXT_METRICS wm; w1->GetMetrics(&wm); bits.push_back({w1, hx, y + (lh - m.height) / 2, wm.width, m.height, li, head, z.substr(a, b - a), 0, p}); a = b; }
            lines.push_back(ln); y += lh;
        }
        if (head && s.l2 > 0 && s.bar == 2) y += bg * 1.6f; head = false; at = e + 1;
    }
    float tw = 0, th = y, under = 0; for (auto& l : lines) tw = std::max(tw, l.w); bool mid = s.bar == 2 && s.l2 > 0 && lines.size() > 1; if (s.bar == 2 && !mid) th += bg; float left = s.bar == 1 ? bg + px * 0.12f : 0, pad = std::ceil(std::max({ow * 1.5f, bp, 2.f}) + sd + px * 0.12f), cw = tw + left;
    int w = std::min(16384, (int)std::ceil(cw + pad * 2)), h = std::min(16384, (int)std::ceil(th + pad * 2)); if (s.band && bp > 0) w = std::min(16384, std::max(w, W * 2)); w += w & 1; h += h & 1; float x0 = (w - cw) / 2 + left, y0 = pad;   // 띠는 어디로 옮겨도 화면 끝까지 닿게 두 배 폭
    if (size) { size[0] = w; size[1] = h; return nullptr; } if (mid) for (auto& b : bits) if (b.first) under = std::max(under, lines[b.line].y + lines[b.line].h); if (!mid) under = y + bg * 0.35f; else under += bg * 0.3f;
    float g = s.prog < 0 ? 1 : s.prog; auto ease = [](float v) { v = std::max(0.f, std::min(1.f, v)); v = 1 - v; return 1 - v * v * v; }; bool open = s.anim == 5; float deco = s.prog < 0 ? 1 : ease(g / (open ? 0.5f : 0.6f)), tg = !open || s.prog < 0 ? g : std::max(0.f, (g - 0.3f) / 0.7f); int N = std::max(1, words ? (int)bits.size() : (int)lines.size()); float lap = words ? std::min(0.5f, 2.2f / N) : 0.45f;
    ComPtr<IWICImagingFactory> wf; CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&wf)); ComPtr<IWICBitmap> bm; if (wf) wf->CreateBitmap(w, h, GUID_WICPixelFormat32bppPBGRA, WICBitmapCacheOnLoad, &bm); ComPtr<ID2D1RenderTarget> rt; if (bm) d2->CreateWicBitmapRenderTarget(bm.Get(), D2D1::RenderTargetProperties(), &rt); if (!rt) return nullptr;
    rt->SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE); rt->BeginDraw(); rt->Clear({0, 0, 0, 0}); ComPtr<ID2D1SolidColorBrush> b; ComPtr<ID2D1StrokeStyle> ss; d2->CreateStrokeStyle(D2D1::StrokeStyleProperties(D2D1_CAP_STYLE_ROUND, D2D1_CAP_STYLE_ROUND, D2D1_CAP_STYLE_ROUND, D2D1_LINE_JOIN_ROUND), nullptr, 0, &ss); auto brush = [&](uint32_t c, float a) { b.Reset(); auto q = cf(c); q.a *= a; rt->CreateSolidColorBrush(q, &b); return b.Get(); };
    if (s.box >> 24)
    {
        float bx0 = s.band ? 0 : x0 - left - bp, bx1 = s.band ? (float)w : x0 + tw + bp, k = open ? deco : 1, wd = (bx1 - bx0) * k, sx = s.align == 0 ? bx0 : s.align == 2 ? bx1 - wd : (bx0 + bx1 - wd) / 2, r = s.boxR < 0 ? bp * 0.5f : std::min({(th + bp * 2) / 2, wd / 2, (th + bp * 2) / 2 * s.boxR}); float al = open || s.anim < 3 || s.prog < 0 ? 1 : ease(g * 3);
        if (wd > 0.5f) { D2D1_ROUNDED_RECT rr{{sx, y0 - bp, sx + wd, y0 + th + bp}, r, r}; if (s.band) rt->FillRectangle(rr.rect, brush(s.box, al)); else rt->FillRoundedRectangle(rr, brush(s.box, al)); }
    }
    if (s.bar == 1) { float c = th * deco; D2D1_ROUNDED_RECT rr{{x0 - left, y0 + (th - c) / 2, x0 - left + bw, y0 + (th + c) / 2}, bw * 0.3f, bw * 0.3f}; rt->FillRoundedRectangle(rr, brush(s.barC, 1)); }
    if (s.bar == 2) { float c = tw * deco, l = s.align == 0 ? x0 : s.align == 2 ? x0 + tw - c : x0 + (tw - c) / 2; D2D1_ROUNDED_RECT rr{{l, y0 + under, l + c, y0 + under + bw}, bw * 0.3f, bw * 0.3f}; rt->FillRoundedRectangle(rr, brush(s.barC, 1)); }
    for (size_t i = 0; i < bits.size(); i++)
    {
        auto& q = bits[i]; auto& l = lines[q.line]; if (s.anim && s.anim < 3 && s.vis >= 0) { int v = s.vis - q.c0; if (s.anim == 1) { if (v <= 0) continue; if (v < (int)q.z.size()) { q.tl = lay(q.z.substr(0, v), q.p, 0); if (!q.tl) continue; } } else if (v > 0) { ComPtr<ID2D1SolidColorBrush> k; rt->CreateSolidColorBrush(cf(s.color2), &k); q.tl->SetDrawingEffect(k.Get(), {0, (UINT32)std::min(v, (int)q.z.size())}); } } int n = words ? (int)i : q.line; float p = s.anim < 3 || s.prog < 0 ? 1 : ease((tg * (1 + (N - 1) * lap) - n * lap)); if (p <= 0) continue; float ox = x0 + (s.align == 0 ? 0 : s.align == 2 ? tw - l.w : (tw - l.w) / 2) + q.x, oy = y0 + q.y, al = words ? p : std::min(1.f, p * 1.5f), dy = (1 - p) * (words ? l.h * 0.45f : l.h * 1.02f); bool clip = !words && p < 1; float m = ow + 1;
        if (clip) rt->PushAxisAlignedClip(D2D1_RECT_F{0, y0 + l.y - m, (float)w, y0 + l.y + l.h + m + sd}, D2D1_ANTIALIAS_MODE_ALIASED); auto out = [&](uint32_t c, float wd, float d) { Outliner o; o.f = d2; o.rt = rt.Get(); o.br = brush(c, al); o.w = wd; o.ss = ss.Get(); o.fill = true; q.tl->Draw(nullptr, &o, ox + d, oy + dy + d); };
        if (sd > 0) out(s.shadow, ow * 2, sd); if (ow > 0) out(s.outline, ow * 2, 0); rt->DrawTextLayout({ox, oy + dy}, q.tl.Get(), brush(q.first || s.l2 <= 0 ? s.color : s.color3, al), D2D1_DRAW_TEXT_OPTIONS_ENABLE_COLOR_FONT); if (clip) rt->PopAxisAlignedClip();
    }
    if (FAILED(rt->EndDraw())) return nullptr; ComPtr<IWICBitmapLock> lk; WICRect r{0, 0, w, h}; if (FAILED(bm->Lock(&r, WICBitmapLockRead, &lk))) return nullptr; UINT st, sz; BYTE* d; lk->GetStride(&st); lk->GetDataPointer(&sz, &d); return loadRgba(*gpu, d, st, w, h, true);
}
/// 꾸민 글자의 크기(px). 그리지 않는다
void measureText(const TextStyle& s, int H, int W, int* size) { facs(); renderFancy(nullptr, s, H, W, d2.Get(), dw.Get(), size); }
FrameP renderText(Gpu& gpu, const TextStyle& s, int H, int W)
{
    facs();
    HRESULT co = CoInitializeEx(nullptr, COINIT_MULTITHREADED); FrameP out; if (s.fancy()) { out = renderFancy(&gpu, s, H, W, d2.Get(), dw.Get()); if (SUCCEEDED(co)) CoUninitialize(); return out; }
    {
        std::wstring tx = wide(s.text); if (tx.empty()) tx = L" "; float px = std::max(4.f, s.size / 100 * H), ow = s.outline >> 24 ? s.outlineW / 100 * H : 0, sd = s.shadow >> 24 ? s.shadowD / 100 * H : 0, bp = s.box >> 24 ? s.boxPad / 100 * H : 0; ComPtr<IDWriteTextFormat> tf; std::wstring fn = wide(s.font.empty() ? "Malgun Gothic" : s.font);
        dw->CreateTextFormat(fn.c_str(), nullptr, s.bold ? DWRITE_FONT_WEIGHT_BOLD : DWRITE_FONT_WEIGHT_NORMAL, s.italic ? DWRITE_FONT_STYLE_ITALIC : DWRITE_FONT_STYLE_NORMAL, DWRITE_FONT_STRETCH_NORMAL, px, L"ko-kr", &tf);
        if (tf)
        {
            tf->SetTextAlignment(s.align == 0 ? DWRITE_TEXT_ALIGNMENT_LEADING : s.align == 2 ? DWRITE_TEXT_ALIGNMENT_TRAILING : DWRITE_TEXT_ALIGNMENT_CENTER); ComPtr<IDWriteTextLayout> tl; float mw = std::max(px, W * s.maxW / 100); dw->CreateTextLayout(tx.c_str(), (UINT32)tx.size(), tf.Get(), mw, 100000, &tl);
            if (tl)
            {
                if (s.lineH > 0) { DWRITE_LINE_METRICS lm{}; UINT32 c = 0; std::vector<DWRITE_LINE_METRICS> v(1); tl->GetLineMetrics(v.data(), 1, &c); if (c) { v.resize(c); tl->GetLineMetrics(v.data(), c, &c); lm = v[0]; float k = s.lineH / 1.2f; tl->SetLineSpacing(DWRITE_LINE_SPACING_METHOD_UNIFORM, lm.height * k, lm.baseline * k); } }
                if (s.spacing != 0) { ComPtr<IDWriteTextLayout1> l1; if (SUCCEEDED(tl.As(&l1))) l1->SetCharacterSpacing(0, s.spacing / 100 * px, 0, {0, (UINT32)tx.size()}); }
                DWRITE_TEXT_METRICS m; tl->GetMetrics(&m); DWRITE_OVERHANG_METRICS oh{}; tl->GetOverhangMetrics(&oh); float pad = std::ceil(std::max({ow * 1.5f, bp, 2.f}) + sd + px * 0.12f); int w = std::min(16384, (int)std::ceil(m.width + pad * 2)), h = std::min(16384, (int)std::ceil(m.height + pad * 2)); w += w & 1; h += h & 1; float ox = pad - m.left, oy = pad - m.top;
                ComPtr<IWICImagingFactory> wf; CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&wf)); ComPtr<IWICBitmap> bm; if (wf) wf->CreateBitmap(w, h, GUID_WICPixelFormat32bppPBGRA, WICBitmapCacheOnLoad, &bm); ComPtr<ID2D1RenderTarget> rt; if (bm) d2->CreateWicBitmapRenderTarget(bm.Get(), D2D1::RenderTargetProperties(), &rt);
                if (rt)
                {
                    rt->SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE); rt->BeginDraw(); rt->Clear({0, 0, 0, 0}); ComPtr<ID2D1SolidColorBrush> b, fxb; bool hd = s.anim == 1; if (s.anim && s.vis >= 0) { UINT32 n = (UINT32)tx.size(), v = std::min<UINT32>(n, (UINT32)s.vis); rt->CreateSolidColorBrush(hd ? D2D1_COLOR_F{0, 0, 0, 0} : cf(s.color2), &fxb); if (hd && v < n) tl->SetDrawingEffect(fxb.Get(), {v, n - v}); if (!hd && v > 0) tl->SetDrawingEffect(fxb.Get(), {0, v}); } ComPtr<ID2D1StrokeStyle> ss; d2->CreateStrokeStyle(D2D1::StrokeStyleProperties(D2D1_CAP_STYLE_ROUND, D2D1_CAP_STYLE_ROUND, D2D1_CAP_STYLE_ROUND, D2D1_LINE_JOIN_ROUND), nullptr, 0, &ss);
                    if (s.box >> 24) { rt->CreateSolidColorBrush(cf(s.box), &b); D2D1_ROUNDED_RECT rr{{pad - bp, pad - bp, pad + m.width + bp, pad + m.height + bp}, bp * 0.5f, bp * 0.5f}; rt->FillRoundedRectangle(rr, b.Get()); b.Reset(); }
                    if (sd > 0) { rt->CreateSolidColorBrush(cf(s.shadow), &b); Outliner o; o.f = d2.Get(); o.rt = rt.Get(); o.br = b.Get(); o.w = ow * 2; o.ss = ss.Get(); o.fill = true; o.hide = hd; tl->Draw(nullptr, &o, ox + sd, oy + sd); b.Reset(); }
                    if (ow > 0) { rt->CreateSolidColorBrush(cf(s.outline), &b); Outliner o; o.f = d2.Get(); o.rt = rt.Get(); o.br = b.Get(); o.w = ow * 2; o.ss = ss.Get(); o.fill = true; o.hide = hd; tl->Draw(nullptr, &o, ox, oy); b.Reset(); }
                    rt->CreateSolidColorBrush(cf(s.color), &b); rt->DrawTextLayout({ox, oy}, tl.Get(), b.Get(), D2D1_DRAW_TEXT_OPTIONS_ENABLE_COLOR_FONT); rt->EndDraw(); ComPtr<IWICBitmapLock> lk; WICRect r{0, 0, w, h};
                    if (SUCCEEDED(bm->Lock(&r, WICBitmapLockRead, &lk))) { UINT st, sz; BYTE* p; lk->GetStride(&st); lk->GetDataPointer(&sz, &p); out = loadRgba(gpu, p, st, w, h, true); }
                }
            }
        }
    }
    if (SUCCEEDED(co)) CoUninitialize(); return out;
}
