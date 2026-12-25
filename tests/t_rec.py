"""녹화: 창 · 화면 일부 · 웹캠 길 · 컴퓨터 소리. 사용자 화면 · 카메라 · 마이크는 쓰지 않는다
창에는 지금 시각(1/60초)을 16비트로 그려, 녹화 파일의 각 프레임이 제 시각의 화면인지 잰다. 소리는 쓰이지 않는 가상 스피커로만 낸다"""
from eng import *
import array, math, threading, struct
from ctypes import wintypes as W
from recdev import devices
u, g, k, wm = C.WinDLL('user32'), C.WinDLL('gdi32'), C.windll.kernel32, C.WinDLL('winmm')
for f, a, r in ((u.CreateWindowExW, [W.DWORD, W.LPCWSTR, W.LPCWSTR, W.DWORD] + [C.c_int] * 4 + [C.c_void_p] * 4, C.c_void_p), (u.GetDC, [C.c_void_p], C.c_void_p), (u.ShowWindow, [C.c_void_p, C.c_int], C.c_int), (u.SetWindowPos, [C.c_void_p, C.c_void_p] + [C.c_int] * 4 + [C.c_uint], C.c_int), (u.DestroyWindow, [C.c_void_p], C.c_int), (g.StretchDIBits, [C.c_void_p] + [C.c_int] * 8 + [C.c_void_p, C.c_void_p, C.c_uint, W.DWORD], C.c_int)): f.argtypes = a; f.restype = r
D.en_now.restype = C.c_double; D.en_rec_open.restype = C.c_void_p; D.en_rec_error.restype = C.c_char_p; D.en_rec_error.argtypes = [C.c_void_p]; D.en_rec_open.argtypes = [C.c_char_p]; D.en_rec_go.argtypes = [C.c_void_p, C.c_char_p, C.c_double]; D.en_rec_stop.argtypes = [C.c_void_p, C.c_double]; D.en_rec_pause.argtypes = [C.c_void_p, C.c_int, C.c_double]; D.en_rec_close.argtypes = [C.c_void_p]
class RS(C.Structure): _fields_ = [(n, C.c_int) for n in 'status w h dropped flags'.split()] + [('l', C.c_float), ('r', C.c_float), ('secs', C.c_double), ('frames', C.c_int64), ('bytes', C.c_int64)]
D.en_rec_state.argtypes = [C.c_void_p, C.POINTER(RS)]
def rs(h): s = RS(); D.en_rec_state(h, C.byref(s)); return s
def ropen(**o): h = D.en_rec_open(json.dumps(o).encode()); assert h, err(); return h
def go(h, at=0, **o): r = D.en_rec_go(h, json.dumps(o).encode(), at); assert r == 0, err()
def stop(h, q=0): r = D.en_rec_stop(h, q); assert r == 0, err(); return json.loads(D.en_info().decode())
class Win:
    """포커스를 받지 않는 시험 창. 맨 뒤에 놓는다"""
    def __init__(s, w=640, h=360, top=False, tool=True): s.tool = tool; s.w, s.h, s.top, s.q, s.flash, s.x, s.y = w, h, top, False, [], 40, 40; s.t = threading.Thread(target=s.run, daemon=True); s.hw = None; s.t.start(); [time.sleep(.02) for _ in range(100) if not s.hw]; time.sleep(.3)
    def run(s):
        s.hw_ = u.CreateWindowExW(0x08000000 | (0x80 if s.tool else 0) | (8 if s.top else 0), 'Static', 'CutSmith 녹화 시험', 0x80000000, s.x, s.y, s.w, s.h, None, None, None, None); u.ShowWindow(s.hw_, 4); u.SetWindowPos(s.hw_, C.c_void_p(-1 if s.top else 1), 0, 0, 0, 0, 0x13); dc = u.GetDC(s.hw_); s.hw = s.hw_; bi = struct.pack('IiiHHIIiiII', 40, 16, -8, 1, 32, 0, 0, 0, 0, 0, 0); m = W.MSG()
        while not s.q:
            t = D.en_now(); n = int(t * 60) & 65535; fl = any(a <= t < a + .1 for a in s.flash); row = [0xFFFFFF if n >> i & 1 else 0 for i in range(16)]; px = array.array('I', row * 2 + [0xFFFFFF if fl else 0x204060] * 96); g.StretchDIBits(dc, 0, 0, s.w, s.h, 0, 0, 16, 8, px.tobytes(), bi, 0, 0xCC0020)
            while u.PeekMessageW(C.byref(m), None, 0, 0, 1): u.DispatchMessageW(C.byref(m))
            time.sleep(1 / 120)
        u.DestroyWindow(s.hw_)
    def close(s): s.q = True; s.t.join(2)
