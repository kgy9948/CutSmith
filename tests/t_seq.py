"""중첩 · 멀티캠: 안에 든 타임라인이 프레임 하나, 소리 한 토막도 어긋나지 않는가"""
from eng import *
import numpy as np
which = sys.argv[1:] or ['nest', 'multi']
def aud(p): r = subprocess.run([FFM, '-v', 'error', '-i', p, '-vn', '-ac', '1', '-ar', '48000', '-f', 'f32le', '-'], capture_output=True).stdout; return np.frombuffer(r, np.float32)
want = list(range(180)) + list(range(360))
if 'nest' in which:
    for f, s in (('n_nest.mp4', '중첩'), ('n_deep.mp4', '두 겹 중첩')): b, _ = file_bits(O(f)); ok(b == want, f'{s}: 모든 프레임 그대로 ({len(b)}장)'); bp, L = beeps(O(f)); g = [round(x) for x in bp]; ok(abs(L - 18) < .06 and all(abs(x - y) < .03 for x, y in zip(bp, g)) and len(set(g)) >= 17, f'{s}: 소리 1초마다 {len(bp)}번 {L:.2f}초')
    b, _ = file_bits(O('n_cut.mp4')); i = 210; ok(b[:210] == want[:210] and b[210:] == want[210::2], f'자르고 2배속: 이어지는 자리 {b[205:215]} {len(b)}장'); bp, L = beeps(O('n_cut.mp4')); ok(abs(L - 12.5) < .06, f'2배속 묶음 소리 길이 {L:.2f}')
if 'multi' in which:
    b, _ = file_bits(O('n_multi.mp4')); ok(b[:60] == list(range(60)) and b[60:120] == list(range(120, 180)) and b[120:180] == list(range(120, 180)), f'카메라 전환 {b[58:62]} {b[118:122]} {len(b)}장'); x = aud(O('n_multi.mp4')); y = aud(M('a_h264.mp4')); n = 48000 * 5; ok(np.abs(x[4800:n] - y[4800:n]).max() < .08, '화면이 바뀌어도 소리는 카메라 1 그대로')
    r = subprocess.run([FFM, '-v', 'error', '-ss', '1', '-i', O('n_grid.mp4'), '-frames:v', '1', '-vf', 'scale=320:180', '-f', 'rawvideo', '-pix_fmt', 'gray', '-'], capture_output=True).stdout; g = np.frombuffer(r, np.uint8).reshape(180, 320).astype(float); ok(g[10:80, 10:150].std() > 15 and g[10:80, 170:310].std() > 15 and g[100:170, 170:310].std() < 3, f'격자: 카메라 둘이 나란히 {g[10:80, 10:150].std():.0f} {g[10:80, 170:310].std():.0f}')
done()
