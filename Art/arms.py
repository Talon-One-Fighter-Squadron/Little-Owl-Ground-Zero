"""Fictional crew equipment, skinned to the same two grip sockets.
The separate latch, magazine, wheel and cradle pieces support local animation.
"""
from shapes import *

# All dimensions are on-screen art fittings in metres. Local zero is the pistol grip.
# Support hand, feed offset, barrel socket, forearm end, receiver width.
config={
 'Kite':(.215,.101,.473,.352,.058),
 'Heron':(.246,.103,.774,.475,.074),
 'Clove':(.281,.124,.446,.279,.084),
 'Kestrel':(.258,.105,.608,.418,.063),
 'Peregrine':(.194,.112,.724,.448,.089),
 'Condor':(.194,.113,.755,.383,.097)}
from forge import *
def chassis(g,k):
    left,_,tip,nose,w=config[k]
    paint=OD if k in ('Kite','Kestrel','Clove','Condor') else FE
    if not g.mid:
        # Keep muzzle, both hand positions and a sight silhouette at distance.
        g.box(BLACK,(0,.056,-.114),(.039,.097,.17),(-2.5,0,0))
        g.box(paint,(0,.099,.061),(w,.096,.24))
        g.box(FE,(0,.108,(.16+nose)*.5),(w*.87,.064,nose-.16))
        g.box(BLACK,(0,.107,(nose+tip)*.5),(.049 if k=='Clove' else .028,.031,tip-nose))
        g.box(BLACK,(0,.192,.061),(.043,.077,.259 if k=='Heron' else .092))
        for j in [0,left]:
            x=-.111 if j and k in ('Peregrine','Condor') else -.075 if j and k=='Clove' else 0
            g.box(BLACK,(x,.018,j),(.033,.124,.038))
            if x:g.box(FE,(x*.5,.084,j),(-x,.02,.04))
        return
    # The butt and its guides travel as one rigid assembly. Seat them just
    # below the receiver centre. Preserve straight rods and round fasteners.
    from support import part
    from shapes import turn
    sink=.024 if k=='Clove' else .016
    part(g,lambda o:heel(o,k,paint),(0,-sink,0),turn(-2.5,0,0))
    handle(g,0,0,False)
    if k=='Clove':
        # Offset the front grip so the elbow and glove can clear the drum.
        from support import part
        part(g,lambda x:handle(x,0,0,True),(-.075,.017,left))
        g.box(FE,(-.04,.071,left-.01),(.105,.027,.049),edge=.005)
        if g.hi:
            screw(g,-.093,.07,left-.011,.0075)
            g.box(BLACK,(-.048,.086,left),(.029,.02,.032),edge=.003)
    elif k in ('Condor','Peregrine'):
        # Offset grab handle beside the saddle, keeping the wrist clear of
        # the post and the folding cover throughout the elevation arc.
        from support import part
        part(g,lambda x:handle(x,0,0,True),(-.111,.017,left))
        g.box(FE,(-.075,.083,left),(.104,.024,.056),edge=.004)
        g.box(BLACK,(-.052,.089,left),(.025,.038,.069),edge=.003)
        if g.hi:
            for z in [-.021,.021]:screw(g,-.064,.089,left+z,.006)
    else:handle(g,left,.017,True)
    casting(g,k,w,paint)
    guard(g,k,w,nose,paint)
    front(g,k,nose,tip)
    # The base and the sight share their animation transform at every LOD.
    g.box(BLACK,(0,.151,.031),(.044,.014,.090),edge=.002)
    part(g,lambda o:optic(o,k),(0,.008,0))

