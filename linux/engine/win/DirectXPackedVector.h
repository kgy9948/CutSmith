#pragma once
#include <cstdint>
#include <cstring>
namespace DirectX { namespace PackedVector { typedef uint16_t HALF;
inline float half1(uint16_t h) { uint32_t s = (h & 0x8000u) << 16, e = h >> 10 & 31, m = h & 1023, r; if (e == 0) { if (!m) r = s; else { e = 113; while (!(m & 1024)) { m <<= 1; e--; } r = s | e << 23 | (m & 1023) << 13; } } else r = s | (e == 31 ? 0x7F800000u : (e + 112) << 23) | m << 13; float f; memcpy(&f, &r, 4); return f; }
inline void XMConvertHalfToFloatStream(float* o, size_t os, const HALF* i, size_t is, size_t n) { for (size_t k = 0; k < n; k++) *(float*)((char*)o + k * os) = half1(*(const HALF*)((const char*)i + k * is)); } } }
