"""Hard-surface art tools. Low, medium and high meshes share grip and action sockets."""
from shapes import *
names=['Kite','Heron','Clove','Kestrel','Peregrine','Condor']
def rect(g,x0,x1,z0,z1,y0,y1,m,e=.002):
    g.box(m,((x0+x1)*.5,(y0+y1)*.5,(z0+z1)*.5),(x1-x0,y1-y0,z1-z0),edge=e)
def rail(g,begin,end,y,count,w=.036,x=0,metal=FE):
    rect(g,x-w*.38,x+w*.38,begin,end,y,y+.009,BLACK)
    if g.hi:
        pitch=(end-begin)/count
        for i in range(count):
            z=begin+pitch*i
            rect(g,x-w*.5,x+w*.5,z,z+pitch*.62,y+.007,y+.013,metal,0)
    else:rect(g,x-w*.5,x+w*.5,begin,end,y+.007,y+.012,metal,0)
def hull(g,color,rows,x=0):
    g.form(color,(x,0,0),[(z,w,hi-lo,(hi+lo)*.5,ch) for z,lo,hi,w,ch in rows])
def slot(g,index,sign,x,z0,z1,y0,y1):
    # A flat UV patch lives on its parent panel. Winding and reading direction
    # change together on the opposite side.
    xx=sign*x
    if sign>0:z0,z1=z1,z0
    g.face(16+index,[(xx,y0,z0),(xx,y0,z1),(xx,y1,z1),(xx,y1,z0)],uv=[(1,0),(0,0),(0,1),(1,1)])
def screw(g,x,y,z,r=.0043,m=EDGE,n=7):
    s=1 if x>0 else -1
    a=np.array((x,y,z))
    ring=np.array([(0,r*cos(t*2*pi/n),r*sin(t*2*pi/n)) for t in range(n)])[::s]
    g.face(m,ring+a)
    if g.hi:
        k=a+np.array((s*.0005,0,0))
        g.face(RUB,ring*.49+k)
def profile(g,pts,col,w,x=0,face=None):
    # A convex cast or trimmed plate in the side elevation. Points are Z,Y.
    p=list(pts)
    area=sum(z*y1-y*z1 for (z,y),(z1,y1) in zip(p[-1:]+p[:-1],p))
    if area<0:p.reverse()
    l=[(x-w*.5,y,z) for z,y in p]
    r=[(x+w*.5,y,z) for z,y in p]
    g.face(col if face is None else face,l)
    g.face(col if face is None else face,r[::-1])
    for i in range(len(p)):
        g.face(col,[l[i-1],r[i-1],r[i],l[i]])