def mag(g,key):
    if key=='Clove':
        if not g.mid:
            g.rod(OD,(0,0,-.057),(0,0,.061),.091,10)
            return
        spin(g,[(-.059,.079,FE),(-.054,.098,BLACK),(-.047,.098,EDGE),(-.043,.094,BLACK),
                (-.034,.091,OD),(.035,.091,OD),(.041,.094,BLACK),(.045,.098,FE),
                (.052,.098,BLACK),(.056,.088,EDGE),(.056,.078,FE),(.05,.074,BLACK)],y=0,n=26)
        g.rod(EDGE,(0,0,.049),(0,0,.063),.028,14)
        if g.hi:
            g.rod(BLACK,(0,0,.052),(0,0,.065),.019,12)
            for i in range(10):
                t=i*pi/5
                x=.087*cos(t);y=.087*sin(t)
                g.rod(FE,(x,y,-.042),(x,y,.04),.01,9)
                g.rod(BLACK,(x*.693,y*.693,.05),(x*.693,y*.693,.054),.016,11)
                g.rod(OD,(x*.693,y*.693,.053),(x*.693,y*.693,.0543),.012,8)
                if i in [0,6]:
                    g.box(OCHRE,(x*1.11,y*1.11,-.017),(.002,.008,.027),(0,0,36*i))
        return
    if key in ('Peregrine','Condor'): 
        bag=key=='Peregrine'
        g.box(CANVAS if bag else FE,Z,(.128,.137,.118),edge=.014 if bag else .007)
        if not g.mid:return
        g.box(WEB if bag else BLACK,(0,.049,0),(.138,.033,.125),edge=.006)
        g.box(BIND if bag else BLACK,(0,-.06,0),(.136,.019,.124),edge=.004)
        g.bar(FE,(-.028,.045,0),(-.088,.064,0),.058,.02,.003)
        if g.hi:
            if bag:
                for side in (-1,1):
                    slot(g,12,side,.0644,-.044,.044,-.039,.03)
                    for z in [-.041,.041]:
                        g.box(BIND,(side*.065,-.002,z),(.007,.128,.015),edge=.0015)
                        g.box(FE,(side*.069,.037,z),(.006,.012,.022),edge=.0015)
                g.box(RUB,(0,.002,-.06),(.038,.043,.006),edge=.003)
                g.box(EDGE,(0,.015,-.064),(.032,.005,.004))
            else:
                for x in [-.066,.066]:
                    g.box(BLACK,(x,0,.027),(.004,.085,.013))
                    g.box(BLACK,(x,.015,-.017),(.004,.041,.052),edge=.002)
                    for j in range(5):
                        g.box(OCHRE if j<2 else FE,(x*1.042,.023,-.032+j*.007),(.003,.016,.004))
                for j in range(4):
                    g.box(BLACK,(-.066,-.019-j*.008,-.015),(.005,.005,.054))
            g.ribbon(BIND,[(.015,.069,-.008),(-.022,.099,-.008),(-.052,.099,-.008),(-.089,.065,-.008)],.031,axis=(0,0,1),thick=.012)
            for i in range(6):
                x=.008-.0175*i;y=.072+.028*math.sin(i*math.pi/6)
                g.rod(BRASS if bag else EDGE,(x,y,-.041),(x,y,.023),.0068,9)
                g.rod(BLACK,(x,y,.023),(x,y,.041),.006,7,end=.002)
                g.rod(FE,(x,y,-.017),(x,y,.007),.008,7)
                g.box(BLACK,(x,y+.005,-.005),(.018,.006,.019))
        return
    if key=='Heron':
        g.box(FE,Z,(.054,.138,.091),(-3,0,0),.007)
        if g.mid:
            g.box(BLACK,(0,-.064,.003),(.059,.015,.096),(-3,0,0),.003)
            if g.hi:
                for s in [-1,1]:
                    for z in [-.025,-.004,.017]:
                        g.box(BLACK,(.027*s,-.019,z),(.005,.077,.01),(-3,0,0),.002)
                    for i in range(3):
                        screw(g,.0274*s,-.012-.017*i,.031,.003,RUB)
        return
    if not g.mid:
        g.box(BLACK,Z,(.037,.16,.07))
        return
    # Lenticular front. Ribs follow the curve. The forward face clears the glove.
    r=turn(90,0,0)
    sections=[(-.075,.036,.072,0,.004),(-.016,.036,.072,0,.004),
              (.026,.037,.074,.003,.005),(.063,.039,.075,.012,.006),(.095,.038,.076,.026,.006)]
    g.form(OD if key=='Kestrel' else BLACK,Z,sections,r)
    g.box(RUB,(0,-.098,.027),(.043,.014,.083),(-3,0,0),.003)
    if g.hi:
        for sign in (-1,1):
            for offset in [-.026,-.012,.025]:
                pts=[(.018*sign,.021,offset),(.019*sign,-.028,.004+offset),
                    (.020*sign,-.062,.012+offset),(.02*sign,-.094,.025+offset)]
                for a,b in zip(pts,pts[1:]):g.bar(FE,a,b,.003,.006)
            g.box(RUB,(.019*sign,-.027,.012),(.005,.074,.014),(-13,0,0),.002)
            for j in range(4):
                g.box(BRASS if j%2==0 else FE,(.022*sign,-.034-.007*j,.013+j*.0016),(.001,.004,.008),(-13,0,0))
def hatch(g):
    # The origin sits on the hinge and this part rotates for belt changes.
    if not g.mid:
        g.box(FE,(0,.008,-.093),(.082,.024,.186))
        return
    hull(g,BLACK,[(-.197,-.006,.008,.05,.004),(-.187,-.012,.02,.084,.009),
                  (-.058,-.011,.026,.084,.006),(-.006,-.009,.017,.074,.006)])
    g.rod(FE,(-.05,.002,0),(.05,.002,0),.012,12)
    if g.hi:
        for s in (-1,1):
            screw(g,s*.05,.002,0,.008)
            slot(g,15,s,.04245,-.174,-.067,-.003,.012)
            g.box(FE,(s*.039,.014,-.122),(.007,.006,.118),edge=.002)
        g.box(OD,(0,.005,-.19),(.056,.021,.028),edge=.003)
        g.rod(EDGE,(-.027,.011,-.204),(.027,.011,-.204),.005,9)
        g.box(FE,(0,.019,-.128),(.049,.01,.112),edge=.003)
        for i in range(6):g.box(BLACK,(0,.024,-.087-.015*i),(.049,.003,.008))
def weapons():
    items={'Feed':hatch}
    for name in config:
        items[name]=lambda g,k=name:chassis(g,k)
        items[name+'Mag']=lambda g,k=name:mag(g,k)
    return items
