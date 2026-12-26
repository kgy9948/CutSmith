// 리눅스에서 엔진을 그대로 컴파일하기 위한 Windows 이름들. 엔진이 쓰는 만큼만 있다
#pragma once
#include <cfloat>
#include <climits>
#include <cstdint>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <string>
#include <unistd.h>
#include <fcntl.h>
#include <time.h>
#define __stdcall
#define __cdecl
#define __declspec(x) __attribute__((visibility("default")))
typedef unsigned int UINT; typedef uint32_t DWORD; typedef int32_t HRESULT; typedef int BOOL; typedef uint8_t BYTE; typedef uint64_t UINT64; typedef int64_t LONGLONG; typedef void* HANDLE; typedef void* HWND; typedef void* HMODULE; typedef void* LPVOID;
struct RECT { int left, top, right, bottom; }; struct LARGE_INTEGER { LONGLONG QuadPart; }; struct GUID { uint32_t a; uint16_t b, c; uint8_t d[8]; };
#define TRUE 1
#define FALSE 0
#define S_OK 0
#define E_FAIL ((HRESULT)0x80004005)
#define SUCCEEDED(x) ((HRESULT)(x) >= 0)
#define FAILED(x) ((HRESULT)(x) < 0)
#define COINIT_MULTITHREADED 0
inline HRESULT CoInitializeEx(void*, int) { return S_OK; } inline void CoUninitialize() {} inline void Sleep(DWORD ms) { usleep(ms * 1000u); }
inline bool DeleteFileW(const char* p) { return unlink(p) == 0; }
#define sscanf_s sscanf
// 파일 하나를 고쳐 쓰는 데 쓰는 것 (mp4 꼬리표)
#define GENERIC_READ 1
#define GENERIC_WRITE 2
#define OPEN_EXISTING 3
#define FILE_BEGIN SEEK_SET
#define INVALID_HANDLE_VALUE ((HANDLE)(intptr_t)-1)
inline HANDLE CreateFileW(const char* p, int, int, void*, int, int, void*) { return (HANDLE)(intptr_t)open(p, O_RDWR | O_CLOEXEC); } inline void CloseHandle(HANDLE h) { close((int)(intptr_t)h); }
inline BOOL SetFilePointerEx(HANDLE h, LARGE_INTEGER l, void*, int w) { return lseek((int)(intptr_t)h, l.QuadPart, w) >= 0; } inline BOOL ReadFile(HANDLE h, void* b, DWORD n, DWORD* g, void*) { DWORD k = 0; while (k < n) { ssize_t r = read((int)(intptr_t)h, (char*)b + k, n - k); if (r <= 0) break; k += (DWORD)r; } *g = k; return TRUE; } inline BOOL WriteFile(HANDLE h, const void* b, DWORD n, DWORD* g, void*) { ssize_t r = write((int)(intptr_t)h, b, n); *g = r < 0 ? 0 : (DWORD)r; return r == (ssize_t)n; }
#define MOVEFILE_REPLACE_EXISTING 1
#define MOVEFILE_WRITE_THROUGH 8
/// 다 쓴 것을 디스크까지 보낸 뒤 바꿔 끼운다
inline bool MoveFileExW(const char* a, const char* b, int) { int f = open(a, O_RDONLY | O_CLOEXEC); if (f >= 0) { fsync(f); close(f); } return rename(a, b) == 0; }
inline FILE* _wfopen(const char* p, const char* m) { return fopen(p, m); } inline DWORD GetCurrentProcessId() { return (DWORD)getpid(); }
#include <errno.h>
inline unsigned long GetLastError() { return (unsigned long)errno; }
inline void QueryPerformanceFrequency(LARGE_INTEGER* l) { l->QuadPart = 1000000000; } inline void QueryPerformanceCounter(LARGE_INTEGER* l) { timespec t; clock_gettime(CLOCK_MONOTONIC, &t); l->QuadPart = t.tv_sec * 1000000000LL + t.tv_nsec; }
