"""실제 창에 붙여 실시간 재생: 시계 · 놓친 프레임 · 메모리 (소리는 음량 0)"""
import sys, tkinter; from eng import *
import ctypes.wintypes as w
class PMC(C.Structure): _fields_ = [('cb', w.DWORD), ('pf', w.DWORD)] + [(n, C.c_size_t) for n in 'pwss wss qpp qp qnp qn pfu ppfu priv'.split()]
gp = C.windll.kernel32.GetCurrentProcess; gp.restype = C.c_void_p; gm = C.windll.psapi.GetProcessMemoryInfo; gm.argtypes = [C.c_void_p, C.c_void_p, w.DWORD]
def mem(): m = PMC(); m.cb = C.sizeof(m); gm(gp(), C.byref(m), m.cb); return round(m.priv / 1048576)
root = tkinter.Tk(); root.geometry('960x540+40+40'); root.title('CutSmith 엔진 시험'); root.update(); hw = C.c_void_p(int(root.winfo_id()))
init(); p = Player(); D.en_attach(p.h, hw, 960, 540, 0xFF101014); D.en_set(p.h, C.c_double(1), 0, C.c_float(0), 0, 0)
def run(name, T, secs=4, rate=1.0, at=0, tol=.08):
    p.set(T); D.en_seek(p.h, C.c_int64(at)); time.sleep(.6); d0 = p.state().dropped; D.en_play(p.h, C.c_double(rate)); a = time.time(); 
    while p.state().pos == at and time.time() - a < 2: time.sleep(.002); root.update()
    lag = time.time() - a; a = time.time(); p0 = p.state().pos; fps = []; 
    while time.time() - a < secs: root.update(); time.sleep(.02); fps.append(p.state().fps)
    s = p.state(); b = time.time(); adv = (s.pos - p0) / TPS; D.en_pause(p.h); e = abs(adv - (b - a) * rate); ok(e < tol + 1 / 30 and s.dropped - d0 <= 3, f'{name}: {adv:.2f}s 진행/{(b - a) * rate:.2f}s, {s.fps:.1f}fps, 놓침 {s.dropped - d0}, 시작 지연 {lag * 1000:.0f}ms, hw={s.hw}, 메모리 {mem()}MB, VRAM {s.vram >> 20}MB, 디코더 {s.readers}')
one = lambda n, d, **k: tl(dict(clips=[clip(M(n), 0, t(d))]), **k)
which = sys.argv[1:] or ['a', 'k', 'cut', 'back', 'two', 'x2']
if 'a' in which: run('720p30 H.264', one('a_h264.mp4', 20))
if 'k' in which: run('4K60 HEVC', one('h_4k60.mp4', info_d := json.loads((lambda b: (D.en_probe(M('h_4k60.mp4').encode(), b, 65536), b.value)[1])(C.create_string_buffer(65536)))['dur'] / TPS, w=3840, h=2160, fn=60), secs=min(4, info_d - .8))
if 'cut' in which: run('0.5초마다 자른 클립', tl(dict(clips=[clip(M('a_h264.mp4'), t(i * .5), t(.5), t((i * 7.3) % 18)) for i in range(20)])), 6)
if 'back' in which: run('거꾸로 재생', one('a_h264.mp4', 20), 3, -1.0, t(10), .15)
if 'two' in which: run('겹친 두 트랙', tl(dict(clips=[clip(M('a_h264.mp4'), 0, t(10))]), dict(clips=[clip(M('c_hevc.mp4'), 0, t(10), scale=.4, x=25, y=25)])))
if 'x2' in which: run('2배 빨리 재생', one('a_h264.mp4', 20), 3, 2.0)
if 'three' in which:
    px = O('p3.enproxy.mkv'); r, i = job('proxy', dict(src=M('h_4k60.mp4'), out=px, h=540)); assert r == 0, i
    q = lambda k: dict(clip(M('h_4k60.mp4'), 0, t(8), t(k * 3), scale=1 if k == 0 else .4, x=0 if k == 0 else (.25 if k == 1 else -.25)), proxy=px); T3 = tl(*[dict(clips=[q(k)]) for k in range(3)], w=3840, h=2160, fn=60); D.en_set(p.h, C.c_double(1), 1, C.c_float(0), 0, 0); run('4K60 세 겹 (프록시)', T3, 4)
D.en_close(p.h); done()
