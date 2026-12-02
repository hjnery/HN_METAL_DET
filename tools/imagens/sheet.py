import sys,subprocess,os
from PIL import Image,ImageDraw
out=sys.argv[1]; cols=int(sys.argv[2]); files=sys.argv[3:]
ims=[]
for f in files:
    png=f[:-4]+'.png'
    if os.path.exists(f): subprocess.run(['python3',os.path.dirname(__file__)+'/svg2png.py',f,png,'900'],check=True); ims.append(Image.open(png).convert('RGB'))
    else: ims.append(Image.new('RGB',(900,300),'#fdd'))
w=640; th=[int(i.size[1]*w/i.size[0]) for i in ims]
rows=[ims[i:i+cols] for i in range(0,len(ims),cols)]; rh=[max(th[i:i+cols]) for i in range(0,len(ims),cols)]
sheet=Image.new('RGB',(w*cols,sum(rh)),'white'); y=0
for r,h in zip(rows,rh):
    for c,im in enumerate(r): sheet.paste(im.resize((w,int(im.size[1]*w/im.size[0]))),(c*w,y))
    y+=h
sheet.save(out); print(sheet.size)
