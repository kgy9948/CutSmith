"""내보내기: 인코더별로 길이 · 해상도 · 코덱 · 프레임 내용 · 소리 맞춤"""
import sys; from eng import *
which = sys.argv[1:]; init()
A, B = M('a_h264.mp4'), M('c_hevc.mp4')
T = tl(dict(clips=[clip(A, 0, fr(45), fr(100)), clip(A, fr(45), fr(45), fr(300)), clip(M('b_h264.mp4'), fr(90), fr(60), fr(30))]))
want = [100 + i for i in range(45)] + [300 + i for i in range(45)] + [30 + i for i in range(60)]
for w in which:
    vc, enc, ten = (w.split(',') + ['0'])[:3]; out = O(f'exp_{vc}_{enc}_{ten}.mp4')
    r, i = job('export', dict(timeline=T, out=out, vcodec=vc, encoder=enc, ten=ten == '1', fxDir=FX)); ok(r == 0, f'{w}: {i}')
    if r: continue
    b, e = file_bits(out); pr = probe(out); v = [s for s in pr['streams'] if s['codec_type'] == 'video'][0]; au = [s for s in pr['streams'] if s['codec_type'] == 'audio'][0]
    ok(b == want, f'{w}: 프레임 {len(b)}개 번호 일치 {[(k, x, y) for k, (x, y) in enumerate(zip(b, want)) if x != y][:5]} {e[:200]}')
    ok(v['codec_name'] == vc and (v['width'], v['height']) == (1280, 720) and abs(float(pr['format']['duration']) - 5) < .05, f"{w}: {v['codec_name']} {v['profile']} {v['pix_fmt']} {v['width']}x{v['height']} {pr['format']['duration']}s {int(pr['format']['bit_rate']) // 1000}kbps v0={v['start_time']} a0={au['start_time']}")
    bp, L = beeps(out); exp = [x for x in (0.667, 2.5 - .0 if False else 1.5, 3.0 if False else None) if x]   # 100번 프레임=3.333초 → 4.0초의 삐는 0.667초에, 300번=10.0초의 삐는 1.5초에
    ok(abs(bp[0] - .667) < .006 and abs(bp[1] - 1.5) < .006 and any(abs(x - 3.0) < .006 for x in bp), f'{w}: 소리 위치 {bp} 길이 {L:.3f}')
done()
