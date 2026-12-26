"""1.14 기능: 움직임 · 제목 틀 · 박자 · 클립 음량 · 가져오기 · 화면 속 화면 · 바꾸기 · 채우기 · 글자 · 안전 영역 · 옛 프로젝트.  인수: motion look beat loud take pip swap text safe old"""
import sys, re, wave, math; from eng import *; import numpy as np
APPX = os.environ.get('APP', os.path.join(ROOT, 'bin', 'Release', 'CutSmith.exe')); D0 = O('v14'); os.makedirs(D0, exist_ok=True); F = lambda n: os.path.join(D0, n).replace('\\', '/'); want = sys.argv[1:] or 'motion look beat loud take pip swap text safe old'.split(); os.environ.setdefault('NOWKIT_AUTOSTART_SIM', 'v14')
def app(*a): r = subprocess.run([APPX, *a], capture_output=True); return r.returncode, r.stdout.decode('utf-8', 'replace') + r.stderr.decode('utf-8', 'replace')
def run(n, *lines): s = F(n + '.txt'); open(s, 'w', encoding='utf-8').write('\n'.join(lines)); r, t = app('run', s); assert '실패 0개' in t, t; return t
def ff(*a): subprocess.run([FFM, '-v', 'error', '-y', *a], check=True)
def gen(n, src, s, fps=30, audio='sine=f=440:r=48000', *x):
    if not os.path.exists(F(n)): ff('-f', 'lavfi', '-i', f'{src}:r={fps}:d={s}', '-f', 'lavfi', '-i', f'{audio}:d={s}', '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '12', '-pix_fmt', 'yuv420p', '-c:a', 'aac', *x, F(n))
    return F(n)
def pic(f, t, w=1280, h=720): return np.frombuffer(subprocess.run([FFM, '-v', 'error', '-ss', f'{t:.4f}', '-i', f, '-frames:v', '1', '-vf', f'scale={w}:{h}', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'], capture_output=True).stdout, np.uint8).reshape(h, w, 3).astype(int)
def png(f): r = subprocess.run([FFM, '-v', 'error', '-i', f, '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'], capture_output=True).stdout; s = probe(f)['streams'][0]; return np.frombuffer(r, np.uint8).reshape(s['height'], s['width'], 3).astype(int)
def box(m): ys, xs = np.where(m); return (xs.min(), ys.min(), xs.max() + 1, ys.max() + 1) if len(xs) else (0, 0, 0, 0)
def clips(n): j = json.load(open(F(n), encoding='utf-8')); return j, [c for t in j['tracks'] for c in t['clips']]
val = lambda t, k: [l for l in t.splitlines() if l.startswith(k + ' ')][-1][len(k) + 1:]
dark, white = gen('dark.mp4', 'color=c=0x202020:s=1280x720', 8), gen('white.mp4', 'color=c=white:s=640x360', 8)
if 'motion' in want:   # 셈한 자리와 내보낸 자리, 미리보기와 내보낸 그림
    ln = ['edition Edits', f'add {dark}', f'put {white} 1', 'len 0:0 4', 'pos 0:0 .25 0 0']; e3 = lambda u: (1 - min(1, u)) ** 3
    for k, (dx, dy) in {5: (-1, 0), 6: (1, 0), 7: (0, 1), 8: (0, -1)}.items():
        run('m', *ln, f'motion 0:0 in {k} 1', f'motion 0:0 out {k} 1', 'now 1.7', f'png {F("m.png")}', f'export {F("m.mp4")} encode --encoder sw --quality 95'); bad = []
        for s in (1.4, 1.7, 3, 4.3, 4.7):
            u = s - 1 if s < 2 else 5 - s if s > 4 else 1; x0, y0 = 480 + dx * e3(u) * 1280, 270 + dy * e3(u) * 720; w0 = (max(0, x0), max(0, y0), min(1280, x0 + 320), min(720, y0 + 180)); g = box(pic(F('m.mp4'), s).min(2) > 128)
            if w0[2] - w0[0] < 4 or w0[3] - w0[1] < 4: continue
            d = max(abs(a - b) for a, b in zip(g, w0)); bad += [(s, g, [round(v) for v in w0])] if d > 3 else []
        dd = abs(png(F('m.png')) - pic(F('m.mp4'), 1.7)).mean(); ok(not bad and dd < 1.2, f'움직임 {k}: 자리 {bad or "맞음"}, 미리보기와 차이 {dd:.2f}')
    run('m', *ln, 'motion 0:0 in 1 .6', 'motion 0:0 out 9 .5', 'now 3', 'selany 0:0', 'split', f'save {F("m.enow")}', 'join', f'save {F("m1.enow")}'); j, c = clips('m.enow'); a, b = c[1], c[2]; j1, c1 = clips('m1.enow'); ok('mi' in a and 'mo' not in a and 'mo' in b and 'mi' not in b and j['enow'] == 5 and len(c1) == 2 and 'mi' in c1[1] and 'mo' in c1[1], '나누면 앞 · 뒤에만 남고 합치면 돌아옴')
    run('m', *ln, 'motion 0:0 in 5 3', 'motion 0:0 out 6 3', 'len 0:0 1', f'export {F("m.mp4")} encode --encoder sw'); g = box(pic(F('m.mp4'), 1.5).min(2) > 128); ok(abs(g[0] - 480) < 8, f'움직임이 클립보다 길면 나눠 씀 {g}')
if 'look' in want:
    n = int(val(run('l0', 'looks'), 'LOOKS')); ls = ['edition Edits', f'add {dark}']; bad = []
    for k in range(n): ls += [f'look {k} "Ag한글\\n둘째 줄"', 'now 0', 'undocount', 'undo', 'undo']
    t = run('l1', *ls); u = [l for l in t.splitlines() if l.startswith('UNDOS')]; ok(len(set(u)) == 1 and u[0] == 'UNDOS 3', f'틀 {n}가지: 넣기가 되돌리기 한 번 ({u[0]} 가운데 글 고치기 하나)')
    for k in (6, 8, 13, 18): run('l2', 'edition Edits', f'add {dark}', f'look {k}', 'now .3', f'png {F("l.png")}', 'now 2', f'png {F("l2.png")}', f'export {F("l.mp4")} encode --encoder sw --quality 95'); d1 = abs(png(F('l.png')) - pic(F('l.mp4'), .3)).mean(); d2 = abs(png(F('l2.png')) - pic(F('l.mp4'), 2)).mean(); on = (abs(pic(F('l.mp4'), 2) - 32).max(2) > 40).sum(); bad += [(k, round(d1, 2), round(d2, 2), int(on))] if d1 > 1.2 or d2 > 1.2 or on < 300 else []
    ok(not bad, f'움직이는 중에도 미리보기와 내보낸 그림이 같음 {bad}')
    r = []
    for tx in ('가', '아주 긴 이름을 적었을 때'): run('l3', 'edition Edits', f'add {dark}', f'look 13 "{tx}\\n직함"', 'now 2', f'png {F("l3.png")}'); r.append(box(png(F('l3.png')).min(2) > 150))
    ok(abs(r[0][0] - r[1][0]) <= 1 and r[1][2] - r[0][2] > 100, f'이름이 길어져도 왼쪽 끝은 그대로 {r}')
    t = run('l4', 'edition Edits', f'add {dark}', 'title "원래 자막" 2', 'now 1', 'look 6', f'save {F("l4.enow")}'); j, c = clips('l4.enow'); tr = [t['clips'] for t in j['tracks']]; ok(all(a.get('start', 0) + a['dur'] <= b.get('start', 0) for t in tr for a, b in zip(t, t[1:])), '겹치는 자리에 넣으면 다른 줄로')
    t = run('l5', 'edition Edits', f'add {dark}', 'look 13 "이름\\n직함"', 'selany 0:0', 'keep 내것', 'now 5', 'own 내것', 'texts', f'save {F("l5.enow")}'); ok('KEEP 1' in t and 'OWN 1' in t and val(t, 'TEXTS').count('이름/직함') == 2, '내 틀로 저장하고 다시 넣기')
    t = run('l6', 'edition Edits', f'add {dark}', 'title "내 글" 3', 'selany 0:0', 'dress 8', 'undocount', f'save {F("l6.enow")}'); c = clips('l6.enow')[1][1]; ok('DRESS 1' in t and c['text']['text'] == '내 글' and c['text']['anim'] == 5 and c['dur'] == 3 * TPS, '모양만 입히기: 글과 길이는 그대로')
def clicks(n, bpm, s=20, lead=.37, accent=4):
    r = 48000; x = np.zeros(int(s * r)); T = []; k = 0; t = lead
    while t < s - .1: i = int(t * r); e = np.exp(-np.arange(int(.09 * r)) / (.018 * r)); a = .85 if k % accent == 0 else .5; x[i:i + len(e)] += a * e * np.sin(2 * np.pi * (90 if k % accent == 0 else 180) * np.arange(len(e)) / r); T.append(t); k += 1; t += 60 / bpm
    x += .02 * np.sin(2 * np.pi * 330 * np.arange(len(x)) / r); w = wave.open(F(n), 'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(r); w.writeframes((np.clip(x, -1, 1) * 32000).astype('<i2').tobytes()); w.close(); return F(n), T
if 'beat' in want:
    A = gen('bA.mp4', 'testsrc2=s=640x360', 7); B = gen('bB.mp4', 'smptebars=s=640x360', 5); near = lambda x, T, e=.05: min(abs(x - t) for t in T) < e
    for bpm in (90, 120, 128, 151):
        w, T = clicks(f'c{bpm}.wav', bpm); t = run('b', 'edition Edits', *[f'add {f}' for f in (A, B, A, B)], f'put {w} 0', 'beatmap', 'tobeat 0 4', f'save {F("b.enow")}'); q = val(t, 'BEATS').split(); j, _ = clips('b.enow'); m = j['tracks'][0]['clips']; cut = [(c.get('start', 0) + c['dur']) / TPS for c in m][:-1]; au = [t for t in j['tracks'] if t.get('video') is False][0]['clips'][0]; b = [float(x) for x in q[3:]]
        ok(abs(float(q[0]) - bpm) < 1 and all(near(x, T) for x in b) and all(near(x, T) for x in cut) and all(near(x, T[::4], .06) for x in cut) and au.get('start', 0) == 0, f'{bpm} BPM → {q[0]}, 이음매 {[round(x, 2) for x in cut]} 가 센 박에, 음악은 그대로')
    w, T = clicks('c120.wav', 120); t = run('b', 'edition Edits', *[f'add {f}' for f in (A, B, A)], f'put {w} 0', 'now 7.5', 'title 제목 1', f'save {F("b0.enow")}', 'tobeat 1 1', f'save {F("b.enow")}', 'undocount'); j0, _ = clips('b0.enow'); j, _ = clips('b.enow'); m = j['tracks'][0]['clips']; cut = [(c.get('start', 0) + c['dur']) / TPS for c in m]; ti = [c for t in j['tracks'] for c in t['clips'] if c.get('type') == 'title'][0]; ti0 = [c for t in j0['tracks'] for c in t['clips'] if c.get('type') == 'title'][0]
    ok(all(near(x, T) for x in cut[:-1]) and all(abs(a - b) < .3 for a, b in zip(cut, (7, 12, 19))) and ti['start'] - m[1]['start'] == ti0['start'] - 7 * TPS, f'이음매만 가까운 박자로 {[round(x, 2) for x in cut]}, 제목은 아래 클립을 따라감')
    t = run('b', 'edition Edits', f'add {A}', f'put {w} 0', 'tobeat 2 2', f'export {F("b.mp4")} encode --encoder sw'); ok('TOBEAT 6' in t or 'TOBEAT 7' in t, '두 박마다 나누기 ' + val(t, 'TOBEAT'))
def r128(f, a=0, d=None): s = subprocess.run([FFM, '-hide_banner', '-ss', str(a), *(['-t', str(d)] if d else []), '-i', f, '-vn', '-af', 'ebur128=peak=true', '-f', 'null', '-'], capture_output=True, text=True, encoding='utf-8', errors='replace').stderr; q = s[s.rindex('Summary'):]; return float(re.search(r'I:\s+(-?[\d.]+)', q)[1]), float(re.search(r'Peak:\s+(-?[\d.inf]+)', q)[1])
if 'loud' in want:
    q = [gen(f'q{i}.mp4', 'color=c=gray:s=320x180', 6, 30, f'aevalsrc=exprs={a}*sin(2*PI*{f}*t)*(0.6+0.4*sin(2*PI*2*t)):s=48000') for i, (a, f) in enumerate(((.02, 300), (.4, 500), (.15, 800)))]
    t = run('d', 'edition Edits', *[f'add {f}' for f in q], 'sel 0 1 2', 'loudto -20', f'save {F("d.enow")}', f'export {F("d.mp4")} encode --encoder sw'); v = [r128(F('d.mp4'), i * 6 + .2, 5.6)[0] for i in range(3)]; g = [c.get('vol', 1) for c in clips('d.enow')[1]]; print('   ', t.splitlines()[0], v, g); ok(abs(v[1] + 20) < .6 and abs(v[2] + 20) < .6 and g[0] <= 3.99 and v[0] < -20, f'-20 LUFS 에 맞춤 {v} (첫 클립은 +12 dB 까지만)')
    t = run('d', 'edition Edits', f'add {q[1]}', f'add {q[2]}', 'sel 0 1', 'loudto -3', f'export {F("d2.mp4")} encode --encoder sw'); v = [r128(F('d2.mp4'), i * 6 + .2, 5.6) for i in range(2)]; ok('LOUD 2 0 2' in t and max(p for _, p in v) < -.8 and v[0][1] > -1.6, f'넘치지 않는 데까지만: 최고 {[p for _, p in v]}')
    s = gen('mute.mp4', 'color=c=gray:s=320x180', 3, 30, 'anullsrc=r=48000:cl=mono'); t = run('d', 'edition Edits', f'add {s}', f'add {q[1]}', 'sel 0 1', 'loudto mid'); ok('LOUD 1 1' in t, '소리 없는 클립은 두고 알림')
if 'take' in want:
    a, b, w = gen('t25.mp4', 'color=c=red:s=640x360', 4, 25), gen('t30.mp4', 'color=c=blue:s=640x360', 4), clicks('c120.wav', 120)[0]
    run('t', 'edition Edits', f'add {a}', 'now 1', 'split', 'now 2.52', 'split', 'sel 1', 'del', f'put {b} .4', 'len 0:0 1', 'title "가져온 글" 1', f'put {w} 1', f'save {F("src.enow")}')
    t = run('t2', 'edition Edits', f'add {dark}', f'proj 1280 720 30 1', f'takefrom {F("src.enow")} 1 0', f'save {F("t1.enow")}', 'undocount', f'export {F("t1.mp4")} encode --encoder sw'); j, c = clips('t1.enow'); ids = [x['id'] for x in c]; fr = TPS // 30; ok(len(set(ids)) == len(ids) and all(x.get('start', 0) % fr == 0 and x['dur'] % fr == 0 for x in c) and len(j['media']) == 4 and '가져온 글' in str(c), f'풀어서 잇기: 클립 {len(c)}개, 번호 겹치지 않음, 프레임에 맞음'); g = pic(F('t1.mp4'), 8.2)[180, 320]; ok(g[0] > 200 and g[1] < 40, f'이어 붙인 자리의 그림 {g}')
    t = run('t3', 'edition Edits', f'add {b}', f'takefrom {F("src.enow")} 0 0', f'save {F("t2.enow")}', f'export {F("t2.mp4")} encode --encoder sw', 'takefrom ' + F('t2.enow') + ' 0 0', f'save {F("t3.enow")}'); j, _ = clips('t2.enow'); g = pic(F('t2.mp4'), 4.2)[300, 320]; j3 = clips('t3.enow')[0]; ok(len(j['seqs']) == 1 and g[0] > 200 and len(j['media']) == 3 and len(j3['seqs']) == 3 and len({s['id'] for s in j3['seqs']}) == 3, f'묶음으로 넣기, 묶음이 든 것도 다시 가져옴 {g}'); t = run('t4', 'edition Edits', f'add {b}', f'takefrom {F("src.enow")} 2'); ok('TAKE 2' in t, '파일만 (이미 있는 것은 빼고)')
if 'pip' in want:
    red, blue = gen('red.mp4', 'color=c=red:s=1280x720', 4), gen('blue.mp4', 'color=c=blue:s=1280x720', 3); R = {}
    for k in range(8): run('p', 'edition Acts', f'add {red}', f'add {blue}', 'sel 0 1', f'pip {k}', 'now 1', f'png {F("p.png")}', f'save {F("p.enow")}'); g = png(F('p.png')); m = (g[..., 2] > 150) & (g[..., 0] < 90); R[k] = box(m); fill = m.sum() / max(1, (R[k][2] - R[k][0]) * (R[k][3] - R[k][1])); R[k] = (*[int(x) for x in R[k]], round(float(fill), 2))
    print('   ', R); s = [(38, 43)] ; ok(R[0][0] > 850 and R[0][1] > 450 and R[1][0] < 60 and R[3][1] < 60 and R[2][0] > 850 and all(abs((r[2] - r[0]) / (r[3] - r[1]) - 16 / 9) < .05 for r in (R[0], R[1], R[2], R[3])), '네 귀퉁이, 비율 그대로'); ok(all(abs((R[k][2] - R[k][0]) - (R[k][3] - R[k][1])) < 6 and .74 < R[k][4] < .82 for k in (6, 7)), '동그라미는 둥글게'); t = run('p', 'edition Edits', f'add {red}', 'sel 0', 'pip 0', 'undocount'); ok('PIP False' in t and 'UNDOS 1' in t, '하나만 고르면 까닭을 말하고 바꾸지 않음')
if 'swap' in want:
    f = [gen(f'sw{i}.mp4', f'color=c={c}:s=320x180', s) for i, (c, s) in enumerate((('red', 2), ('lime', 3), ('blue', 1)))]; t = run('s', 'edition Edits', *[f'add {x}' for x in f], 'now 5.2', 'title 파랑위 .5', 'sel 0 2', 'swap', 'expect 3@0+30 2@0+90 1@0+60', f'save {F("s.enow")}', 'undo', 'expect 1@0+60 2@0+90 3@0+30'); c = [x for x in clips('s.enow')[1] if x.get('type') == 'title'][0]; ok(abs(c.get('start', 0) / TPS - .2) < .001, '서로 바꾸면 위의 제목도 따라감')
    t = run('s', 'edition Edits', f'add {f[1]}', f'add {f[0]}', f'add {f[2]}', 'sel 1', 'fill 1 0 3', f'export {F("s.mp4")} encode --encoder sw', f'save {F("s2.enow")}'); c = clips('s2.enow')[1]; ok('FILL 1.5' in t and c[1]['dur'] == 2 * TPS and c[1]['speed'] == 1.5 and len(c) == 3, '고른 클립 자리에 빠르기 맞춰 채움'); g = pic(F('s.mp4'), 4)[90, 160]; ok(g[1] > 200 and g[0] < 60, f'채운 자리의 그림 {g}')
    t = run('s', 'edition Edits', f'add {f[1]}', 'sel', 'fill 1 0 3'); ok('FILL -' in t, '채울 자리가 없으면 말함')
if 'text' in want:
    t = run('x', 'edition Edits', f'add {dark}', 'title "Hello 세계 hello" 2', 'now 3', 'title "세계 여행" 1', 'findrep hello 안녕', 'texts', 'undocount', 'undo', 'findrep hello 안녕 --cs', 'texts', 'findrep 세계 ""', 'texts'); l = [x[6:] for x in t.splitlines() if x.startswith('TEXTS')]; ok(l == ['안녕 세계 안녕|세계 여행', 'Hello 세계 안녕|세계 여행', 'Hello  안녕| 여행'], f'찾아 바꾸기 {l}')
    j = json.load(open(F('l6.enow'), encoding='utf-8')) if os.path.exists(F('l6.enow')) else None
    if j: c = [c for t in j['tracks'] for c in t['clips'] if c.get('type') == 'title'][0]; c['text'].update(text='하나 둘 셋', anim=2, wt=[[2, .2], [4, .8], [6, 1.5]]); [c['text'].pop(k, 0) for k in ('box', 'boxR')]; open(F('w.enow'), 'w', encoding='utf-8').write(json.dumps(j, ensure_ascii=False)); t = run('x', f'open {F("w.enow")}', 'findrep 둘 스물둘', 'texts', 'findrep 하나 ""', 'texts'); l = [x[6:] for x in t.splitlines() if x.startswith('TEXTS')]; ok(l[0] == '하나 스물둘 셋*2,6,8' and l[1].startswith(' 스물둘 셋*4,6'), f'노래방의 때가 글자를 따라감 {l}')
if 'safe' in want:
    run('f', 'edition Edits', f'add {white}', 'proj 1080 1920 30 1', 'safe 1', 'now 1', f'png {F("f.png")}', f'export {F("f.mp4")} encode --encoder sw --quality 95', 'safe 0', f'png {F("f0.png")}'); g = png(F('f.png')); z = png(F('f0.png')); d = abs(g - z).max(2) > 12; y = 960; row = np.where(~d[y])[0]; ok(d.any() and abs(row.min() - 48) < 8 and abs(row.max() - (1080 - 192)) < 8, f'쇼츠 안전 영역의 왼쪽 {row.min()} 오른쪽 {row.max()} (48, 888)'); e = abs(pic(F('f.mp4'), 1, 1080, 1920) - z).mean(); ok(e < 1, f'내보낸 영상에는 없음 (차이 {e:.2f})')
if 'old' in want:
    import glob; rel = os.path.join(ROOT, '..', '_release', 'CutSmith'); n = 0
    for v in ('1.8.0', '1.9.0', '1.10.0', '1.11.0', '1.12.0', '1.13.0', '1.13.3'):
        src = os.path.join(rel, f'CutSmith-{v}-Portable'); d = O('old/' + v)
        if not os.path.exists(src): print('    없음', v); continue
        if not os.path.exists(d): __import__('shutil').copytree(src, d)
        open(F('o.txt'), 'w', encoding='utf-8').write('\n'.join(['edition Acts', f'add {dark}', 'now 2', 'split', 'now 4', 'split', 'speed 1 2', 'trans 1 t-dissolve .5', f'put {white} 1', 'len 0:0 2', 'pos 0:0 .3 .2 -.1', 'fx 0:0 blur', 'title "옛 제목" 2', 'color 0 exposure 20', f'save {F(f"o{v}.enow")}'])); subprocess.run([os.path.join(d, 'CutSmith.exe'), 'run', F('o.txt')], capture_output=True); p = F(f'o{v}.enow'); [os.path.exists(F(x)) and os.remove(F(x)) for x in ('oA.mp4', 'oB.mp4', 'oB.enow')]
        subprocess.run([os.path.join(d, 'CutSmith.exe'), 'export', p, '-o', F('oA.mp4'), '--mode', 'encode', '--encoder', 'sw'], capture_output=True); run('o2', f'open {p}', f'save {F("oB.enow")}'); app('export', p, '-o', F('oB.mp4'), '--mode', 'encode', '--encoder', 'sw'); J = [json.load(open(x, encoding='utf-8')) for x in (p, F('oB.enow'))]; [[j.pop(k, 0) for k in ('app',)] for j in J]; [m.pop('sig', 0) for j in J for m in j['media']]; h = [hash(subprocess.run([FFM, '-v', 'error', '-i', F(x), '-f', 'framemd5', '-'], capture_output=True).stdout) for x in ('oA.mp4', 'oB.mp4')]; n = len(file_bits(F('oB.mp4'))[0]); ok(n > 180 and J[0] == J[1] and h[0] == h[1], f'{v} 의 프로젝트: 다시 저장해도 같고, 내보낸 그림과 소리도 한 비트까지 같음' + f' ({n}장)' + ('' if h[0] == h[1] else f' (다름, PSNR {psnr(F("oA.mp4"), F("oB.mp4"))})'))
done()
