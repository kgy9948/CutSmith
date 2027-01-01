// 내보내기와 녹화가 함께 쓰는 것: 그림 → 인코더 프레임, 인코더 비우기
#pragma once
#include "en.h"
#include <DirectXPackedVector.h>
/// 그림 한 장을 인코더에 넣을 수 있는 AVFrame 으로 (D3D11 그대로, 또는 읽어 와서)
struct FrameMaker
{
    GpuP gpu; Compositor* comp; int w, h; bool ten, d3d; bool alpha = false; ComPtr<ID3D11Texture2D> astg; AVCodecContext* enc; ComPtr<ID3D11Texture2D> rtTex, stg[3]; ComPtr<ID3D11RenderTargetView> ry, ruv; int64_t wr = 0, rd = 0; int64_t ptsQ[3] = {}; AVFrame* pool = nullptr;
    ~FrameMaker() { av_frame_free(&pool); }
    bool rtvs(ID3D11Texture2D* t, UINT slice, UINT arr, ComPtr<ID3D11RenderTargetView>& y, ComPtr<ID3D11RenderTargetView>& uv) { D3D11_RENDER_TARGET_VIEW_DESC d{}; if (arr > 1) { d.ViewDimension = D3D11_RTV_DIMENSION_TEXTURE2DARRAY; d.Texture2DArray.FirstArraySlice = slice; d.Texture2DArray.ArraySize = 1; } else d.ViewDimension = D3D11_RTV_DIMENSION_TEXTURE2D; d.Format = ten ? DXGI_FORMAT_R16_UNORM : DXGI_FORMAT_R8_UNORM; HRESULT hr = gpu->dev->CreateRenderTargetView(t, &d, &y); if (SUCCEEDED(hr)) { d.Format = ten ? DXGI_FORMAT_R16G16_UNORM : DXGI_FORMAT_R8G8_UNORM; hr = gpu->dev->CreateRenderTargetView(t, &d, &uv); } if (FAILED(hr)) setErr("YUV 렌더 대상 %s", hrStr(hr).c_str()); return SUCCEEDED(hr); }
    bool init()
    {
        if (d3d || alpha) return true; D3D11_TEXTURE2D_DESC d{(UINT)w, (UINT)h, 1, 1, ten ? DXGI_FORMAT_P010 : DXGI_FORMAT_NV12, {1, 0}, D3D11_USAGE_DEFAULT, D3D11_BIND_RENDER_TARGET, 0, 0}; HRESULT hr = gpu->dev->CreateTexture2D(&d, nullptr, &rtTex); if (FAILED(hr)) { setErr("YUV 텍스처 %s", hrStr(hr).c_str()); return false; }
        if (!rtvs(rtTex.Get(), 0, 1, ry, ruv)) return false; d.Usage = D3D11_USAGE_STAGING; d.BindFlags = 0; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ; for (auto& s : stg) if (FAILED(gpu->dev->CreateTexture2D(&d, nullptr, &s))) return false; return true;
    }
    /// 투명도까지: 16비트 실수 RGBA 를 읽어 4:4:4 10비트 + 알파로 (BT.709)
    AVFrame* pushAlpha(GTex& t, int64_t pts)
    {
        D3D11_TEXTURE2D_DESC d; t.tex[0]->GetDesc(&d); d.Usage = D3D11_USAGE_STAGING; d.BindFlags = 0; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ; std::lock_guard<std::recursive_mutex> l(gpu->mu); if (!astg && FAILED(gpu->dev->CreateTexture2D(&d, nullptr, &astg))) { setErr("투명 텍스처"); return nullptr; } gpu->ctx->CopyResource(astg.Get(), t.tex[0].Get()); D3D11_MAPPED_SUBRESOURCE m; if (FAILED(gpu->ctx->Map(astg.Get(), 0, D3D11_MAP_READ, 0, &m))) { setErr("투명 텍스처 읽기"); return nullptr; }
        AVFrame* f = av_frame_alloc(); f->format = enc->pix_fmt; f->width = w; f->height = h; f->pts = pts; av_frame_get_buffer(f, 0); int nt = std::max(1, std::min(8, (int)std::thread::hardware_concurrency() / 2)); std::vector<std::thread> th; bool half = d.Format == DXGI_FORMAT_R16G16B16A16_FLOAT;
        for (int k = 0; k < nt; k++) th.emplace_back([&, k] { std::vector<float> row((size_t)w * 4); for (int y = h * k / nt; y < h * (k + 1) / nt; y++) { const uint8_t* s = (const uint8_t*)m.pData + (size_t)y * m.RowPitch; if (half) DirectX::PackedVector::XMConvertHalfToFloatStream(row.data(), 4, (const DirectX::PackedVector::HALF*)s, 2, (size_t)w * 4); else for (int x = 0; x < w; x++) for (int c = 0; c < 4; c++) row[x * 4 + (c == 0 ? 2 : c == 2 ? 0 : c)] = s[x * 4 + c] / 255.f;
            uint16_t* o[4]; for (int c = 0; c < 4; c++) o[c] = (uint16_t*)(f->data[c] + (size_t)y * f->linesize[c]); for (int x = 0; x < w; x++) { float a = std::max(0.f, std::min(1.f, row[x * 4 + 3])), q = a > 1e-4f ? 1 / a : 0, r = std::min(1.f, std::max(0.f, row[x * 4] * q)), g = std::min(1.f, std::max(0.f, row[x * 4 + 1] * q)), b = std::min(1.f, std::max(0.f, row[x * 4 + 2] * q)), Y = 0.2126f * r + 0.7152f * g + 0.0722f * b; o[0][x] = (uint16_t)(64 + 876 * Y + 0.5f); o[1][x] = (uint16_t)(512 + 896 * (b - Y) / 1.8556f + 0.5f); o[2][x] = (uint16_t)(512 + 896 * (r - Y) / 1.5748f + 0.5f); o[3][x] = (uint16_t)(1023 * a + 0.5f); } } });
        for (auto& x : th) x.join(); gpu->ctx->Unmap(astg.Get(), 0); return f;
    }
    AVFrame* push(GTex& t, int64_t pts)   // 읽어 오는 방식은 두 장 늦게 나온다 (GPU 를 기다리지 않도록)
    {
        if (alpha) return pushAlpha(t, pts);
        if (d3d)
        {
            AVFrame* f = av_frame_alloc(); int r = av_hwframe_get_buffer(enc->hw_frames_ctx, f, 0); if (r < 0) { setErr("GPU 프레임: %s", averr(r).c_str()); av_frame_free(&f); return nullptr; }
            auto* tx = (ID3D11Texture2D*)f->data[0]; D3D11_TEXTURE2D_DESC d; tx->GetDesc(&d); ComPtr<ID3D11RenderTargetView> y, uv; if (!rtvs(tx, (UINT)(intptr_t)f->data[1], d.ArraySize, y, uv)) { av_frame_free(&f); return nullptr; }
            comp->toYuv(t, y.Get(), uv.Get(), w, h, ten); { std::lock_guard<std::recursive_mutex> l(gpu->mu); gpu->ctx->Flush(); } f->pts = pts; return f;
        }
        comp->toYuv(t, ry.Get(), ruv.Get(), w, h, ten); { std::lock_guard<std::recursive_mutex> l(gpu->mu); gpu->ctx->CopyResource(stg[wr % 3].Get(), rtTex.Get()); gpu->ctx->Flush(); } ptsQ[wr % 3] = pts; wr++; return wr - rd >= 3 ? pull() : nullptr;
    }
    AVFrame* pull()
    {
        if (d3d || alpha || rd >= wr) return nullptr; int i = (int)(rd++ % 3); D3D11_MAPPED_SUBRESOURCE m; std::lock_guard<std::recursive_mutex> l(gpu->mu); if (FAILED(gpu->ctx->Map(stg[i].Get(), 0, D3D11_MAP_READ, 0, &m))) return nullptr;
        AVFrame* f = av_frame_alloc(); f->format = enc->pix_fmt; f->width = w; f->height = h; f->pts = ptsQ[i]; av_frame_get_buffer(f, 0); const uint8_t *Y = (uint8_t*)m.pData, *C = Y + (size_t)m.RowPitch * h; int b = ten ? 2 : 1;
        if (enc->pix_fmt == AV_PIX_FMT_NV12 || enc->pix_fmt == AV_PIX_FMT_P010LE) { av_image_copy_plane(f->data[0], f->linesize[0], Y, m.RowPitch, w * b, h); av_image_copy_plane(f->data[1], f->linesize[1], C, m.RowPitch, w * b, h / 2); }
        else if (!ten) { av_image_copy_plane(f->data[0], f->linesize[0], Y, m.RowPitch, w, h); for (int y = 0; y < h / 2; y++) { const uint8_t* s = C + (size_t)y * m.RowPitch; uint8_t *u = f->data[1] + (size_t)y * f->linesize[1], *v = f->data[2] + (size_t)y * f->linesize[2]; for (int x = 0; x < w / 2; x++) { u[x] = s[x * 2]; v[x] = s[x * 2 + 1]; } } }
        else { bool p422 = enc->pix_fmt == AV_PIX_FMT_YUV422P10LE; for (int y = 0; y < h; y++) { auto* s = (const uint16_t*)(Y + (size_t)y * m.RowPitch); auto* o = (uint16_t*)(f->data[0] + (size_t)y * f->linesize[0]); for (int x = 0; x < w; x++) o[x] = s[x] >> 6; } for (int y = 0; y < (p422 ? h : h / 2); y++) { auto* s = (const uint16_t*)(C + (size_t)(p422 ? y / 2 : y) * m.RowPitch); auto *u = (uint16_t*)(f->data[1] + (size_t)y * f->linesize[1]), *v = (uint16_t*)(f->data[2] + (size_t)y * f->linesize[2]); for (int x = 0; x < w / 2; x++) { u[x] = s[x * 2] >> 6; v[x] = s[x * 2 + 1] >> 6; } } }
        gpu->ctx->Unmap(stg[i].Get(), 0); return f;
    }
};
static int drain(AVCodecContext* e, AVFrame* f, AVFormatContext* o, AVStream* st, AVPacket* p, int64_t durTb, std::map<int64_t, int64_t>* durs = nullptr)
{
    int r = avcodec_send_frame(e, f); if (r < 0 && r != AVERROR_EOF) return r; while ((r = avcodec_receive_packet(e, p)) >= 0) { p->stream_index = st->index; if (durs) { auto it = durs->find(p->pts); if (it != durs->end()) { p->duration = it->second; durs->erase(it); } } else if (durTb > 0 && p->duration <= 0) p->duration = durTb; av_packet_rescale_ts(p, e->time_base, st->time_base); r = av_interleaved_write_frame(o, p); if (r < 0) return r; } return r == AVERROR(EAGAIN) || r == AVERROR_EOF ? 0 : r;
}
