"""선 옮기기: 훑기 파일의 그림이 원본의 바로 그 장인지, 빠른지, 내보낸 결과는 그대로인지.  python tests/t_scrub.py [same file fast export]"""
import random, hashlib, shutil; from ctypes import wintypes as W; from eng import *
which = sys.argv[1:] or ['same', 'file', 'fast', 'export']; os.makedirs(O('scrub'), exist_ok=True); SRC = O('scrub/long.mp4'); ST = O('scrub/long.scrub'); SECS = 24
if not os.path.exists(SRC):   # 60 fps 에서 장이 빠진 가변 프레임, 키프레임은 150장마다, B 프레임 없음, 위쪽에 장 번호
    subprocess.run([FFM, '-v', 'error', '-y', '-f', 'lavfi', '-i', f'testsrc2=s=1280x720:r=60:d={SECS}', '-f', 'lavfi', '-i', f'sine=f=440:r=48000:d={SECS}', '-vf', "select='gt(random(1)\\,0.34)',format=yuv420p,split[a][b];[b]crop=1280:90:0:0,scale=64:8,geq=lum='if(bitand(floor(N/pow(2\\,floor(X/4)))\\,1)\\,235\\,16)':cb=128:cr=128,scale=1280:90:flags=neighbor[c];[a][c]overlay=0:0", '-fps_mode', 'vfr', '-c:v', 'libx264', '-preset', 'veryfast', '-bf', '0', '-g', '150', '-keyint_min', '150', '-sc_threshold', '0', '-video_track_timescale', '90000', '-c:a', 'aac', SRC], check=True)
init(); assert hasattr(D, 'en_scrub'), '훑기 파일 기능이 없음'; D.en_scrub_share.restype = C.c_double; share = lambda a, b: D.en_scrub_share(SRC.encode(), C.c_int64(t(a)), C.c_int64(t(b))); use = lambda f: D.en_scrub(SRC.encode(), f.encode())
T = lambda **k: tl(dict(clips=[clip(SRC, 0, t(SECS), **k)]), w=1280, h=720, fn=60)
def moving(p, at, w=1280, h=720, away=None):
    if away is not None: p.frame(away)   # 원본 디코더를 먼 데로 보내 둔다 (가까우면 원본을 그대로 쓰므로)
    b = C.create_string_buffer(w * h * 4); assert D.en_moving(p.h, C.c_int64(at), w, h, b) == 0, err(); return b.raw
def diff(a, b): n = range(0, len(a), 401); return sum(abs(a[i] - b[i]) for i in n) / len(n)
if os.path.exists(ST): use(''); os.remove(ST)
got = []; r = job('scrub', dict(src=SRC, out=ST, h=540, near=t(12)), lambda f, i, u: got.append((f, share(0, SECS), share(11.5, 12.5))) or 0); ok(r[0] == 0 and share(0, SECS) > .999, f'훑기 파일 만들기 {r} {os.path.getsize(ST) >> 10} KB'); k = next((x for x in got if x[2] >= .99), (9, 9, 9)); ok(k[1] < .5, f'지금 선 근처부터 만듦 (전체 {k[1]:.0%} 일 때 이미 있음)')
if 'same' in which:
    p = Player(); p.set(T()); random.seed(2); bad = []; far = []
    for i in range(90): at = fr(random.randrange(0, SECS * 60 - 1), 60); b = moving(p, at); a = p.frame(at); bits_bgra(a) == bits_bgra(b) or bad.append((at, bits_bgra(a), bits_bgra(b))); far.append(diff(a, b))
    ok(not bad, f'아무 데나 90번: 원본과 같은 장 {bad[:3]}'); ok(max(far) < 6, f'색 · 자리도 같음 (평균 차이 최대 {max(far):.1f} / 255)'); ok(sum(x > .05 for x in far) > 70, f'정말 작은 그림을 씀 ({sum(x > .05 for x in far)}/90)')
    for n, k in (('잘라 내고 키움', dict(crop=[.1, .2, .05, .1], scale=1.3, x=.1)), ('1:1 크기', dict(fit=3)), ('거꾸로', dict(rev=True)), ('빠르기 2배', dict(speed=2.0))):
        p.set(tl(dict(clips=[clip(SRC, 0, t(SECS / 2), t(3) if n != '거꾸로' else 0, **k)]), w=1280, h=720, fn=60)); d = [diff(moving(p, fr(q, 60), away=fr((q + 360) % 700, 60)), p.frame(fr(q, 60))) for q in (100, 333, 601)]; ok(.05 < max(d) < 7, f'{n}: 같은 그림 {[round(x, 1) for x in d]}')
    R = M('rot90.mp4'); rs = O('scrub/rot.scrub'); os.path.exists(rs) and os.remove(rs); q = job('scrub', dict(src=R, out=rs, h=540, force=1)); p.set(tl(dict(clips=[clip(R, 0, t(3))]), w=1280, h=720)); d = [diff(moving(p, fr(z), away=fr((z + 45) % 88)), p.frame(fr(z))) for z in (7, 40, 66)]; ok(q[0] == 0 and .05 < max(d) < 7, f'세워 찍은 영상: 같은 그림 {[round(x, 1) for x in d]}'); D.en_scrub(R.encode(), b''); p.close()
