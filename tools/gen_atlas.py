# renders the in-game panel labels (both languages) from text.bin outlines into one small alpha atlas
import struct,gzip,io
from PIL import Image,ImageDraw
from labels import L
d=open('text.bin','rb').read(); p=0
def R(f):
    global p; v=struct.unpack_from('<'+f,d,p); p+=struct.calcsize('<'+f); return v if len(v)>1 else v[0]
meta=[R('hhh') for _ in range(4)]; G=[]
for _ in range(R('i')):
    polys=[];cur=[]
    for _ in range(R('h')):
        op=R('B')
        if op==0: cur=[R('hh')]
        elif op==1: cur.append(R('hh'))
        else: polys.append(cur)
    G.append(polys)
WD={}
for _ in range(R('i')):
    f,n=R('BB'); w=d[p:p+n].decode(); p+=n; x,c=R('hh'); WD[f,w]=(x,[R('hhh') for _ in range(c)])
S=2; A=4
def render(text,fa,bold,size):
    f=(2 if fa else 0)+bold; items=[];w=0
    for t in text.split():
        ff=f if (f,t) in WD else f^2
        if (ff,t) not in WD: raise SystemExit('missing word %r'%t)
        k=size/meta[ff][0]; items.append((ff,t,k)); w+=WD[ff,t][0]*k
    gap=meta[f][2]*size/meta[f][0]; w+=gap*(len(items)-1)
    W,H=int(w*S)+6,int(size*1.5*S); im=Image.new('L',(W*A,H*A)); dr=ImageDraw.Draw(im)
    base=H/S/2+(0.22*size if fa else meta[f][1]*size/meta[f][0]/2); x=(w if fa else 0)+1.5
    for ff,t,k in items:
        adv=WD[ff,t][0]*k
        if fa: x-=adv
        for g,gx,gy in WD[ff,t][1]:
            def area(r): return sum(r[i-1][0]*r[i][1]-r[i][0]*r[i-1][1] for i in range(len(r)))
            for r in sorted(G[g],key=lambda r:-abs(area(r))):
                dr.polygon([((x+(q[0]+gx)*k)*S*A,(base-(q[1]+gy)*k)*S*A) for q in r],fill=255 if area(r)>0 else 0)
        x+=-gap if fa else adv+gap
    return im.resize((W,H),Image.BOX)
ims=[]
for key,(en,fa,bold,size) in L.items():
    ims.append((key+'.en',render(en,False,bold,size))); ims.append((key+'.fa',render(fa,True,bold,size)))
AW=1024; x=y=h=0; pos=[]
for n,i in sorted(ims,key=lambda t:-t[1].size[1]):
    assert i.size[0]<=AW,(n,i.size)
    if x+i.size[0]>AW: x=0;y+=h+2;h=0
    pos.append((n,i,x,y)); x+=i.size[0]+2; h=max(h,i.size[1])
AH=y+h; at=Image.new('L',(AW,AH)); [at.paste(i,(a,b)) for n,i,a,b in pos]
B=io.BytesIO(); B.write(struct.pack('<iii',AW,AH,len(pos)))
for n,i,a,b in pos: e=n.encode(); B.write(struct.pack('<B',len(e))+e+struct.pack('<hhhh',a,b,*i.size))
B.write(at.tobytes()); open('atlas.bin','wb').write(gzip.compress(B.getvalue(),9)); at.save('atlas.png'); print('atlas',AW,AH,len(pos),'labels')
