#pragma once
#include <algorithm>
#include <cmath>
#include <cstdint>
#include <cstring>

// Compare the mean of each sampled output footprint to its source pixel.
// Work in the buffer's own component order (BGRA8 or half RGBA).
inline float upChannel(const uint8_t* p, int channel, bool deep) {
    if (!deep) return p[channel] / 255.f;
    uint16_t v;
    std::memcpy(&v, p + channel * 2, 2);
    int exp = (v >> 10) & 31;
    if (exp == 31) return -2.f;
    if (v & 32768) return 0.f;
    if (exp >= 15) return 1.f;
    return std::ldexp(float((v & 1023) + (exp ? 1024 : 0)), exp ? exp - 25 : -24);
}
inline bool upValid(const uint8_t* src, const uint8_t* dst, int w, int h, int k, bool deep) {
    const int b = deep ? 8 : 4;
    int count = 0, bad = 0;
    double error = 0;
    for (int top = 0; top < h; top += 96) for (int left = 0; left < w; left += 96) {
        int local = 0, samples = 0;
        for (int y = top; y < std::min(top+96,h); y += 12)
        for (int x = left; x < std::min(left+96,w); x += 12) {
            const auto* p = src + (size_t(y)*w+x)*b;
            const auto* q = dst + (size_t(y)*w*k+x)*k*b;
            float diff = 0;
            for (int c = 0; c < 3; ++c) {
                float sum = 0;
                for (int j = 0; j < k; ++j) for (int i = 0; i < k; ++i) {
                    float v = upChannel(q+(j*w*k+i)*b,c,deep);
                    if (v < 0) return false;
                    sum += v;
                }
                diff = std::max(diff, std::abs(sum/(k*k)-upChannel(p,c,deep)));
            }
            error += diff;
            ++samples;
            if (diff > .32f) ++local;
        }
        if (samples >= 12 && local*3 > samples) return false;
        count += samples;
        bad += local;
    }
    return error <= count*.14 && bad*6 <= count;
}
