"""무손실 자르기: 프레임 번호 · 소리 위치 · 다시 인코딩한 양"""
import sys; from eng import *
init(); part = sys.argv[1]
def run(name, segs, mode, want=None, cont='mp4', pts=None):
    out = O(f'll_{name}_{mode}.{cont}'); r, i = job('lossless', dict(segs=[{'src': M(s), 'in': a, 'out': b} for s, a, b in segs], out=out, mode=mode, container=cont))
    if r: ok(False, f'{name} {mode}: {r} {i}'); return
    b, e = file_bits(out); d = float(probe(out)['format']['duration']); bp, L = beeps(out)
    ok((b == want if want else True) and not e.strip(), f"{name} {mode}: 프레임 {len(b)} (기대 {len(want) if want else '-'}) 복사 {i['copied']} 재인코딩 {i['encoded']} 길이 {d:.3f} {e[:160]!r} " + (str([(k, x, y) for k, (x, y) in enumerate(zip(b, want)) if x != y][:4]) if want and b != want else ''))
    return b, bp, L, i, out
R = lambda a, b: list(range(a, b))
if part == '1':
    x = run('h264', [('a_h264.mp4', fr(100), fr(250)), ('a_h264.mp4', fr(400), fr(503))], 'smart', R(100, 250) + R(400, 503)); print(x[1:4]); exp = [20 / 30, 50 / 30, 80 / 30, 110 / 30, 140 / 30, 5 + 20 / 30, 5 + 50 / 30, 5 + 80 / 30]; ok(len(x[1]) == len(exp) and all(abs(a - b) < .025 for a, b in zip(x[1], exp)), f'소리 위치 {x[1]}')
    x = run('h264kf', [('a_h264.mp4', fr(120), fr(240))], 'smart', R(120, 240)); ok(x[3]['encoded'] == 0, '키프레임에 맞으면 재인코딩 0')
    x = run('key', [('a_h264.mp4', fr(100), fr(250)), ('a_h264.mp4', fr(400), fr(503))], 'key'); b = x[0]; k = b.index(360); ok(b[:k] == R(60, 60 + k) and k >= 190 and k <= 194 and b[k:] == R(360, 360 + len(b) - k) and x[3]['encoded'] == 0, f'키프레임 모드 {b[0]}..{b[k-1]} , {b[k]}..{b[-1]}')
    run('short', [('a_h264.mp4', fr(65), fr(75))], 'smart', R(65, 75)); run('mkv', [('a_h264.mp4', fr(10), fr(300))], 'smart', R(10, 300), 'mkv'); run('ts', [('a_h264.mp4', fr(60), fr(180))], 'smart', R(60, 180), 'ts')
if part == '2':
    x = run('mix', [('a_h264.mp4', fr(100), fr(200)), ('b_h264.mp4', fr(50), fr(200)), ('a_h264.mp4', fr(0), fr(60))], 'smart', R(100, 200) + R(50, 200) + R(0, 60)); print(x[1:4])
    F = lambda n: fr(n, 30000, 1001); x = run('hevc', [('c_hevc.mp4', F(37), F(200)), ('c_hevc.mp4', F(250), F(333))], 'smart', R(37, 200) + R(250, 333)); print(x[1:4])
    run('hevckey', [('c_hevc.mp4', F(37), F(200))], 'key'); run('hevc10', [('d_hevc10.mkv', fr(30), fr(100))], 'smart', R(30, 100), 'mkv'); run('av1', [('e_av1.mp4', fr(0), fr(120))], 'smart'); run('prores', [('g_prores.mov', fr(17), fr(99))], 'smart', R(17, 99), 'mov')
    r, i = job('lossless', dict(segs=[{'src': M('a_h264.mp4'), 'in': 0, 'out': fr(30)}, {'src': M('c_hevc.mp4'), 'in': 0, 'out': fr(30)}], out=O('x.mp4'), mode='key')); ok(r == -2 and 'INCOMPAT' in i, f'다른 코덱은 거절: {i}')
done()
