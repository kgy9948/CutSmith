"""판 · 테마 · 언어를 바꿔도 창이 그대로인지 (앱을 그대로 켜고 바깥에서 누른다). python tests/t_window.py"""
from bb import *
import threading
A = copy('window'); M = lambda n: os.path.join(HERE, 'media', n)
def kid(a, w, h=None, near=None):   # 크기로 찾는다 (직접 그린 단추라 이름이 없다)
    return [x for x in kids(a.w) if u.IsWindowVisible(x) and abs(rect(x)[2] - w) < 8 and (h is None or abs(rect(x)[3] - h) < 6)]
class See:
    """창이 하나도 안 보인 때가 있었는지 · 핸들이 바뀌었는지 1ms 마다 본다"""
    def __init__(s, a): s.a = a; s.off = 0; s.other = set(); s.r = rect(a.w); s.mv = 0; s.go = True; s.t = threading.Thread(target=s.run, daemon=True); s.t.start()
    def run(s):
        while s.go:
            if not u.IsWindow(s.a.w) or not u.IsWindowVisible(s.a.w): s.off += 1
            elif rect(s.a.w) != s.r: s.mv += 1
            time.sleep(.001)
    def end(s): s.go = False; s.t.join(); return s.off == 0 and s.mv == 0
a = App(A, [M('a_h264.mp4')], fresh=True); time.sleep(1); sw = kid(a, 74 * 3 + 6, 30); ok(len(sw) == 1, '판 스위치'); sw = sw[0]; r0 = rect(a.w)
for z in ('보통', '최대화'):
    if z == '최대화': u.PostMessageW(a.w, 0x112, 0xF030, 0); time.sleep(1)
    for i, n in ((1, 'Edits'), (2, 'Acts'), (0, 'Cuts'), (2, 'Acts'), (1, 'Edits'), (0, 'Cuts')):
        s = See(a); click(sw, 3 + 74 * i + 37, 15); time.sleep(.6); ok(s.end() and u.IsWindow(sw) and a.tops(600) == [a.w], f'{z} {n}: 같은 창이 줄곧 보임 (사라짐 {s.off} · 움직임 {s.mv})')
o = json.load(open(os.path.join(A, 'data', 'settings.json'), encoding='utf-8-sig')); ok(o.get('edition') in (0, 0.0, None), '고른 판이 남음 %s' % o.get('edition')); u.PostMessageW(a.w, 0x112, 0xF120, 0); time.sleep(.7); r1 = rect(a.w); ok(r1 == r0, f'최대화했다 돌아와도 크기 그대로 {r0} {r1}'); u.PostMessageW(a.w, 0x112, 0xF020, 0); time.sleep(.5); u.PostMessageW(a.w, 0x112, 0xF120, 0); time.sleep(.6); ok(rect(a.w) == r0, f'최소화했다 돌아와도 {rect(a.w)}')
def settings(t=8):
    e = time.time() + t
    while time.time() < e:
        for h in a.tops(600):
            if h != a.w and text(h) in ('설정', 'Settings'): time.sleep(.5); return h
        time.sleep(.1)
def combos(d): return sorted([x for x in kids(d) if u.IsWindowVisible(x) and 270 < rect(x)[2] < 290 and 26 < rect(x)[3] < 42], key=lambda x: rect(x)[1])   # 고르기 칸 (폭 280)
top = min(kid(a, 34 * 7), key=lambda x: rect(x)[1]); click(top, 34 * 6 + 16, 19); d = settings(); ok(d is not None, '설정 창')
for n, nth, vk, k_, want in (('테마 밝게', 0, 0x26, 'theme', 'light'), ('언어 English', 1, 0x28, 'lang', 'en')):
    c = combos(d); ok(len(c) >= 2, '고르기 칸 %d' % len(c)); s = See(a); u.SendMessageTimeoutW(c[nth], 0x100, vk, 1, 2, 1500, C.byref(C.c_size_t())); time.sleep(2.2); got = json.load(open(os.path.join(A, 'data', 'settings.json'), encoding='utf-8-sig')).get(k_); ok(got == want, f'{n}: 바뀜 {got}'); ok(s.end() and u.IsWindow(a.w), f'{n}: 같은 창이 줄곧 보임 (사라짐 {s.off} · 움직임 {s.mv})'); d = settings(4); ok(d is not None, '설정 창이 다시 열림')
if d: shot(d, os.path.join(HERE, 'out', 'window_set2.png')); u.PostMessageW(d, 0x112, 0xF060, 0); time.sleep(.6)
shot(a.w, os.path.join(HERE, 'out', 'window_end.png')); u.PostMessageW(a.w, 0x112, 0xF060, 0); q = a.dlg(5); ok(q is not None and any(text(x) == "Don't save" or 'Save' in text(x) for x in kids(q)), '바꾼 뒤에도 닫을 때 (영어로) 저장할지 물음 ' + str([text(x) for x in kids(q)][2:] if q else '')); done()
