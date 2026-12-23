#!/usr/bin/env python3
"""Original Runway Skylines pilot and parachute meshes. Python 3, no dependencies.

Vertices use Unity's x-right, y-up, z-forward coordinates. OBJ triangle indices
are one-based; every material is C_RRGGBB (sRGB). Geometry uses outward winding
for Vector3.Cross / Unity Mesh.RecalculateNormals. No textures required.
"""
import math
from collections import defaultdict
from pathlib import Path

PI=math.pi
def add(a,b):return tuple(x+y for x,y in zip(a,b))
def sub(a,b):return tuple(x-y for x,y in zip(a,b))
def mul(a,k):return tuple(x*k for x in a)
def dot(a,b):return sum(x*y for x,y in zip(a,b))
def cross(a,b):return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def unit(a):
    n=math.sqrt(dot(a,a));return mul(a,1/n) if n>1e-9 else (0,1,0)
def mix(a,b,t): return add(mul(a,1-t),mul(b,t))
def frame(a,preferred=(1,0,0)):
    d=unit(a)
    if abs(dot(d,preferred))>.96: preferred=(0,0,1)
    u=unit(sub(preferred,mul(d,dot(d,preferred))))
    return d,u,cross(d,u)

class Mesh:
    def __init__(self):self.v=[]; self.f=defaultdict(list)
    def vert(self,p):
        self.v.append(tuple(p));return len(self.v)
    def tri(self,c,a,b,d): self.f[c].append((a,b,d))
    def quad(self,c,a,b,d,e):self.tri(c,a,b,d);self.tri(c,a,d,e)
    def tube(self, rings, color, n=16, cap=True, pref=(1,0,0), wrinkles=0):
        # rings: [(center, major, minor)] oriented smoothly along centerline
        centers=[r[0] for r in rings]
        built=[]
        for j,(p,r1,r2) in enumerate(rings):
            d,u,v=frame(sub(centers[min(j+1,len(centers)-1)],centers[max(0,j-1)]),pref)
            row=[]
            for i in range(n):
                a=2*PI*i/n
                fac=1+wrinkles*(math.cos(5*a+j*1.7)*.6+math.sin(3*a-j*2.2)*.4)
                row.append(self.vert(add(p,add(mul(u,r1*math.cos(a)*fac),mul(v,r2*math.sin(a)*fac)))))
            built.append(row)
        for j in range(len(built)-1):
            for i in range(n):
                a,b=built[j][i],built[j][(i+1)%n]
                c,d=built[j+1][(i+1)%n],built[j+1][i]
                self.quad(color if isinstance(color,str) else color[j],a,b,c,d)
        if cap:
            b=self.vert(centers[0]);t=self.vert(centers[-1])
            for i in range(n):
                self.tri(color if isinstance(color,str) else color[0],b,built[0][(i+1)%n],built[0][i])
                self.tri(color if isinstance(color,str) else color[-1],t,built[-1][i],built[-1][(i+1)%n])
    def sphere(self,p,rs,c,n=20,m=12,orient=None):
        # orientation basis maps X,Y,Z into a new orthogonal frame
        def mapped(q):
            return add(p,q) if orient is None else add(p,add(mul(orient[0],q[0]),add(mul(orient[1],q[1]),mul(orient[2],q[2]))))
        bot=self.vert(mapped((0,-rs[1],0)));top=self.vert(mapped((0,rs[1],0)))
        rows=[]
        for j in range(1,m):
            a=-PI/2+PI*j/m
            row=[]
            for i in range(n):
                t=2*PI*i/n;row.append(self.vert(mapped((rs[0]*math.cos(a)*math.cos(t),rs[1]*math.sin(a),-rs[2]*math.cos(a)*math.sin(t)))))
            rows.append(row)
        for i in range(n):
            k=(i+1)%n
            self.tri(c,bot,rows[0][k],rows[0][i])
            for j in range(len(rows)-1):self.quad(c,rows[j][i],rows[j][k],rows[j+1][k],rows[j+1][i])
            self.tri(c,top,rows[-1][i],rows[-1][k])
    def line(self,pts,width,c,n=7):
        self.tube([(p,width,width) for p in pts],c,n)
    def strap(self,pts,width,thick,c,normal=(0,0,1)):
        self.tube([(p,width/2,thick/2) for p in pts],c,4,pref=cross(normal,sub(pts[-1],pts[0])))
    def box(self,p,rs,c):
        # beveled rectangular-ish block
        x,y,z=rs
        self.tube([(add(p,(0,-y,0)),x*.84,z*.84),(add(p,(0,-y*.72,0)),x,z),
                   (add(p,(0,y*.72,0)),x,z),(add(p,(0,y,0)),x*.84,z*.84)],c,8,wrinkles=0)
    def save(self,path):
        with open(path,'w',encoding='ascii',newline='\n') as f:
            f.write('# Original Runway Skylines mesh, C_RRGGBB materials, +Y up +Z forward\nmtllib Pilot.mtl\n')
            for p in self.v:f.write('v %.5f %.5f %.5f\n'%p)
            for c,faces in self.f.items():
                f.write('usemtl C_'+c+'\n')
                for a,b,d in faces:f.write('f %d %d %d\n'%(a,b,d))

