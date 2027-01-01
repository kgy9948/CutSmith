"""묶음(.enowz) 만들기 · 풀기 · 남이 만든 나쁜 묶음.  python tests/t_pack.py"""
import io, json, os, shutil, subprocess, sys, zipfile
R = os.path.dirname(os.path.dirname(os.path.abspath(__file__))); O = os.path.join(R, 'tests', 'out', 'pack'); M = os.path.join(R, 'tests', 'media'); APP = os.environ.get('APP', os.path.join(R, 'bin', 'Release', 'CutSmith.exe')); shutil.rmtree(O, ignore_errors=True); os.makedirs(O); bad = 0
def ok(c, s):
    global bad; bad += not c; print((' ok  ' if c else 'FAIL ') + s)
def cli(*a): q = subprocess.run([APP, *a], capture_output=True, timeout=240); return q.returncode, (q.stdout + q.stderr).decode('utf-8', 'replace').strip()
def J(p): return json.load(open(p, encoding='utf-8'))
src = os.path.join(O, '원본'); os.makedirs(os.path.join(src, 'b')); shutil.copy(os.path.join(M, 'a_h264.mp4'), os.path.join(src, '산 1.mp4')); shutil.copy(os.path.join(M, 'b_h264.mp4'), os.path.join(src, 'b', '산 1.mp4')); shutil.copy(os.path.join(M, 'c_hevc.mp4'), os.path.join(src, 'unused.mp4'))
P = os.path.join(O, 'p.enow'); t = os.path.join(O, 's.txt'); f = lambda *x: '"' + os.path.join(src, *x).replace('\\', '/') + '"'
open(t, 'w', encoding='utf-8').write(f'edition Edits\nadd {f("산 1.mp4")} {f("b", "산 1.mp4")} {f("unused.mp4")}\nsel 2\ndel\nnow 3\nsplit\nsave {P}\n'.replace('\\', '/')); print(cli('run', t)[1][-40:])
Z = os.path.join(O, '여행.enowz'); r, s = cli('pack', P, '-o', Z); z = zipfile.ZipFile(Z); ok(r == 0 and z.testzip() is None, 'pack ' + s); names = z.namelist(); ok(names == ['project.enow', 'bundle.json', 'media/산 1.mp4', 'media/산 1-2.mp4'], '안에 든 것 ' + str(names)); ok(json.loads(z.read('bundle.json')) == {'cutsmith-bundle': 1, 'media': {'1': 'media/산 1.mp4', '2': 'media/산 1-2.mp4'}}, 'bundle.json'); z.close()
# 원본이 그대로 있는 PC: 사본을 꺼내지 않고 원본에 잇는다
r, s = cli('unpack', Z, '-o', os.path.join(O, 'u1')); a = J(os.path.join(O, 'u1', '여행.enow')); ok(r == 0 and os.listdir(os.path.join(O, 'u1')) == ['여행.enow'] and a['media'][0]['path'].endswith('산 1.mp4') and '원본' in a['media'][0]['path'], '원본이 있으면 원본에')
# 원본이 없는 PC
os.rename(src, src + '-x'); r, s = cli('unpack', Z); d = os.path.join(O, '여행'); a = J(os.path.join(d, '여행.enow')); ok(r == 0 and sorted(os.listdir(os.path.join(d, 'media'))) == ['산 1-2.mp4', '산 1.mp4'] and all(os.path.exists(m['path']) for m in a['media'][:2]), '원본이 없으면 푼 것에')
ok(open(os.path.join(d, 'media', '산 1-2.mp4'), 'rb').read() == open(os.path.join(M, 'b_h264.mp4'), 'rb').read(), '내용 같음'); r, s = cli('unpack', Z); ok(r == 0 and os.path.isdir(os.path.join(O, '여행 2')), '있는 폴더는 덮어쓰지 않음'); r, s = cli('export', os.path.join(d, '여행.enow'), '-o', os.path.join(O, 'x.mp4'), '--height', '180'); ok(r == 0, '푼 것을 내보내기'); os.rename(src + '-x', src)
# Android 가 만든 것 (프로젝트만, 원본은 옆에 없음) · 손으로 묶은 것
def mk(name, *es, deflate=True):
    p = os.path.join(O, name); z = zipfile.ZipFile(p, 'w', zipfile.ZIP_DEFLATED if deflate else zipfile.ZIP_STORED)
    for n, b in es: z.writestr(n, b)
    z.close(); return p
ph = open(os.path.join(R, 'tests', 'shared', 'phone.enow'), 'rb').read(); png = open(os.path.join(M, 'p1.png'), 'rb').read()
r, s = cli('unpack', mk('hand.enowz', ('내 영화/무엇.enow', ph), ('내 영화/media/산.mp4', png)), '-o', os.path.join(O, 'h')); ok(r == 0 and os.path.exists(os.path.join(O, 'h', 'media', '산.mp4')), 'bundle.json 없이 이름으로 ' + s[-80:])
# 나쁜 것들: 실패하고 아무것도 남기지 않아야 한다
def no(p, what, *left):
    d = os.path.join(O, 'bad'); r, s = cli('unpack', p, '-o', d); ok(r != 0 and not os.path.exists(d) and 'Exception' not in s, what + ' → ' + s[-90:])
open(os.path.join(O, 'n1.enowz'), 'wb').write(b'PK\x03\x04nope'); no(os.path.join(O, 'n1.enowz'), 'zip 이 아님'); no(mk('n2.enowz', ('a.mp4', png)), '프로젝트 없음'); no(mk('n3.enowz', ('project.enow', '{')), '깨진 프로젝트'); no(mk('n4.enowz', ('project.enow', b' ' * (17 << 20))), '너무 큰 프로젝트'); no(mk('n5.enowz', *[(f'media/{i}.mp4', b'') for i in range(3001)], ('project.enow', ph)), '너무 많음')
b = bytearray(open(Z, 'rb').read()); i = len(b) // 2; b[i:i + 4000] = b'\x00' * 4000; b2 = open(os.path.join(O, 'n6.enowz'), 'wb'); b2.write(b); b2.close(); os.rename(src, src + '-x'); no(os.path.join(O, 'n6.enowz'), '가운데가 깨짐'); os.rename(src + '-x', src)
ev = json.dumps({'media': {'1': '../../evil.mp4', '2': 'C:\\Windows\\evil2.mp4'}}); r, s = cli('unpack', mk('e.enowz', ('project.enow', ph), ('bundle.json', ev), ('../../evil.mp4', png), ('C:\\Windows\\evil2.mp4', png)), '-o', os.path.join(O, 'in', 'e')); found = [os.path.relpath(os.path.join(a, x), O) for a, _, fs in os.walk(os.path.dirname(O)) for x in fs if x.startswith('evil')]; ok(all(x.startswith(os.path.join('in', 'e', 'media')) for x in found), '경로 벗어나기 ' + str(found))
print('실패', bad)
