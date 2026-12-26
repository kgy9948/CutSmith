#pragma once
#include <utility>
namespace Microsoft { namespace WRL {
template <class T> class ComPtr
{
    T* p = nullptr;
public:
    ComPtr() {} ComPtr(std::nullptr_t) {} ComPtr(T* q) : p(q) { if (p) p->AddRef(); } ComPtr(const ComPtr& o) : p(o.p) { if (p) p->AddRef(); } ComPtr(ComPtr&& o) noexcept : p(o.p) { o.p = nullptr; } ~ComPtr() { Reset(); }
    ComPtr& operator=(const ComPtr& o) { if (o.p) o.p->AddRef(); T* q = p; p = o.p; if (q) q->Release(); return *this; } ComPtr& operator=(ComPtr&& o) noexcept { std::swap(p, o.p); return *this; } ComPtr& operator=(std::nullptr_t) { Reset(); return *this; }
    void Reset() { if (p) { T* q = p; p = nullptr; q->Release(); } } T* Get() const { return p; } T* operator->() const { return p; } explicit operator bool() const { return p != nullptr; } T** GetAddressOf() { return &p; } T** ReleaseAndGetAddressOf() { Reset(); return &p; } struct Ref { ComPtr* q; operator T**() const { return q->ReleaseAndGetAddressOf(); } operator ComPtr*() const { return q; } }; Ref operator&() { return {this}; }
};
} }
