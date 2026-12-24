"""첫 실행 시험: 갓 설치한 상태로 실제 앱을 켜서(시험 모드 없이) 처음 설정을 끝까지 누르고 주요 창을 연다. 창이 하나라도 1초 넘게 답이 없으면 실패
python tests/t_first.py <무설치판 폴더>   — 보이지 않는 데스크톱에서 돌고 설정은 그 폴더의 복사본에만 남는다"""
import ctypes as C, os, shutil, subprocess, sys, time
from ctypes import wintypes as W
u = C.WinDLL('user32', use_last_error=True); k = C.WinDLL('kernel32', use_last_error=True); u.SetProcessDpiAwarenessContext(C.c_void_p(-4)); ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
u.CreateDesktopW.restype = C.c_void_p; u.CreateDesktopW.argtypes = [W.LPCWSTR, C.c_void_p, C.c_void_p, W.DWORD, W.DWORD, C.c_void_p]; u.SetThreadDesktop.argtypes = [C.c_void_p]; u.SendMessageTimeoutW.argtypes = [W.HWND, W.UINT, W.WPARAM, C.c_void_p, W.UINT, W.UINT, C.c_void_p]; u.PostMessageW.argtypes = [W.HWND, W.UINT, W.WPARAM, W.LPARAM]
ENUM = C.WINFUNCTYPE(W.BOOL, W.HWND, W.LPARAM); NAME = 'enowfirst%d' % os.getpid(); DESK = u.CreateDesktopW(NAME, None, None, 0, 0x10000000, None); assert DESK and u.SetThreadDesktop(DESK)
class SI(C.Structure): _fields_ = [('cb', W.DWORD), ('a', W.LPWSTR), ('desk', W.LPWSTR), ('t', W.LPWSTR), ('n', W.DWORD * 7), ('fl', W.DWORD), ('sw', W.WORD), ('c2', W.WORD), ('r2', C.c_void_p), ('h', C.c_void_p * 3)]
class PI(C.Structure): _fields_ = [('hp', W.HANDLE), ('ht', W.HANDLE), ('pid', W.DWORD), ('tid', W.DWORD)]
FAIL = []
def ok(c, m): print(('ok   ' if c else 'FAIL ') + m, flush=True); c or FAIL.append(m); return c
def text(h): b = C.create_unicode_buffer(400); return b.value if u.SendMessageTimeoutW(h, 13, 400, C.cast(b, C.c_void_p), 2, 700, None) else ''
def alive(h, ms=1000): return bool(u.SendMessageTimeoutW(h, 0, 0, None, 2, ms, None))
def tops(pid):
    r = []
    def f(h, _):
        d = W.DWORD(); u.GetWindowThreadProcessId(h, C.byref(d)); q = W.RECT(); u.GetWindowRect(h, C.byref(q))
        if d.value == pid and u.IsWindowVisible(h) and q.right - q.left > 200: r.append(h)
        return True
    u.EnumWindows(ENUM(f), 0); return r
def kids(h):
    r = []; u.EnumChildWindows(h, ENUM(lambda c, _: r.append(c) or True), 0); return [c for c in r if u.IsWindowVisible(c)]
