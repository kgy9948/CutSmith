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
# 자기 업데이트: 고른 폴더에 모든 사용자용으로 설치된 앱은 그 범위 · 그 폴더 그대로 (설치도 레지스트리도 건드리지 않는다)
def args(d, dat):
    os.makedirs(P(d), exist_ok=True); f = os.path.join(P(d), 'uninstall.dat')
    if dat: open(f, 'w', encoding='utf-8').write(dat)
    elif os.path.exists(f): os.remove(f)
    t = P('args.txt'); open(t, 'w', encoding='utf-8').write('setupargs "%s" run\n' % os.path.join(P(d), 'CutSmith.exe')); return next(l[5:].strip() for l in app('run', t)[1].splitlines() if l.startswith('ARGS '))
a = args('고른 폴더', 'name=CutSmith\nscope=all\n'); ok(a == f'/S /allusers "/D={P("고른 폴더")}" /run', '모든 사용자용 + 고른 폴더: ' + a.replace(D_, '…')); a = args('나만', 'name=CutSmith\nscope=me\n'); ok(a == f'/S /me "/D={P("나만")}" /run', '나만: ' + a.replace(D_, '…')); a = args('기록 없음', None); ok(a == '/S /me /run', '기록이 없으면 폴더를 말하지 않음: ' + a)
# 깨진 소리 조각 하나 뒤에도 소리가 이어짐
f = P('snd.ts'); ff('-f', 'lavfi', '-i', 'testsrc2=s=320x180:r=30:d=8', '-f', 'lavfi', '-i', 'sine=f=440:r=48000:d=8', '-c:v', 'libx264', '-g', '30', '-c:a', 'aac', f); b = bytearray(open(f, 'rb').read()); aud = [i for i in range(0, len(b) - 188, 188) if ((b[i + 1] & 31) << 8 | b[i + 2]) == 0x101]
for i in aud[len(aud) // 4:len(aud) // 4 + 4]: b[i + 20:i + 188] = bytes((x * 91 + 7) & 255 for x in range(168))
g = P('snd_bad.ts'); open(g, 'wb').write(b); o = P('snd.mp4'); app('cut', g, '--from', '0', '--to', '7.5', '-o', o, '--mode', 'encode', '--encoder', 'sw'); import array; d = array.array('f', subprocess.run([FFM, '-v', 'error', '-i', o, '-vn', '-ac', '1', '-ar', '48000', '-f', 'f32le', '-'], capture_output=True).stdout); q = [max(abs(x) for x in d[i * 48000:i * 48000 + 4800]) for i in range(1, 7)]; ok(min(q[2:]) > .03, '깨진 조각 뒤의 소리 ' + str([round(x, 2) for x in q]))
rc, s = app('cut', SRC, '--from', '500', '--to', '600', '-o', P('none.mp4')); ok(rc != 0 and not os.path.exists(P('none.mp4')), '영상 밖의 구간은 만들지 않고 말함 ' + s.strip()[:60])
q = P('mb.txt'); open(q, 'w', encoding='utf-8').write('edition Acts\nadd "%s"\nsave "%s"\n' % (SRC, P('mb.enow'))); app('run', q); rc, s = app('export', P('mb.enow'), '-o', P('mb.mp4'), '--mode', 'encode', '--max-mb', '1'); ok(rc != 0 and not os.path.exists(P('mb.mp4')), '프리셋 없는 용량 제한은 말없이 넘기지 않음 ' + s.strip()[:60])
# hvc1 꼬리표의 HEVC (휴대폰 · 그래픽 카드 녹화): 다시 인코딩한 앞뒤도 깨지지 않고, 그대로 옮기기만 하면 hvc1 그대로
for nm, preset in (('hvc1', 'ultrafast'), ('hvc1b', 'veryslow')): ff('-f', 'lavfi', '-i', 'testsrc2=s=640x360:r=30:d=6', '-f', 'lavfi', '-i', 'sine=d=6', '-c:v', 'libx265', '-preset', preset, '-x265-params', 'log-level=none:keyint=60:min-keyint=60:scenecut=0', '-tag:v', 'hvc1', '-c:a', 'aac', P(nm + '.mp4'))
def hv(o): e = subprocess.run([FFM, '-v', 'error', '-i', o, '-f', 'null', '-'], capture_output=True, text=True, errors='replace').stderr; n = subprocess.run([FFM.replace('ffmpeg', 'ffprobe') if 'ffmpeg' in os.path.basename(FFM) and FFM.count('ffmpeg') == 1 else 'ffprobe', '-v', 'error', '-count_frames', '-select_streams', 'v', '-show_entries', 'stream=codec_tag_string,nb_read_frames', '-of', 'csv=p=0', o], capture_output=True, text=True).stdout.strip().split('\n')[-1]; return n, len(e.splitlines())
for nm in ('hvc1', 'hvc1b'):
    o = P(nm + '_cut.mp4'); app('cut', P(nm + '.mp4'), '--from', '1', '--to', '3.5', '-o', o, '--mode', 'smart'); r = hv(o); ok(r == ('hev1,75', 0), f'{nm} 키프레임이 아닌 곳에서 자르기 {r}')
o = P('hvc1_key.mp4'); app('cut', P('hvc1.mp4'), '--from', '2', '--to', '4', '-o', o, '--mode', 'smart'); r = hv(o); ok(r == ('hev1,60', 0), f'열린 묶음 바로 앞에서 끝나도 마지막 프레임까지 {r}')
o = P('hvc1_all.mp4'); app('cut', P('hvc1.mp4'), '--from', '0', '--to', '6', '-o', o, '--mode', 'smart'); r = hv(o); ok(r == ('hvc1,180', 0), f'다시 인코딩한 곳이 없으면 꼬리표 그대로 {r}')
o = P('hvc1_k.mp4'); app('cut', P('hvc1.mp4'), '--from', '3.95', '--to', '4.5', '-o', o, '--mode', 'key'); r = hv(o); ok(int(r[0].split(',')[1]) >= 77, f'키프레임 모드는 늘 앞 키프레임부터 {r}')
done()