def late(path, start, fps, segs=None):
    """각 프레임에 찍힌 시각이 있어야 할 시각보다 얼마나 늦은가 (ms)"""
    b, _ = file_bits(path); out = []
    for i, v in enumerate(b): d = ((int((start + i / fps) * 60) - v + 32768) & 65535) - 32768; out.append(d * 1000 / 60)
    return b, out
def tone(name, at, sec=.1, hz=1000, total=3):
    """가상 스피커에 삐 소리. at: 시작 뒤 초 목록. 돌려주는 값은 첫 샘플을 넘긴 시각"""
    class CAPS(C.Structure): _fields_ = [('a', W.WORD), ('b', W.WORD), ('v', C.c_uint), ('n', C.c_wchar * 32), ('f', W.DWORD), ('ch', W.WORD), ('r', W.WORD), ('s', W.DWORD)]
    ix = None
    for i in range(wm.waveOutGetNumDevs()): c = CAPS(); wm.waveOutGetDevCapsW(C.c_void_p(i), C.byref(c), C.sizeof(c)); ix = i if name.startswith(c.n[:28]) else ix
    assert ix is not None, '가상 스피커 없음'; fmt = struct.pack('HHIIHHH', 1, 2, 48000, 192000, 4, 16, 0); h = C.c_void_p(); assert wm.waveOutOpen(C.byref(h), ix, fmt, None, None, 0) == 0
    pcm = array.array('h', [0] * (48000 * total * 2))
    for a in at:
        for i in range(int(sec * 48000)): v = int(20000 * math.sin(2 * math.pi * hz * i / 48000)); j = (int(a * 48000) + i) * 2; pcm[j] = v; pcm[j + 1] = v
    buf = C.create_string_buffer(pcm.tobytes()); hd = C.create_string_buffer(struct.pack('PIIPIIPP', C.addressof(buf), len(pcm) * 2, 0, 0, 0, 0, 0, 0), 64); wm.waveOutPrepareHeader(h, hd, 48); t = D.en_now(); assert wm.waveOutWrite(h, hd, 48) == 0
    def end(): wm.waveOutReset(h); wm.waveOutUnprepareHeader(h, hd, 48); wm.waveOutClose(h); return buf
    return t, end
