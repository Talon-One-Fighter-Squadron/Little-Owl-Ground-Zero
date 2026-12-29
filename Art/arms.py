"""Fictional crew equipment, skinned to the same two grip sockets.
The separate latch, magazine, wheel and cradle pieces support local animation.
"""
from shapes import *

# All dimensions are on-screen art fittings in metres. Local zero is the pistol grip.
# Support hand, feed offset, barrel socket, forearm end, receiver width.
config={
 'Kite':(.215,.101,.473,.352,.058),
 'Heron':(.246,.103,.774,.475,.074),
 'Clove':(.300,.137,.446,.279,.084),
 'Kestrel':(.258,.105,.608,.418,.063),
 'Peregrine':(.334,.155,.800,.448,.089),
 'Condor':(0,.177,.835,.383,.097)}
from forge import *
def chassis(g,k,first_person=False,fore=None):
    if k=='Kestrel':
        from kestrel import rifle
        return rifle(g,first_person,fore)
    if k=='Clove':
        from clove import launcher
        return launcher(g,first_person,fore)
    if k=='Kite':
        from tern import rifle
        return rifle(g,first_person,fore)
    if k=='Heron':
        from heron import rifle
        return rifle(g,first_person,fore)
    from crew_arms import chassis as mounted
    return mounted(g,k,first_person,fore)

def mag(g,key):
    if key=='Kite':
        from tern import magazine
    elif key=='Heron':
        from heron import magazine
    elif key=='Kestrel':
        from kestrel import magazine
    elif key=='Clove':
        from clove import drum as magazine
    else:
        from crew_arms import mag as mounted
        return mounted(g,key)
    return magazine(g)

