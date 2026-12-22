"""찍은 화면들을 한 장으로: grid.py 결과 열수 폭 파일…"""
import sys; from PIL import Image
out, cols, w = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]); ims = [Image.open(f) for f in sys.argv[4:]]; ims = [i.resize((w, int(i.height * w / i.width))) for i in ims]; rows = [ims[i:i + cols] for i in range(0, len(ims), cols)]; o = Image.new('RGB', (w * cols, sum(max(i.height for i in r) for r in rows))); y = 0
for r in rows:
    for k, i in enumerate(r): o.paste(i, (k * w, y))
    y += max(i.height for i in r)
o.save(out)
