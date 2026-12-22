"""tests/cuts.txt 가 내보낸 파일의 프레임 번호 · 길이 · 소리 위치"""
from eng import *
a = list(range(0, 150)); b = list(range(0, 360)); c = list(range(210, 360)); want = a + b + c
for n, cod, h in (('c_smart.mp4', 'h264', 720), ('c_enc.mp4', 'h264', 720), ('c_enc.webm', 'av1', 360)):
    x, e = file_bits(O(n)); p = probe(O(n)); v = next(s for s in p['streams'] if s['codec_type'] == 'video'); bad = [(i, p, q) for i, (p, q) in enumerate(zip(x, want)) if p != q]; ok(len(x) == 660 and not bad and v['codec_name'] == cod and v['height'] == h, f"{n} {len(x)}장 {v['codec_name']} {v['width']}x{v['height']} {float(p['format']['duration']):.3f}s 틀림 {bad[:4]} {e[:80]}")
    bp, d = beeps(O(n)); exp = [i / 30 for i in range(660) if want[i] % 30 == 0 and (i == 0 or want[i - 1] == want[i] - 1 or want[i] == 0 or True)]; near = [min(abs(q - z) for z in exp) for q in bp]; ok(len(bp) == 22 and max(near) < .03 and abs(d - 22) < .05, f'{n} 소리 {len(bp)}번 최대 어긋남 {max(near) * 1000:.0f}ms 길이 {d:.3f}')
done()
