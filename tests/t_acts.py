"""Acts 결과 확인: 크로마키 · 섞기 · 마스크 · 조정 레이어 · LUT · 키프레임 · 소리 효과"""
from eng import *
import numpy as np
def fr_(p, w=1280, h=720): r = subprocess.run([FFM, '-v', 'error', '-i', p, '-vf', f'scale={w}:{h}:in_color_matrix=bt709:flags=area', '-t', '3', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'], capture_output=True).stdout; return np.frombuffer(r, np.uint8).reshape(-1, h, w, 3).astype(float)
def aud(p): r = subprocess.run([FFM, '-v', 'error', '-i', p, '-t', '3', '-vn', '-ac', '1', '-ar', '48000', '-f', 'f32le', '-'], capture_output=True).stdout; return np.frombuffer(r, np.float32)
which = sys.argv[1:] or ['key', 'mix', 'adj', 'snd']; E = lambda a, b: abs(a - b).mean(); a = fr_(M('a_h264.mp4'), 640, 360) if set(which) & {'key', 'mix', 'adj'} else None; g = fr_(M('green.mp4'), 640, 360) if set(which) & {'key', 'mix'} else None
if 'key' in which:
    f = fr_(O('x_key.mp4'), 640, 360); i = 45; cx = (340 + i * 6) // 2; Y, X = np.mgrid[0:360, 0:640]; d = np.hypot(X - cx, Y - 180); bg = (d > 85) & (Y > 90); ins = d < 70
    ok(E(f[i][bg], a[i][bg]) < 4, f'초록 배경이 지워지고 뒤 영상이 보임 (차 {E(f[i][bg], a[i][bg]):.2f}/255)'); ok(E(f[i][ins], g[i][ins]) < 6, f'인물 자리는 그대로 (차 {E(f[i][ins], g[i][ins]):.2f})')
    ring = (d > 72) & (d < 78); r = f[i][ring]; ex = (r[:, 1] - np.maximum(r[:, 0], r[:, 2])).clip(0).mean(); a2 = a[i][ring]; ex0 = (a2[:, 1] - np.maximum(a2[:, 0], a2[:, 2])).clip(0).mean(); ok(ex < ex0 + 6, f'가장자리에 초록이 남지 않음 ({ex:.1f}, 뒤 영상 자체 {ex0:.1f})')
if 'mix' in which:
    f = fr_(O('x_mul.mp4'), 640, 360); i = 40; w = a[i] * g[i] / 255; ok(E(f[i], w) < 4, f'곱하기 섞기 (차 {E(f[i], w):.2f})'); f = fr_(O('x_mask.mp4'), 640, 360); Y, X = np.mgrid[0:360, 0:640]; n = np.hypot((X - 320) / 160, (Y - 180) / 90); ok(E(f[i][n < .9], g[i][n < .9]) < 4 and E(f[i][n > 1.12], a[i][n > 1.12]) < 4, f'동그라미 마스크 안 {E(f[i][n < .9], g[i][n < .9]):.1f} · 밖 {E(f[i][n > 1.12], a[i][n > 1.12]):.1f}')
if 'adj' in which:
    f = fr_(O('x_adj.mp4'), 640, 360); ok(E(f[20], a[20]) < 3 and E(f[45], 255 - a[45]) < 4 and E(f[70], a[70]) < 3, f'조정 레이어는 1~2초에만 반전 ({E(f[45], 255 - a[45]):.2f})'); f = fr_(O('x_lut.mp4'), 640, 360); ok(E(f[45], 255 - a[45]) < 4, f'LUT 파일대로 색이 바뀜 ({E(f[45], 255 - a[45]):.2f})')
    f = fr_(O('x_kf.mp4'), 640, 360); sh = [abs(np.diff(x[60:, :, :], axis=1)).mean() for x in f]; s0 = [abs(np.diff(x[60:, :, :], axis=1)).mean() for x in a[:90]]; r = [sh[i] / s0[i] for i in (1, 20, 40, 60, 85)]; ok(r[0] > .9 and r[0] > r[1] > r[2] > r[3] and abs(r[3] - r[4]) < .12, f'키프레임대로 점점 흐려짐 {[round(x, 2) for x in r]}')
if 'snd' in which:
    s = aud(M('a_h264.mp4')); p = aud(O('x_pitch.mp4')); pk = lambda x, t0: np.argmax(abs(np.fft.rfft(x[int(t0 * 48000):int(t0 * 48000) + 2400] * np.hanning(2400), 48000))[20:]) + 20; A, B = pk(s, 1.0), pk(p, 1.0); ok(abs(B / A - 2) < .06, f'목소리 높이 +12반음: {A} → {B} Hz')
    for n in ('x_pitch', 'x_aclean'): b0, _ = beeps(M('a_h264.mp4')); b1, L = beeps(O(n + '.mp4')); m = max(abs(x - y) for x, y in zip(b1[1:3], b0[1:3])); ok(m < .012 and abs(L - 3) < .05, f'{n}: 화면과 소리 어긋남 {m * 1000:.0f}ms')
    q = aud(O('x_dsp.mp4')); e = lambda x: abs(np.fft.rfft(x[48000:48000 + 2400] * np.hanning(2400), 48000))[A - 20:A + 20].max(); db = 20 * np.log10(e(q) / e(s)); ok(db < -8, f'트랙 EQ 중음 -18dB → {A} Hz 에서 {db:.1f}dB')
done()
