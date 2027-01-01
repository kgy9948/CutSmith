"""read numbered frames + beeps back from an export"""
import subprocess, sys, json, numpy as np
def frames(f,w=160,h=40):
    pts=[float(x.split(',')[0]) for x in subprocess.run(['ffprobe','-v','error','-select_streams','v:0','-show_entries','frame=pts_time','-of','csv=p=0',f],capture_output=True,text=True).stdout.split()]
    r=subprocess.run(['ffmpeg','-v','error','-i',f,'-fps_mode','passthrough','-vf',f'scale={w}:{h}:flags=area','-f','rawvideo','-pix_fmt','gray','-'],capture_output=True).stdout
    a=np.frombuffer(r,np.uint8).reshape(-1,h,w); out=[]
    for im in a:
        v=0
        for b in range(16): x=(b%8)*w//8; y=(b//8)*h//2; v=v*2+(im[y+4:y+h//2-4,x+4:x+w//8-4].mean()>127)
        out.append((v>>12,v&4095))
    return pts,out
def audio(f,sr=48000):
    r=subprocess.run(['ffmpeg','-v','error','-i',f,'-vn','-af','aresample=async=1:first_pts=0','-ac','1','-ar',str(sr),'-f','f32le','-'],capture_output=True).stdout
    return np.frombuffer(r,np.float32)
def astart(f):
    r=subprocess.run(['ffprobe','-v','error','-show_entries','stream=codec_type,codec_name,start_time,duration,width,height,r_frame_rate,avg_frame_rate','-of','json',f],capture_output=True,text=True).stdout
    return json.loads(r)['streams']
def beeps(a,sr=48000,th=.2):
    on=[];last=-9999
    for i in np.flatnonzero(np.abs(a)>th):
        if i-last>sr*.06: on.append(i/sr)
        last=i
    return on
def off(f):
    pts,fr=frames(f); b=beeps(audio(f)); segs=[]; s=0
    for i in range(1,len(fr)+1):
        if i==len(fr) or fr[i][0]!=fr[i-1][0]: segs.append((s,i)); s=i
    for a,e in segs:
        step={2:1/30,3:1001/30000,4:1/60,5:1/30,1:1/30}[fr[a][0]]; t0=pts[a]-fr[a][1]*step; end=pts[e] if e<len(pts) else pts[-1]+.033
        r=[]
        for x in b:
            if pts[a]-.02<x<end:
                k=(x-t0)/step; n=round(k/15)*15; r.append(float(round((x-t0-n*step)*1000,1)))
        yield fr[a][0],round(pts[a],3),r

if __name__=='__main__':
    for f in sys.argv[1:]:
        print(f); print(' '.join(f'{c}@{p}:{r}' for c,p,r in off(f)))
