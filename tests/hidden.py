"""앱을 사용자에게 보이지 않는 데스크톱에서 돌린다: python tests/hidden.py [--exe=경로] 인수…   (창이 화면에 나오지 않고 포커스 · 커서를 건드리지 않음)"""
import ctypes as C, os, subprocess, sys
from ctypes import wintypes as W
u = C.WinDLL('user32', use_last_error=True); k = C.WinDLL('kernel32', use_last_error=True); ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
u.CreateDesktopW.restype = C.c_void_p; u.CreateDesktopW.argtypes = [W.LPCWSTR, C.c_void_p, C.c_void_p, W.DWORD, W.DWORD, C.c_void_p]
class SI(C.Structure): _fields_ = [('cb', W.DWORD), ('a', W.LPWSTR), ('desk', W.LPWSTR), ('t', W.LPWSTR), ('n', W.DWORD * 7), ('fl', W.DWORD), ('sw', W.WORD), ('c2', W.WORD), ('r2', C.c_void_p), ('h', C.c_void_p * 3)]
class PI(C.Structure): _fields_ = [('hp', W.HANDLE), ('ht', W.HANDLE), ('pid', W.DWORD), ('tid', W.DWORD)]
def run(args, exe=None, limit=int(os.environ.get("LIMIT", "100"))):
    name = 'enowtest%d' % os.getpid(); d = u.CreateDesktopW(name, None, None, 0, 0x10000000, None); assert d, C.get_last_error(); si = SI(); si.cb = C.sizeof(SI); si.desk = name; pi = PI(); exe = exe or os.path.join(ROOT, 'bin', 'Release', 'CutSmith.exe'); open(os.path.join(os.path.dirname(exe), 'portable.txt'), 'a').close()
    assert k.CreateProcessW(exe, C.create_unicode_buffer(subprocess.list2cmdline([exe] + args)), None, None, False, 0, None, ROOT, C.byref(si), C.byref(pi)), C.get_last_error()
    if k.WaitForSingleObject(pi.hp, limit * 1000): k.TerminateProcess(pi.hp, 9); print('시간 초과'); return 9
    c = W.DWORD(); k.GetExitCodeProcess(pi.hp, C.byref(c)); return c.value
if __name__ == '__main__': a = sys.argv[1:]; exe = next((x[6:] for x in a if x.startswith('--exe=')), None); sys.exit(run([x for x in a if not x.startswith('--exe=')], exe))
