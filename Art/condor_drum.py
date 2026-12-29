"""Condor ammunition drum. The two receivers share this single model.

The cylindrical housing is flattened under the saddle. Both handles are
centred at (0,4,-85) mm and the rear of the shell is at -49 mm.
"""
from math import pi
import numpy as np
from shapes import OD, BLACK, FE, EDGE, RUB
from forge import spin

STEEL, GRIP = 36, 37


def _housing(g,eye):
    n=36 if eye and g.hi else 18 if g.hi else 8
    # Cross-section runs from the flat sole, around the crown, to the
    # opposite foot. Keep whole rings even where the radius changes.
    a=np.linspace(-.84,pi+.84,n)
    radial=np.column_stack((np.cos(a),np.sin(a),np.zeros(n)))
    rim=[(-48,44,FE),(-48,54,OD),(-51,56,BLACK),(-51,62,STEEL),
         (-48,65,FE),(-43,65,STEEL),(-42,63,OD),(-33,63,OD),
         (-32,65,STEEL),(-29,65,OD),(-28,63,STEEL),
         (28,63,OD),(29,65,STEEL),(32,65,OD),(33,63,STEEL),
         (43,63,OD),(44,65,STEEL),(48,65,STEEL),(50,61,OD)]
    if not eye:
        rim=[rim[i] for i in (0,2,3,5,7,8,10,11,13,14,16,18)]
    if not g.hi:
        rim=[(-49,59,BLACK),(-45,65,STEEL),(-39,63,OD),
             (39,63,OD),(45,65,STEEL),(49,59,OD)]
    def cap(col,row):
        # The flat across the bottom interrupts the circular profile.
        # Fan about the axle so that rear and front faces stay convex.
        for j in range(len(row)):
            g.face(col,[(0,0,row[j,2]),row[j-1],row[j]])
    last=None
    for z,r,c in rim:
        ring=radial*r+(0,0,z)
        ring[[0,-1],1]=-49
        # Preserve the round, recessed rear plate before flattening.
        if g.hi and r<55:ring[[0,-1],1]=-r*.78
        ring*=.001
        if last is None:
            cap(c,ring[::-1])
        else:
            dz=z-z0
            dr=r-r0
            normal=(radial*dz+(0,0,-dr))/np.hypot(dz,dr)
            for j in range(n-1):
                g.face(c,[last[j],last[j+1],ring[j+1],ring[j]],
                       [normal[j],normal[j+1],normal[j+1],normal[j]])
            g.face(c,[last[-1],last[0],ring[0],ring[-1]])
        last=ring
        z0,r0=z,r
    cap(OD,last)


