"""Collapsible jump rig, harness and aircrew attachment detail."""
from shapes import *

def jumpseat(g):
    # Local deck is y=0, gluteal contact at .411 m. Aft clearance for the pack.
    g.box(CANVAS,(0,.383,.061),(.458,.056,.371),edge=.018)
    g.box(BIND,(0,.361,.052),(.47,.028,.399),edge=.009)
    for k in (-1,1):
        x=k*.222
        g.tube(BLACK,[(x,.024,-.136),(x,.388,-.154),(x,.623,-.297),(x,1.2,-.312),(x,1.232,-.264)],.015,10)
        g.bar(EDGE,(x,.051,-.134),(x,.342,.207),.023,.023,.002)
        g.box(FE,(x,.018,-.125),(.084,.031,.142),edge=.006)
        if g.mid:
            g.rod(BLACK,(x,.357,-.154),(x,.357,.246),.016,10)
            g.rod(EDGE,(x-k*.024,.36,-.152),(x+k*.022,.36,-.152),.022,12)
            g.rod(FE,(x,.334,-.133),(x,.04,.106),.01,8)
            g.box(FE,(x,.018,.109),(.063,.031,.082),edge=.004)
            g.box(RED,(x,.384,.18),(.043,.019,.059),edge=.006)
            if g.hi:
                for y,z in [(.045,-.139),(.339,.191),(.36,-.15)]:
                    g.rod(AL,(x-k*.021,y,z),(x+k*.028,y,z),.008,8)
                g.box(OD,(x*.986,.34,.08),(.033,.021,.112),edge=.003)
                g.rod(FE,(x,1.227,-.27),(x,1.232,-.16),.01,8)
    g.rod(FE,(-.235,1.232,-.16),(.235,1.232,-.16),.014)
    g.box(WEB,(0,.895,-.317),(.427,.524,.011),(1.45,0,0))
    if g.mid:
        for i in range(6):
            g.box(BIND,(-.175+.07*i,.895,-.309),(.032,.524,.005),(1.45,0,0))
        for y in [.661,.835,1.035,1.148]:
            g.box(WEB,(0,y,-.281-y*.024),(.462,.052,.014),(1.45,0,0))
        g.box(EDGE,(0,1.161,-.303),(.119,.048,.015),edge=.003)
        if g.hi:
            for x in [-.04,-.021,.005,.03]:
                g.box(INK,(x,1.166,-.294),(.012,.007,.002))

def pack(g):
    # Zero at bottom of spine. Soft corners with a canvas wrap and a rip flap.
    g.form(CANVAS,Z,[(-.265,.247,.321,.205,.04),(-.25,.327,.388,.208,.055),(-.212,.35,.425,.204,.043),(-.158,.34,.416,.206,.04),(-.123,.273,.375,.208,.032)])
    if not g.mid:return
    g.box(BLACK,(0,.274,-.249),(.278,.157,.026),edge=.017)
    g.box(OD,(0,.238,-.258),(.192,.067,.022),edge=.011)
    for k in (-1,1):
        g.ribbon(BIND,[(k*.094,.013,-.183),(k*.097,.013,-.225),(k*.089,.062,-.267),(k*.086,.278,-.281),(k*.09,.373,-.257),(k*.104,.416,-.205),(k*.113,.42,-.123)],.032)
        g.box(EDGE,(k*.088,.268,-.287),(.046,.037,.012),edge=.005)
        g.box(WEB,(k*.088,.27,-.294),(.026,.019,.006))
        if g.hi:
            # Loops sit flush on the curved side gusset. A backing strip keeps
            # the silhouette continuous with the deflated bag.
            g.box(BIND,(k*.161,.188,-.194),(.023,.257,.075),edge=.01)
            for j in range(5):
                g.box(OD,(k*.174,.092+.047*j,-.195),(.009,.024,.069),edge=.003)
            g.tube(FE,[(k*.103,.389,-.204),(k*.102,.448,-.168),(k*.102,.451,-.135),(k*.102,.403,-.115)],.005)
def flap(g):
    # The cloth lip is sewn along the lower edge, positive Y is closed.
    g.box(WEB,(0,.088,0),(.263,.17,.019),edge=.009)
    if g.mid:
        g.box(OD,(0,.121,-.01),(.119,.049,.006),edge=.003)
        for k in (-1,1):
            g.box(BIND,(k*.116,.084,-.008),(.012,.16,.007),edge=.002)
            g.rod(FE,(k*.091,.151,-.017),(k*.091,.151,-.01),.008,9)
    if g.hi:
        g.box(STONE,(-.023,.126,-.014),(.053,.017,.004))
        g.box(BIND,(.022,.127,-.014),(.024,.017,.004))
def sleeve(g):
    g.form(OD,Z,[(-.116,.206,.284,0,.052),(-.094,.267,.318,0,.04),(.092,.281,.32,0,.044),(.116,.208,.29,.004,.058)])
    if g.mid:
        for k in [-1,1]:
            g.ribbon(BIND,[(k*.083,-.127,.115),(k*.093,.11,.117),(k*.08,.163,.073),(k*.079,.16,-.086),(k*.086,.126,-.115),(k*.09,-.107,-.118),(k*.07,-.159,-.081)],.035)
            g.box(WEB,(0,k*.07,.114),(.227,.035,.008))
        g.box(STONE,(0,.004,-.115),(.056,.028,.007),edge=.002)

