"""화질 · 프레임 올리기와 가변 프레임: 프레임 시각 · 소리 맞춤 · 되읽기 · 까다로운 원본 · 못 쓰는 컴퓨터 · 도중 실패.   python tests/t_enh.py [sync modes odd fail]"""
import sys; from eng import *
import json, shutil, subprocess, numpy as np
D0 = O('enh_cli'); os.makedirs(D0, exist_ok=True); F = lambda n: os.path.join(D0, n).replace('\\', '/'); APP = os.environ.get('APP', os.path.join(ROOT, 'bin', 'Release', 'CutSmith.exe')); ENC = os.environ.get('ENC', 'sw')
def ff(*a): r = subprocess.run([FFM, '-v', 'error', '-y', *a], capture_output=True); assert r.returncode == 0, r.stderr.decode('utf-8', 'replace')[-400:]
def cli(*a, app=APP, env=None): r = subprocess.run([app, *a], capture_output=True, env=dict(os.environ, **(env or {}))); return r.returncode, (r.stdout + r.stderr).decode('utf-8', 'replace')
def conv(src, out, *a, app=APP, env=None, good=True):
    o = F(out); os.path.exists(o) and os.remove(o); r, t = cli('convert', src, '-o', o, '--encoder', ENC, *a, app=app, env=env)
    if good: ok(r == 0 and os.path.exists(o), f'{out}: 만들어짐' + ('' if r == 0 else ' ' + t[-300:]))
    try: return o, json.loads(t[t.rindex('\n{') if '\n{' in t else t.index('{'):]), t, r
    except ValueError: return o, {}, t, r
def pts(f): return sorted(float(x) for x in subprocess.run([FFP, '-v', 'error', '-select_streams', 'v', '-show_entries', 'packet=pts_time', '-of', 'csv=p=0', f], capture_output=True, text=True).stdout.replace(',', '').split())
def info(f): s = json.loads(subprocess.run([FFP, '-v', 'error', '-show_streams', '-of', 'json', f], capture_output=True).stdout)['streams']; return next(x for x in s if x['codec_type'] == 'video'), next((x for x in s if x['codec_type'] == 'audio'), None)
def flashes(f): # 보이는 시각: 프레임마다 밝기와 그 프레임의 시각
    p = pts(f); y = np.frombuffer(subprocess.run([FFM, '-v', 'error', '-i', f, '-an', '-fps_mode', 'passthrough', '-vf', 'scale=2:2', '-pix_fmt', 'gray', '-f', 'rawvideo', '-'], capture_output=True).stdout, np.uint8).reshape(-1, 4).mean(1); assert len(y) == len(p), (len(y), len(p)); return [p[i] for i in range(len(y)) if y[i] > 150 and (i == 0 or y[i - 1] <= 150)]
def beeps(f): a = np.abs(np.frombuffer(subprocess.run([FFM, '-v', 'error', '-i', f, '-vn', '-ac', '1', '-ar', '8000', '-f', 's16le', '-'], capture_output=True).stdout, np.int16).astype(float)); e = a > 5000; i = np.flatnonzero(e); return [i[k] / 8000 for k in range(len(i)) if k == 0 or i[k] - i[k - 1] > 2000]
def long_():
    f = F('long.mp4')   # 10분: 처음 · 가운데 · 끝에서 번쩍임과 삐 소리가 같은 순간. 대부분 멈춘 화면이고 4분대에 움직임
    if not os.path.exists(f): w = 'between(t,1,1.2)+between(t,300,300.2)+between(t,597,597.2)'; ff('-f', 'lavfi', '-i', f"color=c=0x303030:s=320x180:r=30:d=600,drawbox=x='mod(t*60,280)*between(t,240,260)':y=60:w=40:h=40:c=gray:t=fill,drawbox=x=0:y=0:w=320:h=180:c=white:t=fill:enable='{w}'", '-f', 'lavfi', '-i', f"aevalsrc='.8*sin(2*PI*1000*t)*({w})':s=48000:d=600", '-c:v', 'libx264', '-preset', 'veryfast', '-crf', '20', '-pix_fmt', 'yuv420p', '-c:a', 'aac', '-shortest', f)
    return f
