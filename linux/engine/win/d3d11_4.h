// 엔진이 쓰는 Direct3D 11 의 일부를 OpenGL 3.3 위에 (gl.cpp). 이름과 쓰는 법은 같아서 합성기 · 내보내기의 소스는 Windows 와 한 벌이다
#pragma once
#include "windows.h"
#include <atomic>
#include <functional>
#include <memory>
#include <vector>
enum DXGI_FORMAT { DXGI_FORMAT_UNKNOWN = 0, DXGI_FORMAT_R32G32B32A32_FLOAT = 2, DXGI_FORMAT_R16G16B16A16_FLOAT = 10, DXGI_FORMAT_R16G16_UNORM = 35, DXGI_FORMAT_R8G8_UNORM = 49, DXGI_FORMAT_R16_UNORM = 56, DXGI_FORMAT_R8_UNORM = 61, DXGI_FORMAT_B8G8R8A8_UNORM = 87, DXGI_FORMAT_NV12 = 103, DXGI_FORMAT_P010 = 104, DXGI_FORMAT_P016 = 105 };
enum { D3D11_USAGE_DEFAULT = 0, D3D11_USAGE_IMMUTABLE = 1, D3D11_USAGE_DYNAMIC = 2, D3D11_USAGE_STAGING = 3, D3D11_BIND_CONSTANT_BUFFER = 4, D3D11_BIND_SHADER_RESOURCE = 8, D3D11_BIND_RENDER_TARGET = 0x20, D3D11_CPU_ACCESS_WRITE = 0x10000, D3D11_CPU_ACCESS_READ = 0x20000, D3D11_SRV_DIMENSION_TEXTURE2D = 4, D3D11_RTV_DIMENSION_TEXTURE2D = 4, D3D11_RTV_DIMENSION_TEXTURE2DARRAY = 5, D3D11_MAP_READ = 1, D3D11_MAP_WRITE_DISCARD = 4, D3D11_FILTER_MIN_MAG_MIP_POINT = 0, D3D11_FILTER_MIN_MAG_MIP_LINEAR = 0x15, D3D11_TEXTURE_ADDRESS_MIRROR = 2, D3D11_TEXTURE_ADDRESS_CLAMP = 3, D3D11_FILL_SOLID = 3, D3D11_CULL_NONE = 1, D3D11_BLEND_ONE = 2, D3D11_BLEND_INV_SRC_ALPHA = 6, D3D11_BLEND_OP_ADD = 1, D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST = 4 };
struct DXGI_SAMPLE_DESC { UINT Count, Quality; }; struct D3D11_TEXTURE2D_DESC { UINT Width, Height, MipLevels, ArraySize; DXGI_FORMAT Format; DXGI_SAMPLE_DESC SampleDesc; int Usage; UINT BindFlags, CPUAccessFlags, MiscFlags; }; struct D3D11_TEXTURE3D_DESC { UINT Width, Height, Depth, MipLevels; DXGI_FORMAT Format; int Usage; UINT BindFlags, CPUAccessFlags, MiscFlags; };
struct D3D11_SUBRESOURCE_DATA { const void* pSysMem; UINT SysMemPitch, SysMemSlicePitch; }; struct D3D11_MAPPED_SUBRESOURCE { void* pData; UINT RowPitch, DepthPitch; }; struct D3D11_BOX { UINT left, top, front, right, bottom, back; }; struct D3D11_VIEWPORT { float x, y, w, h, n, f; };
struct D3D11_SHADER_RESOURCE_VIEW_DESC { DXGI_FORMAT Format; int ViewDimension; struct { UINT MostDetailedMip, MipLevels; } Texture2D; }; struct D3D11_RENDER_TARGET_VIEW_DESC { DXGI_FORMAT Format; int ViewDimension; struct { UINT MipSlice, FirstArraySlice, ArraySize; } Texture2DArray; };
struct D3D11_SAMPLER_DESC { int Filter, AddressU, AddressV, AddressW; float MipLODBias; UINT MaxAnisotropy; int ComparisonFunc; float BorderColor[4], MinLOD, MaxLOD; }; struct D3D11_BUFFER_DESC { UINT ByteWidth; int Usage; UINT BindFlags, CPUAccessFlags, MiscFlags, StructureByteStride; }; struct D3D11_RASTERIZER_DESC { int FillMode, CullMode; BOOL FrontCounterClockwise; int DepthBias; float a, b; BOOL DepthClipEnable, c, d, e; };
struct D3D11_RENDER_TARGET_BLEND_DESC { BOOL BlendEnable; int SrcBlend, DestBlend, BlendOp, SrcBlendAlpha, DestBlendAlpha, BlendOpAlpha; BYTE RenderTargetWriteMask; }; struct D3D11_BLEND_DESC { BOOL a, b; D3D11_RENDER_TARGET_BLEND_DESC RenderTarget[8]; };
struct GlCtx; typedef std::shared_ptr<GlCtx> GlP;
struct GlObj { std::atomic<int> rc{1}; GlP gl; explicit GlObj(GlP g) : gl(std::move(g)) {} virtual ~GlObj() {} unsigned AddRef() { return ++rc; } unsigned Release() { int n = --rc; if (!n) delete this; return n; } };
struct ID3D11Resource : GlObj { using GlObj::GlObj; };
struct ID3D11Texture2D : ID3D11Resource { D3D11_TEXTURE2D_DESC d; unsigned tex[2] = {0, 0}, fbo[2] = {0, 0}, pbo = 0; bool filled = false; using ID3D11Resource::ID3D11Resource; ~ID3D11Texture2D() override; void GetDesc(D3D11_TEXTURE2D_DESC* o) { *o = d; } };   // NV12 · P010 은 밝기와 색차 두 장. 읽어 오기용은 픽셀 버퍼
struct ID3D11Texture3D : ID3D11Resource { unsigned tex = 0; using ID3D11Resource::ID3D11Resource; ~ID3D11Texture3D() override; };
struct ID3D11Buffer : ID3D11Resource { unsigned ubo = 0; std::vector<char> data; using ID3D11Resource::ID3D11Resource; ~ID3D11Buffer() override; };
struct ID3D11ShaderResourceView : GlObj { ID3D11Resource* res = nullptr; unsigned tex = 0, target = 0; using GlObj::GlObj; ~ID3D11ShaderResourceView() override { if (res) res->Release(); } };
struct ID3D11RenderTargetView : GlObj { ID3D11Texture2D* res = nullptr; int plane = 0; using GlObj::GlObj; ~ID3D11RenderTargetView() override { if (res) res->Release(); } };
struct ID3D11SamplerState : GlObj { unsigned s = 0; using GlObj::GlObj; ~ID3D11SamplerState() override; };
struct ID3D11PixelShader : GlObj { unsigned prog = 0; struct U { int loc, t, s; }; std::vector<U> u; int locC = -1, locF = -1; using GlObj::GlObj; ~ID3D11PixelShader() override; };
struct ID3D11VertexShader : GlObj { using GlObj::GlObj; }; struct ID3D11RasterizerState : GlObj { using GlObj::GlObj; }; struct ID3D11BlendState : GlObj { using GlObj::GlObj; };
struct ID3D11Device : GlObj
{
    using GlObj::GlObj; ~ID3D11Device() override; HRESULT CreateTexture2D(const D3D11_TEXTURE2D_DESC*, const D3D11_SUBRESOURCE_DATA*, ID3D11Texture2D**); HRESULT CreateTexture3D(const D3D11_TEXTURE3D_DESC*, const D3D11_SUBRESOURCE_DATA*, ID3D11Texture3D**); HRESULT CreateShaderResourceView(ID3D11Resource*, const D3D11_SHADER_RESOURCE_VIEW_DESC*, ID3D11ShaderResourceView**); HRESULT CreateRenderTargetView(ID3D11Texture2D*, const D3D11_RENDER_TARGET_VIEW_DESC*, ID3D11RenderTargetView**);
    HRESULT CreateVertexShader(const void*, size_t, void*, ID3D11VertexShader**); HRESULT CreatePixelShader(const void*, size_t, void*, ID3D11PixelShader**); HRESULT CreateSamplerState(const D3D11_SAMPLER_DESC*, ID3D11SamplerState**); HRESULT CreateBuffer(const D3D11_BUFFER_DESC*, void*, ID3D11Buffer**); HRESULT CreateRasterizerState(const D3D11_RASTERIZER_DESC*, ID3D11RasterizerState**); HRESULT CreateBlendState(const D3D11_BLEND_DESC*, ID3D11BlendState**);
};
struct ID3D11DeviceContext : GlObj
{
    using GlObj::GlObj; struct Pipe; Pipe* s = nullptr; ~ID3D11DeviceContext() override;
    void ClearRenderTargetView(ID3D11RenderTargetView*, const float*); void UpdateSubresource(ID3D11Resource*, UINT, const D3D11_BOX*, const void*, UINT pitch, UINT); void CopyResource(ID3D11Texture2D* dst, ID3D11Texture2D* src); HRESULT Map(ID3D11Resource*, UINT, int, UINT, D3D11_MAPPED_SUBRESOURCE*); void Unmap(ID3D11Resource*, UINT); void Flush(); void Draw(UINT, UINT);
    void OMSetRenderTargets(UINT, ID3D11RenderTargetView* const*, void*); void OMSetBlendState(ID3D11BlendState*, const float*, UINT); void RSSetViewports(UINT, const D3D11_VIEWPORT*); void PSSetShader(ID3D11PixelShader*, void*, UINT); void PSSetSamplers(UINT, UINT, ID3D11SamplerState* const*); void PSSetConstantBuffers(UINT, UINT, ID3D11Buffer* const*); void PSSetShaderResources(UINT, UINT, ID3D11ShaderResourceView* const*);
    void RSSetState(ID3D11RasterizerState*) {} void IASetPrimitiveTopology(int) {} void IASetInputLayout(void*) {} void VSSetShader(ID3D11VertexShader*, void*, UINT) {}
};
/// 새 OpenGL 문맥(스레드 하나에 하나). cpu 면 그래픽 카드를 쓰지 않는다. 못 만들면 까닭을 err 에
bool glDevice(bool cpu, ID3D11Device** dev, ID3D11DeviceContext** ctx, std::string& name, bool& soft, std::string& err);
