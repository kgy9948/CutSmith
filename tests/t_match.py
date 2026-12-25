"""프레임 매치: 여러 프레임 속도와 간격이 고르지 않은 녹화를 서로 다른 프로젝트에 넣어 내보내고, 화면에 찍힌 번호와 삐 소리로 견준다"""
import sys, re; from eng import *
import numpy as np
W, H = 320, 180; D0 = O('match'); os.makedirs(D0, exist_ok=True); F = lambda n: os.path.join(D0, n).replace('\\', '/'); RT = {'24': (24, 1), '25': (25, 1), '30': (30, 1), '50': (50, 1), '59.94': (60000, 1001), '60': (60, 1), '23.976': (24000, 1001), '29.97': (30000, 1001)}; want = sys.argv[1:] or ['mix', 'vfr', 'how', 'rate', 'sync', 'still']
def img(n): a = np.zeros((H, W), np.uint8); a[:] = 60; [a.__setitem__((slice(0, H // 6), slice(i * W // 16, (i + 1) * W // 16)), 255 if n >> i & 1 else 0) for i in range(16)]; return a
def make(name, fps, secs, vf=None, extra=()):
    f = F(name)
    if os.path.exists(f): return f
    n, d = RT[fps]; p = subprocess.Popen([FFM, '-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'gray', '-s', f'{W}x{H}', '-r', f'{n}/{d}', '-i', '-', '-f', 'lavfi', '-i', f'sine=f=880:r=48000:d={secs}', *(['-vf', vf, '-fps_mode', 'vfr'] if vf else []), *extra, '-c:v', 'libx264', '-crf', '12', '-g', '30', '-pix_fmt', 'yuv420p', '-c:a', 'aac', '-t', str(secs), f], stdin=subprocess.PIPE); N = round(secs * n / d)
    for i in range(N): p.stdin.write(img(i).tobytes())
    p.stdin.close(); assert p.wait() == 0; return f
def run(*lines):
    s = O('match.txt'); open(s, 'w', encoding='utf-8').write('\n'.join(lines)); r = subprocess.run([os.environ.get('APP', os.path.join(ROOT, 'bin', 'Release', 'CutSmith.exe')), 'run', s], capture_output=True); t = r.stdout.decode('utf-8', 'replace'); bad = [l for l in t.splitlines() if 'FAIL' in l or '??' in l]
    if bad: ok(False, ' / '.join(bad)[:300])
    return t
EX = 'encode --encoder sw --speed 0 --quality 80'
if 'mix' in want:
    for a in ('24', '25', '30', '50', '59.94', '60'):
        src = make(f's{a}.mp4', a, 6); outs = {b: F(f'o_{a}_{b}.mp4') for b in ('24', '25', '30', '59.94', '60')}; run('edition Edits', *[x for b, o in outs.items() for x in ('new', f'proj {W} {H} {RT[b][0]} {RT[b][1]}', f'add {src}', f'export {o} {EX}')])
        for b, o in outs.items(): g = file_bits(o)[0]; fa, fb = RT[a][0] / RT[a][1], RT[b][0] / RT[b][1]; dev = [n / fb - v / fa for n, v in enumerate(g)]; same = sum(1 for x, y in zip(g, g[1:]) if x == y); jump = sum(1 for x, y in zip(g, g[1:]) if y - x > max(1, int(np.ceil(fa / fb)))); ok(abs(len(g) - 6 * fb) <= 1.01 and all(x <= y for x, y in zip(g, g[1:])) and -.002 < min(dev) and max(dev) < 1 / fa + .002 and jump == 0 and (fa < fb or same == 0), f'{a} → {b}: {len(g)}장, 가장 많이 어긋난 곳 {max(dev) * 1000:.1f}ms, 되풀이 {same}')
if 'vfr' in want:
    # 휴대폰처럼 간격이 흔들리는 60fps, 그리고 OBS 처럼 군데군데 빠진 녹화
    j = make('jit.mkv', '60', 8, "settb=1/90000,setpts='(N/60+0.005*sin(N*1.7))/TB'", ('-enc_time_base', '1:90000')); h = make('drop.mp4', '60', 8, "select='not(between(mod(n\\,120)\\,40\\,59)*mod(n\\,2))'"); t = run('edition Edits', f'add {j}', f'add {h}', 'fmt'); print('  ', [l for l in t.splitlines() if l.startswith('FMT')])
    for n, src in (('jit', j), ('drop', h)):
        o = F(f'v_{n}.mp4'); o3 = F(f'v3_{n}.mp4'); t = run('edition Edits', f'proj {W} {H} 60 1', f'add {src}', f'export {o} {EX}', 'new', f'proj {W} {H} 30 1', f'add {src}', f'export {o3} {EX}'); g = file_bits(o)[0]; same = sum(1 for x, y in zip(g, g[1:]) if x == y); sk = sum(1 for x, y in zip(g, g[1:]) if y - x > 1); off = max(abs(v - i) for i, v in enumerate(g)); ok(off <= 1 and (n == 'drop' or same + sk <= 4), f'{n} 60fps 프로젝트: 어긋남 {off}장, 되풀이 {same}, 건너뜀 {sk}'); g = file_bits(o3)[0]; off = max(abs(v - i * 2) for i, v in enumerate(g)); ok(off <= 1, f'{n} 30fps 프로젝트: 어긋남 {off}장')
if 'how' in want:
    s = make('s25.mp4', '25', 6); o4, o2, o3 = F('h4.mp4'), F('h2.mp4'), F('h3.mp4'); t = run('edition Edits', f'proj {W} {H} 30 1', f'add {s}', 'odd 8', 'matchc 0 0 4', 'odd 0', f'export {o4} {EX}', 'undo', 'odd 8', 'matchc 0 1 1', 'odd 0', 'undo', 'matchc 0 0 2', f'export {o2} {EX}', 'odd 0', 'new', f'proj {W} {H} 30 1', f'add {s}', 'matchc 0 0 3', f'export {o3} {EX}')
    g = file_bits(o4)[0]; ok(g == list(range(150)), f'한 장도 버리지 않기: {len(g)}장이 차례대로'); du = lambda f: float(subprocess.run([FFP, '-v', 'error', '-show_entries', 'format=duration', '-of', 'csv=p=0', f], capture_output=True, text=True).stdout); ok(abs(du(o4) - 5) < .06, f'길이 {du(o4):.2f}초 (6초 × 25/30)')
    def freq(f): a = np.frombuffer(subprocess.run([FFM, '-v', 'error', '-i', f, '-ac', '1', '-ar', '48000', '-f', 's16le', '-'], capture_output=True).stdout, np.int16)[24000:24000 + 96000].astype(float); return np.argmax(np.abs(np.fft.rfft(a * np.hanning(len(a))))) / 2
    ok(abs(freq(o4) - 880) < 6, f'음높이 그대로 {freq(o4):.0f} Hz')
    for n, o in (('섞기', o2), ('보간', o3)): k = len(file_bits(o)[0]); ok(abs(k - 180) <= 1 and abs(du(o) - 6) < .08, f'{n}: {k}장, {du(o):.2f}초')
if 'rate' in want:
    s = make('s30.mp4', '30', 6); t = run('edition Edits', f'proj {W} {H} 30 1', f'add {s} {s} {s}', *[f'now {x}\nsplit' for x in (.7, 1.9, 3.3, 7.77, 9.1, 12.4, 15.5)], f'put {s} 4', 'sel 2 3', 'nest', 'times', 'rate 24000 1001', 'times', 'undo', 'times', 'rate 60 1', 'times', 'undos 12'); T = [[float(x) for x in l.split()[1:]] for l in t.splitlines() if l.startswith('TIMES')]
    if len(T) == 4: ok(max(abs(a - b) for a, b in zip(T[0], T[1])) < 1.001 / 23.976 / 2 and len(T[0]) == len(T[1]), f'30 → 23.976: 이음매 {len(T[0])}곳이 {max(abs(a - b) for a, b in zip(T[0], T[1])) * 1000:.1f}ms 안'); ok(T[2] == T[0], '되돌리기 한 번'); ok(T[3] == T[0], '30 → 60: 하나도 움직이지 않음')
    else: ok(False, t[-400:])
if 'still' in want:
    s = make('s24.mp4', '24', 6); o = F('st.mp4'); run('edition Edits', f'proj {W} {H} 60 1', f'add {s}', 'now 2.51', 'still 0 look 1', f'export {o} {EX}'); g = file_bits(o)[0]; n = 151; ok(len(set(g[n:n + 60])) == 1 and abs(g[n + 2] - g[n - 1]) <= 1, f'다른 속도의 영상에서 담은 장면이 그 자리의 그림 {g[n - 1]} {g[n + 2]} {g[n + 61]}')
if 'sync' in want:
    # 10분 동안 1분마다 번쩍이며 삐: 끝에서도 한 프레임 안
    for nm, fps, vf in (('y59', '59.94', None), ('y24', '24', None), ('yv', '60', "settb=1/90000,setpts='(N/60+0.004*sin(N*1.3))/TB'")):
        f = F(nm + '.mkv'); n, d = RT[fps]
        if not os.path.exists(f): subprocess.run([FFM, '-v', 'error', '-y', '-f', 'lavfi', '-i', f"color=c=black:s=160x90:r={n}/{d}:d=606,drawbox=c=white:t=fill:enable='lt(mod(t+0.0001,60),0.2)'" + (',' + vf if vf else ''), '-f', 'lavfi', '-i', "aevalsrc='if(lt(mod(t,60),0.2),0.8*sin(2*PI*1000*t),0)':s=48000:d=606", *(['-fps_mode', 'vfr', '-enc_time_base', '1:90000'] if vf else []), '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '20', '-g', '120', '-c:a', 'flac', f], check=True)
        o = F(nm + '_30.mp4'); run('edition Edits', 'proj 160 90 30 1', f'add {f}', f'export {o} {EX}'); v = np.frombuffer(subprocess.run([FFM, '-v', 'error', '-i', o, '-an', '-vf', 'scale=1:1:flags=area,format=gray', '-f', 'rawvideo', '-'], capture_output=True).stdout, np.uint8); fl = [i / 30 for i in range(1, len(v)) if v[i] > 128 and v[i - 1] <= 128]; a = np.abs(np.frombuffer(subprocess.run([FFM, '-v', 'error', '-i', o, '-ac', '1', '-ar', '8000', '-f', 's16le', '-'], capture_output=True).stdout, np.int16).astype(int)); on = np.where(a > 4000)[0]; be = [on[0] / 8000] + [on[i] / 8000 for i in range(1, len(on)) if on[i] - on[i - 1] > 8000]; be = [x for x in be if x > 1]; dl = [abs(x - y) * 1000 for x, y in zip(fl, be)]; ok(len(fl) == len(be) == 10 and max(dl) < 36, f'{nm}: 10분 뒤 그림과 소리 {dl[-1] if dl else -1:.0f}ms, 가장 큰 차이 {max(dl) if dl else -1:.0f}ms ({len(fl)}/{len(be)}번)')
done()
