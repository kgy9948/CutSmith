"""1.13 기능: 따로 늘리기 · 다시 연결 · 바꿔 끼우기 · 빈자리 · 챕터 · 가리기 · 프리셋 재 보기.  인수: stretch media edit cover limit follow measure"""
import sys, time, shutil; from eng import *; import numpy as np
APPX = os.environ.get('APP', os.path.join(ROOT, 'bin', 'Release', 'CutSmith.exe')); D0 = O('v13'); os.makedirs(D0, exist_ok=True); F = lambda n: os.path.join(D0, n).replace('\\', '/'); want = sys.argv[1:] or ['stretch', 'media', 'edit', 'cover', 'limit', 'follow', 'measure']
def app(*a, env=None): r = subprocess.run([APPX, *a], capture_output=True, env=env); return r.returncode, r.stdout.decode('utf-8', 'replace') + r.stderr.decode('utf-8', 'replace')
def run(n, *lines): s = F(n + '.txt'); open(s, 'w', encoding='utf-8').write('\n'.join(lines)); r, t = app('run', s); assert '실패 0개' in t, t; return t
def ff(*a): subprocess.run([FFM, '-v', 'error', '-y', *a], check=True)
def gen(n, src, s, fps=30, audio='sine=f=440:r=48000', *x):
    if not os.path.exists(F(n)): ff('-f', 'lavfi', '-i', f'{src}:r={fps}:d={s}', '-f', 'lavfi', '-i', f'{audio}:d={s}', '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '14', '-pix_fmt', 'yuv420p', '-c:a', 'aac', *x, F(n))
    return F(n)
def gray(f, t=.5, w=320, h=180): r = subprocess.run([FFM, '-v', 'error', '-ss', str(t), '-i', f, '-frames:v', '1', '-vf', f'scale={w}:{h}:flags=area,format=gray', '-f', 'rawvideo', '-'], capture_output=True).stdout; return np.frombuffer(r, np.uint8).reshape(h, w).astype(float)
def probe(f): return json.loads(subprocess.run([FFP, '-v', 'error', '-show_streams', '-show_format', '-show_chapters', '-of', 'json', f], capture_output=True, text=True, encoding='utf-8').stdout or '{}')
if 'stretch' in want:
    w = gen('white.mp4', 'color=c=white:s=1280x720', 2); size = lambda g: ((g.max(0) > 128).sum() / g.shape[1], (g.max(1) > 128).sum() / g.shape[0])
    for n, a, want_ in (('half', 'stretch 0 .5 1', (.5, 1)), ('low', 'stretch 0 1 .25', (1, .25)), ('both', 'stretch 0 .75 .5', (.75, .5)), ('one', 'stretch 0 1 1', (1, 1))): run('st', 'edition Edits', f'add {w}', a, f'export {F("st_" + n + ".mp4")} encode h264 mp4'); z = size(gray(F('st_' + n + '.mp4'))); ok(abs(z[0] - want_[0]) < .01 and abs(z[1] - want_[1]) < .01, f'{a}: 폭 {z[0]:.2f} 높이 {z[1]:.2f}')
    run('st', 'edition Edits', f'add {w}', 'stretch 0 .5 1', f'save {F("st.enow")}'); j = json.load(open(F('st.enow'), encoding='utf-8')); c = j['tracks'][0]['clips'][0]; ok(j['enow'] == 4 and c['sx'] == .5 and 'sy' not in c, f"파일 번호 {j['enow']}, 폭만 적힘"); run('st1', 'edition Edits', f'add {w}', f'save {F("st1.enow")}'); j = json.load(open(F('st1.enow'), encoding='utf-8')); ok(j['enow'] == 1, '쓰지 않으면 옛 판에서도 열리는 번호')
if 'media' in want:
    A = os.path.join(D0, 'src_a').replace('\\', '/'); B = F(f'moved_{int(time.time())}'); os.makedirs(A, exist_ok=True); os.makedirs(B + '/deep/er'); x = {n: gen(f'src_a/{n}.mp4', f'testsrc2=s=320x180', s) for n, s in (('one', 3), ('two', 4), ('three', 5), ('four', 6))}
    run('m', 'edition Edits', *[f'add {f}' for f in x.values()], 'warm', f'save {F("m.enow")}'); j = json.load(open(F('m.enow'), encoding='utf-8')); ok(all('sig' in m for m in j['media']), '지문이 프로젝트에 적힘')
    shutil.copy(x['one'], B + '/deep/one.mp4'); shutil.copy(x['two'], B + '/deep/er/다른 이름.mp4'); shutil.copy(x['one'], B + '/three.mp4'); keep = {}   # one: 자리만 옮김, two: 이름도 바꿈, three: 이름만 같은 다른 파일, four: 없음
    p = open(F('m.enow'), encoding='utf-8').read().replace('src_a', 'gone_a'); open(F('m2.enow'), 'w', encoding='utf-8').write(p); t = run('m2', f'open {F("m2.enow")}', f'relink {B}', f'save {F("m3.enow")}', 'undo'); print('   ', t.replace('\n', ' | ')[:400])
    ok('FOUND 3 one.mp4 > one.mp4' in t and 'FOUND 3 two.mp4 > 다른 이름.mp4' in t, '옮긴 파일과 이름이 바뀐 파일을 내용으로 찾음'); ok('FOUND 1 three.mp4 > three.mp4' in t and 'FOUND 0 four.mp4 > -' in t and 'LINKED 2' in t, '이름만 같은 것은 저절로 잇지 않음'); j3 = json.load(open(F('m3.enow'), encoding='utf-8')); ok(sum('moved_' in m['path'] for m in j3['media']) == 2 and [c['media'] for c in j3['tracks'][0]['clips']] == [c['media'] for c in j['tracks'][0]['clips']], '클립은 그대로')
    p = json.loads(p); [m.pop('sig', 0) for m in p['media']]; open(F('m4.enow'), 'w', encoding='utf-8').write(json.dumps(p, ensure_ascii=False)); t = run('m4', f'open {F("m4.enow")}', f'relink {B}'); ok('FOUND 2 one.mp4' in t and 'FOUND 0 two.mp4' in t and 'FOUND 1 three.mp4' in t, '지문이 없는 옛 프로젝트는 이름과 규격으로')
if 'edit' in want:
    a, b, s = gen('a5.mp4', 'color=c=red:s=1280x720', 5), gen('b5.mp4', 'color=c=blue:s=1280x720', 5), gen('b1.mp4', 'color=c=lime:s=1280x720', 1)
    t = run('r', 'edition Edits', f'add {a}', f'add {a}', 'pos 0 .5 .2 0', f'replace 0 {b}', f'save {F("r.enow")}', f'replace 0 {s}', f'save {F("r2.enow")}'); j = json.load(open(F('r.enow'), encoding='utf-8'))['tracks'][0]['clips']; j2 = json.load(open(F('r2.enow'), encoding='utf-8'))['tracks'][0]['clips']; ok(j[0]['name'].startswith('b5') and j[0]['scale'] == .5 and j[0]['x'] == .2 and j[0]['dur'] == 5 * TPS, '바꿔도 자리 · 길이 · 크기는 그대로'); ok('CUT 4' in t and j2[0]['dur'] == TPS and j2[1]['start'] == TPS, '짧은 영상이면 클립이 짧아지고 뒤가 당겨짐')
    t = run('g', 'edition Edits', f'add {a}', 'now 1', 'split', 'now 2', 'split', 'now 3', 'split', 'blank 1 3', 'closegaps', f'save {F("g.enow")}'); j = json.load(open(F('g.enow'), encoding='utf-8'))['tracks'][0]['clips']; ok('GAPS 2 0' in t and len(j) == 2 and j[1]['start'] == TPS, f'빈자리 닫기 {[round(c["dur"] / TPS, 2) for c in j]}')
    t = run('d', 'edition Edits', f'add {a}', 'now 2', 'split', 'sel 0', 'dup', 'dups'); ok('DUPS' in t and t.count('0.00-2.00') == 2, '두 번 쓴 장면 ' + [l for l in t.splitlines() if 'DUPS' in l][0]); t = run('h', 'edition Edits', f'add {a}', 'now 1', 'split', 'now 2', 'split', 'history', 'go -2', 'history', 'go 1', 'history'); h = [l for l in t.splitlines() if l.startswith('HIST')]; ok(h[0].startswith('HIST 나누기|나누기') and h[1].endswith('/ 나누기|나누기') and h[2].count('나누기') == 2, '작업 기록 ' + ' · '.join(h))
    run('c', 'edition Edits', f'add {a}', 'marker 1 3', 'mname 처음 끝', f'save {F("c.enow")}'); r = [app('export', F('c.enow'), '--preset', 'talk', '--encoder', 'sw', '--chapters', '-o', F(f'c.{x}')) for x in ('mp4', 'mkv')][0]; q = probe(F('c.mp4'))['chapters']; ok([(c['tags']['title'], round(float(c['start_time']))) for c in q] == [('시작', 0), ('처음', 1), ('끝', 3)], f"챕터 {[(c['tags']['title'], c['start_time']) for c in q]}"); app('export', F('c.enow'), '--preset', 'talk', '--encoder', 'sw', '-o', F('c0.mp4')); ok(not probe(F('c0.mp4'))['chapters'], '켜지 않으면 담지 않음')
if 'cover' in want:
    m = M('mover.mp4'); run('v0', 'edition Edits', f'add {m}', f'export {F("v0.mp4")} encode h264 mp4'); t = run('v', 'edition Edits', f'add {m}', 'cover 0 1.5 .363 .333 .078 .139', f'save {F("v.enow")}', f'export {F("v.mp4")} encode h264 mp4'); print('   ', [l for l in t.splitlines() if 'COVER' in l])
    ok('Edits' in t.split('COVER')[1].splitlines()[0], 'Edits 판에서 쓸 수 있음'); rd = lambda f: np.frombuffer(subprocess.run([FFM, '-v', 'error', '-i', f, '-vf', 'scale=640:360,format=gray', '-f', 'rawvideo', '-'], capture_output=True).stdout, np.uint8).reshape(-1, 360, 640).astype(float); v0, v1 = rd(F('v0.mp4')), rd(F('v.mp4')); bad = []; out = []
    for i in range(len(v0)):
        x, y = (200 + i * 7) / 2, (300 + 130 * np.sin(i / 14)) / 2; x, y = int(x), int(y); d = abs(v0[i] - v1[i]); hf = lambda f: abs(np.diff(f[y - 14:y + 14, x - 14:x + 14], axis=1)).mean(); far = np.ones(d.shape, bool); far[max(0, y - 60):y + 60, max(0, x - 60):x + 60] = False; out.append(d[far].mean()); bad += [i] if d[y - 14:y + 14, x - 14:x + 14].mean() < 3 else []
    ok(not bad and max(out) < 1.5, f'{len(v0)}장 모두 앞뒤로 따라가며 가림 (못 가린 장면 {bad[:8]}, 바깥 차이 {max(out):.2f})')
MB = lambda f: os.path.getsize(f) / 1e6
def noisy(n, s, k=22): return gen(n, 'testsrc2=s=1920x1080', s, 60, 'anoisesrc=a=.3:r=48000', '-vf', f'noise=alls={k}:allf=t')
if 'limit' in want:
    P1 = F('lim.enow'); run('lim', 'edition Edits', f'add {noisy("noisy4.mp4", 4)}', f'save {P1}'); n = 0
    for enc in ('sw', 'amf'):
        for mx in (1, 2, 3, 6): o = F(f'lim_{enc}_{mx}.mp4'); r, t = app('export', P1, '--preset', 'discord', '--max-mb', str(mx), '--encoder', enc, '-o', o); s = os.path.getsize(o) / 1048576 if r == 0 else 99; again = [l for l in t.splitlines() if '다시 만들었' in l]; n += bool(again); v = probe(o)['streams'][0]; ok(s <= mx, f"{enc} {mx} MB → {s:.2f} MB, {v['width']}×{v['height']} {v['avg_frame_rate']} {again}")
    print(f'    다시 만든 적 {n}번')
if 'measure' in want:
    P1, P2 = F('me1.enow'), F('me2.enow'); run('me1', 'edition Edits', f'add {noisy("noisy20.mp4", 20, 8)}', f'save {P1}'); run('me2', 'edition Edits', f'add {gen("calm20.mp4", "testsrc2=s=1920x1080", 20, 60)}', f'save {P2}')
    for nm, pj in (('거친 화면', P1), ('단순한 화면', P2)):
        plan = {x['id']: x for x in json.loads(app('presets', pj)[1])}
        for pre, enc in (('keep', 'amf'), ('talk', 'amf'), ('keep', 'sw'), ('talk', 'sw')):
            t0 = time.time(); r, t = app('export', pj, '--preset', pre, '--encoder', enc, '--measure', '-o', F('x.mp4')); dt = time.time() - t0; g = float(t.strip().splitlines()[-1]); o = F(f'me_{pre}_{enc}.mp4'); app('export', pj, '--preset', pre, '--encoder', enc, '-o', o); ok(abs(g / MB(o) - 1) < .25, f"{nm} {pre} {enc}: 어림 {plan[pre]['mb']:.1f} · 재 봄 {g:.1f} ({dt:.1f}초) · 실제 {MB(o):.1f} MB")
if 'follow' in want:
    m = M('mover.mp4'); P1 = F('fo.enow'); run('fo', 'edition Edits', f'add {m}', f'save {P1}'); o = F('fo.mp4'); r, t = app('export', P1, '--preset', 'shorts', '--encoder', 'sw', '--subject', '0.125,0.36,0.0625,0.111', '-o', o); print('   ', [l for l in t.splitlines() if '따라' in l]); v = probe(o)['streams'][0]; ok(r == 0 and (v['width'], v['height']) == (1080, 1920), f"세로 {v['width']}×{v['height']}")
    rd = lambda f, vf: np.frombuffer(subprocess.run([FFM, '-v', 'error', '-i', f, '-vf', vf + ',format=gray', '-f', 'rawvideo', '-'], capture_output=True).stdout, np.uint8); a = rd(m, 'scale=1280:720').reshape(-1, 720, 1280).astype(float); b = rd(o, 'scale=406:720').reshape(-1, 720, 406).astype(float); xs = []; miss = []
    for i in range(0, min(len(a), len(b)), 5):
        x, y = int(200 + i * 7), int(300 + 130 * np.sin(i / 14)); tp = a[i][y - 30:y + 30, x - 30:x + 30]; row = b[i][y - 30:y + 30]; best = min(((abs(row[:, q:q + 60] - tp).mean(), q + 30) for q in range(0, 346, 2)), key=lambda z: z[0]); xs.append(best[1]); want_ = 203 if 203 <= x <= 1077 else x if x < 203 else x - 874; miss += [(i, best[1], want_)] if abs(best[1] - want_) > 24 else []
    ok(not miss, f'물체가 화면 가운데에 남음: 가로 자리 {min(xs)}~{max(xs)} / 406 (어긋남 {miss[:4]})')
done()
