"""AI 모델을 CutSmith 가 읽는 꼴(ncnn param + 16비트 실수 가중치)로 바꾼다. 값은 그대로다 (실수 자릿수만 32 → 16비트).
   python make_models.py <받은 파일 폴더> <나올 폴더>     (torch · onnx · numpy 필요, 만들 때만)
받은 파일: realesr-general-x4v3.pth · realesr-general-wdn-x4v3.pth · realesr-animevideov3.pth  (github.com/xinntao/Real-ESRGAN v0.2.5.0, BSD-3-Clause)
          ArtCNN_R8F64.onnx  (github.com/Artoriuz/ArtCNN v1.6.2, MIT) · flownet.param · flownet.bin  (github.com/nihui/rife-ncnn-vulkan models/rife-v4.6, MIT)"""
import glob, os, sys, struct, numpy as np
src, out = sys.argv[1:3]; out_ = out; os.makedirs(out, exist_ok=True); F = lambda n: glob.glob(src + '/**/' + n, recursive=True)[0]
def conv(w, b): h = w.astype('<f2').tobytes(); return struct.pack('<I', 0x01306B47) + h + b'\0' * (-len(h) % 4) + b.astype('<f4').tobytes()
def save(name, lines, data):
    blobs = set(); [blobs.update(l.split()[4:4 + int(l.split()[2]) + int(l.split()[3])]) for l in lines]
    open(f'{out}/{name}.param', 'w', newline='\n').write('7767517\n%d %d\n' % (len(lines), len(blobs)) + '\n'.join(lines) + '\n') if lines else None
def srvgg(file, name, param=True):
    import torch
    w = torch.load(F(file), map_location='cpu', weights_only=True); w = {k: v.numpy() for k, v in (w.get('params_ema') or w['params']).items()}; n = max(int(k.split('.')[1]) for k in w); L = ['Input in0 0 1 in0', 'Split s0 1 2 in0 a b']; d = b''; p = 'a'
    for i in range(n + 1):
        v = w[f'body.{i}.weight']
        if v.ndim == 4: d += conv(v, w[f'body.{i}.bias']); L.append(f'Convolution {"last" if i == n else "c%d" % i} 1 1 {p} t{i} 0={v.shape[0]} 1=3 4=1 5=1 6={v.size}')
        else: d += v.astype('<f4').tobytes(); L.append(f'PReLU r{i} 1 1 {p} t{i} 0={v.size}')
        p = f't{i}'
    L += [f'PixelShuffle ps 1 1 {p} u 0=4', 'Interp near 1 1 b n 0=1 1=4.0 2=4.0', 'BinaryOp sum 2 1 u n out0 0=0']; save(name, L if param else [], d); open(f'{out}/{name}.bin', 'wb').write(d)
def artcnn(file, name):
    import onnx
    from onnx import numpy_helper as H
    g = onnx.load(F(file)).graph; I = {i.name: H.to_array(i) for i in g.initializer}; uses = {}; [uses.__setitem__(x, uses.get(x, 0) + 1) for n in g.node for x in n.input]; swish = {}; [swish.__setitem__(n.output[0], n.input[0]) for n in g.node if n.op_type == 'Sigmoid']
    al = {}; left = {}; L = ['Input in0 0 1 in0']; d = b''; al['input'] = 'in0'; nodes = list(g.node); real = {}
    def cnt(o):   # 이 값이 쓰이는 횟수 (Sigmoid × 자기 자신은 Swish 하나로)
        return sum(1 for n in nodes if o in n.input and not (n.op_type == 'Mul' and any(swish.get(x) == o for x in n.input)))
    def emit(o, blob):
        c = cnt(o); al[o] = blob
        if c > 1: L.append(f'Split sp_{blob} 1 {c} {blob} ' + ' '.join(f'{blob}_{i}' for i in range(c))); left[o] = [f'{blob}_{i}' for i in range(c)]
    def use(o): return left[o].pop(0) if o in left else al[o]
    for k, n in enumerate(nodes):
        o = n.output[0]; b = f'v{k}'
        if n.op_type == 'Conv': w, c = I[n.input[1]], I[n.input[2]]; d += conv(w, c); L.append(f'Convolution c{k} 1 1 {use(n.input[0])} {b} 0={w.shape[0]} 1=3 4=1 5=1 6={w.size}'); emit(o, b)
        elif n.op_type == 'Sigmoid': L.append(f'Swish w{k} 1 1 {use(n.input[0])} {b}'); al[o] = b
        elif n.op_type == 'Mul': s = next(x for x in n.input if x in swish); emit(o, al[s])
        elif n.op_type == 'Add': L.append(f'BinaryOp a{k} 2 1 {use(n.input[0])} {use(n.input[1])} {b} 0=0'); emit(o, b)
        elif n.op_type == 'DepthToSpace': L.append(f'PixelShuffle ps 1 1 {use(n.input[0])} out0 0=2'); break
        else: raise SystemExit(n.op_type)
    save(name, L, d); open(f'{out}/{name}.bin', 'wb').write(d)
