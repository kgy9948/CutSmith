"""1.7 기능의 결과 파일 검사 (tests/more1~6.txt 를 먼저 돌린다)"""
from eng import *
import numpy as np, glob
def fr(p, w=320, h=180, n=None, pix='rgb24', vf=''): r = subprocess.run([FFM, '-v', 'error', '-i', p] + (['-frames:v', str(n)] if n else []) + ['-vf', (vf + ',' if vf else '') + f'scale={w}:{h}:flags=area', '-f', 'rawvideo', '-pix_fmt', pix, '-'], capture_output=True).stdout; return np.frombuffer(r, np.uint8).reshape(-1, h, w, {'rgb24': 3, 'rgba': 4, 'gray': 1}[pix]).astype(float)
which = sys.argv[1:] or ['mask', 'alpha', 'ease', 'subs', 'split', 'slides', 'time', 'multi', 'parts']
def near(a, b, t): return abs(np.array(a, float) - np.array(b, float)).max() <= t
if 'mask' in which:
    g = fr(O('m_pen.mp4'), pix='gray', n=5)[2, :, :, 0]; y, x = np.mgrid[0:180, 0:320]; px, py = (x + .5) / 320, (y + .5) / 180; ins = (py > .2) & ((py - .2) / .7 < 1 - abs(px - .5) / .3); ok(abs((g > 128) & ~ins).sum() + abs((g < 128) & ins).sum() < 320 * 180 * .004, f'펜 마스크 세모 (어긋난 점 {int((((g > 128) != ins)).sum())}개)')
    s = fr(O('m_pens.mp4'), pix='gray', n=5)[2, :, :, 0]; ar = (s > 128).mean(); ok(.16 < ar < .24 and s[90, 160] > 200 and s[54, 96] > 60 and s[int(.27 * 180), 160] > 128, f'곡선 마스크는 네모(16%)보다 불룩함 {ar * 100:.1f}%')
    m = fr(O('m_matte.mp4'), n=5)[2]; ok(near(m[90, 160], [254, 0, 0], 12) and m[20, 30].max() < 12 and abs((m[..., 0] > 128).mean() - .16) < .01, f'매트: 위 모양대로만 {(m[..., 0] > 128).mean():.3f}'); m = fr(O('m_matte3.mp4'), n=5)[2]; ok(m[90, 160].max() < 12 and near(m[20, 30], [254, 0, 0], 12), '매트 바깥')
if 'alpha' in which:
    P = probe(O('m_alpha.mov'))['streams'][0]; a = fr(O('m_alpha.mov'), pix='rgba', n=2, vf='scale=in_color_matrix=bt709')[1]; ok('yuva444' in P['pix_fmt'] and a[20, 30, 3] < 2 and a[90, 160, 3] > 253 and near(a[90, 160, :3], [255, 0, 0], 8), f"투명 영상 {P['codec_name']} {P.get('profile')} {P['pix_fmt']} 바깥 {a[20, 30, 3]:.0f} 안 {a[90, 160]}")
if 'ease' in which:
    f = fr(O('m_ease.mp4')); q = [(f[i, 90, :, 2] > 128).mean() for i in (60, 75, 86)]; ok(abs(q[0] - .125) < .05 and abs(q[1] - .4219) < .06 and q[2] > .75, f'전환을 천천히 시작: 진행 {[round(x, 2) for x in q]} (고르게면 0.5 · 0.75 · 0.93)')
if 'subs' in which:
    for e, c in (('mp4', 'mov_text'), ('mkv', 'subrip')):
        p = probe(O('m_subs.' + e)); s = [x for x in p['streams'] if x['codec_type'] == 'subtitle']; t = subprocess.run([FFM, '-v', 'error', '-i', O('m_subs.' + e), '-map', '0:s', '-f', 'srt', '-'], capture_output=True).stdout.decode('utf-8'); ok(len(s) == 1 and s[0]['codec_name'] == c and '00:00:01,000 --> 00:00:02,000' in t and '하나' in t and '00:00:03,000 --> 00:00:0' in t and '둘' in t, f'{e} 자막 트랙 {t[:60]!r}')
    z = os.path.getsize(O('m_size.mp4')); ok(1.3e6 < z < 2.03e6, f'목표 2 MB → {z / 1e6:.2f} MB')
