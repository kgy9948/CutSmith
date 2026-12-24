"""CutSmith 엔진(DLL)을 파이썬에서 직접 부르는 시험 도구"""
import ctypes as C, json, os, subprocess, sys, time
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FF = os.environ.get('EN_FF', os.path.join(ROOT, 'ffmpeg', 'bin'))
if not os.path.exists(FF): FF = os.path.dirname(os.path.realpath(__import__('shutil').which('ffmpeg')))
FFM, FFP = 'ffmpeg', 'ffprobe'
os.add_dll_directory(FF)
D = C.CDLL(os.environ.get('EN_DLL', os.path.join(ROOT, 'engine', 'build', 'CutSmith.Engine.dll')))
TPS = 705600000
M = lambda n: os.path.join(ROOT, 'tests', 'media', n)
O = lambda n: os.path.join(ROOT, 'tests', 'out', n)
FX = os.path.join(ROOT, 'effects')
for f in 'en_error en_info en_fxerror'.split(): getattr(D, f).restype = C.c_char_p
D.en_open.restype = C.c_void_p; D.en_thumb_open.restype = C.c_void_p
CB = C.CFUNCTYPE(C.c_int, C.c_double, C.c_char_p, C.c_void_p)
class St(C.Structure): _fields_ = [(n, C.c_int) for n in 'playing hw warp renderW renderH dropped'.split()] + [('pos', C.c_int64), ('fps', C.c_float), ('l', C.c_float), ('r', C.c_float), ('vram', C.c_int64), ('readers', C.c_int)]
def init(**o): return D.en_init(C.c_wchar_p(O(f'engine-{os.getpid()}.log')), json.dumps(o).encode())
def err(): return (D.en_error() or b'').decode('utf-8', 'replace')
def t(s): return round(s * TPS)
def fr(n, fn=30, fd=1): return n * TPS * fd // fn
_id = [0]
def clip(src=None, start=0, dur=1, in_=0, type='video', **k):
    _id[0] += 1; return dict(id=_id[0], src=src or '', type=type, start=start, dur=dur, **{'in': in_}, **k)
def tl(*tracks, w=1280, h=720, fn=30, fd=1, **k): return dict(w=w, h=h, fn=fn, fd=fd, tracks=[dict(id=i + 1, video=tr.get('video', True), **{a: b for a, b in tr.items() if a != 'video'}) for i, tr in enumerate(tracks)], **k)
def job(kind, j, cb=None):
    f = CB(cb or (lambda p, i, u: 0)); r = D.en_job(kind.encode(), json.dumps(j, ensure_ascii=False).encode(), f, None); return r, (json.loads(D.en_info().decode()) if r == 0 else err())
class Player:
    def __init__(s, **o): s.h = C.c_void_p(D.en_open(json.dumps(dict(fxDir=FX, **o)).encode())); assert s.h.value, err()
    def set(s, tl): assert D.en_timeline(s.h, json.dumps(tl, ensure_ascii=False).encode()) == 0, err()
    def frame(s, t, w=1280, h=720):
        b = C.create_string_buffer(w * h * 4); assert D.en_frame(s.h, C.c_int64(t), w, h, b) == 0, err(); return b.raw
    def close(s): D.en_close(s.h)
    def state(s): x = St(); D.en_state(s.h, C.byref(x)); return x
def bits_bgra(b, w=1280, h=720):
    """화면 위쪽에 찍힌 16비트 프레임 번호"""
    y = h // 16; return sum(1 << i for i in range(16) if b[(y * w + int((i + .5) * w / 16)) * 4 + 1] > 128)
def file_bits(path, vf=''):
    r = subprocess.run([FFM, '-v', 'error', '-i', path, '-an', '-fps_mode', 'passthrough', '-vf', (vf + ',' if vf else '') + 'crop=iw:ih/8:0:0,scale=16:1:flags=area,format=gray', '-f', 'rawvideo', '-'], capture_output=True)
    d = r.stdout; return [sum(1 << i for i in range(16) if d[k + i] > 128) for k in range(0, len(d) - 15, 16)], r.stderr.decode('utf-8', 'replace')
def beeps(path):
    """1 kHz 삐 소리가 시작하는 시각들(초)"""
    import array; d = array.array('f', subprocess.run([FFM, '-v', 'error', '-i', path, '-vn', '-ac', '1', '-ar', '48000', '-f', 'f32le', '-'], capture_output=True).stdout); out = []; last = -1e9
    for i in range(0, len(d) - 48, 48):
        if max(abs(x) for x in d[i:i + 48]) > .3:
            if i - last > 9600: out.append(round(i / 48000, 3))
            last = i
    return out, len(d) / 48000
def probe(path): return json.loads(subprocess.run([FFP, '-v', 'error', '-show_streams', '-show_format', '-of', 'json', path], capture_output=True, text=True, encoding='utf-8').stdout)
def psnr(a, b): return float(__import__('re').findall(r'average:([\d.inf]+)', subprocess.run([FFM, '-i', a, '-i', b, '-lavfi', 'psnr', '-f', 'null', '-'], capture_output=True, text=True, errors='replace').stderr)[-1])
FAIL = []
T00 = time.time()
def ok(c, m): print(('%5.1f ' % (time.time() - T00)) + ('ok   ' if c else 'FAIL ') + m, flush=True); c or FAIL.append(m)
def done(): print('실패 %d개' % len(FAIL)); sys.stdout.flush(); os._exit(len(FAIL) > 0)