def rife(name):
    L = open(F('flownet.param')).read().split('\n')[2:]; L = [x for x in L if x.strip()]; cut = next(i for i, x in enumerate(L) if x.split()[1] == 'add_74') + 1; L = L[:cut]; t = [x.split() for x in L]
    for i, x in enumerate(t):   # 마지막 옮겨 붙이기는 원본 크기에서 직접 하므로, 움직임과 가림만 내놓는다
        if x[1] == 'splitncnn_45': t[i] = None
        elif x[1] == 'add_73': x[6] = 'flow'
        elif x[1] == 'add_74': x[6] = 'mask'
    t = [x for x in t if x]; made = {b for x in t for b in x[4 + int(x[2]):4 + int(x[2]) + int(x[3])]}; used = {b for x in t for b in x[4:4 + int(x[2])]}
    for x in t:             # 아무도 쓰지 않는 갈래를 Split 에서 뺀다
        if x[0] == 'Split': keep = [b for b in x[5:] if b in used]; x[3] = str(len(keep)); x[5:] = keep
    save(name, [' '.join(x) for x in t], b''); open(f'{out}/{name}.bin', 'wb').write(open(F('flownet.bin'), 'rb').read())
srvgg('realesr-general-x4v3.pth', 'natural'); srvgg('realesr-general-wdn-x4v3.pth', 'natural-keep', False); srvgg('realesr-animevideov3.pth', 'anime'); artcnn('ArtCNN_R8F64.onnx', 'faithful'); rife('between')
for f in sorted(os.listdir(out)): print(os.path.getsize(f'{out}/{f}'), f)
def header(file, dst):   # 그래픽 카드용 작은 신경망(ArtCNN C4F16)은 엔진 안에 넣는다: 층마다 [나가는 4묶음][9칸][들어오는 4묶음] 행렬, 끝에 치우침
    import onnx
    from onnx import numpy_helper as H
    g = onnx.load(F(file)).graph; I = {i.name: H.to_array(i) for i in g.initializer}; v = []
    for n in g.node:
        if n.op_type != 'Conv': continue
        w, b = I[n.input[1]], I[n.input[2]]; no, ni = w.shape[:2]; W = np.zeros((no, 9, max(4, ni)), 'f4'); W[:, :, :ni] = w.reshape(no, ni, 9).transpose(0, 2, 1)
        for o in range(0, no, 4):
            for k in range(9):
                for i in range(0, W.shape[2], 4): v.append(W[o:o + 4, k, i:i + 4].reshape(-1))
        v.append(b.reshape(-1))
    h = np.concatenate(v).astype('<f2').view('<u2'); s = '// ArtCNN C4F16 (github.com/Artoriuz/ArtCNN v1.6.2, MIT, Copyright (c) Joao Chrisostomo) 의 가중치, 16비트 실수. tools/make_models.py 가 만든 파일\n#pragma once\n#include <cstdint>\nstatic const uint16_t FASTNET[] = {\n' + ''.join(','.join('0x%x' % x for x in h[i:i + 64]) + ',\n' for i in range(0, len(h), 64)) + '};\n'
    open(dst, 'w', newline='\n', encoding='utf-8').write(s); print(len(h), dst)
if len(sys.argv) > 3: header('ArtCNN_C4F16.onnx', sys.argv[3])
