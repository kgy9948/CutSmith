"""리눅스 엔진의 선 옮기기: 훑기 파일이 만들어지고, 원본의 그 장과 같고, 더 빠른지.  python3 linux_scrub.py <엔진 폴더> <tests/out/scrub/long.mp4> <쓸 폴더>   (long.mp4 는 t_scrub.py 가 만든다)"""
import ctypes as C, json, os, random, sys, time
E, SRC, OUT = sys.argv[1:4]; T = 705600000; D = C.CDLL(E + '/libcutsmith.so'); D.en_init((OUT + '/log.txt').encode('utf-16le') + b'\0\0', b'{}'); D.en_open.restype = C.c_void_p; D.en_error.restype = C.c_char_p; D.en_scrub_share.restype = C.c_double; CB = C.CFUNCTYPE(C.c_int, C.c_double, C.c_char_p, C.c_void_p); bad = 0
def ok(c, m): global bad; bad += not c; print('ok   ' if c else 'FAIL ', m, flush=True)
f = OUT + '/l.scrub'; os.path.exists(f) and os.remove(f); cb = CB(lambda p, i, u: 0); t0 = time.time(); r = D.en_job(b'scrub', json.dumps(dict(src=SRC, out=f, h=540)).encode(), cb, None); ok(r == 0, 'make %s %.1f s %s' % (r, time.time() - t0, (D.en_error() or b'').decode() if r else ''))
ok(D.en_scrub_share(SRC.encode(), C.c_int64(0), C.c_int64(20 * T)) > .999, 'all of it'); h = C.c_void_p(D.en_open(b'{}')); W, H = 640, 360; b = C.create_string_buffer(W * H * 4)
D.en_timeline(h, json.dumps(dict(w=1280, h=720, fn=60, fd=1, tracks=[dict(id=1, video=True, clips=[dict(id=1, type='video', src=SRC, start=0, dur=24 * T, **{'in': 0})])])).encode())
bits = lambda: sum(1 << i for i in range(16) if b.raw[((H // 16) * W + int((i + .5) * W / 16)) * 4 + 1] > 128); random.seed(3); n = 0; a = z = 0.0
for i in range(25):
    at = C.c_int64(random.randrange(10, 1400) * T // 60); t0 = time.time(); D.en_moving(h, at, W, H, b); t1 = time.time(); m = bits(); D.en_frame(h, at, W, H, b); t2 = time.time(); n += m != bits(); a += t1 - t0; z += t2 - t1
ok(n == 0, 'same frame 25 times, wrong %d' % n); ok(a < z, 'small picture %.0f ms, original %.0f ms' % (a * 40, z * 40)); D.en_close(h); print('bad', bad); os._exit(bad > 0)
