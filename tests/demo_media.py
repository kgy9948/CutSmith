"""소개 화면에 쓸 영상 3개를 직접 그려 만든다 (저작권 걱정 없는 그림): 노을 산 · 밤바다 · 도시"""
import numpy as np, subprocess, sys, os
W, H, N = 1280, 720, 300; ff = sys.argv[1]; out = sys.argv[2]; rng = np.random.default_rng(5); X = np.arange(W); Y = np.linspace(0, 1, H)[:, None]
def lerp(a, b, t): return np.array(a, float) + (np.array(b, float) - np.array(a, float)) * t
def sky(stops): v = np.zeros((H, 3)); y = np.linspace(0, 1, H); p = [s[0] for s in stops]; [v.__setitem__((slice(None), c), np.interp(y, p, [s[1][c] for s in stops])) for c in range(3)]; return np.repeat(v[:, None, :], W, 1)
def ridge(seed, amp, base, rough=6): r = np.random.default_rng(seed); x = np.arange(W * 3); h = sum(amp / (k ** 1.15) * np.sin(x * k * 2 * np.pi / (W * 1.7) + r.uniform(0, 6.3)) for k in range(1, rough * 5)); return base - h * .5
def glow(img, cx, cy, r, col, a): yy, xx = np.mgrid[0:H, 0:W]; d = ((xx - cx) ** 2 + (yy - cy) ** 2) / (r * r); img += (np.exp(-d) * a)[..., None] * np.array(col)
def fill(img, top, col): m = np.arange(H)[:, None] >= top[None, :]; img[m] = col
def write(name, fn, tone):
    p = subprocess.Popen([ff, '-v', 'error', '-y', '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-s', f'{W}x{H}', '-r', '30', '-i', '-', '-f', 'lavfi', '-i', tone, '-t', '10', '-c:v', 'libx264', '-crf', '17', '-g', '60', '-pix_fmt', 'yuv420p', '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709', '-vf', 'scale=out_color_matrix=bt709', '-c:a', 'aac', '-b:a', '160k', f'{out}/{name}.mp4'], stdin=subprocess.PIPE)
    for i in range(N): p.stdin.write(np.clip(fn(i / N), 0, 255).astype(np.uint8).tobytes())
    p.stdin.close(); p.wait()
base1 = sky([(0, (38, 32, 84)), (.35, (150, 62, 110)), (.62, (255, 140, 86)), (.8, (255, 206, 130)), (1, (255, 220, 160))]); rs = [(ridge(3, 120, 430), (132, 66, 104), 40), (ridge(8, 150, 500), (84, 42, 84), 90), (ridge(12, 120, 590), (44, 24, 58), 170), (ridge(21, 60, 670), (20, 12, 32), 300)]
def mountain(t):
    im = base1.copy(); glow(im, 860 - 60 * t, 330 + 60 * t, 190, (120, 70, 10), .9); glow(im, 860 - 60 * t, 330 + 60 * t, 46, (255, 230, 170), 1.2)
    for r, c, s in rs: fill(im, r[int(t * s * 4):][:W], c)
    return im
base2 = sky([(0, (6, 14, 40)), (.5, (20, 52, 96)), (.56, (46, 96, 140)), (.561, (12, 40, 78)), (1, (4, 14, 34))]); st = rng.uniform(0, 1, (160, 3))
def sea(t):
    im = base2.copy(); 
    for x, y, b in st: im[int(y * H * .5), int(x * W)] += 200 * b * (.6 + .4 * np.sin(t * 40 + b * 90))
    glow(im, 420, 190, 130, (60, 80, 100), .8); glow(im, 420, 190, 40, (255, 250, 225), 1.3); y0 = int(H * .561); yy = np.arange(y0, H)[:, None]; d = (yy - y0) / (H - y0)
    w = np.sin(X[None, :] * .02 / (.15 + d) + t * 38 + yy * .5) * np.sin(X[None, :] * .007 / (.1 + d) - t * 22 + yy * .23); g = np.exp(-((X[None, :] - 420) / (60 + 260 * d)) ** 2); im[y0:] += (np.clip(w, 0, 1) * (28 + 190 * g) * (.4 + d))[..., None] * np.array((.9, 1, 1.05)); return im
base3 = sky([(0, (16, 12, 38)), (.6, (70, 34, 92)), (1, (190, 70, 110))]); b = []; x = -40
while x < W * 1.5: w = int(rng.uniform(46, 110)); b.append((x, w, int(rng.uniform(230, 520)), rng.integers(0, 1 << 30))); x += w + int(rng.uniform(0, 14))
def city(t):
    im = base3.copy(); glow(im, 640, 640, 420, (110, 50, 60), .8)
    for x, w, top, sd in b:
        q = int(x - t * 260); a, z = max(0, q), min(W, q + w)
        if z <= a: continue
        im[top:, a:z] = (22, 18, 44); r = np.random.default_rng(sd)
        for yy in range(top + 14, H - 30, 22):
            for xx in range(q + 8, q + w - 12, 16):
                k = r.random(); on = k < .46 + .08 * np.sin(t * 12 + k * 60)
                if on and xx >= 0 and xx + 8 < W: im[yy:yy + 11, xx:xx + 8] = (255, 206, 120) if k < .3 else (150, 210, 255)
    return im
{'mountain': lambda: write('노을 산', mountain, 'sine=f=196:r=48000,volume=0.25,tremolo=f=0.5:d=0.7'), 'sea': lambda: write('밤바다', sea, 'anoisesrc=c=brown:a=0.4:r=48000,tremolo=f=0.2:d=0.9'), 'city': lambda: write('도시의 밤', city, 'sine=f=110:r=48000,volume=0.3,tremolo=f=2:d=0.9')}[sys.argv[3]]()