def sync():
    s = long_()
    for n, a in [('drop.mp4', ['--vfr', 'same']), ('drop.mkv', ['--vfr', 'same']), ('motion.mov', ['--vfr', 'motion', '--min-fps', '5']), ('parts.mp4', ['--vfr', 'parts:0:00-3:00=10,3:00-6:00=23.976,9:00-10:00=60'])]:
        o, i, t, r = conv(s, n, *a)
        if r: continue
        p = pts(o); d = np.diff(p); fl, be = flashes(o), beeps(o); v, au = info(o); dur = float(v.get('duration', 0) or 0); ok(all(d > 0) and len(p) == i['written'], f'{n}: 시각이 늘 앞으로 · 장 수 {len(p)}'); ok(len(fl) == 3 and len(be) == 3 and max(abs(x - y) for x, y in zip(fl, be)) <= (.043 if 'parts' in n else .034) and max(abs(x - y) for x, y in zip(fl, (1, 300, 597))) <= .043, f'{n}: 번쩍임과 삐 소리 ' + ' '.join(f'{x - y:+.3f}' for x, y in zip(fl, be)))
        if dur: ok(abs(dur - 600) < .05, f'{n}: 길이 {dur:.3f}')
        if 'drop' in n: ok(len(p) < 2500 and os.path.getsize(o) <= os.path.getsize(s) * 1.6, f'{n}: 18000장 중 {len(p)}장')
        # CutSmith 로 되읽어 일정하게 되돌린다
        b, i2, _, _ = conv(o, 'back_' + n.split('.')[0] + n[-3:] + '.mp4', '--fps', '30'); q = pts(b); fb = flashes(b); ok(len(q) in range(17998, 18003) and len(set(np.round(np.diff(q), 4))) <= 2 and len(fb) == 3 and max(abs(x - y) for x, y in zip(fb, (1, 300, 597))) <= .067, f'{n}: 되읽어 일정하게 {len(q)}장, 번쩍임 ' + ' '.join(f'{x:.3f}' for x in fb))
def modes():
    s = F('mix.mp4'); ff('-f', 'lavfi', '-i', "testsrc2=s=640x360:r=30:d=6,select='1'", '-f', 'lavfi', '-i', 'sine=440:d=6', '-c:v', 'libx264', '-crf', '18', '-pix_fmt', 'yuv420p', '-c:a', 'aac', s)
    # 원본이 들쭉날쭉한 영상: 시각을 하나하나 지킨다
    v = F('uneven.mp4'); ff('-i', s, '-vf', "select='not(between(mod(n,10),3,5))*not(eq(mod(n,7),2))'", '-fps_mode', 'passthrough', '-c:v', 'libx264', '-crf', '18', '-c:a', 'copy', v); a = pts(v); o, i, _, _ = conv(v, 'keep.mp4', '--vfr', 'source', '--size', '320x180'); b = pts(o); ok(len(a) == len(b) and max(abs(x - y) for x, y in zip(a, b)) < .0006, f'원본 간격 그대로: {len(a)}장, 가장 큰 차이 {max(abs(x - y) for x, y in zip(a, b)) * 1000:.2f}ms'); o, _, t, r = conv(s, 'none.mp4', '--vfr', 'source', good=False); ok(r == 0 and not os.path.exists(o), '고른 원본은 바꿀 것이 없다고 말함')
    o, i, _, _ = conv(s, 'parts2.mp4', '--vfr', 'parts:0:01-0:02=5,0:03-0:04=60'); p = np.array(pts(o)); n = [int(((p >= x - 1e-4) & (p < x + 1 - 1e-4)).sum()) for x in range(6)]; ok(n == [30, 5, 30, 60, 30, 30], f'구간마다: {n}')
    o, i, _, _ = conv(s, 'p4.mp4', '--vfr', 'parts:0:01-0:02=60', '--rate', 'gpu', '--fps', '30'); ok(i.get('written') == 210, f"구간마다 + 사이 장면 {i.get('written')}")
    r, t = cli('convert', s, '--vfr', 'parts:0:02-0:01=60', '-o', F('x.mp4')); ok(r == 2, '잘못 적은 구간은 거절'); r, t = cli('convert', s, '--vfr', 'parts:0:00-0:03=60,0:02-0:04=10', '-o', F('x.mp4')); ok(r == 2, '겹친 구간은 거절')
    o, i, _, _ = conv(s, 'cpu.mp4', '--vfr', 'motion', '--rate', 'motion', '--fps', '60'); ok(i.get('written', 0) > 100, f"CPU 보간 + 움직임에 맞춰 {i.get('written')}")
    # 내보내기: 클립마다 정한 속도 · 똑같은 화면 빼기
    pj = F('p.enow'); sc = F('s.txt'); open(sc, 'w', encoding='utf-8').write(f'add {s}\nsave {pj}\n'); cli('run', sc)
    if os.path.exists(pj):
        j = open(pj, encoding='utf-8').read(); q = json.loads(j); c = [c for c in json.dumps(q)]; 
        def walk(x):
            if isinstance(x, dict):
                if 'clips' in x and x['clips'] and 'dur' in x['clips'][0]: x['clips'][0]['vr'] = 10
                [walk(y) for y in x.values()]
            elif isinstance(x, list): [walk(y) for y in x]
        walk(q); open(pj, 'w', encoding='utf-8').write(json.dumps(q)); e = F('clips.mp4'); os.path.exists(e) and os.remove(e); r, t = cli('export', pj, '-o', e, '--vfr', 'clips', '--encoder', 'sw'); ok(r == 0 and len(pts(e)) == 60, f'내보내기: 클립마다 10 fps → {len(pts(e)) if r == 0 else t[-200:]}장'); e2 = F('up.mp4'); os.path.exists(e2) and os.remove(e2); r, t = cli('export', pj, '-o', e2, '--preset', 'yt1080', '--up', 'gpu', '--encoder', 'sw', '--vfr', 'same'); ok(r == 0 and info(e2)[0]['height'] == 1080, '내보내기: 프로젝트보다 크게 ' + (str(info(e2)[0]['width']) if r == 0 else t[-200:]))
    else: ok(False, '프로젝트를 저장하지 못함')
