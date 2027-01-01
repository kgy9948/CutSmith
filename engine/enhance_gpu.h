// Enhancer 의 안쪽 (enhance.h 가 구조체 안에서 끼워 넣는다): 크기 바꾸기 · 두 장 견주기 · 2배 신경망 · 움직임 보상
#ifdef __linux__
    // 리눅스의 그리기 층은 OpenGL 3.3 이라 계산 셰이더가 없다: 이 일은 CPU 로 (AI 길에서만 쓰인다)
    GP resize(GP in, int W, int H)
    {
        if (!in || !read(*in, ba)) return nullptr; int w = in->w, h = in->h, b = deep ? 8 : 4; struct K { int a; std::vector<float> k; }; auto mk = [](int n, int N) { std::vector<K> v((size_t)N); double r = n / (double)N, f = std::max(1.0, r); for (int i = 0; i < N; i++) { double s = (i + .5) * r - .5; int a = (int)std::ceil(s - 3 * f), z = (int)std::floor(s + 3 * f); double t = 0; std::vector<double> g; for (int q = a; q <= z; q++) { double x = std::fabs((q - s) / f) * M_PI, y = x < 1e-4 ? 1 : x >= 3 * M_PI ? 0 : 3 * std::sin(x) * std::sin(x / 3) / (x * x); g.push_back(y); t += y; } v[i].a = a; for (double y : g) v[i].k.push_back((float)(y / t)); } return v; };
        auto kx = mk(w, W), ky = mk(h, H); std::vector<float> mid((size_t)W * h * 3); int nt = std::max(1, std::min(8, (int)std::thread::hardware_concurrency() - 1)); auto par = [&](int n, const std::function<void(int)>& f) { std::vector<std::thread> t; for (int k = 0; k < nt; k++) t.emplace_back([&, k] { for (int i = n * k / nt; i < n * (k + 1) / nt; i++) f(i); }); for (auto& x : t) x.join(); };
        par(h, [&](int y) { std::vector<float> r((size_t)w * 3); const uint8_t* s = ba.data() + (size_t)y * w * b; for (int x = 0; x < w; x++) for (int c = 0; c < 3; c++) r[x * 3 + c] = deep ? halfF(((const uint16_t*)s)[x * 4 + c]) : s[x * 4 + c] / 255.f; float* o = &mid[(size_t)y * W * 3]; for (int x = 0; x < W; x++) { float v[3] = {}; auto& k = kx[x]; for (size_t i = 0; i < k.k.size(); i++) { int q = std::max(0, std::min(w - 1, k.a + (int)i)) * 3; for (int c = 0; c < 3; c++) v[c] += r[q + c] * k.k[i]; } memcpy(o + x * 3, v, 12); } });
        bo.resize((size_t)W * H * b); par(H, [&](int y) { auto& k = ky[y]; std::vector<float> v((size_t)W * 3); for (size_t i = 0; i < k.k.size(); i++) { const float* m = &mid[(size_t)std::max(0, std::min(h - 1, k.a + (int)i)) * W * 3]; float g = k.k[i]; for (int x = 0; x < W * 3; x++) v[x] += m[x] * g; } uint8_t* o = bo.data() + (size_t)y * W * b; for (int x = 0; x < W; x++) { for (int c = 0; c < 3; c++) { float z = std::max(0.f, std::min(1.f, v[x * 3 + c])); if (deep) ((uint16_t*)o)[x * 4 + c] = halfOf(z); else o[x * 4 + c] = (uint8_t)(z * 255 + .5f); } if (deep) ((uint16_t*)o)[x * 4 + 3] = 0x3C00; else o[x * 4 + 3] = 255; } }); return write(bo, W, H);
    }
    std::vector<float> boxes; bool hudOn = false; float keep = 1; bool hudFind(const std::vector<GP>&, int, int) { return true; }
    bool hudRead(std::vector<uint8_t>&) { return true; }
    GP hudClean(GP a) { return a; }
    GP hudBack(GP, GP, GP o, float) { return o; }
    std::vector<uint8_t> d0, d1;
    bool diff(GP a, GP b, Diff& o) { if (!read(*a, d0) || !read(*b, d1)) return false; o = cpuDiff(d0.data(), d1.data(), a->w, a->h, a->w * (deep ? 8 : 4), deep ? 8 : 4, 0); return true; }
