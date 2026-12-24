"""회전 · 사진 · 글자 · 파형 · 키프레임 · 썸네일 · 프록시"""
import sys; from eng import *
init(); p = Player(); W, H = 1280, 720
def px(b, x, y): i = (y * W + x) * 4; return tuple(b[i:i + 3][::-1])
info = lambda n: (lambda b: json.loads(b.value.decode()) if D.en_probe(M(n).encode(), b, 65536) else None)(C.create_string_buffer(65536))
# 회전: 엔진이 그린 화면과 ffmpeg(자동 회전)의 결과를 견준다
import subprocess
def ref(n, vf, w=W, h=H, ss=0): return subprocess.run([FFM, '-v', 'error', '-ss', str(ss), '-i', M(n), '-frames:v', '1', '-vf', vf, '-pix_fmt', 'bgra', '-f', 'rawvideo', '-'], capture_output=True).stdout
def diff(a, b): s = range(0, min(len(a), len(b)) - 4, 4 * 97); return sum(abs(a[i + c] - b[i + c]) for i in s for c in range(3)) / (len(s) * 3)
fit = f'scale={W}:{H}:in_color_matrix=bt709:force_original_aspect_ratio=decrease:flags=bicubic,pad={W}:{H}:(ow-iw)/2:(oh-ih)/2:black'
T0 = time.time()
for n in ('rot90.mp4', 'still.png', 'a_h264.mp4', 'd_hevc10.mkv', 'h_4k60.mp4'):
    p.set(tl(dict(clips=[clip(M(n), 0, TPS, type='image' if n.endswith('png') else 'video')]))); a = p.frame(0); b = ref(n, fit); d = diff(a, b); ok(len(b) == len(a) and d < 4, f'{n} 화면이 ffmpeg 과 같음 (평균 차 {d:.2f}/255) {info(n).get("video", {}).get("rot")}')
# 색 · 글자 · 투명도 · 크기
p.set(tl(dict(clips=[clip(type='color', dur=TPS, color=0xFF204060)]), dict(clips=[clip(type='color', dur=TPS, color=0xFFFFFFFF, opacity=.5, scale=.5)]))); b = p.frame(0); ok(abs(px(b, 10, 10)[0] - 0x20) < 3 and abs(px(b, 10, 10)[2] - 0x60) < 3, f'색 배경 {px(b, 10, 10)}'); ok(all(abs(c - (e + 255) / 2) < 4 for c, e in zip(px(b, 640, 360), (0x20, 0x40, 0x60))), f'반투명 겹치기 {px(b, 640, 360)}')
p.set(tl(dict(clips=[clip(type='title', dur=TPS, text=dict(text='안녕 CutSmith', font='맑은 고딕', size=12, color=0xFFFFFFFF))]))); b = p.frame(0); n = sum(1 for i in range(0, len(b), 4) if b[i] > 200); ok(3000 < n < 200000, f'글자 그리기 밝은 점 {n}개'); open(O('title.bgra'), 'wb').write(b)
# 파형
r = D.en_wave(M('a_h264.mp4').encode(), 0, O('a.wave').encode(), None, None); d = open(O('a.wave'), 'rb').read(); import struct; h = struct.unpack('4i', d[:16]); per = (len(d) - 16) // max(1, h[3]); pk = [max(abs(x) for x in struct.unpack(f'{per}b', d[16 + i * per:16 + i * per + per])) for i in range(h[3])]; on = [i for i in range(1, len(pk)) if pk[i] > 40 and pk[i - 1] <= 40]; ok(r == 0 and abs(h[3] - 2000) < 30 and len(on) == 20, f'파형 {h} 칸당 {per}바이트, 삐 {len(on)}번')
# 키프레임
for n in ('a_h264.mp4', 'c_hevc.mp4', 'f_vp9.webm'):
    buf = (C.c_int64 * 10000)(); k = D.en_keyframes(M(n).encode(), buf, 10000, None, None); mine = [round(buf[i] / TPS, 3) for i in range(max(0, k))]
    j = json.loads(subprocess.run([FFP, '-v', 'error', '-select_streams', 'v:0', '-show_entries', 'packet=pts_time,flags', '-of', 'json', M(n)], capture_output=True, text=True).stdout)['packets']; s0 = float(json.loads(subprocess.run([FFP, '-v', 'error', '-show_format', '-of', 'json', M(n)], capture_output=True, text=True).stdout)['format']['start_time']); real = sorted(round(float(q['pts_time']) - s0, 3) for q in j if 'K' in q['flags'])
    ok(len(mine) == len(real) and all(abs(a - b) < .002 for a, b in zip(mine, real)), f'키프레임 {n} {len(mine)}/{len(real)}')
# 썸네일
for n in ('a_h264.mp4', 'e_av1.mp4', 'rot90.mp4', 'still.png', 'h_4k60.mp4'):
    t0 = time.time(); h = C.c_void_p(D.en_thumb_open(M(n).encode())); b = C.create_string_buffer(400 * 90 * 4); w = [D.en_thumb_get(h, C.c_int64(t(x)), 90, b, len(b), 0) for x in (0, 1, 2, 3)]; D.en_thumb_close(h); ok(all(x > 40 for x in w), f'썸네일 {n} 폭 {w} {1000 * (time.time() - t0) / 4:.0f}ms/장')
# 프록시: 프레임 번호가 원본과 같아야 한다
for n, N in (('a_h264.mp4', 600), ('c_hevc.mp4', 360),):
    t0 = time.time(); r, i = job('proxy', dict(src=M(n), out=O(n + '.enproxy.mkv'), h=360)); 
    if r: ok(False, f'프록시 {n} {i}'); continue
    bits = file_bits(O(n + '.enproxy.mkv'))[0]; dt = time.time() - t0; N = N or len(bits); ok(bits == list(range(N)), f'프록시 {n} {len(bits)}장 {dt:.1f}s {os.path.getsize(O(n + ".enproxy.mkv")) // 1024}KB {i}')
done()
