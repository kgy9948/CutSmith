"""편집을 잃지 않는지: 창을 밖에서 닫을 때(종료 · 작업 끝내기) · 여러 창이 함께 꺼졌을 때. python tests/t_safe.py"""
from bb import *
A = copy('safe'); M = lambda n: os.path.join(HERE, 'media', n); AS = os.path.join(A, 'data', 'autosave'); r = C.c_size_t()
saved = lambda: sorted(f for f in os.listdir(AS) if f.endswith('.enow')) if os.path.exists(AS) else []
def waitsave(n, t=25):
    e = time.time() + t
    while time.time() < e and len(saved()) < n: time.sleep(.3)
    return len(saved())
a = App(A, [M('a_h264.mp4')], fresh=True); ok(waitsave(1) == 1, '편집하면 자동 저장')
for h in a.tops(1): u.SendMessageTimeoutW(h, 0x11, 0, 0, 2, 3000, C.byref(r))
ok(a.code() is None and u.IsWindowVisible(a.w), '다른 앱이 종료를 막으면 창이 그대로 남음'); u.SendMessageTimeoutW(a.w, 0x16, 1, 0, 2, 5000, C.byref(r)); a.waitend(8); a.kill(); ok(len(saved()) == 1, 'Windows 를 끄면 저장하지 않은 편집이 남음')
b = App(A, []); d = b.dlg(8); ok(d and b.btn(d, '되살리기'), '다음에 켤 때 묻기'); b.press(d, '되살리기'); time.sleep(1.5); u.PostMessageW(b.w, 0x112, 0xF060, 0); q = b.dlg(5); ok(q and b.btn(q, '저장 안 함'), '되살린 편집은 닫을 때 저장할지 물음'); b.kill(); b = App(A, []); b.press(b.dlg(8), '되살리기'); time.sleep(1); u.PostMessageW(b.w, 0x10, 0, 0); ok(b.waitend(8) == 0, '밖에서 닫으면 끝남'); b.kill(); ok(len(saved()) == 1, '작업 끝내기(WM_CLOSE)로 닫혀도 남음')
c = App(A, [M('a_h264.mp4')]); d1 = App(A, [M('b_h264.mp4')]); ok(waitsave(3) == 3, '창 두 개가 저마다 자동 저장'); c.kill(); d1.kill()
e = App(A, []); d = e.dlg(8); e.press(d, '되살리기'); time.sleep(1.5); ok(len(saved()) == 3, '하나를 되살려도 나머지는 남음 %d' % len(saved())); e.kill()
f = App(A, []); n = 0
while (d := f.dlg(4)) and n < 5: f.press(d, '버리기'); n += 1; time.sleep(.6)
ok(n == 3 and saved() == [], '버리기는 하나씩 %d %s' % (n, saved()))
u.PostMessageW(f.w, 0x112, 0xF060, 0); ok(f.waitend(8) == 0, '빈 창은 묻지 않고 닫힘'); f.kill(); done()