def harness(g):
    # Chest webbing routes either side of the chest. Integrated dropped leg pouches.
    for k in (-1,1):
        g.ribbon(BIND,[(k*.137,.009,-.162),(k*.12,.257,-.174),(k*.124,.387,-.092),(k*.127,.402,.02),(k*.134,.361,.103),(k*.127,.265,.162),(k*.095,.028,.186),(k*.149,-.033,.118)],.048,thick=.008)
        if g.mid:
            g.box(FE,(k*.13,.303,.15),(.057,.068,.026),(29,0,0),.005)
            g.box(OD,(k*.131,.306,.163),(.039,.039,.018),(29,0,0),.003)
            g.ribbon(WEB,[(k*.106,.118,.197),(k*.15,.101,.149),(k*.197,.12,.081),(k*.198,.154,-.072),(k*.162,.186,-.128)],.027,(0,1,0))
            g.box(BIND,(k*.177,.102,-.041),(.046,.077,.097),(-8,0,0),.005)
            g.box(CANVAS,(k*.192,.018,-.02),(.078,.144,.137),edge=.022)
            g.box(WEB,(k*.201,.062,-.02),(.083,.061,.143),edge=.012)
            if g.hi:
                g.box(BIND,(k*.244,.028,-.019),(.011,.094,.031),edge=.004)
                g.box(EDGE,(k*.249,.01,-.02),(.014,.03,.038),edge=.003)
                g.box(WEB,(k*.2,-.026,.015),(.077,.018,.074))
                g.box(AL,(k*.128,.292,.181),(.033,.006,.009))
    if g.mid:
        g.box(BIND,(0,.223,.19),(.24,.036,.019),(9,0,0),.004)
        g.box(FE,(.02,.224,.2),(.065,.042,.018),edge=.006)
        g.box(EDGE,(.028,.224,.213),(.019,.028,.009),edge=.002)
        g.rod(OCHRE,(.108,.139,.208),(.102,.195,.205),.009)
        g.rod(RED,(.083,.149,.205),(.128,.15,.21),.01)
        if g.hi:g.tube(RUB,[(.106,.187,.202),(.124,.231,.189),(.122,.269,.16)],.0045)

def belt(g):
    for k in (-1,1):
        g.ribbon(OD,[(k*.229,-.154,.116),(k*.223,-.037,.165),(k*.16,.014,.209),(k*.075,.05,.221),(0,.059,.224)],.055,(0,1,0),.006)
    g.box(BLACK,(0,.057,.225),(.07,.057,.013),edge=.004)
    g.rod(EDGE,(0,.057,.23),(0,.057,.245),.028)
    if g.mid:g.box(RED,(.009,.057,.245),(.045,.016,.009),edge=.003)

def scope(g):
    g.box(OD,Z,(.131,.09,.117),edge=.015)
    for k in (-1,1):
        x=k*.038
        g.rod(BLACK,(x,0,-.063),(x,0,.075),.034,14)
        g.rod(EDGE,(x,0,.068),(x,0,.083),.036,14)
        if g.mid:g.rod(GLASS,(x,0,.083),(x,0,.085),.03,16)
def strap(g):
    g.box(BIND,(0,0,.5),(.026,.005,1))
    if g.mid:
        g.box(WEB,(0,.003,.5),(.019,.003,.996))
        g.box(EDGE,(0,.004,.23),(.031,.014,.079),edge=.002)
        g.box(BIND,(0,.01,.23),(.022,.006,.058))
        if g.hi:
            for x in (-.009,.009):g.box(STONE,(x,.005,.54),(.00065,.0005,.47))
            g.box(AL,(0,.011,.222),(.031,.007,.018),edge=.001)
def traySteps(g):
    # Detachable side rail, offset stirrups and twin treads. One draw per
    # full side regardless of occupancy. X is along the bed, Z is outboard.
    g.box(FE,(0,-.051,.009),(5.30,.087,.021),edge=.004 if g.hi else 0)
    for x in (-2.22,-.74,.74,2.22):
        g.box(WEB,(x,.012,-.196),(.584,.028,.376),edge=.009 if g.mid else 0)
        if g.mid:g.box(BIND,(x,.026,-.195),(.533,.006,.325),edge=.002 if g.hi else 0)
        for side in (-1,1):
            a=x+side*.306
            g.bar(BLACK,(a,-.049,.027),(a,-.982,.164),.033,.032)
            if not g.mid:continue
            g.box(FE,(a,-.046,.026),(.071,.099,.035),edge=.005)
            g.rod(AL,(a,-.043,.043),(a,-.043,.054),.011,6)
            if g.hi:
                g.rod(BLACK,(a,.004,-.04),(a,.055,-.04),.013,6)
                g.rod(BLACK,(a,.055,-.04),(a,.055,.043),.013,6)
                g.rod(BLACK,(a,.055,.043),(a,-.047,.043),.013,6)
                g.rod(RUB,(a,.055,-.032),(a,.055,.035),.016,8)
                g.box(EDGE,(a,-.121,-.037),(.071,.025,.116))
        for y,z in [(-.50,.121),(-.993,.169)]:
            g.box(BLACK,(x,y-.018,z),(.655,.036,.145),edge=.006 if g.hi else 0)
            if not g.mid:continue
            g.box(FE,(x,y-.002,z),(.55,.009,.124))
            if g.hi:
                for k in (-1,0,1):g.box(RUB,(x,y+.004,z+.042*k),(.523,.006,.021))
                for k in (-1,1):g.box(STONE,(x+k*.267,y-.018,z+.074),(.045,.015,.004))

def rigging():
    return dict(Seat=jumpseat,Pack=pack,Flap=flap,Sleeve=sleeve,Harness=harness,Belt=belt,Glasses=scope,Strap=strap,TraySteps=traySteps)