#else
    struct V { ComPtr<ID3D11Texture2D> t; ComPtr<ID3D11ShaderResourceView> s; ComPtr<ID3D11UnorderedAccessView> u; int w = 0, h = 0, n = 1; };
    std::map<std::string, ComPtr<ID3D11ComputeShader>> css; ComPtr<ID3D11Buffer> ccb, wb; ComPtr<ID3D11ShaderResourceView> wsv; ComPtr<ID3D11Buffer> sb, sbr[1]; ComPtr<ID3D11UnorderedAccessView> sbu; V fm[3], net;
    bool mk(V& v, int w, int h, int n, DXGI_FORMAT f)
    {
        if (v.t && v.w == w && v.h == h && v.n == n) return true; v = V{}; D3D11_TEXTURE2D_DESC d{(UINT)w, (UINT)h, 1, (UINT)n, f, {1, 0}, D3D11_USAGE_DEFAULT, D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_UNORDERED_ACCESS, 0, 0}; if (FAILED(g->dev->CreateTexture2D(&d, nullptr, &v.t))) { setErr("AI_MEMORY"); return false; }
        D3D11_SHADER_RESOURCE_VIEW_DESC s{}; s.Format = f; D3D11_UNORDERED_ACCESS_VIEW_DESC u{}; u.Format = f; if (n > 1) { s.ViewDimension = D3D11_SRV_DIMENSION_TEXTURE2DARRAY; s.Texture2DArray.MipLevels = 1; s.Texture2DArray.ArraySize = n; u.ViewDimension = D3D11_UAV_DIMENSION_TEXTURE2DARRAY; u.Texture2DArray.ArraySize = n; } else { s.ViewDimension = D3D11_SRV_DIMENSION_TEXTURE2D; s.Texture2D.MipLevels = 1; u.ViewDimension = D3D11_UAV_DIMENSION_TEXTURE2D; }
        if (FAILED(g->dev->CreateShaderResourceView(v.t.Get(), &s, &v.s)) || FAILED(g->dev->CreateUnorderedAccessView(v.t.Get(), &u, &v.u))) { setErr("AI_MEMORY"); return false; } v.w = w; v.h = h; v.n = n; return true;
    }
    ID3D11ComputeShader* cs(const char* n, const char* src)
    {
        auto& p = css[n]; if (p) return p.Get(); double t0 = now(); ComPtr<ID3DBlob> b, e; uint64_t k = 1469598103934665603ull; for (const char* q = src; *q; q++) k = (k ^ (uint8_t)*q) * 1099511628211ull;   // 처음 한 번만 번역하고 결과를 캐시에 둔다 (모두 합쳐 5초쯤 걸린다)
        char nm[48]; snprintf(nm, sizeof nm, "\\cs-%016llx.cso", (unsigned long long)k); std::string cf = c->cacheDir.empty() ? "" : c->cacheDir + nm; if (!cf.empty()) if (FILE* f = _wfopen(wide(cf).c_str(), L"rb")) { std::vector<char> d(1 << 20); size_t z = fread(d.data(), 1, d.size(), f); fclose(f); if (z > 32 && z < d.size() && !memcmp(d.data(), "DXBC", 4) && SUCCEEDED(g->dev->CreateComputeShader(d.data(), z, nullptr, &p)) && p) return p.Get(); p.Reset(); }
        HRESULT hr = D3DCompile(src, strlen(src), n, nullptr, nullptr, "main", "cs_5_0", D3DCOMPILE_OPTIMIZATION_LEVEL3, 0, &b, &e); if (FAILED(hr)) { setErr("CS %s %s", n, e ? (char*)e->GetBufferPointer() : ""); return nullptr; } g->dev->CreateComputeShader(b->GetBufferPointer(), b->GetBufferSize(), nullptr, &p); if (p && !cf.empty()) if (FILE* f = _wfopen(wide(cf + ".tmp").c_str(), L"wb")) { bool w = fwrite(b->GetBufferPointer(), 1, b->GetBufferSize(), f) == b->GetBufferSize(); w = fclose(f) == 0 && w; if (w) MoveFileExW(wide(cf + ".tmp").c_str(), wide(cf).c_str(), MOVEFILE_REPLACE_EXISTING); else DeleteFileW(wide(cf + ".tmp").c_str()); } if (getenv("CS_TIME")) fprintf(stderr, "cs %s %.2f\n", n, now() - t0); return p.Get();
    }
    /// 계산 한 번. 값은 int4 · float4 세 칸까지
    bool run(ID3D11ComputeShader* s, const void* cbv, size_t cbn, std::initializer_list<ID3D11ShaderResourceView*> in, std::initializer_list<ID3D11UnorderedAccessView*> out, int gx, int gy)
    {
        if (!s) return false; std::lock_guard<std::recursive_mutex> l(g->mu); auto* x = g->ctx.Get(); if (!ccb) { D3D11_BUFFER_DESC b{64, D3D11_USAGE_DYNAMIC, D3D11_BIND_CONSTANT_BUFFER, D3D11_CPU_ACCESS_WRITE, 0, 0}; if (FAILED(g->dev->CreateBuffer(&b, nullptr, &ccb))) return false; } D3D11_MAPPED_SUBRESOURCE m; if (FAILED(x->Map(ccb.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &m))) { setErr("AI_LOST"); return false; } memcpy(m.pData, cbv, cbn); x->Unmap(ccb.Get(), 0);
        ID3D11SamplerState* ss[] = {c->smp.Get()}; x->CSSetShader(s, nullptr, 0); x->CSSetConstantBuffers(0, 1, ccb.GetAddressOf()); x->CSSetSamplers(0, 1, ss); x->CSSetShaderResources(0, (UINT)in.size(), in.begin()); x->CSSetUnorderedAccessViews(0, (UINT)out.size(), out.begin(), nullptr); x->Dispatch(gx, gy, 1); ID3D11ShaderResourceView* z[8] = {}; ID3D11UnorderedAccessView* zu[4] = {}; x->CSSetShaderResources(0, 8, z); x->CSSetUnorderedAccessViews(0, 4, zu, nullptr); return true;
    }
    /// 계산 결과(실수 텍스처)를 이 길의 형식으로
    GP give(V& v) { auto t = g->get(1, F(), v.w, v.h); if (!t) return nullptr; static const char* S = "Texture2D t0:register(t0);float4 main(float4 p:SV_Position,float2 uv:TEXCOORD0):SV_Target{return float4(saturate(t0.Load(int3(p.xy,0)).rgb),1);}"; if (!psGive && !px(S, psGive)) return nullptr; draw(psGive.Get(), t->rtv[0].Get(), v.w, v.h, v.s.Get()); return t; }
    ComPtr<ID3D11PixelShader> psGive, psLan; bool px(const char* s, ComPtr<ID3D11PixelShader>& p) { ComPtr<ID3DBlob> b, e; if (FAILED(D3DCompile(s, strlen(s), "ps", nullptr, nullptr, "main", "ps_5_0", D3DCOMPILE_OPTIMIZATION_LEVEL3, 0, &b, &e))) { setErr("PS %s", e ? (char*)e->GetBufferPointer() : ""); return false; } return SUCCEEDED(g->dev->CreatePixelShader(b->GetBufferPointer(), b->GetBufferSize(), nullptr, &p)); }
    void draw(ID3D11PixelShader* ps, ID3D11RenderTargetView* rt, int w, int h, ID3D11ShaderResourceView* s) { std::lock_guard<std::recursive_mutex> l(g->mu); auto* x = g->ctx.Get(); D3D11_VIEWPORT vp{0, 0, (float)w, (float)h, 0, 1}; x->OMSetRenderTargets(1, &rt, nullptr); x->OMSetBlendState(nullptr, nullptr, ~0u); x->RSSetViewports(1, &vp); x->RSSetState(c->rs.Get()); x->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST); x->IASetInputLayout(nullptr); x->VSSetShader(c->vs.Get(), nullptr, 0); x->PSSetShader(ps, nullptr, 0); x->PSSetConstantBuffers(0, 1, ccb.GetAddressOf()); x->PSSetShaderResources(0, 1, &s); x->Draw(3, 0); ID3D11ShaderResourceView* z = nullptr; x->PSSetShaderResources(0, 1, &z); ID3D11RenderTargetView* zr = nullptr; x->OMSetRenderTargets(1, &zr, nullptr); }
    /// Lanczos3, 가로 · 세로 두 번. 줄일 때는 그만큼 넓게 본다
    GP resize(GP in, int W, int H)
    {
        static const char* S = R"(Texture2D t0:register(t0);cbuffer C:register(b0){float4 q;}
float L(float x){x=abs(x);if(x<1e-4)return 1;if(x>=3)return 0;x*=3.14159265;return 3*sin(x)*sin(x/3)/(x*x);}
float4 main(float4 p:SV_Position,float2 uv:TEXCOORD0):SV_Target{uint w,h;t0.GetDimensions(w,h);bool v=q.y>0.5;float n=v?h:w,r=q.x,f=max(r,1),s=((v?p.y:p.x))*r-0.5;int a=(int)ceil(s-3*f),b=(int)floor(s+3*f);float4 c=0;float k=0;[loop]for(int i=a;i<=b;i++){float g=L((i-s)/f);int j=clamp(i,0,(int)n-1);c+=t0.Load(int3(v?int2(p.x,j):int2(j,p.y),0))*g;k+=g;}c/=k;return float4(saturate(c.rgb),1);})";
        if (!psLan && !px(S, psLan)) return nullptr; auto mid = g->get(1, DXGI_FORMAT_R16G16B16A16_FLOAT, W, in->h), o = g->get(1, F(), W, H); if (!mid || !o) { setErr("AI_MEMORY"); return nullptr; } auto cbset = [&](float r, float v) { float q[16] = {r, v}; if (!ccb) { D3D11_BUFFER_DESC b{64, D3D11_USAGE_DYNAMIC, D3D11_BIND_CONSTANT_BUFFER, D3D11_CPU_ACCESS_WRITE, 0, 0}; g->dev->CreateBuffer(&b, nullptr, &ccb); } D3D11_MAPPED_SUBRESOURCE m; if (SUCCEEDED(g->ctx->Map(ccb.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &m))) { memcpy(m.pData, q, 64); g->ctx->Unmap(ccb.Get(), 0); } };
        std::lock_guard<std::recursive_mutex> l(g->mu); cbset(in->w / (float)W, 0); draw(psLan.Get(), mid->rtv[0].Get(), W, in->h, in->srv[0].Get()); cbset(in->h / (float)H, 1); draw(psLan.Get(), o->rtv[0].Get(), W, H, mid->srv[0].Get()); return o;
    }
    /// 밝기만 2배로 키우는 작은 신경망 (합성곱 일곱 층, 16갈래). 색은 Catmull-Rom 으로
    GP net2(GP in)
    {
        static const char* C1 = R"(Texture2D t0:register(t0);Texture2DArray<float4> F:register(t1);Buffer<float4> W:register(t2);Texture2DArray<float4> R:register(t3);RWTexture2DArray<float4> O:register(u0);cbuffer C:register(b0){int2 z;int at;int relu;int add;int first;int2 pad;}
[numthreads(8,8,1)]void main(uint3 d:SV_DispatchThreadID){int2 p=d.xy;if(any(p>=z))return;float4 x[9][4];int k=0;
[unroll]for(int j=-1;j<=1;j++)[unroll]for(int i=-1;i<=1;i++){int2 q=clamp(p+int2(i,j),0,z-1);if(first){x[k][0]=float4(dot(saturate(t0.Load(int3(q,0)).rgb),float3(.2126,.7152,.0722)),0,0,0);x[k][1]=x[k][2]=x[k][3]=0;}else{[unroll]for(int s=0;s<4;s++)x[k][s]=F.Load(int4(q,s,0));}k++;}
int a=at;int ni=first?1:4;[unroll]for(int o=0;o<4;o++){float4 v=0;if(first){[unroll]for(int m=0;m<9;m++){int b=a+(o*9+m)*4;float u=x[m][0].x;v+=float4(W[b].x,W[b+1].x,W[b+2].x,W[b+3].x)*u;}v+=W[a+144+o];}else{[unroll]for(int m2=0;m2<9;m2++)[unroll]for(int s2=0;s2<4;s2++){int b2=a+((o*9+m2)*4+s2)*4;float4 u2=x[m2][s2];v+=float4(dot(W[b2],u2),dot(W[b2+1],u2),dot(W[b2+2],u2),dot(W[b2+3],u2));}v+=W[a+576+o];}
if(relu)v=max(v,0);if(add)v+=R.Load(int4(p,o,0));O[int3(p,o)]=v;}})";
        static const char* C2 = R"(Texture2D t0:register(t0);Texture2DArray<float4> F:register(t1);Buffer<float4> W:register(t2);RWTexture2D<float4> O:register(u0);cbuffer C:register(b0){int2 z;int at;int relu;int add;int first;int2 pad;}