def spin(g,rings,y=.107,x=0,n=16,back=True,front=True):
    # Consecutive axial rings form one continuous lathe. Negative z steps
    # point the normals inward so that optics and muzzles have visible depth.
    n=n if g.hi else max(7,n//2) if g.mid else 5
    radial=np.array([(cos(2*pi*i/n),sin(2*pi*i/n),0) for i in range(n)])
    def row(t):return radial*t[1]+np.array([x,y,t[0]])
    prev=row(rings[0])
    if back:g.face(rings[0][2],prev[::-1])
    for a,b in zip(rings,rings[1:]):
        nxt=row(b);dz=b[0]-a[0];dr=b[1]-a[1]
        ns=(radial*dz+np.array([0,0,-dr]))/max(1e-8,math.hypot(dz,dr))
        for i in range(n):
            j=(i+1)%n
            uv=[(i/n,0),((i+1)/n,0),((i+1)/n,1),(i/n,1)]
            g.face(b[2],[prev[i],prev[j],nxt[j],nxt[i]],[ns[i],ns[j],ns[j],ns[i]],uv)
        prev=nxt
    if front:g.face(rings[-1][2],prev)
def lip(g,z,r,hole,y=.107,x=0,n=18,shell=BLACK):
    spin(g,[(z-.013,r*.96,BLACK),(z-.003,r,shell),(z,r*.92,EDGE),
            (z,hole,FE),(z-.003,hole*.88,EDGE),(z-.028,hole*.86,RUB)],y,x,n,False)
def face_glass(g,z,y,x,r,side=1,n=16):
    a=1 if side>0 else -1
    disk=np.array([(cos(i*2*pi/n),sin(i*2*pi/n)) for i in range(n)])[::a]
    origin=np.array((x,y,z))
    g.face(30,[(x+r*u,y+r*v,z) for u,v in disk],
            [unit((-.27*u,-.27*v,a)) for u,v in disk],uv=[(.5+.5*u,.5+.5*v) for u,v in disk])
    if g.hi:
        # Recessed retaining ring and two offset spanner recesses
        for i in [0,pi]:
            g.rod(RUB,(x+.94*r*cos(i),y,z),(x+.94*r*cos(i),y,z+.002*a),.0019,5)
def knurl(g,y,z,r,n,length,x=0,col=BLACK):
    if not g.hi:return
    for i in range(n):
        s=2*pi*i/n
        g.box(col,(x+r*cos(s),y+r*sin(s),z),(.00265,.0034,length),(0,0,math.degrees(s)))
def heel(g,k,paint):
    # A low, radiused heel leaves room under the full helmet. Build the
    # comb up in front of the cheek. The rails are straight in side view.
    long=k=='Heron'
    z=-.217 if long else -.196 if k in ('Condor','Peregrine') else -.175 if k=='Clove' else -.201
    y=.078 if long else .064 if k=='Clove' else .069
    hull(g,RUB,[(z,-.012,y-.004,.035,.007),(z+.009,-.022,y,.05,.009),
                (z+.021,-.018,y+.002,.053,.009),(z+.027,.003,y-.004,.044,.008)])
    if g.hi:
        for i in range(7):
            yy=-.007+.009*i
            rect(g,-.018,.018,z-.002,z+.0003,yy,yy+.004,BLACK,0)
    if long:
        hull(g,FE,[(z+.021,.026,.076,.042,.006),(-.155,.04,.081,.046,.008),(-.047,.051,.091,.046,.006)])
        g.bar(BLACK,(0,.013,z+.022),(0,.055,-.094),.026,.022,.0035)
        g.box(RUB,(0,.091,-.117),(.058,.028,.099),(-3,0,0),.008)
        if g.hi:
            for s in [-1,1]:
                rect(g,s*.022-.003,s*.022+.003,-.181,-.088,.047,.071,BLACK,.002)
                for zz in [-.166,-.115]:screw(g,.0254*s,.061,zz,.0078)
    elif k=='Condor':
        hull(g,BLACK,[(z+.02,.004,.068,.044,.006),(-.124,.021,.086,.067,.011),(-.059,.044,.092,.062,.007)])
        hull(g,paint,[(z+.03,.051,.084,.054,.011),(-.103,.065,.114,.071,.012),(-.053,.067,.118,.059,.011)])
        if g.hi:
            for s in (-1,1):
                for i in range(4):
                    g.bar(FE,(s*.033,.054,-.148+.014*i),(s*.036,.087,-.133+.014*i),.005,.006,0)
    elif k=='Peregrine':
        hull(g,paint,[(z+.023,-.012,.070,.047,.01),(-.143,.012,.090,.056,.009),(-.083,.038,.096,.048,.007),(-.044,.062,.108,.061,.006)])
        g.box(RUB,(0,.099,-.116),(.063,.022,.095),(-4,0,0),.007)
        if g.hi:
            for side in [-1,1]:
                slot(g,13,side,.0283,-.154,-.121,.037,.074)
    elif k=='Kestrel':
        g.rod(BLACK,(0,.053,z+.024),(0,.070,-.036),.017,12)
        hull(g,paint,[(z+.022,-.012,.068,.045,.005),(-.15,.009,.086,.052,.01),(-.105,.041,.091,.054,.006),(-.084,.05,.087,.045,.005)])
        if g.hi:
            profile(g,[(-.169,.011),(-.153,.022),(-.118,.048),(-.162,.055)],BLACK,.05)
            g.rod(FE,(0,.069,-.13),(0,.042,-.121),.012,8)
    else:
        g.rod(EDGE,(0,.055,z+.019),(0,.074,-.031),.015,12)
        g.bar(BLACK,(0,.015,z+.02),(0,.055,-.049),.022,.019,.003)
        if k=='Clove':
            g.bar(paint,(0,.009,z+.019),(0,.047,-.096),.044,.026,.004)
            g.box(BLACK,(0,.068,-.115),(.052,.029,.088),edge=.008)
        else:
            hull(g,OD,[(z+.018,-.004,.069,.045,.007),(-.141,.018,.079,.048,.007),(-.1,.047,.083,.05,.008)])
            g.box(RUB,(0,.085,-.131),(.049,.015,.083),edge=.005)
    g.box(BLACK,(0,.084,-.056),(.058,.08,.031),edge=.005)
    if g.hi:
        g.rod(FE,(.026,.051,-.052),(.026,.122,-.052),.009,9)
        screw(g,-.03,.082,-.058)
def handle(g,z,y,fore):
    tilt=-7 if fore else 12
    a=(tilt,0,0)
    g.box(RUB,(0,y+.002,z),(.039,.114,.047),a,.008)
    g.box(BLACK,(0,y+.052,z+.05*math.tan(math.radians(tilt))),(.037,.032,.05),a,.006)
    if g.hi:
        for j in range(4):
            v=y-.032+.019*j
            g.box(BLACK,(0,v,z+(v-y)*math.tan(math.radians(tilt))),(.041,.005,.047),a,.001)
        g.box(FE,(0,y-.053,z-.05*math.tan(math.radians(tilt))),(.041,.011,.05),a,.0025)
        if not fore:
            g.ribbon(FE,[(0,.052,.018),(0,.017,.023),(0,.016,.049),(0,.02,.061),(0,.057,.069)],.016,thick=.007)
            g.ribbon(EDGE,[(0,.054,.038),(0,.038,.035),(0,.029,.04)],.007,thick=.005)

def telescope(g,x=0,y=.204):
    # A cold blue aperture in a shadowed optical bell. The retainer and the
    # shades sit ahead of it, including at the middle mesh level.
    spin(g,[(-.087,.032,RUB),(-.081,.036,RUB),(-.071,.036,RUB),(-.068,.034,EDGE),
            (-.029,.034,BLACK),(-.016,.023,FE),(.129,.023,BLACK),(.172,.043,FE),
            (.23,.044,OD),(.235,.041,EDGE),(.235,.037,FE),(.219,.037,RUB)],y,x,20,False,False)
    face_glass(g,.2191,y,x,.037)
    face_glass(g,-.0867,y,x,.032,-1)
    for z in [-.003,.109]:
        g.box(BLACK,(x,y-.031,z),(.049,.04,.032),edge=.006)
        spin(g,[(z-.016,.027,EDGE),(z+.016,.027,FE)],y,x,12)
        if g.hi:
            for sign in (-1,1):
                g.box(BLACK,(x+.023*sign,y,z),(.014,.012,.033),edge=.002)
                screw(g,x+sign*.031,y,z,.0046)
    g.box(BLACK,(x,.158,.052),(.053,.021,.172),edge=.004)
    g.rod(EDGE,(x-.033,y,.051),(x+.036,y,.051),.015,12)
    g.rod(BLACK,(x,y,.051),(x,y+.036,.051),.017,14)
    if g.hi:
        g.rod(FE,(x,y+.032,.051),(x,y+.049,.051),.019,14)
        g.rod(BLACK,(x+.032,y,.051),(x+.047,y,.051),.017,12)
        screw(g,x+.0471,y,.051,.009)
        knurl(g,y,-.049,.0349,19,.027,x,FE)
        spin(g,[(.175,.044,FE),(.18,.044,EDGE),(.189,.044,RUB),(.192,.044,EDGE)],y,x,16,False,False)
        g.rod(RUB,(x,y+.048,.051),(x,y+.051,.051),.014,9)
        for j in range(10):
            t=j*.628
            g.box(INK,(x+.018*cos(t),y+.049,.051+.018*sin(t)),(.002,.001,.003),(0,-36*j,0))
def optic(g,k):
    if k=='Heron':telescope(g);return
    heavy=k in ('Condor','Peregrine')
    x=-.072 if heavy else -.052 if k=='Clove' else 0
    y=.207 if heavy else .194
    if k in ('Kite','Condor'):
        if heavy:
            g.box(BLACK,(-.053,.14,.013),(.066,.019,.088),edge=.004)
            g.box(FE,(-.072,.155,.011),(.047,.025,.063),edge=.003)
        g.box(FE,(x,y-.031,.013),(.048,.036,.088),edge=.006)
        g.rod(FE,(x-.025,y-.016,.006),(x+.026,y-.016,.006),.012,10)
        # Open reflex sight with separate legs and an angled brow
        for a in [-1,1]:
            g.box(BLACK,(x+.023*a,y+.006,.049),(.005,.054,.026),(-12,0,0),.002)
            g.bar(FE,(x+.023*a,y+.029,.045),(x+.014*a,y+.037,.045),.005,.024)
        g.box(BLACK,(x,y+.036,.045),(.031,.005,.025),edge=.002)
        if g.hi:
            g.box(GLASS,(x,y+.019,.047),(.042,.004,.003))
            g.box(RUB,(x,y-.009,-.005),(.04,.012,.034),edge=.003)
            g.rod(OD,(x+.018,y-.017,.005),(x+.033,y-.017,.005),.013,10)
            g.box(RED,(x,y-.001,-.011),(.004,.003,.002))
            g.box(BLACK,(x,y-.014,-.035),(.044,.012,.02),edge=.002)
        return
    if abs(x)>.01:
        g.box(BLACK,(x*.8,.142,.047),(abs(x)*.89,.016,.114),edge=.004)
        g.box(FE,(x,.157 if heavy else .152,.036),(.038,.033,.059),edge=.004)
    g.box(FE,(x,y-.028,.034),(.047,.029,.08),edge=.004)
    r=.027 if k!='Clove' else .022
    spin(g,[(-.028,r,RUB),(-.021,r,BLACK),(-.016,r*.85,FE),(.041,r*.85,BLACK),
            (.064,r*1.18,FE),(.089,r*1.18,BLACK),(.09,r*.91,EDGE),(.079,r*.91,RUB)],y,x,14,False,False)
    face_glass(g,.0792,y,x,r*.904);face_glass(g,-.0279,y,x,r*.88,-1)
    if g.hi:
        g.rod(FE,(x,y+.013,.009),(x,y+.034,.009),.012,11)
        g.rod(EDGE,(x-.031,y,.008),(x-.017,y,.008),.009,9)
        knurl(g,y,.077,r*1.19,14,.012,x,FE)
        g.box(RUB,(x,y-.022,-.002),(.058,.014,.058),edge=.003)
def casting(g,k,w,paint):
    heavy=k in ('Peregrine','Condor')
    # Split the top and bottom shells visibly. Narrow waist with a low
    # grip-web into a distinct forward magazine well or feed tray.
    hull(g,BLACK,[(-.049,.072,.109,w*.68,.006),(-.018,.046,.111,w*.88,.009),
                  (.031,.041,.105,w*.72,.004),(.063,.047,.096,w*.74,.005),
                  (.158,.024,.107,w*.86,.007),(.171,.036,.109,w*.9,.004)])
    hull(g,paint,[(-.055,.078,.123,w*.76,.007),(-.028,.056,.143,w,.009),
                  (.132,.056,.143,w,.009),(.179,.069,.133,w*.86,.008),(.192,.076,.13,w*.86,.007)])
    if k=='Clove':
        g.box(BLACK,(0,.091,.122),(.099,.034,.122),edge=.006)
    elif heavy:
        g.box(EDGE,(.031,.077,.122),(.083,.018,.088),edge=.003)
    elif k=='Heron':
        hull(g,FE,[(.049,.016,.074,w*.89,.005),(.151,.014,.086,w*.9,.008),(.163,.04,.087,w*.91,.006)])
    else:
        hull(g,paint,[(.058,.032,.071,.041,.006),(.081,.016,.079,.045,.004),
                      (.139,.011,.072,.044,.004),(.156,.034,.072,.046,.004)])
    if not heavy:rail(g,-.044,.193,.142,16)
    else:
        hull(g,FE,[(-.055,.095,.131,w*.89,.01),(-.048,.091,.159,w*.86,.008),
             (-.014,.09,.156,w*.86,.009),(-.006,.104,.141,w*.79,.006)])
    if g.hi:
        for s in [-1,1]:
            x=w*.5*s
            slot(g,names.index(k),s,w*.5+.00034,-.027,.131,.065,.133)
            # Bolt recesses and stamped flanges. One side has the charging
            # channel, the other a selector and latch assembly.
            g.box(BLACK,(x,.066,.054),(.003,.004,.164))
            g.box(FE,(x,.132,.054),(.003,.003,.163))
            for z in (-.038,.149):
                g.rod(BLACK,(x*.75,.097,z),(x*1.053,.097,z),.009,8)
                screw(g,x*1.063,.097,z,.0077)
            if s==1:
                g.box(BLACK,(x+.0007,.103,.072),(.004,.021,.075),edge=.0017)
                g.box(BLUE,(x+.002,.102,.075),(.004,.013,.057),edge=.0014)
                g.box(FE,(x+.003,.092,.075),(.007,.004,.076))
                g.rod(EDGE,(x,.109,.046),(x+.019,.106,.041),.0055,7)
                g.box(BLACK,(x+.022,.107,.035),(.016,.012,.025),(6,13,2),.002)
            else:
                screw(g,x-.001,.083,.022,.0095)
                g.bar(BLACK,(x,.083,.022),(x-.005,.071,-.006),.005,.011,.002)
                g.bar(FE,(x,.124,.118),(x-.008,.095,.141),.006,.014,.001)
                screw(g,x-.001,.078,.153,.005)
            g.rod(BLACK,(0,.045,.075),(s*.028,.045,.075),.006,8)
            g.box(EDGE,(s*.03,.045,.072),(.009,.013,.017),edge=.002)
    if k!='Clove':
        g.box(BLACK,(0,.059,-.016),(.045,.021,.036),edge=.003)
def guard(g,k,w,nose,paint):
    c=BLACK if k in ('Heron','Kite') else paint
    a=.166;h=.109
    wide=(.086 if k=='Clove' else .068 if k in ('Peregrine','Condor','Heron') else .057)
    hull(g,c,[(a,.068,.135,w*.97,.009),(a+.032,.068,.144,wide,.008),
              (nose-.013,.068,.144,wide,.008),(nose,.076,.136,wide*.97,.008)])
    if g.hi:
        for side in (-1,1):
            slot(g, {'Peregrine':8,'Condor':8,'Heron':6,'Kite':7,'Clove':11,'Kestrel':10}[k],
                 side,wide*.5+.00026,a+.033,nose-.014,.075,.137)
            for z in (a+.03,nose-.02):
                screw(g,side*(wide*.5+.0005),.106,z,.0048)
        rail(g,a+.029,nose-.019,.142,max(4,int((nose-a)*57)),metal=BLACK)
    else:g.box(BLACK,(0,.145,(nose+a)*.5),(.025,.01,nose-a))
    rect(g,-.017,.017,a+.016,nose-.022,.057,.074,BLACK)

def folded(g,pivot,end,x=.039,thick=.008,y=.063):
    # Hard stop and telescoping legs in carry position.
    g.rod(FE,(-x-.004,y,pivot),(x+.004,y,pivot),thick*1.59,10)
    for s in [-1,1]:
        r=s*x
        if g.hi:
            screw(g,s*(x+.0044),y,pivot,thick)
            g.rod(BLACK,(r,y,pivot),(1.03*r,y+.018,end*.35+pivot*.65),thick*1.2,9)
            g.rod(EDGE,(1.03*r,y+.018,end*.35+pivot*.65),(1.08*r,y+.03,end),thick*.63,8)
            g.box(RUB,(1.08*r,y+.03,end),(.018,.035,.012),(0,0,8*s),.003)
            for j in range(3):
                g.box(BLACK,(r*1.039,y+.020+j*.0015,end*.41+pivot*.59+(end-pivot)*.088*j),(.014,.014,.005))
        else:g.bar(BLACK,(r,y,pivot),(1.08*r,y+.03,end),thick*1.7)
def front(g,k,z,t):
    if not g.hi:
        radius={'Kite':.024,'Clove':.042,'Condor':.032,'Peregrine':.021}.get(k,.014)
        g.rod(FE,(0,.107,z-.021),(0,.107,t-.031),radius,10)
        if k=='Heron':rect(g,-.025,.025,t-.121,t-.018,.087,.127,BLACK)
        lip(g,t,radius*1.24,.013 if k!='Clove' else .029,n=10)
        return
    if k=='Kite':
        spin(g,[(z-.01,.017,BLACK),(z+.007,.024,FE),(z+.016,.025,BLACK),
                (z+.017,.021,EDGE),(z+.025,.021,FE),(z+.03,.026,BLACK),
                (t-.032,.026,BLACK),(t-.029,.023,EDGE),(t-.01,.023,FE)],front=False)
        knurl(g,.107,z+.017,.0238,14,.018)
        lip(g,t,.024,.0092,shell=FE)
        rect(g,-.009,.009,.306,.344,.146,.164,FE)
        g.rod(EDGE,(-.014,.157,.315),(.014,.157,.315),.006,8)
        g.box(BLACK,(0,.173,.317),(.012,.042,.021),(-11,0,0),.0028)
        g.rod(INK,(0,.19,.312),(0,.2,.312),.0028,7)
    elif k=='Kestrel':
        spin(g,[(z-.015,.014,FE),(z+.005,.017,FE),(z+.025,.019,BLACK),(z+.026,.014,EDGE),
             (t-.088,.012,FE),(t-.08,.017,EDGE),(t-.014,.017,BLACK)],n=16,front=False)
        for u in [t-.065,t-.048,t-.031]:
            spin(g,[(u,.017,BLACK),(u+.004,.019,EDGE),(u+.007,.019,FE),(u+.009,.017,BLACK)],n=12,back=False,front=False)
        lip(g,t,.019,.0094)
        g.bar(FE,(0,.086,.426),(0,.087,.467),.023,.03,.005)
        g.rod(BLACK,(0,.087,.465),(0,.087,.493),.011,10)
        g.rod(BLACK,(0,.116,.438),(0,.157,.438),.011,8)
        g.bar(BLACK,(0,.119,.461),(0,.152,.438),.017,.01,.002)
        g.rod(FE,(-.012,.149,.44),(.012,.149,.44),.007,9)
        folded(g,.388,.22,.036,.006,.074)
    elif k=='Heron':
        # A stepped light-catching crown and clear openings on both sides.
        end=t-.125
        spin(g,[(z-.032,.021,BLACK),(z+.013,.021,BLACK),(z+.018,.018,EDGE),
                (end-.027,.015,FE),(end-.026,.018,BLACK),(end-.009,.018,BLACK),(end,.024,EDGE)],n=16)
        for i in range(9):
            a=2*pi*i/9
            g.bar(BLACK,(.017*cos(a),.107+.017*sin(a),z+.021),
                  (.0143*cos(a),.107+.0143*sin(a),end-.027),.003,.0034)
        for sign in (-1,1):
            hull(g,BLACK,[(end-.002,.103+.017*sign,.111+.017*sign,.04,.003),
                     (end+.017,.103+.017*sign,.111+.017*sign,.061,.002),
                     (t-.012,.103+.017*sign,.111+.017*sign,.058,.002),
                     (t-.004,.103+.017*sign,.111+.017*sign,.038,.002)])
        for i in range(4):
            u=end+.008+.033*i
            hull(g,FE,[(u,.087,.127,.055,.004),(u+.009,.087,.127,.059,.004),(u+.015,.088,.126,.053,.004)])
            lip(g,u+.0155,.0165,.011,n=11,shell=FE)
            for s in [-1,1]:screw(g,.0296*s,.108,u+.009,.003)
        lip(g,t,.021,.0125,shell=BLACK)
        folded(g,.43,.239,.043,.009)
        g.rod(BLACK,(.028,.101,.054),(.084,.072,.005),.009,9)
        g.rod(FE,(.077,.076,.014),(.089,.069,.002),.015,11)
    elif k=='Clove':
        spin(g,[(z-.068,.042,FE),(z-.012,.046,OD),(z,.052,BLACK),
                (z+.014,.052,FE),(z+.017,.046,EDGE),(z+.028,.045,BLACK),
                (z+.036,.043,FE),(t-.037,.045,OD),(t-.035,.05,BLACK),
                (t-.021,.05,FE),(t-.018,.044,EDGE),(t-.009,.044,FE)],n=22,front=False)
        for i in range(10):
            r=i*.2*pi
            g.rod(BLACK,(.041*cos(r),.107+.041*sin(r),z+.032),
                (.045*cos(r),.107+.045*sin(r),t-.035),.0037,6)
        lip(g,t,.046,.034,n=24)
        # Protection around the forward sighting unit.
        g.box(OD,(-.051,.126,.254),(.043,.044,.092),(-4,0,0),.008)
        g.rod(BLACK,(-.052,.127,.291),(-.052,.127,.306),.017,12)
        g.rod(RED,(-.052,.127,.306),(-.052,.127,.3064),.012,13)
        g.rod(GLASS,(-.052,.127,.3064),(-.052,.127,.307),.009,11)
        for i in range(2):screw(g,-.073,.128,.226+i*.052)
    elif k=='Peregrine':
        spin(g,[(z-.019,.021,BLACK),(z+.011,.023,EDGE),(z+.014,.02,BLACK),
            (t-.102,.016,FE),(t-.078,.014,EDGE),(t-.066,.015,BLACK),
            (t-.043,.011,FE),(t-.036,.019,EDGE),(t-.013,.023,BLACK)],front=False)
        for j in range(7):
            u=z+.027+.016*j
            spin(g,[(u,.017,FE),(u+.003,.024,BLACK),(u+.008,.024,FE),(u+.009,.017,BLACK)],n=11,back=False,front=False)
        g.rod(BLACK,(0,.076,z-.027),(0,.076,z+.151),.012,9)
        g.rod(FE,(0,.077,z+.12),(0,.077,z+.161),.016,10)
        rect(g,-.015,.015,z+.113,z+.133,.062,.145,FE)
        for a in (-1,1):
            g.box(BLACK,(.013*a,.153,z+.122),(.006,.037,.018),edge=.0013)
            screw(g,.0154*a,.077,z+.121)
        g.rod(EDGE,(0,.145,z+.123),(0,.165,z+.123),.003,7)
        lip(g,t,.023,.011)
        g.rod(BLACK,(-.044,.121,.279),(.044,.121,.279),.011,9)
        g.bar(FE,(.041,.121,.279),(.058,.2,.265),.014,.019,.003)
        g.bar(EDGE,(.058,.2,.265),(.055,.208,.242),.02,.018,.004)
        g.rod(BLACK,(.055,.208,.25),(.057,.217,.133),.013,12)
        for i in range(6):g.box(RUB,(.056,.213+i*.00076,.224-.014*i),(.026,.026,.007),(-5,0,0),.002)
    else:
        spin(g,[(z-.021,.041,BLACK),(z+.006,.043,BLACK),(z+.023,.043,FE),
            (z+.029,.035,EDGE),(z+.097,.035,OD),(z+.104,.04,FE),
            (z+.122,.04,BLACK),(z+.127,.031,EDGE),(t-.118,.026,FE),
            (t-.115,.034,BLACK),(t-.093,.034,FE),(t-.084,.028,EDGE),
            (t-.013,.031,BLACK)],n=19,front=False)
        for s in [-1,1]:
            g.rod(FE,(s*.034,.078,z-.038),(s*.034,.082,z+.119),.012,9)
            g.rod(EDGE,(s*.034,.082,z+.115),(s*.026,.091,t-.107),.006,10)
            for j in range(4):
                u=z+.031+j*.018
                g.box(BLACK,(s*.041,.08,u),(.013,.028,.011),edge=.002)
            for u in [z+.038,z+.086]:
                screw(g,.041*s,.108,u,.0063)
            rect(g,.039*s-.006,.039*s+.006,z+.033,z+.092,.092,.127,FE)
        for j in range(4):
            u=t-.075+j*.016
            spin(g,[(u,.029,BLACK),(u+.003,.033,FE),(u+.008,.033,FE),(u+.009,.029,RUB)],n=14,back=False,front=False)
        lip(g,t,.036,.019,n=20)
        g.rod(FE,(0,.138,z+.018),(0,.142,z+.099),.017,10)
        g.rod(GLASS,(0,.142,z+.093),(0,.142,z+.102),.014,10)
