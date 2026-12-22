"""소리 효과마다 늦어지는 시간을 잰다 (짧은 소리의 무게중심 비교)"""
import subprocess, numpy as np, sys, concurrent.futures as cf
import os; F = os.path.abspath('ffmpeg/bin/ffmpeg.exe'); sr = 48000; rng = np.random.default_rng(1); x = np.zeros(sr * 3); on = [.7, 1.4, 2.1]
for t in on: i = int(t * sr); n = 2400; x[i:i + n] = rng.normal(0, .25, n) * np.hanning(n) ** .3
s = np.stack([x, x], 1).astype('<f4').tobytes()
def run(l):
    _, k, c = l.rstrip('\r\n').split('\t'); r = subprocess.run([F, '-v', 'error', '-f', 'f32le', '-ar', '48000', '-ac', '2', '-i', '-', '-af', (c or 'anull') + ',aformat=sample_fmts=flt:sample_rates=48000:channel_layouts=stereo', '-f', 'f32le', '-'], input=s, capture_output=True); y = np.frombuffer(r.stdout, '<f4').reshape(-1, 2).mean(1)
    if len(y) < sr: return k, None, r.stderr[:200]
    d = []
    for t in on:
        i = int(t * sr) - 2000; w = np.abs(y[i:i + 9000]); w = np.convolve(w, np.ones(48) / 48, 'same'); d.append(int(np.argmax(w > w.max() * .25)) - 2000)
    return k, int(np.median(d)), len(y) - len(x)
with cf.ThreadPoolExecutor(6) as p:
    for k, d, e in p.map(run, open('tests/out/afx.tsv', encoding='utf-8')):
        if d is None or abs(d) > 60: print(k, d, e)
