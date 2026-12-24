"""말소리 자동 자막: 합성 음성으로 글과 시각을 확인. 앞서 tests/out/ko1.wav · en1.wav 와 data/models 의 모델이 있어야 한다"""
import subprocess, sys, os, re, difflib, time
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); APP = os.environ.get('APP', os.path.join(ROOT, 'bin', 'Release', 'CutSmith.exe')); O = lambda n: os.path.join(ROOT, 'tests', 'out', n); FAIL = []; open(os.path.join(os.path.dirname(APP), 'portable.txt'), 'a').close()
def ok(c, m): print(('ok   ' if c else 'FAIL ') + m, flush=True); c or FAIL.append(m)
def run(src, m, style, *x):
    o = O(f'sp_{os.path.basename(src)}_{m}_{style}.srt'); os.path.exists(o) and os.remove(o); t = time.time(); r = subprocess.run([APP, 'captions', src, '-o', o, '--model', m, '--style', style, *x], capture_output=True, encoding='utf-8', errors='replace'); assert os.path.exists(o), r.stdout + r.stderr; c = []
    for b in open(o, encoding='utf-8-sig').read().strip().split('\n\n'): l = b.strip().split('\n'); f = [sum(float(v.replace(',', '.')) * 60 ** (2 - i) for i, v in enumerate(q.split(':'))) for q in l[1].split(' --> ')]; c.append((f[0], f[1], ' '.join(l[2:])))
    return c, time.time() - t
KO = '안녕하세요 오늘은 새로 산 카메라로 바다를 찍어 보겠습니다 날씨가 아주 맑아서 파도 소리도 잘 들립니다 다음 영상에서 다시 만나요'; EN = 'welcome back to the channel today we are going to edit a short travel video and add captions automatically'
key = lambda s: re.sub(r'[^\w]', '', s).lower()
def check(c, want, need, name): r = difflib.SequenceMatcher(None, key(' '.join(x[2] for x in c)), key(want)).ratio(); ok(r >= need, f'{name}: 글 {r * 100:.0f}% 일치, 자막 {len(c)}개'); ok(all(a < b for a, b, _ in c) and all(c[i][1] <= c[i + 1][0] + .001 for i in range(len(c) - 1)), f'{name}: 겹치지 않고 순서대로')
def starts(c, name):
    for w, t in (('안녕', .09), ('오늘은', 1.84), ('날씨가', 8.03), ('다음', 15.12)): h = [x for x in c if x[2].startswith(w)]; ok(h and abs(h[0][0] - t) < .25, f"{name}: '{w}' {h[0][0] if h else '없음'}초 (말은 {t}초)")
a = sys.argv[1:] or ['ko', 'en', 'cpu']
if 'ko' in a:
    for m in ('base', 'small', 'turbo'): c, t = run(O('ko1.wav'), m, 'normal'); check(c, KO, .9 if m != 'turbo' else .97, f'한국어 {m} {t:.1f}초'); starts(c, m)
    c, _ = run(O('ko1.wav'), 'turbo', 'word'); ok(len(c) in (18, 19), f'낱말마다 {len(c)}개'); c, _ = run(O('ko1.wav'), 'turbo', 'short'); ok(max(len(x[2]) for x in c) <= 12, f"짧게: {[x[2] for x in c]}")
if 'en' in a: c, t = run(O('en1.wav'), 'turbo', 'normal'); check(c, EN, .97, f'영어 {t:.1f}초'); print([x[2] for x in c])
if 'cpu' in a: c, t = run(O('ko1.wav'), 'base', 'normal', '--cpu', '--lang', 'ko'); check(c, KO, .9, f'CPU 로 {t:.1f}초'); starts(c, 'CPU')
if 'long' in a:   # 9분: 같은 말 30번 + 배경 음악. 어긋남이 쌓이지 않는가 (small 은 가끔 마침표를 빼서 두 문장이 한 자막에 붙는다)
    L = 17.7924
    for m in ('base', 'small', 'turbo'):
        c, t = run(O('long.wav'), m, 'normal')
        for w, t0 in (('안녕', .09), ('오늘은', 1.84), ('날씨가', 8.03), ('다음', 15.12)): h = [x[0] for x in c if x[2].startswith(w)]; d = [min(abs(v - k * L - t0) for k in range(30)) for v in h]; ok((26 if m == 'small' else 29) <= len(h) <= 30 and max(d) < .3, f"긴 소리 {m} {t:.0f}초: '{w}' 30번 가운데 {len(h)}번, 가장 큰 어긋남 {max(d):.2f}초")
print('실패 %d개' % len(FAIL)); sys.exit(len(FAIL) > 0)