def _face(g,eye):
    # Sunk circular pressings on a rolled cover. The dished walls carry
    # a narrow highlight on one side and a dark lip on the opposite side.
    n=8 if eye else 4
    for i in range(6):
        a=i*pi/3
        t=np.linspace(a-pi/6,a+pi/6,n+1)
        outer=np.column_stack((np.cos(t),np.sin(t),np.zeros(n+1)))*.044
        center=outer[n//2]*.67
        radial=[.85,.67,.39,0] if eye else [.66,0]
        edge=np.vstack([outer,np.outer(radial,outer[-1]),np.outer(radial[-2::-1],outer[0])])
        axis=edge-center
        axis/=np.linalg.norm(axis,axis=1)[:,None]
        last=edge+(0,.003,-.049)
        rings=[(-49,7.4,OD),(-50,6.4,STEEL),(-48.3,4.8,BLACK)] if eye else [
            (-49,7.3,OD),(-48.3,5.3,BLACK)]
        for z,r,col in rings:
            ring=center+axis*(r*.001)+(0,.003,z*.001)
            for j in range(len(ring)):
                g.face(col,[last[j-1],ring[j-1],ring[j],last[j]])
            last=ring
        g.face(RUB,last[::-1])
    if not eye:
        g.rod(FE,(0,0,-.052),(0,0,-.048),.0135,10)
        return
    spin(g,[(-.055,.0075,BLACK),(-.054,.0115,FE),(-.052,.0115,STEEL),
            (-.051,.015,OD),(-.048,.016,OD)],y=0,n=18)
    for i in range(6):
        a=i*pi/3+pi/6
        x,y=.030*np.cos(a),.030*np.sin(a)+.003
        g.rod(BLACK,(x,y,-.048),(x,y,-.050),.0025,8)
        g.rod(EDGE,(x,y,-.0498),(x,y,-.0505),.0017,6)
    # Two arc-shaped stampings above and below the hub.
    for side in (-1,1):
        for angle in (-.82,.82):
            t=np.linspace(angle-.22,angle+.22,7)
            rays=np.column_stack((np.sin(t),np.cos(t),np.zeros(len(t))))*side
            for j in range(6):
                u,v=rays[j:j+2]
                g.face(BLACK,[u*.038+(0,.003,-.0493),u*.041+(0,.003,-.0493),
                              v*.041+(0,.003,-.0493),v*.038+(0,.003,-.0493)])


def _handle(g,eye):
    if not g.hi:
        for y in (-.038,.046):
            g.box(FE,(0,y,-.066),(.013,.010,.044))
        g.box(BLACK,(0,.004,-.085),(.018,.094,.017))
        return
    # Bend both mounting arms into one continuous handle, with no blunt
    # caps or visible intersections at the two corners.
    line=np.array([(-38,-48),(-38,-73),(-36,-80),(-31,-84),(-26,-85),
                   (34,-85),(39,-84),(44,-80),(46,-73),(46,-48)])*.001
    if not eye:line=line[[0,1,3,6,8,9]]
    n=12 if eye else 7
    t=np.arange(n)*(2*pi/n)
    last=None
    for j,p in enumerate(line):
        dy,dz=line[min(j+1,len(line)-1)]-line[max(0,j-1)]
        scale=np.sin(t)/np.hypot(dy,dz)
        normals=np.column_stack((np.cos(t),dz*scale,-dy*scale))
        ring=(0,p[0],p[1])+normals*.0065
        if last is not None:
            for k in range(n):
                g.face(FE,[last[k-1],last[k],ring[k],ring[k-1]],
                       [prev[k-1],prev[k],normals[k],normals[k-1]])
        last,prev=ring,normals
    g.rod(GRIP,(0,-.030,-.085),(0,.038,-.085),.010,16 if eye else 8)
    for y in (-.038,.046):
        g.box(STEEL,(0,y,-.051),(.031,.015,.008),edge=.002 if eye else 0)
        if eye:
            for x in (-.011,.011):
                g.rod(EDGE,(x,y,-.054),(x,y,-.056),.0031,8)
                g.rod(BLACK,(x,y,-.0558),(x,y,-.0564),.0016,6)
    if eye:
        for y in (-.031,.036):
            g.rod(BLACK,(0,y,-.085),(0,y+.003,-.085),.0107,14)
        for j in range(5):
            y=-.024+j*.014
            g.rod(RUB,(0,y,-.085),(0,y+.001,-.085),.01035,14,cap=False)


def drum(g,eye=False):
    if not g.mid:
        p=[(-53,-49),(53,-49),(62,13),(33,58),(-33,58),(-62,13)]
        rear=np.array([(x,y,-49) for x,y in p])*.001
        front=rear+(0,0,.098)
        g.face(OD,rear[::-1])
        g.face(OD,front)
        for i in range(len(p)):
            g.face(OD,[rear[i-1],rear[i],front[i],front[i-1]])
        return
    _housing(g,eye)
    _handle(g,eye)
    if not g.hi:return
    _face(g,eye)
    for side in (-1,1):
        g.box(BLACK,(.056*side,-.039,0),(.006,.019,.080))
        g.box(STEEL,(.058*side,-.038,0),(.005,.011,.076))
        if eye:
            for z in (-.027,.027):
                g.rod(FE,(.058*side,-.038,z),(.062*side,-.038,z),.0035,8)
                g.rod(RUB,(.061*side,-.038,z),(.0624*side,-.038,z),.0017,6)
