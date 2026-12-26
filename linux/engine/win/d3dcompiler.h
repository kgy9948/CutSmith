#pragma once
#include "d3d11_4.h"
struct ID3DBlob { std::atomic<int> rc{1}; std::string s; unsigned AddRef() { return ++rc; } unsigned Release() { int n = --rc; if (!n) delete this; return n; } void* GetBufferPointer() { return &s[0]; } size_t GetBufferSize() { return s.size(); } };
#define D3DCOMPILE_OPTIMIZATION_LEVEL3 0
#define D3DCOMPILE_ENABLE_BACKWARDS_COMPATIBILITY 0
/// 셰이더는 만들 때 GLSL 로 옮겨 둔 것(shaders.pack)에서 찾는다
HRESULT D3DCompile(const void* src, size_t n, const char*, void*, void*, const char* entry, const char* target, UINT, UINT, ID3DBlob** out, ID3DBlob** err);
