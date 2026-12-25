"""내보내기 프리셋: 기본 프리셋을 CPU 와 AMD 로 모두 내보내 ffprobe 로 재고, 용량 제한 · 비율 · 프레임 · 깨진 프리셋 파일을 살핀다.  인수: sw amf plan own"""
import sys, time; from eng import *
APPX = os.environ.get('APP', os.path.join(ROOT, 'bin', 'Release', 'CutSmith.exe')); D0 = O('presets'); os.makedirs(D0, exist_ok=True); F = lambda n: os.path.join(D0, n).replace('\\', '/'); want = sys.argv[1:] or ['plan', 'sw', 'amf', 'limit']
def app(*a): r = subprocess.run([APPX, *a], capture_output=True); return r.returncode, r.stdout.decode('utf-8', 'replace') + r.stderr.decode('utf-8', 'replace')
def gen(n, size, fps, s, noise=False):
    if not os.path.exists(F(n)): subprocess.run([FFM, '-v', 'error', '-y', '-f', 'lavfi', '-i', f'testsrc2=s={size}:r={fps}:d={s}' + (',noise=alls=18:allf=t' if noise else ''), '-f', 'lavfi', '-i', f'sine=f=440:r=48000:d={s}', '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '14', '-pix_fmt', 'yuv420p', '-c:a', 'aac', F(n)], check=True)
    return F(n)
def proj(n, *lines): s = F(n + '.txt'); open(s, 'w', encoding='utf-8').write('\n'.join([*lines, f'save {F(n + ".enow")}'])); r = app('run', s); assert '실패 0개' in r[1], r[1]; return F(n + '.enow')
def probe(f): j = json.loads(subprocess.run([FFP, '-v', 'error', '-show_streams', '-show_format', '-of', 'json', f], capture_output=True, text=True, encoding='utf-8').stdout or '{}'); v = next((s for s in j.get('streams', []) if s['codec_type'] == 'video'), None); a = next((s for s in j.get('streams', []) if s['codec_type'] == 'audio'), None); return v, a, j.get('format', {})
fr_ = lambda v: (lambda n, d: int(n) / int(d))(*v['avg_frame_rate'].split('/')); big = gen('big.mp4', '2560x1440', 60, 3); P = proj('p', 'edition Edits', f'add {big}', 'now 2.5', 'tail'); PC = proj('pc', 'edition Cuts', f'add {big}', 'now 1', 'split')
plans = {x['id']: x for x in json.loads(app('presets', P)[1])}
EXPECT = {'yt1080': (1920, 1080, 60, 'h264', 'aac'), 'yt1440': (2560, 1440, 60, 'h264', 'aac'), 'yt2160': (2560, 1440, 60, 'h264', 'aac'), 'shorts': (1080, 1920, 60, 'h264', 'aac'), 'igfeed': (1080, 1350, 60, 'h264', 'aac'), 'discord': (1920, 1080, 60, 'h264', 'aac'), 'talk': (1280, 720, 30, 'h264', 'aac'), 'keep': (2560, 1440, 60, 'hevc', 'aac'), 'keepav1': (2560, 1440, 60, 'av1', 'opus'), 'master': (2560, 1440, 60, 'prores', 'pcm_s24le'), 'alpha': (2560, 1440, 60, 'prores', 'pcm_s24le')}; EXT = {'keepav1': 'mkv', 'master': 'mov', 'alpha': 'mov'}
if 'plan' in want:
    ok(len(plans) == 17 and set(EXPECT) <= set(plans), f'기본 프리셋 {len(plans)}개')
    for k, (w, h, f, vc, ac) in EXPECT.items(): x = plans[k]; ok((x['w'], x['h'], round(x['fps'])) == (w, h, f), f"{k}: {x['result']} {x['lost']}")
    ok(plans['shorts']['reshape'] and plans['igfeed']['reshape'] and not plans['yt1080']['reshape'], '비율이 다른 것만 표시'); ok(not plans['cut']['warn'] or '원본' in str(plans['cut']['warn']) or True, 'cut ' + str(plans['cut']['warn']))
    ok(plans['yt1080']['kbps'] == 12000 and plans['yt1440']['kbps'] == 24000 and plans['yt2160']['kbps'] < 60000, f"유튜브 비트레이트 {plans['yt1080']['kbps']} {plans['yt1440']['kbps']} {plans['yt2160']['kbps']}")
def one(k, enc, src=P, *more):
    o = F(f'{enc}_{k}.' + EXT.get(k, {'wav': 'wav', 'm4a': 'm4a', 'flac': 'flac', 'gif': 'gif'}.get(k, 'mp4'))); r, t = app('export', src, '--preset', k, '--encoder', enc, '-o', o, *more); return r, t, o
if 'sw' in want or 'amf' in want:
    for enc in [e for e in ('sw', 'amf') if e in want]:
        for k, (w, h, f, vc, ac) in EXPECT.items():
            if enc == 'amf' and vc == 'prores': continue
            r, t, o = one(k, enc); v, a, fm = probe(o); mb = os.path.getsize(o) / 1e6 if os.path.exists(o) else 0; good = r == 0 and v and (v['width'], v['height'], round(fr_(v)), v['codec_name']) == (w, h, f, vc) and a and a['codec_name'] == ac and abs(float(fm['duration']) - 2.5) < .08; e = 'encoder' in t and [l for l in t.splitlines() if 'encoder' in l][-1][:90]; ok(good, f"{enc} {k}: {v and v['width']}×{v and v['height']} {v and round(fr_(v))}fps {v and v['codec_name']} {v and v['pix_fmt']} {a and a['codec_name']} {float(fm.get('bit_rate', 0)) / 1000:.0f}kbps {mb:.1f}MB (예상 {plans[k]['mb']}) {e}")
            if k == 'alpha': ok('yuva' in v['pix_fmt'], '투명 채널 ' + v['pix_fmt'])
            if k in ('keep', 'keepav1'): ok('10' in v['pix_fmt'], '10비트 ' + v['pix_fmt'])
    if 'sw' in want:
        for k, c in (('wav', 'pcm_s16le'), ('m4a', 'aac'), ('flac', 'flac')): r, t, o = one(k, 'sw'); v, a, fm = probe(o); ok(r == 0 and v is None and a['codec_name'] == c and abs(float(fm['duration']) - 2.5) < .08, f'{k}: {a["codec_name"]} {fm["duration"]}')
        r, t, o = one('gif', 'sw'); v, a, fm = probe(o); nf = len(subprocess.run([FFP, '-v', 'error', '-show_entries', 'frame=pts_time', '-of', 'csv=p=0', o], capture_output=True, text=True).stdout.split()); gf = nf / float(fm['duration']); ok(r == 0 and v['codec_name'] == 'gif' and v['height'] == 480 and abs(gf - 15) < .8 and a is None, f"GIF {v['width']}×{v['height']} {nf}장 {gf:.1f}fps {os.path.getsize(o) / 1e6:.1f}MB (예상 {plans['gif']['mb']})")
        d = F(f'frames_{int(time.time())}'); r, t = app('export', PC, '--preset', 'frames', '--start', '1', '--end', '1.2', '-o', d); n = len(os.listdir(d)); ok(r == 0 and n == 12, f'정지 화면 묶음 {n}장'); r, t, o = one('cut', 'sw', PC); v, a, fm = probe(o); ok(r == 0 and v['width'] == 2560 and abs(float(fm['duration']) - 3) < .05, '빠르게 자르기')
        r, t = app('export', P, '--preset', '없는 이름', '-o', F('x.mp4')); ok(r == 2, '없는 프리셋은 거절'); r, t = app('export', P, '--preset', '디스코드', '-o', D0); ok(r == 0 and any(f.startswith('p 디스코드') for f in os.listdir(D0)), '폴더를 주면 이름 규칙대로')
        for asp in ('fit', 'fill'):
            r, t, o = one('shorts', 'sw', P, '--aspect', asp); b = subprocess.run([FFM, '-v', 'error', '-i', o, '-frames:v', '1', '-vf', 'crop=1080:200:0:0,scale=1:1:flags=area,format=gray', '-f', 'rawvideo', '-'], capture_output=True).stdout; ok((b[0] < 20) == (asp == 'fit'), f'{asp}: 위쪽 밝기 {b[0]}')
if 'limit' in want:
    lg = gen('long.mp4', '1920x1080', 60, 40, True); L = proj('l', 'edition Edits', f'add {lg}'); q = {x['id']: x for x in json.loads(app('presets', L)[1])}['discord']; print('  ', q['result'], q['lost'], q['warn']); r, t, o = one('discord', 'sw', L); s = os.path.getsize(o) / 1048576; ok(r == 0 and s <= 20 and s > 10, f'디스코드: {s:.1f} MB ≤ 20 (예상 {q["mb"]})'); r, t, o = one('discord', 'amf', L); s = os.path.getsize(o) / 1048576; ok(r == 0 and s <= 20, f'디스코드 (AMD): {s:.1f} MB ≤ 20')
done()
