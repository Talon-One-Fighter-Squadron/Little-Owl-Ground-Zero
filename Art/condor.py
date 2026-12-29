"""Twin Condor. The gunner carries the head, the loader the existing folding bogie.
The bore axes straddle the wheel pivot. Both drums use one shared mesh.
All local coordinates are millimetres relative to the right spade grip.
"""
from math import sin,cos,pi
from shapes import BLACK,FE,EDGE,OD,WEB,RUB,AL,STONE,turn,Z
from forge import hull,spin

def p(a):
    return tuple(x*.001 for x in a)

def block(g,c,a,d,e=0,r=Z):
    g.box(c,p(a),p(d),r,e*.001 if g.hi else 0)

def rod(g,c,a,b,r,n=10,end=None):
    g.rod(c,p(a),p(b),r*.001,n,end=None if end is None else end*.001)

def bar(g,c,a,b,w,d=None):
    g.bar(c,p(a),p(b),w*.001,(w if d is None else d)*.001)

def sleeve(g,x,y,rings,n=16):
    spin(g,[(z*.001,r*.001,m) for z,r,m in rings],y*.001,x*.001,n=n)

def rib(g,c,x,y,z,r,w,h,n):
    # An annulus without a fan across the line of sight.
    spin(g,[(z,r,c),(z+h,r,c),(z+h,r-w,c),(z,r-w,c),(z,r,c)],
         y,x,n=n,front=False,back=False)

def guard(g,s,x,eye):
    # Formed, flanged wings. The step below the barrel leaves room for the
    # trunnions. One uninterrupted outer edge runs to the folded return.
    cx=x+s*114
    if not g.mid:
        block(g,OD,(cx,96,317),(148,265,10))
        return
    def point(a,b,z):
        return p((cx+s*a,b,z-abs(a+81)*.14+(b-100)*.064))
    def plate(points,c):
        outline=points if s>0 else points[::-1]
        back=[point(a,b,315) for a,b in outline]
        front=[point(a,b,323) for a,b in outline]
        g.face(c,front)
        g.face(c,back[::-1])
        for i in range(len(back)):
            g.face(BLACK,[back[i-1],back[i],front[i],front[i-1]])
    plate([(-75,28),(74,28),(74,236),(65,246),(-68,246),(-75,239)],OD)
    plate([(-43,28),(-22,-51),(66,-51),(74,-43),(74,28)],OD)
    # A jointed link with a recessed hub at both ends.
    bar(g,BLACK,(x+s*12,77,227),(cx+s*6,77,291),22,30)
    if not g.hi:return
    g.bar(FE,point(70,-43,313),point(70,231,313),.007,.006)
    g.bar(FE,point(-65,241,313),point(64,241,313),.009,.005)
    g.bar(BLACK,point(-69,36,313),point(-69,235,313),.006,.006)
    g.bar(FE,point(-46,46,305),point(26,161,305),.024,.011)
    g.bar(OD,point(-45,51,299),point(23,159,299),.014,.005)
    g.bar(FE,point(-26,78,302),point(30,-27,302),.021,.015)
    g.bar(OD,point(-22,76,293),point(27,-22,293),.010,.008)
    g.bar(FE,point(-39,54,302),p((x+s*22,67,254)),.042,.027)
    g.bar(FE,point(35,166,308),point(37,-27,308),.009,.005)
    for a,b in [(-43,52),(26,161),(30,-26),(-14,93)]:
        pos=point(a,b,292)
        g.rod(BLACK,pos,point(a,b,316),.010,10)
        g.rod(EDGE,pos,point(a,b,288),.0065,6)
    if eye:
        for a,b in [(-59,231),(57,231),(57,-37),(-59,102),(57,61)]:
            g.rod(BLACK,point(a,b,316),point(a,b,312),.0047,9)
            g.rod(FE,point(a,b,312),point(a,b,310),.0032,6)
        for a,b,c,d in [(-66,245,64,245),(73,232,73,-39),(-74,230,-74,36)]:
            g.bar(EDGE,point(a,b,314),point(c,d,314),.0015,.002)
        g.bar(BLACK,point(-12,-45,311),point(54,-45,311),.008,.008)

