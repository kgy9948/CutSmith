"""배치와 미리보기 손잡이: 화면 조작 시험을 돌리고, 끌어 만든 움직임을 내보낸 파일에서 실제 자리를 재어 견준다"""
import sys; sys.argv = ['x']
from eng import *
import numpy as np
log = O('ui_layout.txt'); subprocess.run([sys.executable, os.path.join(ROOT, 'tests', 'hidden.py')] + (['--exe=' + os.environ['APP']] if 'APP' in os.environ else []) + ['--uitest', log, M('a_h264.mp4'), '--layout'], env=dict(os.environ, LIMIT='175')); s = open(log, encoding='utf-8').read(); print('\n'.join(l for l in s.splitlines() if l.startswith('FAIL')))
for l in s.splitlines():
    if not l.startswith('EXPECT'): continue
    t, x, y, w, h = map(float, l.split()[1:]); r = subprocess.run(['ffmpeg', '-v', 'error', '-ss', str(t), '-i', log + '.exp.mp4', '-frames:v', '1', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'], capture_output=True).stdout; a = np.frombuffer(r, np.uint8).reshape(-1, 1280, 3).astype(int); m = (a[..., 0] > 90) & (a[..., 2] > 90) & (a[..., 1] < 70); ys, xs = np.where(m); g = (xs.min(), ys.min(), xs.max() + 1 - xs.min(), ys.max() + 1 - ys.min()); d = max(abs(p - q) for p, q in zip(g, (x, y, w, h))); ok(d <= 3, f'내보낸 파일 {t}초: 셈 {int(x)},{int(y)} {int(w)}×{int(h)} / 파일 {g} 차이 {d:.0f}점')
ok('실패 0개' in s, f'화면 조작 시험 ({s.count(chr(10) + "ok ") + s.startswith("ok ")}가지)'); done()