def main():
    sys.stdout.reconfigure(encoding='utf-8'); init(); which = sys.argv[1:] or ['win', 'region', 'cam', 'sound', 'pause', 'both', 'cli', 'crash']
    if 'win' in which:
        w = Win(); h = ropen(kind='window', hwnd=w.hw, cursor=False); time.sleep(.5); s = rs(h); ok(s.w == 640 and s.h == 360 and s.flags == 0, f'창 잡기 {s.w}x{s.h}')
        for fps, codec in ((60, 'h264'), (30, 'hevc')): p = O(f'rec_{codec}.mp4'); q = D.en_now() + .1; go(h, q, out=p, fn=fps, vcodec=codec, speed=0, q=20); time.sleep(max(0, q + 3 - D.en_now())); i = stop(h); b, l = late(p, i['start'], fps); ok(abs(len(b) - i["seconds"] * fps) <= 1 + i['dropped'] and i['dropped'] <= 2, f"{codec} {fps}fps {i['encoder']} 직결 {i['zeroCopy']}: {len(b)}장, 놓침 {i['dropped']}"); l.sort(); ok(-20 < l[len(l) // 2] < 60 and l[-2] < 90, f'프레임 시각 늦음 가운데 {l[len(l) // 2]:.0f}ms, 가장 큼 {l[-1]:.0f}ms'); P = probe(p); ok(abs(float(P["format"]["duration"]) - i["seconds"]) < 1 / fps + .005, f"길이 {P['format']['duration']}")
        D.en_rec_close(h); w.close()
    if 'region' in which:
        w = Win(320, 180, True); h = ropen(kind='monitor', x=50, y=50, crop=[40, 40, 320, 180], cursor=False); time.sleep(.5); q = D.en_now(); go(h, q, out=O('rec_region.mp4'), fn=30, speed=0, q=20); time.sleep(1.6); i = stop(h, q + 1.5); D.en_rec_close(h); w.close(); b, l = late(O('rec_region.mp4'), i['start'], 30); ok(i['w'] == 320 and i['h'] == 180 and sum(abs(x) < 90 for x in l) >= len(l) - 2, f"화면 일부 {i['w']}x{i['h']} {len(b)}장, 늦음 {sorted(l)[len(l) // 2]:.0f}ms"); [os.remove(O('rec_region.mp4'))]
    if 'cam' in which:
        h = ropen(kind='camera', file=M('a_h264.mp4'), w=1280, h=720, fps=30); time.sleep(1); s = rs(h); ok(s.w == 1280 and s.h == 720 and s.flags == 0, f'웹캠 길(파일로 대신) {s.w}x{s.h} {err()}'); go(h, 0, out=O('rec_cam.mp4'), fn=30, speed=0, q=20); time.sleep(2.05); i = stop(h); D.en_rec_close(h); b, _ = file_bits(O('rec_cam.mp4')); d = [y - x for x, y in zip(b, b[1:])]; ok(len(b) >= 60 and sum(x == 1 for x in d) >= len(d) * .85 and all(0 <= x <= 3 for x in d), f'프레임이 차례로 {b[:5]}… 이어짐 {sum(x == 1 for x in d)}/{len(d)}')
        h = ropen(kind='camera', id='없는 장치'); time.sleep(.7); s = rs(h); ok(s.flags & 4, f"없는 카메라는 이유를 알림 {(D.en_rec_error(h) or b'').decode()}"); D.en_rec_close(h)
    sp = next((x for x in devices()['outs'] if 'Steam Streaming Speakers' in x['name']), None)
    if 'sound' in which and sp:
        w = Win(); hv = ropen(kind='window', hwnd=w.hw, cursor=False); ha = ropen(audio='sys', audioId=sp['id']); time.sleep(.5); q = D.en_now() + .05; go(hv, q, out=O('rec_av.mp4'), fn=60, speed=0, q=20); go(ha, q, out=O('rec_a.wav')); time.sleep(.4); t, end = tone(sp['name'], [.5, 1.5, 2.5], total=4); w.flash = [t + x for x in (.5, 1.5, 2.5)]; time.sleep(3.4); q2 = D.en_now(); a = stop(ha, q2); v = stop(hv, q2); end(); D.en_rec_close(ha); D.en_rec_close(hv); w.close()
        bp, L = beeps(O('rec_a.wav')); ok(abs(L - (q2 - q)) < .002, f'소리 길이 {L:.4f} (녹음한 시간 {q2 - q:.4f})'); want = [t - q + x for x in (.5, 1.5, 2.5)]; ok(len(bp) == 3 and all(abs((bp[i + 1] - bp[i]) - 1) < .002 for i in range(2)), f'삐 소리 사이 1초 {bp}'); lag = bp[0] - want[0] if bp else 9; ok(-.005 < lag < .12, f'소리가 놓인 자리: 앱이 소리를 넘긴 때보다 {lag * 1000:.0f}ms 뒤 (장치 버퍼)')
        r = subprocess.run([FFM, '-v', 'error', '-i', O('rec_av.mp4'), '-vf', 'crop=iw:ih/2:0:ih/2,scale=1:1:flags=area,format=gray', '-f', 'rawvideo', '-'], capture_output=True).stdout; on = [i / 60 for i in range(1, len(r)) if r[i] > 180 and r[i - 1] <= 180]; ok(len(on) == 3 and all(-.01 < on[i] - want[i] < .06 for i in range(3)), f'번쩍임이 놓인 자리 {[round((x - y) * 1000) for x, y in zip(on, want)]}ms'); ok(not (a['dropped']), 'wav ' + str(probe(O('rec_a.wav'))['streams'][0]['codec_name']))
    if 'pause' in which:
        w = Win(); h = ropen(kind='window', hwnd=w.hw, cursor=False, **(dict(audio='sys', audioId=sp['id']) if sp else {})); time.sleep(.5); q = D.en_now(); go(h, q, out=O('rec_pause.mp4'), fn=30, speed=0, q=20); time.sleep(1); D.en_rec_pause(h, 1, q + 1); time.sleep(1.5); s = rs(h); ok(s.status == 2 and abs(s.secs - 1) < .02, f'멈춘 동안 시계가 서 있음 {s.secs:.2f}'); q1 = D.en_now(); D.en_rec_pause(h, 0, q1); time.sleep(1); i = stop(h, q1 + 1); D.en_rec_close(h); w.close(); b, _ = file_bits(O('rec_pause.mp4')); j = max(range(1, len(b)), key=lambda x: b[x] - b[x - 1]); P = probe(O('rec_pause.mp4')); ok(abs(len(b) - 60) <= 2 and abs(j - 30) <= 2 and abs((b[j] - b[j - 1]) / 60 - (q1 - q - 1)) < .15, f'멈췄다 잇기: {len(b)}장, {j}번째에서 {(b[j] - b[j - 1]) / 60:.2f}초 건너뜀'); ok(all(abs(float(x['duration']) - 2) < .07 for x in P['streams']), f"영상 · 소리 길이 {[x['duration'] for x in P['streams']]}")
    if 'both' in which and sp:   # 한 파일 안의 번쩍임과 삐 소리: 어느 인코더로 담아도 어긋나지 않는가
        for enc in ('sw', 'auto'):
            w = Win(); h = ropen(kind='window', hwnd=w.hw, cursor=False, audio='sys', audioId=sp['id']); time.sleep(.5); q = D.en_now() + .05; go(h, q, out=O('rec_both.mp4'), fn=60, speed=0, q=20, encoder=enc); time.sleep(.4); t, end = tone(sp['name'], [.5, 1.5, 2.5], total=4); w.flash = [t + x for x in (.5, 1.5, 2.5)]; time.sleep(3.4); i = stop(h, D.en_now()); end(); D.en_rec_close(h); w.close(); bp, L = beeps(O('rec_both.mp4')); st = [float(x.get('start_time', 0)) for x in probe(O('rec_both.mp4'))['streams']]
            r = subprocess.run([FFM, '-v', 'error', '-i', O('rec_both.mp4'), '-vf', 'fps=60:start_time=0,crop=iw:ih/2:0:ih/2,scale=1:1:flags=area,format=gray', '-f', 'rawvideo', '-'], capture_output=True).stdout; on = [i_ / 60 for i_ in range(1, len(r)) if r[i_] > 180 and r[i_ - 1] <= 180]; d = [round((a - b) * 1000) for a, b in zip(on, bp)]; ok(len(d) == 3 and all(-125 < x < 40 for x in d) and st[0] < .001, f"{i['encoder']}: 그림 - 소리 {d}ms, 시작 {st}")
    if 'cli' in which:
        w = Win(tool=False); f = O('rec_cli.mp4'); os.path.exists(f) and os.remove(f); r = subprocess.run([os.path.join(ROOT, 'bin', 'Release', 'CutSmith.exe'), 'record', '-o', f, '--window', '녹화 시험', '--seconds', '2', '--fps', '30'] + (['--sound', 'Steam Streaming Speakers'] if sp else []), capture_output=True, encoding='utf-8', errors='replace'); w.close(); ok(r.returncode == 0 and os.path.exists(f), '명령줄 녹화 ' + r.stdout[-160:].strip() + r.stderr[-100:]); P = probe(f); ok(len(P['streams']) == (2 if sp else 1) and abs(float(P['format']['duration']) - 2) < .1, f"길이 {P['format']['duration']}")
    if 'load' in which:   # 1080p 60fps 10초: 놓치는 프레임과 CPU
        w = Win(1920, 1080); h = ropen(kind='window', hwnd=w.hw, cursor=False); time.sleep(.6); ft = lambda: (lambda c, e, k_, u_: (k.GetProcessTimes(C.c_void_p(-1), C.byref(c), C.byref(e), C.byref(k_), C.byref(u_)), (k_.value + u_.value) / 1e7)[1])(*[C.c_uint64() for _ in range(4)]); c0 = ft(); time.sleep(4); idle = (ft() - c0) / 4; q = D.en_now(); go(h, 0, out=O('rec_load.mp4'), fn=60, speed=0, q=22); c0 = ft(); time.sleep(10); cpu = (ft() - c0) / 10; i = stop(h); D.en_rec_close(h); w.close(); b, l = late(O('rec_load.mp4'), i['start'], 60); ok(i['dropped'] <= 3 and i['frames'] >= 590, f"1080p60 {i['encoder']}: {i['frames']}장, 놓침 {i['dropped']}, 늘어난 CPU {100 * (cpu - idle):.0f}% (코어 하나 기준), {os.path.getsize(O('rec_load.mp4')) >> 20} MB"); os.remove(O('rec_load.mp4'))
    if 'long' in which and sp:   # 60초: 장치 시계가 달라도 소리가 밀리지 않는가
        ha = ropen(audio='sys', audioId=sp['id']); time.sleep(.5); go(ha, 0, out=O('rec_long.wav')); t, end = tone(sp['name'], [1 + 5 * x for x in range(12)], total=58); time.sleep(58); i = stop(ha); end(); D.en_rec_close(ha); bp, L = beeps(O('rec_long.wav')); d = [round((bp[x] - bp[0] - 5 * x) * 1000, 1) for x in range(len(bp))]; ok(len(bp) == 12 and max(map(abs, d)) < 8, f'1분 동안 어긋남 {d} ms, 길이 {L:.3f} / {i["seconds"]:.3f}')
    if 'crash' in which:   # 녹화 중에 꺼져도 그때까지는 열린다
        w = Win(); p = subprocess.Popen([sys.executable, '-X', 'utf8', __file__, 'die', str(w.hw)]); p.wait(); w.close(); f = O('rec_die.enpart.mp4'); b, e = file_bits(f); ok(len(b) >= 100, f'녹화 중에 강제로 꺼진 파일도 열림 {len(b)}장 {e[:60]}'); os.path.exists(f) and os.remove(f)
    if 'die' in which: h = ropen(kind='window', hwnd=int(sys.argv[2]), cursor=False); time.sleep(.5); go(h, 0, out=O('rec_die.mp4'), fn=60, speed=0, q=20); time.sleep(4); k.TerminateProcess(C.c_void_p(k.GetCurrentProcess() or -1), 3)
    done()
main()
