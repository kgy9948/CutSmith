"""추적 모자이크 · 더킹 · 색 맞추기 · 자동 색"""
from eng import *
import numpy as np
def rgb(p, i, w=1280, h=720): r = subprocess.run([FFM, '-v', 'error', '-i', p, '-vf', f'select=eq(n\\,{i}),scale={w}:{h}:in_color_matrix=bt709:flags=area', '-frames:v', '1', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'], capture_output=True).stdout; return np.frombuffer(r, np.uint8).reshape(h, w, 3).astype(float)
for i in (5, 40, 80):
    x, y = int(200 + i * 7), int(300 + 130 * np.sin(i / 14)); a, b = rgb(M('mover.mp4'), i), rgb(O('s_track.mp4'), i); d = abs(a - b).mean(2); ins = d[y - 40:y + 40, x - 40:x + 40].mean(); m = np.ones(d.shape, bool); m[max(0, y - 90):y + 90, max(0, x - 90):x + 90] = False; ok(ins > 25 and d[m].mean() < 3, f'{i}번 프레임: 움직이는 곳만 가려짐 (안 {ins:.0f}, 밖 {d[m].mean():.1f})')
dm = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out', 'demo', '노을 산.mp4'); ref, cold, mt, au = rgb(dm, 60, 320, 180), rgb(M('cold.mp4'), 60, 320, 180), rgb(O('s_match.mp4'), 180, 320, 180), rgb(O('s_auto.mp4'), 180, 320, 180)
e0, e1 = abs(cold - ref).mean(), abs(mt - ref).mean(); ok(e1 < e0 * .45, f'색 맞추기: 기준 화면과의 차이 {e0:.1f} → {e1:.1f}'); s = lambda v: np.percentile(v, 99) - np.percentile(v, 1); ok(s(au) > s(cold) * 1.15, f'자동 색: 밝기 폭 {s(cold):.0f} → {s(au):.0f}')
def aud(p): r = subprocess.run([FFM, '-v', 'error', '-i', p, '-vn', '-ac', '1', '-ar', '48000', '-f', 'f32le', '-'], capture_output=True).stdout; return np.frombuffer(r, np.float32)
a, b = aud(O('s_mus0.mp4')), aud(O('s_mus1.mp4')); r = lambda x, t: float(np.sqrt((x[int(t * 48000):int((t + .5) * 48000)] ** 2).mean())); q = 20 * np.log10(r(b, 5) / r(a, 5)); ok(-13 < q < -11, f'말할 때 음악 {q:.1f}dB')
done()