# Layered original color scheme: vintage oxblood leather, ivory shearling, muted OD canvas.
LEATHER='493A32';CUFF='332923';SHEAR='B7A78D';JACKET='665145';JACKET_DARK='514136'
TROUSER='696953';TROUSER_DARK='535341';BOOTS='352D29';SOLE='272522';SKIN='BB8E6C'
HELMET='52443A';HELMET_EDGE='3B3029';GOGGLE='322D2A';LENS='748B8A';GLINT='B8C5BC'
PACK='696B49';PACK_EDGE='515339';WEB='A39A75';STITCH='93836B';BUCKLE='8A8B78';METAL='575A53'
GLOVE='544539';SCARF='BCB39B'
def pilot(deployed):
    m=Mesh()
    # Flight trousers, jacket torso, collar. Deliberately overlapping clothing layers.
    m.tube([((0,-.22,0),.176,.13),((0,-.15,0),.193,.144),((0,-.025,.005),.181,.13),
            ((0,.12,0),.188,.14)],TROUSER,24,wrinkles=.024)
    m.tube([((0,-.045,0),.188,.144),((0,.005,0),.207,.148),((0,.092,.012),.213,.151),
            ((0,.24,.005),.226,.16),((0,.38,0),.25,.155),((0,.445,-.004),.226,.13),
            ((0,.49,0),.145,.099)],JACKET,32,wrinkles=.027)
    m.tube([((0,-.055,0),.194,.146),((0,-.02,0),.206,.151),((0,.012,0),.208,.149)],CUFF,28)
    m.tube([((0,.455,0),.139,.103),((0,.497,0),.137,.111),((0,.552,.012),.091,.087)],SHEAR,24,wrinkles=.035)
    m.tube([((0,.49,.013),.085,.074),((0,.578,.016),.079,.066)],SCARF,20)
    # Helmet and face, ear pads, goggles. The face is a sculpted oval in front of the helmet.
    m.sphere((0,.695,.005),(.121,.148,.112),HELMET,28,16)
    m.sphere((0,.673,.069),(.089,.101,.074),SKIN,24,14)
    m.sphere((0,.653,.134),(.022,.031,.021),SKIN,16,10)
    m.sphere((0,.608,.102),(.055,.039,.047),SKIN,20,10)
    for s in (-1,1):
        m.sphere((s*.108,.677,.006),(.035,.054,.053),HELMET_EDGE,20,10)
        m.sphere((s*.133,.678,.005),(.014,.045,.039),HELMET,16,10)
        # goggle strap wrapping around helmet sides
        m.line([(s*.057,.735,.102),(s*.105,.731,.063),(s*.118,.719,-.004),(s*.101,.717,-.059)],.012,GOGGLE)
        m.sphere((s*.049,.714,.116),(.05,.038,.025),GOGGLE,20,12)
        m.sphere((s*.049,.714,.137),(.042,.029,.010),LENS,22,10)
        m.line([(s*.049-.021,.725,.146),(s*.049-.006,.731,.146),(s*.049+.012,.731,.145)],.003,GLINT)
        # chinstrap from ear to chin
        m.line([(s*.110,.652,.040),(s*.086,.608,.077),(s*.043,.591,.093),(0,.592,.095)],.009,HELMET_EDGE)
    m.line([(-.019,.711,.13),(0,.717,.139),(.019,.711,.13)],.01,GOGGLE)
    # Zipper, pockets and seams on jacket, webbing over shoulder.
    m.line([(0,.026,.153),(0,.16,.170),(0,.32,.166),(0,.446,.126)],.007,CUFF)
    for s in (-1,1):
        x=s*.105
        m.strap([(x-.058,.22,.147),(x+.055,.22,.151)],.037,.012,JACKET_DARK)
        m.line([(x-.051,.219,.152),(x-.045,.114,.155),(x+.051,.112,.152),(x+.055,.219,.148)],.004,STITCH)
        m.sphere((x,.224,.161),(.010,.010,.007),METAL,10,7)
        # Shoulder harness strap continues from pack around shoulder down front.
        m.strap([(s*.131,.21,-.171),(s*.161,.441,-.112),(s*.161,.459,.012),
                 (s*.151,.39,.126),(s*.121,.222,.162),(s*.093,.07,.151)],.054,.016,WEB)
        m.box((s*.115,.197,.171),(.036,.026,.012),METAL)
        m.box((s*.115,.197,.18),(.024,.013,.006),WEB)
    m.strap([(-.181,.085,.105),(-.121,.07,.153),(0,.069,.161),(.121,.07,.153),(.181,.085,.105)],.058,.018,WEB)
    m.box((0,.075,.179),(.047,.031,.015),BUCKLE)
    m.box((0,.076,.194),(.031,.020,.007),METAL)
    m.box((0,.076,.201),(.022,.011,.0035),BUCKLE)
    # Back parachute rucksack with flap, seams and straps.
    m.tube([((0,-.047,-.177),.153,.085),((0,0,-.204),.184,.107),((0,.18,-.207),.184,.117),
            ((0,.326,-.207),.176,.092),((0,.387,-.184),.132,.071)],PACK,24,wrinkles=.022)
    m.line([(-.155,.266,-.259),(-.12,.216,-.322),(0,.191,-.332),(.12,.216,-.322),(.155,.266,-.259)],.008,PACK_EDGE)
    m.line([(-.177,.045,-.238),(-.174,.226,-.245),(-.148,.331,-.228)],.005,PACK_EDGE)
    m.line([(.177,.045,-.238),(.174,.226,-.245),(.148,.331,-.228)],.005,PACK_EDGE)
    for s in (-1,1):
        m.strap([(s*.081,-.027,-.26),(s*.094,.061,-.319),(s*.094,.24,-.322),(s*.081,.348,-.257)],.031,.012,WEB,(0,0,-1))
        m.box((s*.092,.18,-.332),(.024,.021,.008),BUCKLE)
    m.box((0,.266,-.325),(.046,.027,.006),PACK_EDGE)
    # Articulated arms; hands wrap straps in deployed pose, open in freefall.
    hands=[]
    for s in (-1,1):
        shoulder=(s*.213,.385,.001)
        if deployed: elbow=(s*.382,.498,.026);wrist=(s*.312,.804,.035);handend=(s*.305,.865,.036)
        else: elbow=(s*.480,.30,-.045);wrist=(s*.665,.460,.105);handend=(s*.725,.493,.124)
        a=mix(shoulder,elbow,.33); b=mix(shoulder,elbow,.72); c=mix(elbow,wrist,.34); d=mix(elbow,wrist,.8)
        m.tube([(shoulder,.104,.101),(a,.106,.099),(b,.090,.087),(elbow,.083,.083),
                (c,.076,.071),(d,.060,.057),(wrist,.049,.048)],JACKET,22,wrinkles=.055)
        m.tube([(mix(elbow,wrist,.84),.063,.060),(wrist,.053,.052),(mix(wrist,handend,.2),.047,.046)],CUFF,18)
        direction,u,v=frame(sub(handend,wrist))
        center=mix(wrist,handend,.72)
        # palm and fingers shaped into glove, fingers curl around invisible riser.
        m.sphere(center,(.045,.067,.033),GLOVE,16,12,orient=(u,direction,mul(v,-1)))
        for j in range(4):
            p=add(center,mul(u,(j-1.5)*.018))
            end=add(add(p,mul(direction,.045+(1-abs(j-1.5)/1.5)*.011)),mul(v,.018 if deployed else .006))
            m.tube([(add(p,mul(direction,.018)),.014,.014),(mix(p,end,.7),.013,.013),(end,.010,.011)],GLOVE,10)
        thumb=add(center,mul(u,-.035*s))
        m.tube([(thumb,.018,.017),(add(add(thumb,mul(u,-.018*s)),mul(direction,.02)),.016,.014),(add(add(thumb,mul(u,-.018*s)),mul(direction,.042)),.012,.012)],GLOVE,10)
        hands.append(center)
    # Trousers with tucked boots, ankles, soft knee folds and boot details.
    for s in (-1,1):
        hip=(s*.099,-.125,0)
        if deployed: knee=(s*.146,-.454,.035);ankle=(s*.179,-.772,-.023)
        else: knee=(s*.225,-.444,.060);ankle=(s*.310,-.681,-.150)
        a=mix(hip,knee,.32);b=mix(hip,knee,.72);c=mix(knee,ankle,.25);d=mix(knee,ankle,.64)
        m.tube([(hip,.114,.116),(a,.110,.111),(b,.091,.096),(knee,.082,.084),
                (c,.085,.084),(d,.065,.072),(mix(knee,ankle,.81),.055,.061)],TROUSER,22,wrinkles=.042)
        m.tube([(mix(knee,ankle,.70),.064,.068),(mix(knee,ankle,.79),.069,.068),
                (mix(knee,ankle,.93),.061,.066),(ankle,.059,.063)],BOOTS,20,wrinkles=.02)
        center=add(ankle,(0,-.044,.057))
        m.sphere(center,(.067,.064,.137),BOOTS,20,12)
        m.tube([(add(center,(0,-.062,0)),.064,.130),(add(center,(0,-.05,0)),.070,.135),(add(center,(0,-.041,0)),.067,.132)],SOLE,24)
        # Toe cap and boot laces.
        m.line([add(center,(-.048,.018,.060)),add(center,(0,.045,.092)),add(center,(.048,.018,.060))],.0035,CUFF)
        for i in range(3):
            p=add(ankle,(0,-.009+i*.025,.064-i*.007))
            m.line([add(p,(-.027,0,0)),add(p,(.027,.006,0))],.0035,STITCH)
        m.strap([(s*.13,-.063,.149),(s*.166,-.166,.098),(s*.17,-.21,-.02),(s*.141,-.16,-.102)],.043,.014,WEB)
    if deployed: canopy(m,hands)
    return m

