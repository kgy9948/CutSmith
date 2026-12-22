"""tests/edits1.txt · edits2.txt 가 내보낸 결과: 전환 · 속도 · 자막 · 겹침 · 소리"""
from eng import *
import numpy as np
def frames(p, vf=''):
    r = subprocess.run([FFM, '-v', 'error', '-i', p, '-vf', (vf + ',' if vf else '') + 'scale=320:180:in_color_matrix=bt709', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'], capture_output=True).stdout; return np.frombuffer(r, np.uint8).reshape(-1, 180, 320, 3).astype(float)
def aud(p, ch=2): r = subprocess.run([FFM, '-v', 'error', '-i', p, '-vn', '-ac', str(ch), '-ar', '48000', '-f', 'f32le', '-'], capture_output=True).stdout; return np.frombuffer(r, np.float32).reshape(-1, ch)
def rms(x): return float(np.sqrt((x ** 2).mean())) if len(x) else 0
which = sys.argv[1:] or ['trans', 'speed', 'sub', 'pip', 'vol', 'ass']; A = M('a_h264.mp4'); B = M('b_h264.mp4')
if 'trans' in which:
    b, _ = file_bits(O('e_trans.mp4')); ok(len(b) == 510 and b[:134] == list(range(134)) and b[167:] == list(range(17, 360)), f'전환 밖의 프레임 그대로 ({len(b)}장)'); f = frames(O('e_trans.mp4')); a = frames(A); c = frames(B); mid = 150; want = (a[150] + c[0]) / 2; d = abs(f[mid] - want).mean(); ok(d < 4, f'이음매 한가운데는 두 화면의 절반씩 (차 {d:.2f}/255)'); q = 140; p = .5 + (q - 150) / 30; w2 = a[140] * (1 - p) + c[0] * p; ok(abs(f[q] - w2).mean() < 5, f'전환 1/6 지점 차 {abs(f[q] - w2).mean():.2f}')
if 'speed' in which:
    b, _ = file_bits(O('e_speed.mp4')); ok(len(b) == 75 + 360 and b[:75] == [i * 2 for i in range(75)], f'2배속: 두 장마다 한 장 {b[:6]}'); r = b[75:]; ok(r == list(range(359, -1, -1)), f'거꾸로 {r[:4]}…{r[-3:]}')
    bp, L = beeps(O('e_speed.mp4')); fast = [x for x in bp if x < 2.45]; ok(abs(L - 14.5) < .05 and len(fast) == 5 and all(abs(x - i * .5) < .04 for i, x in enumerate(fast)), f'2배속 소리는 0.5초마다 {[round(x, 3) for x in fast]} 길이 {L:.3f}')
if 'sub' in which or 'ass' in which:
    a = frames(A)
    for n in [x for x in ('sub', 'ass') if x in which]:
        f = frames(O(f'e_{n}.mp4')); D_ = lambda i, y0, y1, src=None: abs(f[i][y0:y1, 130:190] - (a if src is None else src)[i][y0:y1, 130:190]).mean()
        if n == 'sub': ok(D_(15, 120, 180) < 4 and D_(45, 140, 172) > 12 and D_(45, 30, 90) < 4, f'아래 자막은 1~2.5초에만 ({D_(15, 120, 180):.1f} → {D_(45, 140, 172):.1f})'); ok(D_(95, 8, 40) > 6 and D_(95, 140, 172) < 4, f'위쪽 자막 ({D_(95, 8, 40):.1f})'); ok(D_(112, 8, 40) > 6 and D_(112, 140, 172) > 6, '겹친 시각에는 둘 다'); ok(D_(74, 140, 172) > 12 and D_(75, 140, 172) < 4, '끝나는 프레임이 정확함'); base = f
if 'pip' in which:
    f = frames(O('e_pip.mp4')); a = frames(A); c = frames(B); ok(abs(f[30] - a[30]).mean() < 3 and abs(f[130] - a[130]).mean() < 3, '겹치기 전후는 본편'); i = 90; q = f[i][95:175, 170:310]; s = subprocess.run([FFM, '-v', 'error', '-i', B, '-vf', 'select=eq(n\\,30),scale=160:90:in_color_matrix=bt709', '-frames:v', '1', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'], capture_output=True).stdout; s = np.frombuffer(s, np.uint8).reshape(90, 160, 3).astype(float); d = abs(f[i][92:178, 162:318] - s[2:88, 2:158]).mean(); ok(d < 9, f'오른쪽 아래 절반 크기로 겹침 (차 {d:.1f})'); ok(abs(f[i][:88] - a[i][:88]).mean() < 3, '나머지는 본편')
    x = aud(O('e_pip.mp4')); bp, _ = beeps(O('e_pip.mp4')); ok(len(bp) >= 6, f'두 소리가 섞임 {len(bp)}번')
if 'vol' in which:
    x = aud(O('e_vol.mp4')); y = aud(A); pk = lambda z, s: float(abs(z[int(s * 48000):int((s + .2) * 48000)]).max()); ok(pk(x, 1) < .001, f'앞 클립 소리 꺼짐 {pk(x, 1):.4f}'); r = pk(x, 4) / pk(y, 4); ok(abs(20 * np.log10(r) + 20) < .5, f'떼어 낸 소리 -20dB → {20 * np.log10(r):.2f}dB')
if 'zoom' in which:
    f = frames(O('e_zoom.mp4')); a = frames(A); g = frames(O('e_zoom2.mp4')); hi = subprocess.run([FFM, '-v', 'error', '-i', A, '-vf', 'crop=640:360:640:360,scale=320:180:in_color_matrix=bt709', '-frames:v', '100', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'], capture_output=True).stdout; hi = np.frombuffer(hi, np.uint8).reshape(-1, 180, 320, 3).astype(float); E = lambda x, y: abs(x[8:-8, 8:-8] - y[8:-8, 8:-8]).mean()
    ok(E(f[29], a[29]) < 3 and E(f[160], a[160]) < 3, '확대 전과 돌아온 뒤는 원래 화면'); ok(E(f[90], hi[90]) < 6, f'확대가 끝나면 고른 네모가 화면을 채움 (차 {E(f[90], hi[90]):.1f})')
    # 가운데 세로 경계(빨강/초록…)가 매 프레임 조금씩 움직이는지: 화면을 s 배로 늘린 기준과 비교
    mv = [E(f[i], a[i]) for i in range(30, 61)]; ok(all(E(f[i], hi[i]) > 8 for i in (32, 40, 45)) and mv[2] < mv[10] < mv[20], f'사이는 컷이 아니라 이어짐 {[round(x) for x in mv[::5]]}'); ok(max(E(f[i], g[i]) for i in range(0, 180, 7)) < 1.5, '움직이는 클립을 나눠도 화면이 같음')
    c = frames(O('e_crop.mp4')); ok(c[30][60:120, :70].mean() < 4 and c[30][60:120, -70:].mean() < 4 and E(c[30][:, 90:230], a[30][:, 90:230]) < 90, '좌우 잘라 내기')
done()