float4 cw(float t){return float4(((-0.5*t+1)*t-0.5)*t,(1.5*t-2.5)*t*t+1,((-1.5*t+2)*t+0.5)*t,(0.5*t-0.5)*t*t);}float3 P(int2 q){return saturate(t0.Load(int3(clamp(q,0,z-1),0)).rgb);}
[numthreads(8,8,1)]void main(uint3 d:SV_DispatchThreadID){int2 p=d.xy;if(any(p>=z))return;float4 v=0;int m=0;[unroll]for(int j=-1;j<=1;j++)[unroll]for(int i=-1;i<=1;i++){int2 q=clamp(p+int2(i,j),0,z-1);[unroll]for(int s=0;s<4;s++){int b=at+(m*4+s)*4;float4 u=F.Load(int4(q,s,0));v+=float4(dot(W[b],u),dot(W[b+1],u),dot(W[b+2],u),dot(W[b+3],u));}m++;}v+=W[at+144];
[unroll]for(int y=0;y<2;y++)[unroll]for(int x=0;x<2;x++){float2 t=float2(x,y)*.5+.25-.5;int2 f=p+int2(floor(t));t-=floor(t);float4 a=cw(t.x),b=cw(t.y);float3 c=0;[unroll]for(int n=0;n<4;n++)c+=b[n]*(a.x*P(f+int2(-1,n-1))+a.y*P(f+int2(0,n-1))+a.z*P(f+int2(1,n-1))+a.w*P(f+int2(2,n-1)));float Y=saturate(v[y*2+x]);O[p*2+int2(x,y)]=float4(saturate(c+Y-dot(c,float3(.2126,.7152,.0722))),1);}})";
        if (!wsv) { size_t n = sizeof FASTNET / 2; std::vector<float> f(n); for (size_t i = 0; i < n; i++) { uint32_t h = FASTNET[i], e = h >> 10 & 31, m = h & 1023; f[i] = (h & 0x8000 ? -1.f : 1.f) * (e ? std::ldexp(1 + m / 1024.f, (int)e - 15) : std::ldexp(m / 1024.f, -14)); } D3D11_BUFFER_DESC b{(UINT)n * 4, D3D11_USAGE_IMMUTABLE, D3D11_BIND_SHADER_RESOURCE, 0, 0, 0}; D3D11_SUBRESOURCE_DATA s{f.data()}; if (FAILED(g->dev->CreateBuffer(&b, &s, &wb))) return nullptr; D3D11_SHADER_RESOURCE_VIEW_DESC v{}; v.Format = DXGI_FORMAT_R32G32B32A32_FLOAT; v.ViewDimension = D3D11_SRV_DIMENSION_BUFFER; v.Buffer.NumElements = (UINT)n / 4; if (FAILED(g->dev->CreateShaderResourceView(wb.Get(), &v, &wsv))) return nullptr; }
        int w = in->w, h = in->h; for (auto& v : fm) if (!mk(v, w, h, 4, DXGI_FORMAT_R16G16B16A16_FLOAT)) return nullptr; if (!mk(net, w * 2, h * 2, 1, DXGI_FORMAT_R16G16B16A16_FLOAT)) return nullptr; auto *a = cs("net", C1), *b = cs("last", C2); int at = 0, gx = (w + 7) / 8, gy = (h + 7) / 8, q[16] = {w, h, 0, 0, 0, 1}; if (!a || !b) return nullptr;
        if (!run(a, q, 64, {in->srv[0].Get(), nullptr, wsv.Get(), nullptr}, {fm[0].u.Get()}, gx, gy)) return nullptr; at = 148; q[5] = 0; int s = 0; for (int i = 1; i <= 5; i++) { int o = i % 2 ? 1 : 2; q[2] = at; q[3] = i < 5; q[4] = i == 5; if (!run(a, q, 64, {nullptr, fm[s].s.Get(), wsv.Get(), fm[0].s.Get()}, {fm[o].u.Get()}, gx, gy)) return nullptr; s = o; at += 580; }
        q[2] = at; if (!run(b, q, 64, {in->srv[0].Get(), fm[s].s.Get(), wsv.Get()}, {net.u.Get()}, gx, gy)) return nullptr; return give(net);
    }
    /// 두 장이 얼마나 다른가. 32×18 칸마다 (평균 차이, 4×4 묶음의 가장 큰 차이, 두 장의 칸 평균)
    bool diff(GP a, GP b, Diff& o)
    {
        static const char* S = R"(Texture2D A:register(t0);Texture2D B:register(t1);RWTexture2D<float4> O:register(u0);cbuffer C:register(b0){int2 z;int2 n;}
[numthreads(4,3,1)]void main(uint3 d:SV_DispatchThreadID){int2 p0=int2(d.xy)*z/n,p1=int2(d.xy+1)*z/n;float s=0,m=0,ya=0,yb=0,c=0;[loop]for(int y=p0.y;y<p1.y;y+=4)[loop]for(int x=p0.x;x<p1.x;x+=4){float q=0;[unroll]for(int j=0;j<4;j++)[unroll]for(int i=0;i<4;i++){int3 k=int3(min(int2(x+i,y+j),z-1),0);float3 u=A.Load(k).rgb,v=B.Load(k).rgb,e=abs(u-v);q+=max(e.r,max(e.g,e.b));ya+=dot(u,float3(.2126,.7152,.0722));yb+=dot(v,float3(.2126,.7152,.0722));}q/=16;s+=q;m=max(m,q);c+=1;}O[d.xy]=float4(s/c,m,ya/c/16,yb/c/16);})";
        if (!mk(dv, 32, 18, 1, DXGI_FORMAT_R32G32B32A32_FLOAT)) return false; int q[16] = {a->w, a->h, 32, 18}; if (!run(cs("diff", S), q, 64, {a->srv[0].Get(), b->srv[0].Get()}, {dv.u.Get()}, 8, 6)) return false; std::vector<float> v; if (!cells(v)) return false; o = Diff{}; for (size_t i = 0; i < v.size(); i += 4) { auto* f = &v[i]; o.mean += f[0] * 255 / 576; o.moving += f[0] * 255 > 2 ? 1 / 576. : 0; o.cell = std::max<double>(o.cell, f[0] * 255); o.fine = std::max<double>(o.fine, f[1] * 255); o.scene += std::fabs(f[2] - f[3]) * 255 / 576; } return true;
    }
    /// 32×18 칸의 값을 읽는다
    bool cells(std::vector<float>& v)
    {
        std::lock_guard<std::recursive_mutex> l(g->mu);
        if (!dst) { D3D11_TEXTURE2D_DESC d; dv.t->GetDesc(&d); d.Usage = D3D11_USAGE_STAGING; d.BindFlags = 0; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ; if (FAILED(g->dev->CreateTexture2D(&d, nullptr, &dst))) return false; } g->ctx->CopyResource(dst.Get(), dv.t.Get()); D3D11_MAPPED_SUBRESOURCE m; if (FAILED(g->ctx->Map(dst.Get(), 0, D3D11_MAP_READ, 0, &m))) { setErr("AI_LOST"); return false; }
        v.resize(32 * 18 * 4); for (int y = 0; y < 18; y++) memcpy(&v[(size_t)y * 128], (uint8_t*)m.pData + (size_t)y * m.RowPitch, 512); g->ctx->Unmap(dst.Get(), 0); return true;
    }
    V dv; ComPtr<ID3D11Texture2D> dst;
    // ── 움직임 보상: 만들 장면의 격자에서, 거친 그림부터 고운 그림으로 내려가며 앞뒤가 가장 잘 맞는 움직임을 찾는다 (구멍이 생기지 않는 방식) ──
    struct Pyr { int64_t id = -1; V l[7]; } py[2]; V mv[2][7], mo; int levels = 0;
    bool pyramid(GP a, int64_t id, Pyr& p)
    {
        static const char* S0 = "Texture2D A:register(t0);RWTexture2D<float> O:register(u0);cbuffer C:register(b0){int2 z;}[numthreads(8,8,1)]void main(uint3 d:SV_DispatchThreadID){if(any(int2(d.xy)>=z))return;O[d.xy]=dot(A.Load(int3(d.xy,0)).rgb,float3(.2126,.7152,.0722));}";
        static const char* S1 = "Texture2D<float> A:register(t0);RWTexture2D<float> O:register(u0);SamplerState s:register(s0);cbuffer C:register(b0){int2 z;}[numthreads(8,8,1)]void main(uint3 d:SV_DispatchThreadID){if(any(int2(d.xy)>=z))return;float2 u=(d.xy+.5)/z,e=.5/z;O[d.xy]=(A.SampleLevel(s,u+e*float2(-.5,-.5)*2,0)+A.SampleLevel(s,u+e*float2(.5,-.5)*2,0)+A.SampleLevel(s,u+e*float2(-.5,.5)*2,0)+A.SampleLevel(s,u+e*float2(.5,.5)*2,0))*.25;}";
        int w = a->w, h = a->h; levels = 0; for (int i = 0; i < 7; i++) { if (i && std::min(w, h) < 24) break; if (!mk(p.l[i], w, h, 1, DXGI_FORMAT_R16_FLOAT)) return false; int q[16] = {w, h}; if (!run(i ? cs("down", S1) : cs("luma", S0), q, 64, {i ? p.l[i - 1].s.Get() : a->srv[0].Get()}, {p.l[i].u.Get()}, (w + 7) / 8, (h + 7) / 8)) return false; levels = i + 1; w = (w + 1) / 2; h = (h + 1) / 2; } p.id = id; return true;
    }
    GP motion(GP a, int64_t ia, GP b, int64_t ib, float t)
    {
        // 벡터의 단위는 그 층의 점. 한 칸은 8×8 점이고 12×12 점을 견준다
        static const char* ME = R"(Texture2D<float> A:register(t0);Texture2D<float> B:register(t1);Texture2D<float4> P:register(t2);RWTexture2D<float4> O:register(u0);SamplerState s:register(s0);cbuffer C:register(b0){int2 z;int2 n;int2 pn;int mode;int top;float t;float lam;float2 pad;}
static float2 iz;static float2 ctr;
float sad(float2 v){float e=0;[unroll]for(int j=0;j<6;j++)[unroll]for(int i=0;i<6;i++){float2 q=ctr+float2(i*2-5,j*2-5);e+=abs(A.SampleLevel(s,(q-v*t)*iz,0)-B.SampleLevel(s,(q+v*(1-t))*iz,0));}return e/36;}
[numthreads(8,8,1)]void main(uint3 d:SV_DispatchThreadID){int2 g=d.xy;if(any(g>=n))return;iz=1.0/z;ctr=(g+.5)*8;float2 pr=0;float2 bv=0;float bc;
if(mode==0){if(!top){float2 u=(g+.5)/2-.5;pr=P.Load(int3(clamp(int2(round(u)),0,pn-1),0)).xy*2;}bv=pr;bc=sad(bv);float zc=sad(0)+lam*min(length(pr),8)*.25;if(zc<=bc+.002){bv=0;bc=zc;}
 if(!top){int2 c0=int2(floor((g+.5)/2-.5));[loop]for(int k=0;k<4;k++){float2 v=P.Load(int3(clamp(c0+int2(k&1,k>>1),0,pn-1),0)).xy*2;float c=sad(v)+lam*min(length(v-pr),8)*.25;if(c<bc){bc=c;bv=v;}}}
 float st=top?4:2;[loop]for(int r=0;r<(top?5:4);r++){float2 o=bv;[loop]for(int k2=0;k2<8;k2++){float2 dr=float2(k2<3?-1:k2<5?0:1,k2==0||k2==3||k2==5?-1:k2==1||k2==6?0:1);float2 v=o+dr*st;float c=sad(v)+lam*min(length(v-pr),8)*.25;if(c<bc){bc=c;bv=v;}}st*=.5;}}
else{ // 이웃의 움직임을 빌려 와 견준다: 외딴 오류가 사라진다
 float2 v9[9];float2 av=0;[unroll]for(int k=0;k<9;k++){v9[k]=P.Load(int3(clamp(g+int2(k%3-1,k/3-1),0,n-1),0)).xy;}bv=v9[4];bc=1e9;[loop]for(int m=0;m<9;m++){float ds=0;[unroll]for(int q=0;q<9;q++)ds+=min(length(v9[m]-v9[q]),8);float c=sad(v9[m])+lam*ds/9;if(c<bc){bc=c;bv=v9[m];}}}
O[g]=float4(bv,sad(bv),0);})";
        // 점마다 둘레 아홉 칸의 움직임을 모두 대 보고, 앞뒤 색이 잘 맞는 것일수록 크게 섞는다.
        static const char* MC = R"(Texture2D A:register(t0);Texture2D B:register(t1);Texture2D<float4> P:register(t2);Texture2D<float> W:register(t3);RWTexture2D<float4> O:register(u0);SamplerState s:register(s0);cbuffer C:register(b0){int2 z;int2 n;int2 pn;int mode;int top;float t;float lam;float2 pad;}