if 'file' in which:
    n = os.path.getsize(ST); use(''); ok(share(0, SECS) == 0, '놓으면 쓰지 않음'); ok(use(ST) == 0 and share(0, SECS) > .999, '다시 열기'); use(''); shutil.copy(ST, O('scrub/cut.scrub')); open(O('scrub/cut.scrub'), 'r+b').truncate(n * 2 // 3); ok(use(O('scrub/cut.scrub')) == 0 and .2 < share(0, SECS) < .95, f'끝이 잘린 파일: 성한 데까지만 {share(0, SECS):.0%}'); r = job('scrub', dict(src=SRC, out=O('scrub/cut.scrub'), h=540)); ok(r[0] == 0 and share(0, SECS) > .999, '모자란 데만 이어서 만듦'); p = Player(); p.set(T()); ok(all(bits_bgra(moving(p, fr(q, 60))) == bits_bgra(p.frame(fr(q, 60))) for q in range(5, 1430, 97)), '이어 만든 파일도 같은 장'); p.close(); use('')
    open(O('scrub/junk.scrub'), 'wb').write(b'junk' * 50); ok(use(O('scrub/junk.scrub')) != 0, '엉뚱한 파일은 받지 않음'); c = [0]
    def stop(f, i, u): c[0] += 1; return 1 if c[0] > 12 else 0
    f = O('scrub/half.scrub'); os.path.exists(f) and os.remove(f); r = job('scrub', dict(src=SRC, out=f, h=540), stop); ok(r[0] == 1 and share(0, SECS) < 1, '그만두기'); r = job('scrub', dict(src=SRC, out=f, h=540)); ok(r[0] == 0 and share(0, SECS) > .999, '그만둔 데서 이어서'); use('')
    g = O('scrub/intra.mp4'); subprocess.run([FFM, '-v', 'error', '-y', '-f', 'lavfi', '-i', 'testsrc2=s=640x360:r=30:d=4', '-c:v', 'libx264', '-g', '1', g], check=True); ok(job('scrub', dict(src=g, out=O('scrub/i.scrub')))[0] == 2, '키프레임이 촘촘한 영상은 만들지 않음'); ok(job('scrub', dict(src=SRC, out=O('scrub/part.scrub'), a=t(8), b=t(10)))[0] == 0 and share(8, 10) > .999 and share(0, SECS) < .5, '쓰는 부분만 만들기'); use('')
if 'export' in which:
    use(ST); h = []
    for i in (0, 1): q = O(f'scrub/out{i}.mp4'); use(ST if i else ''); r = job('export', dict(timeline=dict(T(), **{}), out=q, video=dict(codec='h264', encoder='libx264', q=20), audio=dict(codec='aac'))); ok(r[0] == 0, f'내보내기 {i} {"" if r[0] == 0 else r[1]}'); h.append(subprocess.run([FFM, '-v', 'error', '-i', q, '-f', 'md5', '-'], capture_output=True, text=True).stdout)
    ok(h[0] == h[1] and h[0] != '', f'내보낸 그림 · 소리가 똑같음 {h[0].strip()}')
if 'fast' in which:
    u = C.WinDLL('user32', use_last_error=True); u.CreateDesktopW.restype = C.c_void_p; u.CreateDesktopW.argtypes = [W.LPCWSTR, C.c_void_p, C.c_void_p, W.DWORD, W.DWORD, C.c_void_p]; u.SetThreadDesktop.argtypes = [C.c_void_p]; ok(bool(u.SetThreadDesktop(u.CreateDesktopW('cutscrub%d' % os.getpid(), None, None, 0, 0x10000000, None))), '보이지 않는 데스크톱'); u.CreateWindowExW.restype = C.c_void_p; u.CreateWindowExW.argtypes = [W.DWORD, W.LPCWSTR, W.LPCWSTR, W.DWORD] + [C.c_int] * 4 + [C.c_void_p] * 4
    D.en_attach.argtypes = [C.c_void_p, C.c_void_p, C.c_int, C.c_int, C.c_uint]; hw = u.CreateWindowExW(0, 'Static', 'x', 0x90000000, 0, 0, 864, 486, None, None, None, None); use(ST); p = Player(); p.set(T()); D.en_attach(p.h, hw, 864, 486, 0xFF101014); D.en_set(p.h, C.c_double(1), 0, C.c_float(0), 0, 0); time.sleep(.5)
    def shown(): a, b, k = C.c_int64(), C.c_double(), C.c_int(); n = D.en_shown(p.h, C.byref(a), C.byref(b), C.byref(k)); return n, a.value, b.value, k.value
    def go(f, kinds=(0, 1, 2), exact=True):
        n = shown()[0]; a = time.perf_counter(); D.en_seek(p.h, C.c_int64(fr(f, 60)))
        while time.perf_counter() - a < 3: 
            s = shown()
            if s[0] != n and (not exact or s[1] == fr(f, 60)) and s[3] in kinds: return (s[2] - a) * 1000
            time.sleep(.0004)
        return 3000
    med = lambda v: sorted(v)[len(v) // 2]; random.seed(4); pts = [random.randrange(30, SECS * 60 - 30) for _ in range(40)]; v = [go(f, (0, 2)) for f in pts]; ok(med(v) < 20 and sorted(v)[37] < 50, f'눌러 옮기기: 그 장이 나올 때까지 보통 {med(v):.0f} ms, 거의 늘 {sorted(v)[37]:.0f} ms 안')
    v = [go(1400 - i * 2, (0, 2)) for i in range(200)]; ok(med(v) < 20 and sorted(v)[190] < 40, f'뒤로 훑기: {med(v):.0f} / {sorted(v)[190]:.0f} ms'); D.en_seek(p.h, C.c_int64(fr(777, 60))); time.sleep(.8); s = shown(); ok(s[1] == fr(777, 60) and s[3] == 0, f'멈추면 원본 화면으로 바뀜 (종류 {s[3]})')
    use(''); v = [go(f, exact=False) for f in pts]; ok(sorted(v)[37] < 60, f'훑기 파일이 없어도 무언가 {sorted(v)[37]:.0f} ms 안에 보임'); v = [go(f, (0,)) for f in pts[:10]]; ok(max(v) < 1000, f'훑기 파일이 없어도 끝내 그 장이 나옴 ({max(v):.0f} ms)'); ok(shown()[3] == 0, '정확한 원본'); p.close()
done()
