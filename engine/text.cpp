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
FrameP renderText(Gpu& gpu, const TextStyle& s, int H, int W)
{
    static ComPtr<ID2D1Factory> d2; static ComPtr<IDWriteFactory> dw; static std::once_flag once; std::call_once(once, [] { D2D1CreateFactory(D2D1_FACTORY_TYPE_MULTI_THREADED, d2.GetAddressOf()); DWriteCreateFactory(DWRITE_FACTORY_TYPE_SHARED, __uuidof(IDWriteFactory), (IUnknown**)dw.GetAddressOf()); });
    HRESULT co = CoInitializeEx(nullptr, COINIT_MULTITHREADED); FrameP out;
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