float3 a_(float2 q){return A.SampleLevel(s,q/z,0).rgb;}float3 b_(float2 q){return B.SampleLevel(s,q/z,0).rgb;}float mx(float3 c){return max(c.r,max(c.g,c.b));}
[numthreads(8,8,1)]void main(uint3 d:SV_DispatchThreadID){int2 p=d.xy;if(any(p>=z))return;float2 q=p+.5;int2 g=p/8;float3 sum=0;float w=0,best=1;float3 ca=a_(q),cb=b_(q);
[loop]for(int k=0;k<9;k++){int2 h=clamp(g+int2(k%3-1,k/3-1),0,n-1);float4 m=P.Load(int3(h,0));float2 pa=q-m.xy*t,pb=q+m.xy*(1-t);float3 x=a_(pa),y=b_(pb);float e=mx(abs(x-y));[unroll]for(int j=0;j<4;j++){float2 o=float2(j<2?-1.5:1.5,(j&1)?-1.5:1.5);e+=mx(abs(a_(pa+o)-b_(pb+o)));}e/=5;best=min(best,e);float2 ds=(q-(h+.5)*8)/8;float r=exp(-dot(ds,ds)*1.5)*exp(-e*26)+1e-6;
 bool oa=any(pa<0)||any(pa>z),ob=any(pb<0)||any(pb>z);float ka=(1-t)*(oa?.001:1),kb=t*(ob?.001:1);if(mode==2){ka*=1.01-W.SampleLevel(s,pa/z,0);kb*=1.01-W.SampleLevel(s,pb/z,0);}float3 v=(x*ka+y*kb)/max(ka+kb,1e-6);sum+=v*r;w+=r;}float3 o=sum/w;
float3 f=lerp(ca,cb,t);o=lerp(o,f,smoothstep(.22,.45,best));O[p]=float4(o,best);})";
        auto pick = [&](GP x, int64_t id) { for (auto& p : py) if (p.id == id) return &p; Pyr* q = py[0].id == ia || py[0].id == ib ? &py[1] : &py[0]; return pyramid(x, id, *q) ? q : (Pyr*)nullptr; }; Pyr* A = pick(a, ia); if (!A) return nullptr; Pyr* B = pick(b, ib); if (!B) return nullptr;
        struct { int z[2], n[2], pn[2], mode, top; float t, lam, pad[6]; } q{}; static_assert(sizeof q == 64, ""); q.t = t; V* prev = nullptr; auto* me = cs("me", ME);
        for (int l = levels - 1; l >= 0; l--) { int w = A->l[l].w, h = A->l[l].h, nx = (w + 7) / 8, ny = (h + 7) / 8; q.z[0] = w; q.z[1] = h; q.n[0] = nx; q.n[1] = ny; q.pn[0] = prev ? prev->w : 1; q.pn[1] = prev ? prev->h : 1; q.top = prev == nullptr; for (auto& m : mv) if (!mk(m[l], nx, ny, 1, DXGI_FORMAT_R16G16B16A16_FLOAT)) return nullptr;
            q.mode = 0; q.lam = .004f; if (!run(me, &q, 64, {A->l[l].s.Get(), B->l[l].s.Get(), prev ? prev->s.Get() : nullptr}, {mv[0][l].u.Get()}, (nx + 7) / 8, (ny + 7) / 8)) return nullptr; q.mode = 1; q.lam = .006f; for (int k = 0; k < 2; k++) if (!run(me, &q, 64, {A->l[l].s.Get(), B->l[l].s.Get(), mv[k][l].s.Get()}, {mv[1 - k][l].u.Get()}, (nx + 7) / 8, (ny + 7) / 8)) return nullptr; prev = &mv[0][l]; }
        if (!mk(mo, a->w, a->h, 1, DXGI_FORMAT_R16G16B16A16_FLOAT)) return nullptr; q.z[0] = a->w; q.z[1] = a->h; q.n[0] = prev->w; q.n[1] = prev->h; q.mode = hudOn ? 2 : 0; if (!run(cs("mc", MC), &q, 64, {a->srv[0].Get(), b->srv[0].Get(), prev->s.Get(), hudOn ? hw.s.Get() : nullptr}, {mo.u.Get()}, (a->w + 7) / 8, (a->h + 7) / 8)) return nullptr;
        static const char* AV = "Texture2D A:register(t0);RWTexture2D<float4> O:register(u0);cbuffer C:register(b0){int2 z;int2 n;}[numthreads(4,3,1)]void main(uint3 d:SV_DispatchThreadID){int2 a=int2(d.xy)*z/n,b=int2(d.xy+1)*z/n;float s=0,c=0;[loop]for(int y=a.y;y<b.y;y+=3)[loop]for(int x=a.x;x<b.x;x+=3){s+=A.Load(int3(x,y,0)).a;c++;}O[d.xy]=s/max(c,1);}";
        int r[16] = {a->w, a->h, 32, 18}; std::vector<float> v; if (!mk(dv, 32, 18, 1, DXGI_FORMAT_R32G32B32A32_FLOAT) || !run(cs("avg", AV), r, 64, {mo.s.Get()}, {dv.u.Get()}, 8, 6) || !cells(v)) return nullptr; resid = 0; bad = 0; for (size_t i = 0; i < v.size(); i += 4) { resid += v[i] * 255 / 576; if (v[i] > .07f) bad += 1 / 576.; } return give(mo);
    }
    /// 화면에 붙어 있는 글자 · 조준점 · 표시를 찾는다. 사이 장면을 만들기 전에 지워 두었다가(그러지 않으면 배경에 끌려가 겹쳐 보인다) 만든 뒤 제자리에 도로 얹는다.
    /// 배경이 움직인 서로 다른 장 f (4~8장)에서, 둘레보다 밝거나 어두운 정도가 내내 같은 쪽으로 남는 점이 그것이다. 반투명해서 값이 배경 따라 바뀌는 1점짜리 선도 잡힌다. 늘리기 전의 크기에서 본다
    V hm, hw; bool hudOn = false; float keep = 1;
    bool hudFind(const std::vector<GP>& f, int W, int H)
    {
        static const char* H1 = R"(Texture2D F[8]:register(t0);RWTexture2D<float4> O:register(u0);cbuffer C:register(b0){int2 z;int n;float k;}float mx(float3 c){return max(c.r,max(c.g,c.b));}
static int2 p;static float3 lo1,lo2,hi1,hi2,a1,a2,b1,b2,v1,v2,w1,w2,x1_,x2_,y1_,y2_;
void two(float3 v,inout float3 l1,inout float3 l2,inout float3 h1,inout float3 h2){l2=min(l2,max(l1,v));l1=min(l1,v);h2=max(h2,min(h1,v));h1=max(h1,v);}
void top(float3 v,inout float3 x1,inout float3 x2,inout float3 x3){float3 a=max(x1,v),b=min(x1,v);x1=a;a=max(x2,b);b=min(x2,b);x2=a;x3=max(x3,b);}
// 둘레 여덟 점에서 세 번째로 밝은(어두운) 점과 견준다: 선은 둘레를 두 번 지나므로, 선 위의 점은 잡히고 선 곁의 점은 잡히지 않는다
void ring(Texture2D T,int r,float3 c,inout float3 l1,inout float3 l2,inout float3 h1,inout float3 h2){float3 a1_=-9,a2_=-9,a3_=-9,b1_=-9,b2_=-9,b3_=-9;[unroll]for(int i=0;i<8;i++){int2 d=int2(i<3?-1:i<5?0:1,i==0||i==3||i==5?-1:i==1||i==6?0:1);float3 u=T.Load(int3(clamp(p+d*r,0,z-1),0)).rgb;top(u,a1_,a2_,a3_);top(-u,b1_,b2_,b3_);}float3 up=c-a3_,dn=c+b3_;two(up,l1,l2,x1_,x2_);two(dn,y1_,y2_,h1,h2);}
void add(Texture2D T){float3 c=T.Load(int3(p,0)).rgb;ring(T,2,c,lo1,lo2,hi1,hi2);ring(T,6,c,a1,a2,b1,b2);two(c,v1,v2,w1,w2);}
[numthreads(8,8,1)]void main(uint3 d:SV_DispatchThreadID){p=d.xy;if(any(p>=z))return;lo1=lo2=a1=a2=v1=v2=y1_=y2_=9;x1_=x2_=-9;hi1=hi2=b1=b2=w1=w2=-9;add(F[0]);add(F[1]);add(F[2]);if(n>3)add(F[3]);if(n>4)add(F[4]);if(n>5)add(F[5]);if(n>6)add(F[6]);if(n>7)add(F[7]);
bool o=n>5;float3 s=max(max(o?lo2:lo1,o?a2:a1),-min(o?hi2:hi1,o?b2:b1));float th=(n>5?1:n>4?1.3:1.8)/k;float3 g=o?min(w2-v1,w1-v2):w1-v1;O[p]=float4(smoothstep(.022*th,.05*th,mx(s)),mx(g),n>3?smoothstep(n>5?.065:.045,n>5?.03:.02,mx(w1-v1)):0,max(0,mx(s)));})";
        // 막힌 그림(글자 안쪽 · 아이콘)은 값이 그대로인 점이 위의 점 가까이에 있을 때, 넓은 판은 여러 장에서 거의 같은 값일 때. 둘레로 반 점쯤 번지게
        static const char* H2 = R"(Texture2D<float4> M:register(t0);RWTexture2D<float> O:register(u0);SamplerState sm:register(s0);cbuffer C:register(b0){int2 z;int2 n;}