if 'split' in which:
    f = fr(O('m_split.mp4'), n=40)[30]; ok(near(f[90, 80], [254, 0, 0], 14) and near(f[90, 240], [0, 0, 254], 14) and near(f[5, 5], [254, 0, 0], 14) and near(f[175, 315], [0, 0, 254], 14), f'좌우 2칸 {f[90, 80]} {f[90, 240]}')
    f = fr(O('m_ba.mp4')); w = [(f[i, 90, :, 2] > 128).mean() for i in (30, 191, 360, 478)]; ok(near(w, [.5, .08, .92, .5], .05), f'앞뒤 비교: 위 클립 폭 {[round(x, 2) for x in w]}')
    f = fr(O('m_prog.mp4')); w = [(f[i, 178, :, 1] > 60).mean() for i in (0, 120, 240, 478)]; ok(near(w, [0, .125, .25, .5], .02) and f[240, 150, 100, 1] < 20, f'진행 막대 {[round(x, 2) for x in w]}')
    f = fr(O('m_logo.mp4'), n=3)[1]; b = np.argwhere(f[..., 1] > 120); ok(len(b) and 270 < b[:, 1].mean() < 300 and 150 < b[:, 0].mean() < 172 and abs((b[:, 1].max() - b[:, 1].min() + 1) / 320 - .12) < .01, f'로고 오른쪽 아래 {b.mean(0).round() if len(b) else None}')
if 'slides' in which: f = fr(O('m_slides.mp4')); ok(len(f) == 240 and near(f[20, 90, 160], [254, 0, 0], 16) and near(f[90, 90, 160], [0, 128, 0], 16) and near(f[150, 90, 160], [0, 0, 254], 16) and near(f[230, 90, 160], [254, 254, 0], 16) and near(f[60, 90, 160], [127, 64, 0], 40), f'슬라이드쇼 {len(f)}장, 겹치는 가운데 {f[60, 90, 160]}')
if 'time' in which:
    b, _ = file_bits(O('m_seq.mp4')); ok(b == list(range(40)), f'그림 연속 → 영상 {len(b)}장'); b, _ = file_bits(O('m_lapse.mp4')); d = [y - x for x, y in zip(b, b[1:])]; ok(len(b) == 60 and set(d) == {10}, f'타임랩스 10배: {b[:4]}')
    r = subprocess.run([FFM, '-hide_banner', '-i', O('m_lufs.wav'), '-af', 'ebur128=peak=true', '-f', 'null', '-'], capture_output=True, text=True, errors='replace').stderr if os.path.exists(O('m_lufs.wav')) else ''
    if r: import re; I = float(re.findall(r'I:\s+(-?[\d.]+) LUFS', r)[-1]); tp = float(re.findall(r'Peak:\s+(-?[\d.]+) dBFS', r)[-1]); L = [x.split() for x in open(O('more7.log'), encoding='utf-8', errors='replace') if x.startswith('LUFS')]; ok(abs(float(L[0][1]) - I) < .3 and abs(float(L[0][3]) - tp) < 1, f'음량 {L[0][1]} LUFS · {L[0][3]} dBTP (FFmpeg ebur128: {I} · {tp})'); ok(abs(float(L[1][1]) + 14) < .4, f'-14 에 맞춘 뒤 {L[1][1]}')
if 'multi' in which:
    f = fr(O('m_auto.mp4')); red = [(f[i, 90, 160, 0] > 128) for i in range(0, 480, 30)]; want = [i % 8 < 4 for i in range(16)]; ok(sum(a == b for a, b in zip(red, want)) >= 14, f"말하는 쪽으로: {''.join('A' if x else 'B' for x in red)}")
    a, b, c = (fr(O(n), n=480) for n in ('m_auto.mp4', 'm_baked.mp4', 'm_thaw.mp4')); ok(len(a) == len(b) == len(c) and abs(a - c).max() < 12 and abs(a[::7] - b[::7]).mean() < 2, f'미리 렌더링 · 풀기 뒤에도 같은 화면 {len(a)} {len(b)} {len(c)}장')
if 'parts' in which:
    for d, n, L in (('parts', 3, [2, 2, 12]), ('parts1', 3, [1, 4, 11])): f = sorted(glob.glob(O(d + '/*'))); t = [float(probe(x)['format']['duration']) for x in f]; ok(len(f) == n and near(t, L, .08), f'{d}: {[os.path.basename(x) for x in f]} {[round(x, 2) for x in t]}')
    ok(len(glob.glob(O('parts2/*.mp4'))) >= 2, '여러 프로젝트 한꺼번에')
done()