def hatch(g,eye=False):
    from peregrine_optic import fit
    from section_arms import cast,pad,plate,pin,m
    from peregrine import OXIDE,SHELL
    fit(g,eye)
    # One pivot local to the front knuckle. The skirt narrows behind
    # the feed opening. Its rolled shoulder carries the rail, not the box.
    if not g.mid:
        pad(g,BLACK,(0,3,-96),(63,27,191))
        return
    if not g.hi:
        cast(g,OXIDE,[(-201,-9,3,51,3),(-169,-12,17,63,6),
                      (-82,-12,17,63,6),(-68,-12,14,77,5),
                      (-34,-12,13,77,5),(-8,-9,10,54,5)])
        g.rod(BLACK,(-.036,0,0),(.036,0,0),.009,8)
        return
    # Drawn steel shell, almost flat along the rear. The top rolls into
    # the sides with a small radius, then turns under at the leading edge.
    rows=[(-203,-9,1,48,3),(-201,-11,4,53,4),(-189,-11.5,9,60,5),
          (-180,-11.5,13,62,6),(-161,-11.5,16,62,7),
          (-91,-11.5,16,62,7),(-79,-11.5,15.6,64,6),
          (-70,-10,14,73,6),(-64,-10,13,76,6),
          (-33,-10,13,76,6),(-26,-10,12,73,6),
          (-19,-10,11,64,6),(-12,-9,10,55,5),(-6,-7,8,51,5)]
    prev=None
    for z,base,top,width,radius in rows:
        w=width/2
        ring=[(w-1.6,base),(w,base+1.6)]
        for sign in (1,-1):
            for i in range(5):
                a=(i+(0 if sign==1 else 4))*pi/8
                ring.append((sign*(w-radius)+radius*cos(a),top-radius+radius*sin(a)))
        ring.extend([(-w,base+1.6),(-w+1.6,base)])
        ring=[m((x,y,z)) for x,y in ring]
        if prev is None:g.face(OXIDE,ring[::-1])
        else:
            for i in range(len(ring)):
                g.face(OXIDE if i!=0 else BLACK,[prev[i-1],prev[i],ring[i],ring[i-1]])
        prev=ring
    g.face(OXIDE,prev)
    # Independent overlapping lower lip, sprung keeper and a rear catch.
    cast(g,BLACK,[(-203,-11,-8,47,1),(-189,-12,-8,65,1),
                  (-87,-12,-8,65,1),(-77,-11,-8,66,1)])
    cast(g,BLACK,[(-183,11,16.2,27,1.7),(-164,13,18,39,2),
                  (-87,13,18,39,2),(-55,9,16.9,33,2),(-43,10,16,26,1)])
    cast(g,BLACK,[(-207,-8,-2,26,1),(-205,-10,2,33,2),
                  (-198,-9,5,34,2),(-194,-8,6,31,2)])
    for y in (-6,-3.4,-.8):
        pad(g,OXIDE,(0,y,-206.85),(22,1.1,1.9),.4)
    for s in (-1,1):
        # Rear ears, side latch and impressed strap along the flank.
        plate(g,BLACK,[(-195,-9),(-191,1),(-181,6),(-98,8),
                       (-85,3),(-83,-3),(-94,-9)],2.3,s*30.6)
        plate(g,OXIDE,[(-183,-7),(-180,2),(-172,4),(-100,5),
                       (-94,0),(-97,-6)],1.7,s*31.6)
        plate(g,BLACK,[(-202,-9),(-202,-1),(-192,6),(-183,6),
                       (-180,-8)],5,s*28.5)
        pin(g,s*31.5,-2,-192,3.8,eye)
        for z in (-161,-104):
            g.rod(BLACK,m((s*32,-.9,z)),m((s*34.3,-.9,z)),.0039,10,end=.0034)
        if eye:
            g.tube(FE,[m((s*34,y,z)) for z,y in ((-161,-1),(-165,0),(-165,3),
                (-162,4),(-104,4),(-100,2.7),(-100,0),(-103,-1),(-161,-1))],.00072,6)
            pad(g,BLACK,(s*34,1,-133),(2.5,7,4),.65)
        # Rounded guide ears over the tray opening, with a turned hem.
        plate(g,BLACK,[(-74,-10),(-73,6),(-67,9),(-32,9),(-27,5),
                       (-27,-10)],4.5,s*37.4)
        plate(g,OXIDE,[(-72,-9),(-71,5),(-67,7),(-34,7),(-30,4),
                       (-30,-9)],2,s*39.4)
        for z in (-70,-32):
            pad(g,OXIDE,(s*39,-4,z),(4.5,20,4.3),1.25)
        if eye:
            pad(g,BLACK,(s*40.15,-8.6,-51),(1.25,1.5,34),.42)
            pad(g,FE,(s*19.9,16,-128),(2,1.35,75),.55)
            g.tube(FE,[m((s*31.7,-3,-25)),m((s*31.7,-3,-8)),m((s*31.7,0,0))],.00085,6)
    # A pair of radiused knuckles straddle the central fixed yoke.
    g.rod(BLACK,(-.036,0,0),(.036,0,0),.0045,14)
    for s in (-1,1):
        plate(g,OXIDE,[(-23,-7),(-22,9),(-2,9),(5,6),(7,0),
                       (3,-7)],11,s*22)
        g.rod(OXIDE,m((s*16,0,0)),m((s*28.5,0,0)),.009,16)
        g.rod(FE,m((s*28,0,0)),m((s*30,0,0)),.0067,12)
        pin(g,s*36.3,0,0,4,eye)
    if eye:
        # The reverse face actually comes into view at full lift.
        # Recessed follower channel with paired shoes and a transverse cam.
        cast(g,RUB,[(-184,-12.1,-9,30,1),(-156,-12.1,-9,43,1),
                    (-85,-12.1,-9,43,1),(-78,-11.6,-8,36,1)])
        for s in (-1,1):
            pad(g,OXIDE,(s*17.5,-12,-126),(5,2.2,93),.8)
            pad(g,FE,(s*16,-12,-43),(4,5,36),1)
            pad(g,BLACK,(s*16,-12.5,-54),(7,5.8,11),1.1)
        g.bar(FE,m((-13,-12.5,-156)),m((12,-12.5,-82)),.006,.0019,.0006)
        pad(g,OXIDE,(0,-11,-31),(51,4,10),1)
        for z in (-165,-94):
            g.rod(BLACK,m((0,-12,z)),m((0,-13.6,z)),.005,12)

def weapons():
    from tern import latch
    items={'Feed':hatch,'TernLatch':latch}
    for name in config:
        items[name]=lambda g,k=name:chassis(g,k)
        items[name+'Mag']=lambda g,k=name:mag(g,k)
    return items