def click(h): q = W.RECT(); u.GetClientRect(h, C.byref(q)); p = (q.bottom // 2) << 16 | (q.right // 2); [u.PostMessageW(h, m, w, p) for m, w in ((0x200, 0), (0x201, 1), (0x202, 0))]
def until(f, s):
    e = time.time() + s
    while time.time() < e:
        r = f()
        if r: return r
        time.sleep(.1)
def main(src):
    d = os.path.join(ROOT, 'tests', 'out', 'first'); shutil.rmtree(d, True); shutil.copytree(src, d, ignore=lambda p, n: [x for x in n if x == 'data' and os.path.samefile(p, src)]); open(os.path.join(d, 'portable.txt'), 'a').close(); os.makedirs(os.path.join(d, 'data')); open(os.path.join(d, 'data', 'settings.json'), 'w').write('{"update.auto":false,"lang":"ko"}'); exe = os.path.join(d, 'CutSmith.exe'); cmd = lambda: C.create_unicode_buffer('"%s" "%s"' % (exe, os.path.join(ROOT, 'tests', 'media', 'a_h264.mp4')))   # 파일을 넘기면 사용자가 켜 둔 EditNow 와 따로 켜진다
    si = SI(); si.cb = C.sizeof(SI); si.desk = NAME; pi = PI(); assert k.CreateProcessW(exe, cmd(), None, None, False, 0, None, d, C.byref(si), C.byref(pi)); pid = pi.pid
    try:
        find = lambda t: next((h for h in tops(pid) if t in text(h)), None); w = until(lambda: find('처음 설정'), 20); ok(w, '처음 설정 창이 열림')
        def steady(h, what, s):   # s 초 동안 0.25초마다 답을 재고, 쓴 CPU 도 본다
            t = lambda: (lambda a: (k.GetProcessTimes(pi.hp, C.byref(a[0]), C.byref(a[1]), C.byref(a[2]), C.byref(a[3])), (a[2].value + a[3].value) / 1e7)[1])([C.c_uint64() for _ in range(4)]); e = time.time() + s; bad = 0; worst = 0; c0 = t()
            while time.time() < e: q = time.time(); bad += not alive(h); worst = max(worst, time.time() - q); time.sleep(.25)
            return ok(bad == 0, f'{what}: 가장 늦은 답 {worst * 1000:.0f}ms, CPU {(t() - c0) / s * 100:.0f}%')
        btn = lambda t, h: next((c for c in kids(h) if text(c) == t), None); step = lambda: next((text(c) for c in kids(w) if '단계' in text(c)), '')
        if w:
            steady(w, '1단계', 1.5); b = btn('다음', w); ok(b, "'다음' 단추"); click(b); ok(until(lambda: step().startswith('2'), 5), '2단계로'); steady(w, '2단계 (가속 확인 중과 끝난 뒤)', 12); js = os.path.join(d, 'data', 'hw.json'); ok(os.path.exists(js), '가속 확인이 끝남'); steady(w, '확인이 끝난 뒤에도', 2)
            back = btn('이전', w); back and click(back); ok(until(lambda: step().startswith('1'), 5), '이전으로'); b = btn('다음', w); b and click(b); ok(until(lambda: step().startswith('2'), 5), '다시 2단계 (결과를 아는 채로)'); steady(w, '다시 2단계', 3); b = btn('다음', w); b and click(b); ok(until(lambda: step().startswith('3'), 5), '3단계로'); b = btn('시작하기', w); b and click(b); ok(until(lambda: not find('처음 설정'), 5), '처음 설정 끝')
        m = until(lambda: next((h for h in tops(pid) if text(h).startswith('CutSmith') or u.GetWindow(h, 4) == 0), None), 10); ok(m, '메인 창'); m and steady(m, '메인 창', 3)
    finally:
        c = W.DWORD(); k.GetExitCodeProcess(pi.hp, C.byref(c)); ok(c.value == 259, '끝까지 꺼지지 않음'); k.TerminateProcess(pi.hp, 0); k.WaitForSingleObject(pi.hp, 5000)
    # 두 번째 실행: 처음 설정이 다시 나오지 않고, 저장된 확인 결과를 읽는다
    pi = PI(); assert k.CreateProcessW(exe, cmd(), None, None, False, 0, None, d, C.byref(si), C.byref(pi)); time.sleep(5); hs = tops(pi.pid); ok(hs and all(alive(h) for h in hs) and not any('처음 설정' in text(h) for h in hs), '다시 켜면 바로 메인 창'); k.TerminateProcess(pi.hp, 0); k.WaitForSingleObject(pi.hp, 5000); print('실패 %d개' % len(FAIL)); sys.stdout.flush(); os._exit(len(FAIL) > 0)
sys.stdout.reconfigure(encoding='utf-8'); main(os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else os.path.join(ROOT, 'bin', 'Release')))
