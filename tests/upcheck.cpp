#include "../engine/upcheck.h"
#include <vector>
#include <cassert>
int main() {
    for (int k : {2, 4}) for (int b : {4, 8}) {
        std::vector<uint8_t> a(193*101*b), z(a.size()*k*k);
        auto ok = [&] { return upValid(a.data(), z.data(), 193, 101, k, b==8); };
        assert(ok());
        for (size_t i=0; i<z.size(); i+=b)
            if (b==4) z[i]=255; else z[i+1]=0x3c;
        assert(!ok());
        for (size_t i=0; i<a.size(); i+=b)
            if (b==4) a[i]=255; else a[i+1]=0x3c;
        assert(ok());
        if (b==8) { z[1]=0x7e; assert(!ok()); }
    }
}