// 반투명한 판의 테두리는 아주 옅지만 길게 이어진다: 가로나 세로로 양쪽 여덟 점이 모두 옅게 남으면 테두리로 본다
float run(int2 p,int2 d){float a=0,b=0;[unroll]for(int i=1;i<=8;i++){a+=min(M.Load(int3(clamp(p+d*i,0,n-1),0)).w,.03);b+=min(M.Load(int3(clamp(p-d*i,0,n-1),0)).w,.03);}return smoothstep(.007,.013,min(min(a,b)/8,M.Load(int3(p,0)).w));}
float at(int2 p){p=clamp(p,0,n-1);float3 c=M.Load(int3(p,0)).xyz;float s=c.x,t=0,m=0,g=0;[unroll]for(int j=-2;j<=2;j++)[unroll]for(int i=-2;i<=2;i++){float2 vg=M.Load(int3(clamp(p+int2(i,j),0,n-1),0)).xz;float v=vg.x;g+=max(vg.x,vg.y);t+=v;m=max(m,v*(max(abs(i),abs(j))<2?1:.7));}float e=0;[branch]if(c.y<.2){float4 o=0;[loop]for(int k=2;k<=8;k++){o.x=max(o.x,M.Load(int3(clamp(p+int2(k,0),0,n-1),0)).x);o.y=max(o.y,M.Load(int3(clamp(p-int2(k,0),0,n-1),0)).x);o.z=max(o.z,M.Load(int3(clamp(p+int2(0,k),0,n-1),0)).x);o.w=max(o.w,M.Load(int3(clamp(p-int2(0,k),0,n-1),0)).x);}e=min(min(o.x,o.y),min(o.z,o.w))*smoothstep(.2,.1,c.y);}   // 지도처럼 선으로 둘러싸인 반투명한 안쪽
return max(max(e,s*smoothstep(.8,2.2,t)),max(smoothstep(.13,.06,c.y)*smoothstep(1.5,4,t)*m,c.z*smoothstep(8,13,g)));}
float rim(int2 p){p=clamp(p,0,n-1);return max(run(p,int2(1,0)),run(p,int2(0,1)));}
[numthreads(8,8,1)]void main(uint3 d:SV_DispatchThreadID){int2 p=d.xy;if(any(p>=z))return;float2 u=(p+.5)*n/z-.5;int2 f=floor(u);float w=0;[unroll]for(int j=-1;j<=2;j++)[unroll]for(int i=-1;i<=2;i++){float l=length(f+int2(i,j)-u);if(l<1.9)w=max(w,max(at(f+int2(i,j)),rim(f+int2(i,j)))*saturate(1.9-l));}O[p]=saturate(w);})";
        hudOn = false; if (f.size() < 3 || keep <= 0) return true; int w = f[0]->w, h = f[0]->h, n = std::min<int>(8, (int)f.size()); if (!mk(hm, w, h, 1, DXGI_FORMAT_R16G16B16A16_FLOAT) || !mk(hw, W, H, 1, DXGI_FORMAT_R16_FLOAT)) return false; struct { int w, h, n; float k; int p[12]; } q{w, h, n, keep}; int r[16] = {W, H, w, h}; auto S = [&](int i) { return i < n ? f[i]->srv[0].Get() : nullptr; };
        return hudOn = run(cs("hud1", H1), &q, 64, {S(0), S(1), S(2), S(3), S(4), S(5), S(6), S(7)}, {hm.u.Get()}, (w + 7) / 8, (h + 7) / 8) && run(cs("hud2", H2), r, 64, {hm.s.Get()}, {hw.u.Get()}, (W + 7) / 8, (H + 7) / 8);
    }
    /// 지운 자리를 한 점에 1바이트로
    ComPtr<ID3D11Texture2D> hst; int hsw = 0, hsh = 0;
    bool hudRead(std::vector<uint8_t>& o)
    {
        if (!hst || hsw != hw.w || hsh != hw.h) { D3D11_TEXTURE2D_DESC d; hw.t->GetDesc(&d); d.Usage = D3D11_USAGE_STAGING; d.BindFlags = 0; d.CPUAccessFlags = D3D11_CPU_ACCESS_READ; hst.Reset(); if (FAILED(g->dev->CreateTexture2D(&d, nullptr, &hst))) { setErr("AI_MEMORY"); return false; } hsw = hw.w; hsh = hw.h; }
        std::lock_guard<std::recursive_mutex> l(g->mu); g->ctx->CopyResource(hst.Get(), hw.t.Get()); D3D11_MAPPED_SUBRESOURCE m; if (FAILED(g->ctx->Map(hst.Get(), 0, D3D11_MAP_READ, 0, &m))) { setErr("AI_LOST"); return false; } o.resize(((size_t)hsw * hsh + 3) & ~(size_t)3); for (int y = 0; y < hsh; y++) { auto* s = (const uint16_t*)((uint8_t*)m.pData + (size_t)y * m.RowPitch); uint8_t* q = o.data() + (size_t)y * hsw; for (int x = 0; x < hsw; x++) q[x] = s[x] == 0 ? 0 : (uint8_t)(std::min(1.f, halfF(s[x])) * 255 + .5f); } g->ctx->Unmap(hst.Get(), 0); return true;
    }
    /// 글자가 있던 자리를 둘레의 색으로 메운다
    GP hudClean(GP a)
    {
        static const char* S = R"(Texture2D A:register(t0);Texture2D<float> W:register(t1);RWTexture2D<float4> O:register(u0);cbuffer C:register(b0){int2 z;}
[numthreads(8,8,1)]void main(uint3 d:SV_DispatchThreadID){int2 p=d.xy;if(any(p>=z))return;float3 c=A.Load(int3(p,0)).rgb;float w=W.Load(int3(p,0));if(w>.01){float3 s=c*1e-4;float n=1e-4;float u=z.y/1080.0;[loop]for(int r=0;r<7;r++){float R=max(r+1,(3+r*r*1.1+r*2)*u);[loop]for(int k=0;k<12;k++){float a=(k+r*.5)*.5235988;float2 o=float2(cos(a),sin(a))*R;int3 q=int3(clamp(p+int2(round(o)),0,z-1),0);float g=saturate(1-W.Load(q)*2)/(R*R);s+=A.Load(q).rgb*g;n+=g;}}c=lerp(c,s/n,w);}O[p]=float4(c,1);})";
        int w = a->w, h = a->h, q[16] = {w, h}; if (!mk(mo, w, h, 1, DXGI_FORMAT_R16G16B16A16_FLOAT) || !run(cs("hud3", S), q, 64, {a->srv[0].Get(), hw.s.Get()}, {mo.u.Get()}, (w + 7) / 8, (h + 7) / 8)) return nullptr; return give(mo);
    }
    GP hudBack(GP a, GP b, GP o, float t)
    {
        static const char* S = R"(Texture2D A:register(t0);Texture2D B:register(t1);Texture2D X:register(t2);Texture2D<float> W:register(t3);RWTexture2D<float4> O:register(u0);cbuffer C:register(b0){int2 z;float t;int n;int on;int3 pad;}cbuffer R:register(b1){float4 box[8];}
[numthreads(8,8,1)]void main(uint3 d:SV_DispatchThreadID){if(any(int2(d.xy)>=z))return;int3 c=int3(d.xy,0);float3 a=A.Load(c).rgb,b=B.Load(c).rgb,o=X.Load(c).rgb;if(on)o=lerp(o,lerp(a,b,t),W.Load(c));float2 p=d.xy+.5;float m=0;[loop]for(int i=0;i<n;i++){float2 e=min(p-box[i].xy*z,box[i].zw*z-p);m=max(m,saturate(min(e.x,e.y)/max(2,z.y/180.0)+.5));}O[d.xy]=float4(lerp(o,t<.5?a:b,m),1);})";
        struct { int w, h; float t; int n, on, p[11]; } q{a->w, a->h, t, (int)boxes.size() / 4, hudOn}; if (!mk(mo, a->w, a->h, 1, DXGI_FORMAT_R16G16B16A16_FLOAT)) return nullptr; if (!bxb) { float f[32] = {}; for (size_t i = 0; i < boxes.size() && i < 32; i++) f[i] = boxes[i]; D3D11_BUFFER_DESC d{128, D3D11_USAGE_IMMUTABLE, D3D11_BIND_CONSTANT_BUFFER, 0, 0, 0}; D3D11_SUBRESOURCE_DATA sd{f}; if (FAILED(g->dev->CreateBuffer(&d, &sd, &bxb))) return nullptr; } g->ctx->CSSetConstantBuffers(1, 1, bxb.GetAddressOf());
        if (!run(cs("hud4", S), &q, 64, {a->srv[0].Get(), b->srv[0].Get(), o->srv[0].Get(), hudOn ? hw.s.Get() : nullptr}, {mo.u.Get()}, (a->w + 7) / 8, (a->h + 7) / 8)) return nullptr; return give(mo);
    }
    ComPtr<ID3D11Buffer> bxb; std::vector<float> boxes;   // 사용자가 그은 칸 (왼쪽 · 위 · 오른쪽 · 아래, 0~1): 그 안은 가까운 장을 그대로
#endif
