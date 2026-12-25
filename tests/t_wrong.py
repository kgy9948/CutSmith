"""결과 파일이 편집과 다르게 나오지 않는지: 색인이 없는 형식(TS · MPG)의 원본 그대로 자르기, 화면이나 소리를 바꾼 편집. python tests/t_wrong.py"""
from eng import *
APP = os.environ.get('APP', os.path.join(ROOT, 'bin', 'Release', 'CutSmith.exe')); D_ = O('wrong'); os.makedirs(D_, exist_ok=True); os.environ['NOWKIT_AUTOSTART_SIM'] = D_; SRC = M('a_h264.mp4'); P = lambda n: os.path.join(D_, n)
def app(*a): r = subprocess.run([APP, *a], capture_output=True, timeout=120); return r.returncode, (r.stdout + r.stderr).decode('utf-8', 'replace')
def ff(*a): subprocess.run([FFM, '-v', 'error', '-y', *a], check=True)
for n, a in {'g60.ts': ['-c:v', 'libx264', '-g', '60', '-c:a', 'aac'], 'one.ts': ['-c:v', 'libx264', '-g', '900', '-c:a', 'aac'], 'open.m2ts': ['-c:v', 'libx264', '-x264-params', 'open-gop=1:keyint=15', '-c:a', 'ac3'], 'hevc.ts': ['-c:v', 'libx265', '-x265-params', 'log-level=none:keyint=60', '-c:a', 'aac'], 'm2.mpg': ['-c:v', 'mpeg2video', '-g', '15', '-q:v', '3', '-c:a', 'mp2']}.items():
    f = P(n); os.path.exists(f) or ff('-i', SRC, '-t', '10', '-preset', 'veryfast', *a, f); o = P('cut_' + n.replace('.m2ts', '.ts').replace('.mpg', '.mkv'))
    if os.path.exists(o): os.remove(o)
    rc, s = app('cut', f, '--from', '4.2', '--to', '5.6', '-o', o, '--mode', 'smart'); b = file_bits(o)[0] if rc == 0 else []; lo = 119 if n == 'm2.mpg' else 125
    ok(rc == 0 and len(b) >= 42 and lo <= b[0] <= 126 and b == list(range(b[0], b[0] + len(b))), f'{n} 원본 그대로 자르기: {len(b)}장 {b[:1]}..{b[-1:]}')
    e = P('enc_' + n + '.mp4'); rc, s = app('cut', f, '--from', '1.2', '--to', '2', '-o', e, '--mode', 'encode', '--encoder', 'sw'); b = file_bits(e)[0]; ok(b and 34 <= b[0] <= 36 and b[-1] - b[0] >= 22, f'{n} 다시 인코딩: {b[:1]}..{b[-1:]}')
S = TPS
def why(name, clip={}, track={}, top={}):
    c = {'id': 2, 'dur': S * 3, 'in': S, 'media': 1, **clip}; p = {'enow': 1, 'next': 9, 'auto': False, 'w': 1280, 'h': 720, 'media': [dict(id=1, path=SRC, dur=S * 20, w=1280, h=720, audio=2, video=True, vc='h264', pix='yuv420p', ac='aac')], 'tracks': [{'id': 1, 'clips': [c], **track}], **top}; f = P(name + '.enow'); json.dump(p, open(f, 'w', encoding='utf-8'), ensure_ascii=False); return app('export', f, '-o', P(name + '.mp4'), '--mode', 'smart')
ok(why('plain')[0] == 0, '자르기만 한 것은 원본 그대로'); ok(why('small', top={'w': 640, 'h': 360})[0] == 0, '크기만 다르면 원본 크기 그대로')
for n, k in dict(flipH=dict(clip={'flipH': True}), flipV=dict(clip={'flipV': True}), pan=dict(clip={'pan': .5}), stream=dict(clip={'as': 1}), mute=dict(track={'mute': True}), hide=dict(track={'hide': True}), vol=dict(track={'vol': .5}), tpan=dict(track={'pan': -1}), solo=dict(top={'tracks': [{'id': 1, 'clips': [{'id': 2, 'dur': S, 'media': 1}]}, {'id': 3, 'video': False, 'solo': True, 'name': 'x', 'clips': []}]}), master=dict(top={'master': .5}), shape=dict(top={'w': 1080, 'h': 1920})).items():
    rc, s = why(n, **k); ok(rc == 1 and '원본 그대로 내보낼 수 없는 까닭' in s, f'{n}: 그대로 옮기지 않고 까닭을 말함')
done()
