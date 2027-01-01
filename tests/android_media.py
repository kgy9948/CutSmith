"""numbered frames (16 bit blocks: 4 clip id + 12 frame no) + beep at every 15th frame; cont.mp4 = continuous sine"""
import subprocess, sys, os, numpy as np
O=sys.argv[1]; os.makedirs(O,exist_ok=True)
def vid(name,cid,fn,fd,n,w,h,sr,codec,tone=None,extra=[]):
    import wave
    N=int(n*fd/fn*sr); t=np.arange(N)/sr
    if tone: a=.4*np.sin(2*np.pi*tone*t)
    else:
        a=np.zeros(N); k=0
        while k*fd/fn*sr<N:
            s=int(round(k*fd/fn*sr)); e=min(N,s+int(.02*sr)); a[s:e]=.8*np.sin(2*np.pi*1000*(np.arange(s,e)-s)/sr); k+=15
    wv=f'{O}/{name}.wav'
    with wave.open(wv,'wb') as f: f.setnchannels(2); f.setsampwidth(2); f.setframerate(sr); f.writeframes((np.repeat(a[:,None],2,1)*32767).astype('<i2').tobytes())
    p=subprocess.Popen(['ffmpeg','-v','error','-y','-f','rawvideo','-pix_fmt','gray','-s',f'{w}x{h}','-r',f'{fn}/{fd}','-i','-','-i',wv,'-c:v',codec,'-pix_fmt','yuv420p','-g','60','-c:a','aac','-b:a','192k',*(['-tag:v','hvc1'] if 'x265' in codec else []),*extra,f'{O}/{name}.mp4'],stdin=subprocess.PIPE)
    bw=w//8; bh=h//2
    for i in range(n):
        v=(cid<<12)|i; im=np.zeros((h,w),np.uint8)+30
        for b in range(16):
            if v>>(15-b)&1: x=(b%8)*bw; y=(b//8)*bh; im[y:y+bh,x:x+bw]=225
        p.stdin.write(im.tobytes())
    p.stdin.close(); assert p.wait()==0; os.remove(wv)
vid('cont',1,30,1,360,1280,720,48000,'libx264',440)
vid('a',2,30,1,300,1280,720,48000,'libx264')
vid('b',3,30000,1001,300,1280,720,44100,'libx264')
vid('c',4,60,1,600,1920,1080,48000,'libx265')
vid('music',5,30,1,300,320,180,48000,'libx264',300)
subprocess.run(['ffmpeg','-v','error','-y','-i',f'{O}/music.mp4','-vn','-c:a','copy',f'{O}/music.m4a'],check=True)
