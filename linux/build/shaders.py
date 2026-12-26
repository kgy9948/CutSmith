#!/usr/bin/env python3
"""합성기 · 효과의 HLSL 을 GLSL 3.3 으로 옮겨 linux/engine/shaders.pack 에. 효과(effects/*.enfx)나 engine/comp.cpp 의 셰이더를 고치면 다시.
   python3 shaders.py <libcutsmith.so> <dxc> <spirv-cross> <effects 폴더> <나올 pack>    (dxc: DirectXShaderCompiler, 만드는 데만 쓰고 배포하지 않음)"""
import ctypes as C, glob, json, os, re, subprocess, sys, tempfile
so, dxc, sc, fx, out = sys.argv[1:]; d = tempfile.mkdtemp(); os.environ['CS_SHADER_DUMP'] = d; D = C.CDLL(so); D.en_open.restype = C.c_void_p; D.en_error.restype = C.c_char_p; D.en_init(None, b'{}')
h = D.en_open(json.dumps({'fxDir': fx}).encode()); assert h, D.en_error(); ids = sorted(os.path.basename(f)[:-5] for f in glob.glob(fx + '/*.enfx')); T = 705600000
buf = C.create_string_buffer(64 * 64 * 4)
for i in ids:
    tr = {'tin': {'id': i, 'dur': T}} if i.startswith('t-') else {'fx': [{'id': i, 'p': {}}]}
    tl = {'w': 64, 'h': 64, 'fn': 30, 'fd': 1, 'tracks': [{'id': 1, 'video': True, 'clips': [dict(id=1, type='color', color='#ff0000', start=0, dur=2 * T, **tr)]}]}
    D.en_shot(C.c_void_p(h), json.dumps(tl).encode(), C.c_int64(T // 2), 64, 64, buf)
fs = sorted(glob.glob(d + '/*.hlsl')); print(len(ids), '효과 ·', len(fs), '셰이더'); bad = 0; pack = b''; N = {'t0': 0, 't1': 1, 't2': 2, 'src': 0, 'src2': 1, 'lut': 2}; S = {'s0': 0, 'sp': 1, 'smp': 0, 'smpPoint': 1, 'smpMirror': 2, 'SPIRV_Cross_DummySampler': 1}
env = dict(os.environ, LD_LIBRARY_PATH=os.path.join(os.path.dirname(os.path.dirname(dxc)), 'lib'))
for f in fs:
    # 행렬은 쓰지 않으므로 줄 · 칸 차례는 상관없다. 옛 컴파일러(fxc)만 봐주는 문법은 여기서 고친다
    s = open(f, encoding='utf-8').read(); spv = f[:-5] + '.spv'; open(f, 'w', encoding='utf-8').write(s)
    r = subprocess.run([dxc, '-spirv', '-T', 'ps_6_0', '-E', 'main', '-HV', '2018', '-O3', '-fvk-use-dx-layout', '-Wno-everything', '-Fo', spv, f], capture_output=True, text=True, env=env)
    if r.returncode: bad += 1; print('!!', os.path.basename(f), r.stderr[:700]); continue
    r = subprocess.run([sc, spv, '--version', '330', '--no-es', '--no-420pack-extension', '--relax-nan-checks'], capture_output=True, text=True)
    if r.returncode: bad += 1; print('!!', os.path.basename(f), r.stderr[:500]); continue
    g = r.stdout
    def nm(m): a = next((k for k in sorted(N, key=len, reverse=True) if m.group(1).startswith(k) and m.group(1)[len(k):] in S), None); assert a, m.group(0); return f'S_{N[a]}_{S[m.group(1)[len(a):]]}'
    g = re.sub(r'SPIRV_Cross_Combined(\w+)', nm, g); g = re.sub(r'in vec2 in_var_TEXCOORD0', 'in vec2 uv_', g).replace('in_var_TEXCOORD0', 'uv_'); g = re.sub(r'layout\(std140\) uniform type_(\w+)', r'layout(std140) uniform B_\1', g)
    b = g.encode(); pack += f'{os.path.basename(f)[:-5]} {len(b)}\n'.encode() + b + b'\n'
open(out, 'wb').write(pack); print(len(pack), 'bytes ·', bad, '실패'); sys.exit(1 if bad else 0)