def receiver(g,x,s,eye):
    # Shallow cast channel, two stepped rails and a circular rear buffer.
    hull(g,FE,[(.059,.057,.109,.062,.008),(.074,.049,.123,.078,.009),
        (.212,.049,.124,.078,.009),(.244,.054,.133,.081,.009),
        (.284,.065,.145,.080,.009),(.295,.071,.143,.074,.007)],x*.001)
    block(g,BLACK,(x,129,168),(65,18,107),3)
    block(g,FE,(x,141,175),(73,10,80),3)
    block(g,BLACK,(x,61,142),(87,15,149),2)
    sleeve(g,x,97,[(35,19,BLACK),(39,24,FE),(58,26,BLACK),(70,31,FE)],12)
    if not g.hi:return
    for k in (-1,1):
        u=x+k*41
        block(g,BLACK,(u,96,163),(7,39,184),1.5)
        block(g,OD,(u+k*4,103,170),(5,13,184),1)
        block(g,FE,(u+k*5,81,165),(8,8,160),1)
        block(g,RUB,(u+k*4,92,153),(3,7,105))
        rod(g,EDGE,(u+k*6,92,85),(u+k*6,92,170),2.7,7)
        block(g,FE,(u+k*7,92,91),(8,23,23),1)
        for z in (91,220):
            rod(g,BLACK,(u,94,z),(u+k*13,94,z),6.7,7)
            rod(g,EDGE,(u+k*13,94,z),(u+k*15,94,z),4.1,6)
    sleeve(g,x,97,[(24,10,BLACK),(28,13,EDGE),(29,20,BLACK),(37,20,FE)],16)
    block(g,OD,(x,50,132),(77,14,94),2.7)
    block(g,RUB,(x,42,131),(48,4,56))
    if eye:
        for j in range(10):
            t=j*pi/5
            block(g,BLACK,(x+20*sin(t),97+20*cos(t),33),(5,5,10),.8,(0,0,-j*36))
        for k in (-1,1):
            block(g,BLACK,(x+32*k,117,89),(11,16,49),2)
            rod(g,FE,(x+32*k,117,58),(x+32*k,117,87),5,9)
            rod(g,EDGE,(x+32*k,117,56),(x+32*k,117,60),3,6)
            block(g,FE,(x+28*k,140,135),(14,21,17),3)
            rod(g,BLACK,(x+28*k,139,122),(x+28*k,139,136),5,10)
        block(g,FE,(x,128,80),(45,13,58),3)
        block(g,RUB,(x,134,79),(23,3,37),1)
        for i in range(4):block(g,FE,(x,136,67+8*i),(20,2,3))
        sleeve(g,x,97,[(22,6,BLACK),(23,9,FE),(25,9,EDGE)],10)
        block(g,RUB,(x,97,21.8),(10,2,1),r=(0,0,26))
        rod(g,BLACK,(x+s*53,101,136),(x+s*72,114,140),5,9)
        rod(g,FE,(x+s*72,114,140),(x+s*86,114,140),8,12)
        rod(g,BLACK,(x+s*86,114,140),(x+s*90,114,140),9,12)

def tube(g,s,eye):
    x=-80+s*79
    if not g.mid:
        block(g,FE,(x,91,195),(84,82,254))
        block(g,BLACK,(x,107,409),(54,54,194))
        block(g,BLACK,(x,107,669),(24,24,330))
        guard(g,s,x,eye)
        return
    receiver(g,x,s,eye)
    guard(g,s,x,eye)
    sleeve(g,x,107,[(271,39,BLACK),(293,39,FE),(303,28,BLACK),
            (320,27,BLACK),(324,18,RUB),(491,18,BLACK),(495,31,FE),
            (550,28,FE),(567,16,BLACK),(806,13,BLACK),
            (811,16,FE),(835,15,BLACK),(835,10,EDGE),(815,10,RUB)],22 if eye else 12)
    for k in (-1,1):
        block(g,OD,(x+k*30,97,405),(9,40,194),2)
    if not g.hi:return
    for k in (-1,1):
        block(g,FE,(x+k*29,78,402),(14,6,185),1)
        block(g,FE,(x+k*29,117,406),(13,6,179),1)
        rod(g,BLACK,(x+k*24,70,294),(x+k*24,70,500),7,8)
        for z in range(342,490,31):
            block(g,RUB,(x+k*34.6,97,z),(1.6,13,22),1)
    if eye:
        count=13*13
        for j in range(count+1):
            a=j*2*pi/13
            here=p((x+24*cos(a),107+24*sin(a),324+167*j/count))
            if j:g.rod(EDGE,last,here,.0043,6,cap=False)
            last=here
        for z in (328,490,571,786):
            rod(g,FE,(x,107,z),(x,107,z+6),30 if z<560 else 18,16)
        for j in range(3):
            block(g,RUB,(x,137-1.2*j,505+16*j),(11,4,9),1)
    else:
        for j in range(8):
            z=328+j*21
            rod(g,EDGE,(x,107,z),(x,107,z+10),26,7)
    for k in (-1,1):
        block(g,RUB,(x+28*k,107,524),(4,16,43),1)
        for j in range(4):
            block(g,FE,(x+29*k,107,508+j*10),(4,17,4))
    block(g,BLACK,(x,73,516),(45,15,53),3)
    rod(g,BLACK,(x,107,766),(x,107,783),15,12)

def rings(g,eye):
    # Keep the inner circle open. The UI supplies the centre aiming point.
    bar(g,BLACK,(-80,58,145),(-80,208,84),14,12)
    if not g.mid:return
    for s in (-1,1):
        bar(g,FE,(-80,187,92),(-80+25*s,213,83),6,5)
    rib(g,BLACK,-.080,.242,.081,.046,.0035,.008,42 if eye else 24)
    if not g.hi:return
    rib(g,FE,-.080,.242,.082,.024,.0017,.004,34 if eye else 16)
    for j in range(8):
        a=pi*j/4
        def ray(r):return (-80+r*sin(a),242+r*cos(a),84)
        rod(g,BLACK,ray(24),ray(44),.85,5)
    if eye:
        rib(g,EDGE,-.080,.242,.0807,.046,.0008,.0006,48)
        for j in range(4):
            a=j*pi/2
            rod(g,FE,(-80+24*sin(a),242+24*cos(a),84),
                (-80+17*sin(a),242+17*cos(a),84),.91,6)

def chassis(g,key,first_person=False,fore=None):
    from condor_controls import controls
    controls(g,first_person)
    for side in (-1,1):
        tube(g,side,first_person)
    rings(g,first_person)


def mag(g,key):
    from condor_drum import drum
    drum(g)