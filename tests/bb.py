"""바깥에서 돌리는 시험 도구: 포터블 사본을 보이지 않는 데스크톱에서 켜고, 창에 진짜 마우스 · 키 메시지를 보낸다 (시험용 코드 길이 아니라 사용자가 쓰는 길)"""
import ctypes as C, time, sys, os, subprocess, json, shutil
from ctypes import wintypes as W
from PIL import Image
u=C.WinDLL('user32',use_last_error=True); g=C.windll.gdi32; k=C.WinDLL('kernel32',use_last_error=True)
u.SetProcessDpiAwarenessContext(C.c_void_p(-4))
u.CreateDesktopW.restype=C.c_void_p; u.SetThreadDesktop.argtypes=[C.c_void_p]; u.CreateDesktopW.argtypes=[W.LPCWSTR,C.c_void_p,C.c_void_p,W.DWORD,W.DWORD,C.c_void_p]
for f in 'SendMessageW PostMessageW'.split(): getattr(u,f).argtypes=[W.HWND,W.UINT,C.c_size_t,C.c_ssize_t]
u.SendMessageTimeoutW.argtypes=[W.HWND,W.UINT,C.c_size_t,C.c_ssize_t,W.UINT,W.UINT,C.c_void_p]
NAME='cshunt%d'%os.getpid(); D=u.CreateDesktopW(NAME,None,None,0,0x10000000,None); assert D and u.SetThreadDesktop(D)
HERE=os.path.dirname(os.path.abspath(__file__)); ROOT=os.path.dirname(HERE)
def copy(name):
    """시험마다 자기 설정 · 자동 저장을 갖는 사본"""
    a=os.path.join(HERE,'out',name); s=os.path.dirname(os.path.abspath(os.environ['APP'])) if 'APP' in os.environ else os.path.join(ROOT,'bin','Release'); shutil.rmtree(a,ignore_errors=True); os.makedirs(a)
    for f in ('CutSmith.exe','CutSmith.exe.config'): shutil.copy(os.path.join(s,f),a)
    for d in ('engine','effects'): shutil.copytree(os.path.join(s,d),os.path.join(a,d))
    open(os.path.join(a,'portable.txt'),'w').close(); return a
class SI(C.Structure): _fields_=[('cb',W.DWORD),('a',W.LPWSTR),('desk',W.LPWSTR),('t',W.LPWSTR),('n',W.DWORD*7),('fl',W.DWORD),('sw',W.WORD),('c2',W.WORD),('r2',C.c_void_p),('h',W.HANDLE*3)]
class PI(C.Structure): _fields_=[('hp',W.HANDLE),('ht',W.HANDLE),('pid',W.DWORD),('tid',W.DWORD)]
P=C.WINFUNCTYPE(W.BOOL,W.HWND,W.LPARAM)
def rect(h): r=W.RECT(); u.GetWindowRect(h,C.byref(r)); return r.left,r.top,r.right-r.left,r.bottom-r.top
def text(h):
    b=C.create_unicode_buffer(4000); r=C.c_size_t(); u.SendMessageTimeoutW(h,13,4000,C.addressof(b),2,2000,C.byref(r)); return b.value
def cls(h): b=C.create_unicode_buffer(200); u.GetClassNameW(h,b,200); return b.value
def kids(h):
    r=[]; u.EnumChildWindows(h,P(lambda x,_:(r.append(x),True)[1]),0); return r
def shot(h,path):
    _,_,w,hh=rect(h); dc=u.GetDC(0); m=g.CreateCompatibleDC(dc); b=g.CreateCompatibleBitmap(dc,w,hh); g.SelectObject(m,b); u.PrintWindow(h,m,2)
    class BI(C.Structure): _fields_=[('s',W.DWORD),('w',W.LONG),('h',W.LONG),('p',W.WORD),('b',W.WORD),('c',W.DWORD),('z',W.DWORD*5)]
    bi=BI(40,w,-hh,1,32); buf=C.create_string_buffer(w*hh*4); g.GetDIBits(m,b,0,hh,buf,C.byref(bi),0); Image.frombuffer('RGB',(w,hh),buf,'raw','BGRX',0,1).save(path); g.DeleteObject(b); g.DeleteDC(m); u.ReleaseDC(0,dc)
