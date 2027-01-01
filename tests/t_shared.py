"""편집 규칙의 답을 Android 판과 나눠 쓴다. PC 가 아래 동작을 하나씩 하며 저장한 것 → tests/shared/rules.json
   python tests/t_shared.py            지금 PC 판의 답이 그 파일과 같은지 (다르면 FAIL)
   python tests/t_shared.py write      규칙을 일부러 바꿨을 때 새로 적기 (Android 의 단위 시험도 같이 돌릴 것)"""
import json, os, subprocess, sys
R = os.path.dirname(os.path.dirname(os.path.abspath(__file__))).replace('\\', '/'); M = R + '/tests/media/'; O = R + '/tests/out/shared/'; F = R + '/tests/shared/rules.json'; os.makedirs(O, exist_ok=True); os.makedirs(R + '/tests/shared', exist_ok=True)
APP = os.environ.get('APP', R + '/bin/Release/CutSmith.exe')
SETS = {
 'cut': [f'add {M}a_h264.mp4 {M}b_h264.mp4', 'title "하나" 3', 'now 4', 'title "둘" 2', f'put {M}mic.wav 1', 'marker 9',
   'sel', 'now 5', 'split', 'now 7', 'head', 'now 10', 'tail', 'undo', 'redo', 'move 2 0', 'move 0 2', 'sel 1', 'del', 'now 2.5', 'split', 'sel 1', 'dup', 'trimhead 1 0.5', 'trimtail 1 -0.7', 'trimhead 1 -9', 'trimtail 1 99', 'now 1', 'tail', 'now 0.5', 'head', 'sel 0', 'del'],
 'speed': [f'add {M}a_h264.mp4', 'now 3', 'split', 'now 8', 'split', 'now 9', 'title "말" 2', f'put {M}mic.wav 4', 'sel', 'speed 1 2', 'speed 1 0.5', 'speed 1 1', 'speed 0 1.7', 'speed 2 0.33', 'speed 2 3', 'now 1.3', 'split', 'now 2', 'head', 'trimtail 0 -0.2', 'trimhead 1 0.4', 'move 0 3', 'sel 2', 'del'],
 'rate': [f'add {M}e_av1.mp4 {M}a_h264.mp4', 'rate 30000 1001', 'now 2.2', 'split', 'now 3.3', 'split', 'speed 1 1.25', 'now 4.4', 'head', 'now 7.1', 'tail', 'move 1 3', 'move 2 0', 'trimtail 0 0.9', 'trimhead 2 1.1'],
}
RICH = [f'add {M}a_h264.mp4 {M}b_h264.mp4', 'now 3', 'split', 'now 8', 'split', 'sel 1', 'nest', 'trans 2 t-dissolve 1', 'fx 0 blur rad 0', 'fxkey 0 0 rad 0 0 2 60', 'afx 0 comp', 'sel', f'put {M}b_h264.mp4 2', 'pos 0:0 0.5 0.25 0.25', 'title "여러 줄\\n글자" 3', 'now 1', 'fx 0:0 invert', 'trans 1 t-wipe 1', 'afx 2 limiter', 'pen 2 1 0.1 0.1 0.9 0.1 0.5 0.9']
def clean(j):
    j['app'] = 'CutSmith'
    for m in j['media']: m['path'] = 'C:\\Videos\\' + os.path.basename(m['path'].replace('\\', '/')); m.pop('sig', None)
    return json.dumps(j, ensure_ascii=False, separators=(',', ':'))
def dump(j):
    C = lambda c: {k: c[k] for k in ('type', 'start', 'dur', 'in', 'speed') if k in c} | {'media': c.get('media', -1)}
    return {'tracks': [{'video': t.get('video', True), 'role': t.get('role', ''), 'clips': [C(c) for c in t['clips']]} for t in j['tracks']], 'markers': [m['t'] for m in j.get('markers', [])]}
def run(name, ops):
    ls = ['edition Edits'] ; n = 0
    for o in ops: ls += [o, f'save {O}{name}{n:02}.enow']; n += 1
    p = f'{O}{name}.txt'; open(p, 'w', encoding='utf-8').write('\n'.join(ls) + '\n'); q = subprocess.run([APP, 'run', p], capture_output=True, timeout=300); out = q.stdout.decode('utf-8', 'replace')
    if '실패 0개' not in out: print('FAIL', name, out[-600:])
    st = [json.load(open(f'{O}{name}{i:02}.enow', encoding='utf-8')) for i in range(len(ops))]
    return st
def main():
    w = 'write' in sys.argv; new = {}
    if w: open(R + '/tests/shared/rich.enow', 'w', encoding='utf-8', newline='\n').write(clean(run('rich', RICH)[-1]))
    for name, ops in SETS.items():
        st = run(name, ops); last = max(i for i, o in enumerate(ops) if o.split()[0] in ('add', 'put', 'title', 'marker', 'rate')); s = st[last]; s['app'] = 'CutSmith'
        for m in s['media']: m['path'] = 'media/' + os.path.basename(m['path'].replace('\\', '/')); m.pop('sig', None)
        new[name] = {'start': s, 'steps': [{'op': ops[i], **dump(st[i])} for i in range(last + 1, len(ops))]}
    t = json.dumps(new, ensure_ascii=False, separators=(',', ':')).replace('{"op"', '\n{"op"') + '\n'
    if w: open(F, 'w', encoding='utf-8', newline='\n').write(t); print('적음', len(t)); return
    old = json.load(open(F, encoding='utf-8')); bad = 0
    for n in new:
        for a, b in zip(old[n]['steps'], new[n]['steps']):
            ok = a == b; bad += not ok; print(' ok ' if ok else 'FAIL', n, a['op'])
    # Android 가 만든 프로젝트를 열고 저장해도 잃는 것이 없는지
    p = R + '/tests/shared/phone.enow'; t = O + 'phone.txt'; open(t, 'w', encoding='utf-8').write(f'open {p}\nsave {O}phone.enow\n'); subprocess.run([APP, 'run', t], capture_output=True, timeout=60)
    a = json.load(open(p, encoding='utf-8')); b = json.load(open(O + 'phone.enow', encoding='utf-8')); a.pop('app'); b.pop('app'); miss = lost(a, b, ''); bad += len(miss); print('FAIL ' + ' | '.join(miss) if miss else ' ok  phone.enow')
    print('실패', bad)
def lost(a, b, at):
    """a 에 있던 것 가운데 b 에서 사라지거나 달라진 것"""
    if isinstance(a, dict): return [x for k, v in a.items() for x in (lost(v, b[k], f'{at}/{k}') if k in b else [f'{at}/{k} 없음'])]
    if isinstance(a, list): return [f'{at} 개수'] if len(a) != len(b) else [x for i, v in enumerate(a) for x in lost(v, b[i], f'{at}/{i}')]
    return [] if a == b else [f'{at} {a} → {b}']
main()
