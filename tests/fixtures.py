"""시험이 읽는 작은 파일들을 tests/out 에 다시 만든다 (tests/out 을 비운 뒤 한 번)"""
import os, subprocess, sys
O = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'out'); D = os.path.join(O, 'demo'); os.makedirs(D, exist_ok=True); os.makedirs(os.path.join(O, 'parts2'), exist_ok=True)
S = '1\n00:00:01,000 --> 00:00:02,500\n첫 번째 자막입니다\n\n2\n00:00:03,000 --> 00:00:04,500\n{\\an8}위쪽에 나오는 자막\n\n3\n00:00:03,500 --> 00:00:04,500\n<b>아래쪽</b> 자막\n'
open(os.path.join(O, 't.srt'), 'w', encoding='utf-8').write(S); open(os.path.join(O, 't949.srt'), 'w', encoding='cp949').write(S)
open(os.path.join(O, 'inv.cube'), 'w').write('LUT_3D_SIZE 2\n' + ''.join(f'{1 - r} {1 - g} {1 - b}\n' for b in (0, 1) for g in (0, 1) for r in (0, 1)))
subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'lavfi', '-i', 'sine=f=262:r=48000:d=20', '-f', 'lavfi', '-i', 'sine=f=330:r=48000:d=20', '-filter_complex', 'amix=2,volume=0.7', os.path.join(D, '잔잔한 음악.wav')], check=True)
ps = [subprocess.Popen([sys.executable, os.path.join(os.path.dirname(O), 'demo_media.py'), 'ffmpeg', D, n]) for n, f in (('mountain', '노을 산'), ('sea', '밤바다'), ('city', '도시의 밤')) if not os.path.exists(os.path.join(D, f + '.mp4'))]; [p.wait() for p in ps]
T = os.path.join(O, 'still', 'talk.wav')   # t_words.py 가 만드는 합성 음성
if os.path.exists(T): subprocess.run(['ffmpeg', '-v', 'error', '-y', '-i', T, os.path.join(O, 'ko1.wav')], check=True)
os.makedirs(os.path.join(O, 'match'), exist_ok=True)   # 화면 시험(--match · --hunt)이 여는 다른 규격의 영상
for n, z, r in (('small', '160x90', 60), ('tall', '180x320', 60), ('s24', '320x180', 24), ('s25', '320x180', 25), ('s60', '320x180', 60)):
    f = os.path.join(O, 'match', n + '.mp4'); os.path.exists(f) or subprocess.run(['ffmpeg', '-v', 'error', '-y', '-f', 'lavfi', '-i', f'testsrc2=s={z}:r={r}:d=6'] + ([] if n in ('small', 'tall') else ['-f', 'lavfi', '-i', 'sine=f=440:r=48000:d=6']) + ['-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-c:a', 'aac', f], check=True)