def canopy(m,hands):
    # Scalloped round game canopy, sewn gores and reinforced circular vent.
    # Geometry only, not a technical parachute design.
    n=128; rings=16; gores=16; rim_y=3.39; radius=2.48
    rows=[]; cream=['CFCCB0','C6C3A7','D5CFB8','C9C6A9']; olive=['858B66','7F8760','929875','88906C']
    # Slight outward swell in each fabric gore. Opening near top intentionally visible.
    for j in range(rings):
        a=.105+(PI/2-.105)*j/(rings-1)
        row=[]
        for i in range(n):
            t=2*PI*i/n
            gorewave=.5-.5*math.cos(gores*t)
            r=radius*math.sin(a)*(1+.023*gorewave*math.sin(a))
            y=rim_y+1.85*math.cos(a)+.055*gorewave*math.sin(a)**5
            row.append(m.vert((r*math.cos(t),y,-r*math.sin(t))))
        rows.append(row)
    # cross on top contour points outward when traversal is top to rim and angle increases?
    # At theta=0, dr outward+down, tangent -z; tangent cross dr gives (-y? x negative).
    # Use radial progression then circumferential to orient exterior outward and up.
    for j in range(rings-1):
        for i in range(n):
            k=(i+1)%n;g=i//(n//gores)
            c=(olive if g%4==0 else cream)[g%4]
            a,b,d,e=rows[j][i],rows[j+1][i],rows[j+1][k],rows[j][k]
            m.quad(c,a,b,d,e)
            # separate inner face for underside, with darkened fabric and slight offset.
    # Interior copy offset inward, less illuminated color. No reliance on two-sided shader.
    inner=[]
    for row in rows:
        rr=[]
        for idx in row:
            x,y,z=m.v[idx-1]
            rr.append(m.vert((x*.997,y-.013,z*.997)))
        inner.append(rr)
    for j in range(rings-1):
        for i in range(n):
            k=(i+1)%n;g=i//(n//gores)
            c='777C5B' if g%4==0 else ('B9B696' if g%2 else 'C4BFA0')
            m.quad(c,inner[j][i],inner[j][k],inner[j+1][k],inner[j+1][i])
    # Ring bindings and vent rim. Thin edge stitching along every gore.
    for row,c in [(rows[0],'ABAB8B'),(rows[-1],'A8AB86')]:
        pts=[m.v[idx-1] for idx in row]
        m.line(pts+[pts[0]],.013,c,5)
    for g in range(gores):
        i=g*(n//gores)
        pts=[add(m.v[r[i]-1],(0,.005,0)) for r in rows]
        m.line(pts,.009,'A8AA8D',5)
    # Suspension cords, visible from above and below. Group into left/right shoulder risers.
    for i in range(gores*2):
        t=2*PI*i/(gores*2)
        r=radius*(1+.023*(.5-.5*math.cos(gores*t)))
        p=(r*math.cos(t),rim_y+.055*(.5-.5*math.cos(gores*t)),-r*math.sin(t))
        s=0 if p[0]<0 else 1
        h=hands[s]; join=(h[0]*1.41,h[1]+.42,.005)
        m.line([p,mix(p,join,.49),join],.0105,'B8B292',5)
    for s,h in zip((-1,1),hands):
        join=(h[0]*1.41,h[1]+.42,.005)
        m.strap([(s*.161,.433,-.13),h,join],.045,.020,WEB)
        m.box(add(h,(0,.075,0)),(.025,.024,.024),METAL)

if __name__=='__main__':
    out=Path(__file__).resolve().parent
    colors=set()
    for name,mode in [('PilotFreefall.obj',False),('PilotParachute.obj',True)]:
        m=pilot(mode);m.save(out/name);colors.update(m.f)
        fcount=sum(len(f) for f in m.f.values())
        print(name,len(m.v),'vertices',fcount,'triangles',(out/name).stat().st_size,'bytes')
        for fs in m.f.values():
            for a,b,c in fs:
                assert min(a,b,c)>0 and max(a,b,c)<=len(m.v)
                A,B,C=(m.v[i-1] for i in (a,b,c))
                normal=cross(sub(B,A),sub(C,A))
                assert dot(normal,normal)>1e-18,(name,A,B,C)
    material_blocks = ['newmtl C_'+c+'\nKd '+' '.join('%.5f'%(int(c[i:i+2],16)/255) for i in (0,2,4))+'\nKa 0.12 0.12 0.12\nKs 0.05 0.05 0.05\nNs 8' for c in sorted(colors)]
    (out/'Pilot.mtl').write_text('\n\n'.join(material_blocks)+'\n', encoding='ascii')
