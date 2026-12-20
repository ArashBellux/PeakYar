import re,struct,io
import uharfbuzz as hb
from fontTools.ttLib import TTFont
from fontTools.pens.basePen import BasePen
src=open('App.cs',encoding='utf8').read()
src=re.sub(r'@"[^"]*"','0',src); src=re.sub(r"'(?:\\.|[^'\\\n])'",'0',src); src=re.sub(r'//[^\n"]*\n','\n',src)
lits=re.findall(r'"((?:[^"\\]|\\.)*)"',src)
words=set()
for l in lits: words.update(w for w in l.split() if len(w)<=24)
from labels import L as LB
for v in LB.values(): words.update((v[0]+' '+v[1]).split())
words.update(['F%d'%i for i in range(1,13)]+['%dx'%i for i in range(1,5)])
for k in range(1,5): words.add('%dx'%k)
# "X: ON" pieces are glued to the previous word at runtime
for t in re.findall(r'new Row\("\w+", \w+, "([^"]+)"',src):
    w=t.split()[-1]; words.add(w+':')
fa=lambda w: any('\u0600'<=c<='\u06ff' for c in w)
class P(BasePen):
    def __init__(s,gs): super().__init__(gs); s.o=[]
    def _moveTo(s,p): s.o.append((0,p))
    def _lineTo(s,p): s.o.append((1,p))
    def _curveToOne(s,a,b,c): s.o.append((2,a+b+c))
    def _closePath(s): s.o.append((3,()))
glyphs=[];gid={};out=[];meta=[]
for fi,f in enumerate(['en4','en7','fa4','fa7']):
    tt=TTFont(f+'.ttf'); gs=tt.getGlyphSet(); order=tt.getGlyphOrder()
    face=hb.Face(open(f+'.ttf','rb').read()); font=hb.Font(face)
    meta.append((face.upem,tt['OS/2'].sCapHeight or 700,gs[tt.getBestCmap()[32]].width))
    for w in sorted(words):
        if fa(w)!=(fi>1): continue
        b=hb.Buffer(); b.add_str(w); b.guess_segment_properties(); hb.shape(font,b,{} if fi>1 else {'liga':False,'dlig':False,'clig':False,'calt':False,'kern':False})
        if any(i.codepoint==0 for i in b.glyph_infos):
            print('skip',f,repr(w)); continue
        x=0;L=[]
        for i,p in zip(b.glyph_infos,b.glyph_positions):
            key=(fi,i.codepoint)
            if key not in gid:
                pen=P(gs); gs[order[i.codepoint]].draw(pen); gid[key]=len(glyphs); glyphs.append(pen.o)
            if glyphs[gid[key]]: L.append((gid[key],x+p.x_offset,p.y_offset))
            x+=p.x_advance
        out.append((fi,w,x,L))
from shapely.geometry import Polygon
from shapely.ops import unary_union
from shapely.geometry.polygon import orient
def slim(o,k):
    rings=[];cur=[]
    for op,c in o:
        if op==0: cur=[c[0]] if isinstance(c[0],tuple) else [c]
        elif op==1: cur.append(c)
        elif op==2:
            a=cur[-1];p=[(c[i],c[i+1]) for i in(0,2,4)]
            for t in(.25,.5,.75,1): u=1-t; cur.append(tuple(u**3*a[j]+3*u*u*t*p[0][j]+3*u*t*t*p[1][j]+t**3*p[2][j] for j in(0,1)))
        else:
            if len(cur)>2: rings.append([(x*k,y*k) for x,y in cur])
    area=lambda r: sum(r[i-1][0]*r[i][1]-r[i][0]*r[i-1][1] for i in range(len(r)))/2
    big=max(rings,key=lambda r:abs(area(r)),default=None)
    if big is None: return []
    sg=area(big)>0
    solid=unary_union([Polygon(r).buffer(0) for r in rings if (area(r)>0)==sg])
    holes=[Polygon(r).buffer(0) for r in rings if (area(r)>0)!=sg]
    if holes: solid=solid.difference(unary_union(holes))
    solid=solid.buffer(2).buffer(-2).simplify(5)
    out=[]
    for g in [orient(q) for q in getattr(solid,'geoms',[solid])]:
        for r in [g.exterior]+list(g.interiors):
            if Polygon(r).area<400: continue
            pts=[(round(x),round(y)) for x,y in list(r.coords)[:-1]]; out.append((0,pts[0])); out+= [(1,p) for p in pts[1:]]; out.append((3,()))
    return out
B=io.BytesIO(); W=lambda f,*a: B.write(struct.pack('<'+f,*a))
S=lambda fi: 2000/meta[fi][0]
for i,m in enumerate(meta): W('hhh',*[round(v*S(i)) for v in m])
W('i',len(glyphs))
own={v:k[0] for k,v in gid.items()}
for gi,g in enumerate(glyphs):
    g=slim(g,S(own[gi]))
    W('h',len(g))
    for op,c in g: W('B',op); [W('h',v) for v in c]
W('i',len(out))
for fi,w,x,L in out:
    e=w.encode('utf8'); W('BB',fi,len(e)); B.write(e); W('hh',round(x*S(fi)),len(L)); [W('hhh',t[0],round(t[1]*S(fi)),round(t[2]*S(fi))) for t in L]
open('text.bin','wb').write(B.getvalue()); print(meta,len(glyphs),'glyphs',len(out),'words',len(B.getvalue()),'bytes')