def odd():
    b = ['-f', 'lavfi', '-i', 'testsrc2=s={}:r=24:d=1.5', '-f', 'lavfi', '-i', 'sine=440:d=1.5']; mk = lambda n, sz, *x: (ff(*[z.format(sz) for z in b], *x, F(n)), F(n))[1]; x264 = ['-c:v', 'libx264', '-crf', '18', '-c:a', 'aac']
    L = [('홀수 크기', mk('o1.mp4', '427x241', '-c:v', 'libx264', '-crf', '18', '-pix_fmt', 'yuv444p', '-c:a', 'aac'), (854, 482)), ('10비트', mk('o2.mp4', '426x240', '-c:v', 'libx265', '-crf', '18', '-pix_fmt', 'yuv420p10le', '-c:a', 'aac'), (852, 480)), ('HDR', mk('o3.mp4', '426x240', '-c:v', 'libx265', '-crf', '18', '-pix_fmt', 'yuv420p10le', '-color_trc', 'smpte2084', '-color_primaries', 'bt2020', '-colorspace', 'bt2020nc', '-x265-params', 'colorprim=bt2020:transfer=smpte2084:colormatrix=bt2020nc', '-c:a', 'aac'), (852, 480)), ('아주 작은 것', mk('o5.mp4', '64x36', *x264, '-pix_fmt', 'yuv420p'), (128, 72))]
    t = mk('o4a.mp4', '426x240', *x264, '-pix_fmt', 'yuv420p'); ff('-display_rotation', '90', '-i', t, '-c', 'copy', F('o4.mp4')); L.append(('돌려 찍은 휴대폰 영상', F('o4.mp4'), (480, 852)))
    for n, s, (w, h) in L:
        for m in ('gpu', 'ai'):
            o, i, t, r = conv(s, f'odd_{os.path.basename(s)[:2]}_{m}.mp4', '--size', f'{w}x{h}', '--fps', '48', '--up', m, '--rate', m)
            if r == 0: v, a = info(o); ok((v['width'], v['height']) == (w, h) and len(pts(o)) == 72 and a and not v.get('side_data_list') and i['made'] > 0, f"{n} · {m}: {v['width']}×{v['height']} {v['pix_fmt']} {len(pts(o))}장"); ok(n != 'HDR' or 'SDR' in t, 'HDR 은 SDR 로 바뀐다고 말함') if n == 'HDR' else None; ok(n != '10비트' or '10' in v['pix_fmt'], '10비트는 10비트로') if n == '10비트' else None
    # 그림보다 소리가 긴 영상, 투명한 영상
    s = F('tail.mp4'); ff('-f', 'lavfi', '-i', 'testsrc2=s=320x180:r=30:d=1', '-f', 'lavfi', '-i', 'sine=440:d=3', '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-c:a', 'aac', s); o, i, _, r = conv(s, 'tail_ai.mp4', '--size', '640x360', '--up', 'ai', '--vfr', 'same'); v, a = info(o); ok(abs(float(a['duration']) - 3) < .05 and float(v['duration']) >= 1, f"소리만 남은 뒷부분도 그대로 {a['duration']}")
    s = F('alpha.mov'); ff('-f', 'lavfi', '-i', 'testsrc2=s=320x180:r=30:d=1,format=yuva444p10le,colorchannelmixer=aa=.5', '-c:v', 'prores_ks', '-profile:v', '4', s); o, i, t, r = conv(s, 'alpha_ai.mov', '--size', '640x360', '--up', 'ai'); ok(r == 0 and 'yuva' in info(o)[0]['pix_fmt'] and '투명' in t, '투명한 영상은 지키고, AI 를 쓰지 않는다고 말함')
