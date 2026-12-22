"""디코드 정확도: 모든 형식 · 차례대로 / 아무 데나 / 거꾸로 — 화면에 찍힌 프레임 번호로 확인"""
import sys, random; from eng import *
dec = int(sys.argv[1]) if len(sys.argv) > 1 else 0; init(decode=dec); random.seed(4)
F = [('a_h264.mp4', 30, 1, 600), ('b_h264.mp4', 30, 1, 360), ('c_hevc.mp4', 30000, 1001, 359), ('d_hevc10.mkv', 30, 1, 240), ('e_av1.mp4', 30, 1, 240), ('f_vp9.webm', 25, 1, 200), ('g_prores.mov', 30, 1, 180)]
p = Player()
for n, fn, fd, N in F:
    p.set(tl(dict(clips=[clip(M(n), 0, fr(N, fn, fd))]), fn=fn, fd=fd)); bad = []; t0 = time.time()
    for name, seq in (('차례', list(range(0, 45))), ('임의', [random.randrange(N) for _ in range(14)]), ('거꾸로', list(range(N - 1, N - 10, -1)))):
        for i in seq:
            g = bits_bgra(p.frame(fr(i, fn, fd)))
            if g != i: bad.append((name, i, g))
    ok(not bad, f'{n} dec={dec} {time.time() - t0:.1f}s hw={p.state().hw} {bad[:6]}')
done()