def lp(x,y): return ((y&0xffff)<<16)|(x&0xffff)
def click(h,x=None,y=None):
    _,_,w,hh=rect(h); x=w//2 if x is None else x; y=hh//2 if y is None else y
    u.PostMessageW(h,0x200,0,lp(x,y)); u.PostMessageW(h,0x201,1,lp(x,y)); u.PostMessageW(h,0x202,0,lp(x,y)); time.sleep(.15)
def key(h,vk,wait=.15): u.PostMessageW(h,0x100,vk,1); u.PostMessageW(h,0x101,vk,0xC0000001-(1<<32)); time.sleep(wait)
def typ(h,s):
    for c in s: u.PostMessageW(h,0x102,ord(c),1)
    time.sleep(.2)
SET={'setup.done':True,'lay.told':True,'lang':'ko','theme':'dark','boot.off':True,'volume':0.0,'update.auto':False,'autosave':10.0}
import atexit; LIVE=[]; atexit.register(lambda: [k.TerminateProcess(a.h,1) for a in LIVE])   # 시험이 도중에 멈춰도 창을 남기지 않는다
class App:
    def __init__(s,d,args=(),settings=None,fresh=False,wait=True):
        s.d=d; exe=os.path.join(d,'CutSmith.exe'); da=os.path.join(d,'data')
        if fresh and os.path.exists(da): shutil.rmtree(da)
        os.makedirs(da,exist_ok=True); sp=os.path.join(da,'settings.json')
        if settings is not False:
            o=json.load(open(sp,encoding='utf-8-sig')) if os.path.exists(sp) else {}; o.update(SET); o.update(settings or {}); json.dump(o,open(sp,'w',encoding='utf-8'),ensure_ascii=False)
        os.environ['NOWKIT_AUTOSTART_SIM']=os.path.join(HERE,'out','sim'+str(os.getpid())); si=SI(); si.cb=C.sizeof(SI); si.desk=NAME; pi=PI()
        assert k.CreateProcessW(exe,C.create_unicode_buffer(subprocess.list2cmdline([exe]+list(args))),None,None,False,0,None,d,C.byref(si),C.byref(pi)),C.get_last_error()
        s.h=pi.hp; s.pid=pi.pid; LIVE.append(s)
        if wait: s.main()
    def tops(s,minw=150):
        r=[]
        def f(h,_):
            d=W.DWORD(); u.GetWindowThreadProcessId(h,C.byref(d))
            if d.value==s.pid and u.IsWindowVisible(h) and rect(h)[2]>minw: r.append(h)
            return True
        u.EnumWindows(P(f),0); return r
    def main(s,t=25):
        e=time.time()+t
        while time.time()<e:
            for h in s.tops(600):
                if text(h).startswith('CutSmith'): s.w=h; time.sleep(1.5); return h
            time.sleep(.2)
        raise Exception('no window')
    def dlg(s,t=6):
        e=time.time()+t
        while time.time()<e:
            l=[h for h in s.tops() if h!=getattr(s,'w',0)]
            if l: time.sleep(.3); return l[0]
            time.sleep(.1)
        return None
    def btn(s,h,t): return next((x for x in kids(h) if text(x)==t and u.IsWindowVisible(x)),None)
    def press(s,h,t):
        b=s.btn(h,t); assert b,(t,[text(x) for x in kids(h)]); click(b); time.sleep(.3)
    def code(s): c=W.DWORD(); k.GetExitCodeProcess(s.h,C.byref(c)); return None if c.value==259 else c.value
    def waitend(s,t=10):
        e=time.time()+t
        while time.time()<e and s.code() is None: time.sleep(.1)
        return s.code()
    def kill(s): k.TerminateProcess(s.h,1); k.WaitForSingleObject(s.h,8000); time.sleep(.3)
    def ofcls(s,h,n): return [x for x in kids(h) if n in cls(x)]
def ok(c,m): print(('ok   ' if c else 'FAIL ')+m,flush=True)
FAIL=[]
_ok=ok
def ok(c,m): _ok(c,m); c or FAIL.append(m)
def done(): print('실패 %d개'%len(FAIL),flush=True); [k.TerminateProcess(a.h,1) for a in LIVE]; os._exit(len(FAIL)>0)