def fail():
    s = F('small.mp4'); ff('-f', 'lavfi', '-i', 'testsrc2=s=480x270:r=30:d=2', '-c:v', 'libx264', '-crf', '20', '-pix_fmt', 'yuv420p', s); A = ['--size', '960x540', '--up', 'ai']; h0 = open(s, 'rb').read()
    def left(): return [x for x in os.listdir(D0) if 'enpart' in x and x[:2] in ('f_', 'st')]
    for n, env, good, word in [('타일을 줄여 가며 끝냄', 'oom', True, ''), ('그래픽 메모리가 끝내 모자람', 'oomall', False, '그래픽 메모리'), ('도중에 장치가 한 번 사라짐', 'lost', True, ''), ('장치가 거듭 사라짐', 'lostall', False, '응답하지')]:
        o, i, t, r = conv(s, f'f_{env}.mp4', *A, env={'CS_AI_FAIL': env}, good=False); ok((r == 0) == good and (os.path.exists(o) == good) and word in t and not left(), f'{n}: ' + (f"{i.get('frames')}장" if good else t.strip().splitlines()[-1][:60]))
    o, i, t, r = conv(s, 'f_vk.mp4', *A, env={'VK_LOADER_DRIVERS_DISABLE': '*'}, good=False); ok(r == 1 and 'Vulkan' in t and not os.path.exists(o), 'Vulkan 이 없으면 까닭을 말함'); o, i, t, r = conv(s, 'f_vk2.mp4', '--size', '960x540', '--up', 'gpu', '--fps', '60', '--rate', 'gpu', env={'VK_LOADER_DRIVERS_DISABLE': '*'}); ok(r == 0, 'Vulkan 이 없어도 그래픽카드 길은 됨')
    d = F('noai'); shutil.rmtree(d, True); shutil.copytree(os.path.dirname(APP), d, ignore=shutil.ignore_patterns('data', 'ai', 'CutSmith.AI.dll')); x = os.path.join(d, 'CutSmith.exe'); o, i, t, r = conv(s, 'f_no.mp4', *A, app=x, good=False); ok(r == 1 and '다시 설치' in t, 'AI 파일이 없으면 무엇이 없는지 말함'); o, i, t, r = conv(s, 'f_no2.mp4', '--size', '960x540', app=x); ok(r == 0, 'AI 파일이 없어도 나머지는 됨'); shutil.rmtree(d, True)
    # 멈춤: 조각 파일이 남지 않는다 (엔진을 바로 불러)
    E = os.path.join(os.path.dirname(APP), 'engine'); import ctypes as C; os.add_dll_directory(E); L = C.WinDLL(os.path.join(E, 'CutSmith.Engine.dll')); CB = C.WINFUNCTYPE(C.c_int, C.c_double, C.c_char_p, C.c_void_p); L.en_init(None, b'{}'); T = 705600000; n = [0]
    def cb(f, i, u): n[0] += 1; return 1 if n[0] > 3 else 0
    o = F('stop.mp4'); j = dict(out=o, w=960, h=540, fn=60, fd=1, acodec='none', encoder='sw', conv=dict(w=480, h=270, fn=30, fd=1, up='ai', fi='ai', kind='natural'), timeline=dict(w=960, h=540, fn=30, fd=1, tracks=[dict(id=1, video=True, clips=[dict(id=1, type='video', src=s, start=0, dur=2 * T)])])); r = L.en_job(b'export', json.dumps(j).encode(), CB(cb), None); ok(r == 1 and not os.path.exists(o) and not left(), '도중에 멈추면 파일도 조각도 없음'); ok(open(s, 'rb').read() == h0, '원본은 그대로')
W = sys.argv[1:] or ['modes', 'odd', 'fail', 'sync']
for w in W: globals()[w]()
done()
