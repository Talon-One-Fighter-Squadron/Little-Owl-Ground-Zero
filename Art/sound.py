"""Non-destructive edit list for original Little Owl airborne effects.
The existing game mixer, distance falloff and voice budget remain in charge.
Source: effects and two isolated voice sessions by Sound, directed from supplied performances.
PCM output is packed using the Owl's existing 32kHz resource path.
"""
from pathlib import Path
import numpy as np, soundfile as sf
import sys
from scipy.signal import resample_poly, butter, sosfilt, sosfiltfilt
from fractions import Fraction
base=Path(__file__).parent
snd=base/'Audio'
out=base.parent/'Baked'/'Audio'
logs=base.parent/'Evidence'
data={}
r=32000
def stream(stem,a,b,rate=1):
    if stem not in data:
        raw,sr=sf.read(snd/(stem+'.wav'),always_2d=True)
        assert sr==48000
        data[stem]=raw.mean(axis=1)
    sample=data[stem][round(a*48000):round(b*48000)]
    factor=Fraction(r/(48000*rate)).limit_denominator(1440)
    return resample_poly(sample,factor.numerator,factor.denominator)
def norm(x,n=.84):return x*n/max(.000001,np.abs(x).max())
def band(x,bottom=76,top=13940):
    return sosfiltfilt(butter(2,[bottom,top],fs=r,btype='bandpass',output='sos'),x)
def trim(x,fade=.002,tail=.052):
    x=x.copy()
    a,b=min(len(x)//4,round(fade*r)),min(len(x)//3,round(tail*r))
    if a>0:x[:a]*=np.sin(np.linspace(0,np.pi*.5,a))**2
    if b>0:x[-b:]*=np.cos(np.linspace(0,np.pi*.5,b))**2
    return x
def join(*cues):
    out=np.zeros(max(round(i[0]*r)+len(i[1]) for i in cues))
    for t,x,scale in cues:
        i=round(t*r)
        out[i:i+len(x)]+=x*scale
    return out
def loop(x,d=.38):
    n=round(r*d)
    c=np.linspace(0,np.pi*.5,n)
    y=x[n:].copy()
    y[-n:]=x[-n:]*np.cos(c)+x[:n]*np.sin(c)
    return y
# Cut only leading pads on individual action cues. Bed loops and the
# sustained fabric / deployment accents retain their full build-up.
attacks={'Clove','Condor','Condor2','Heron','KiteBolt','KestrelBolt','Seat',
         'Belt','Belt2','Brass','Buckle1','Handle','Cover','Lock','Eject','Drum',
         'Shell','Tripod','Foot','Deck1','Load','Touch'}
def put(name,x,peak=.828,room=False):
    if name in attacks:
        hit=int(np.argmax(abs(x)>.12*np.max(abs(x))))
        x=x[max(0,hit-round(.008*r)):]
    x=norm(x,peak) if room else norm(trim(x,.001,.017),peak)
    assert np.all(np.isfinite(x)) and len(x)<=15*r and np.abs(x).max()<=1
    samples=np.rint(32767*x).astype('<i2')
    samples.tofile(out/('Wing'+name+'.pcm'))
    pieces[name]=samples
def cut(stem,a,b,rate=1,hp=77,lp=13900,tail=.046):
    return norm(trim(band(stream(stem,a,b,rate),hp,lp),tail=tail))
def snip(name,s,a,b,rate=1,**kw): put(name,cut(s,a,b,rate,**kw))
pieces={}
def fabric():
    for i,(a,b) in enumerate([(.201,.705),(1.126,1.654)]):snip('Buckle'+str(i),'Cabin',a,b)
    for i,(a,b) in enumerate([(5.297,5.807),(5.867,6.374),(6.407,6.998)]):
        x=cut('Cabin',a,b,1.026-i*.036,56)
        # Place the leading sole sound on contact, the creak can trail.
        first=np.argmax(abs(x)>.09)
        put('Deck'+str(i),trim(x[max(0,first-620):]))
        y=cut('Flutter',9.07+.61*i,9.48+.61*i,1.33)
        put('Dirt'+str(i),join((0,trim(y,.008,.102),.7),(0,band(x[max(0,first-420):],62,980),.58)))
    snip('Cloth','Cabin',3.042,3.86)
    snip('Pack','Flutter',.315,1.47,.91)
    snip('Tug','Silk',.06,.508,1.04)
    snip('Sling','Silk',.595,1.04,1.014)
    snip('Pin','Silk',3.159,3.926)
    snip('Load','Silk',8.187,9.082,.896)
    snip('Stitch','Silk',9.99,10.62)
    put('Blossom',join((0,cut('Silk',5.51,7.841,.937,48),.84),(.118,cut('Flutter',.028,1.287,.847,77),.47)))
    snip('Release','Flutter',20.73,22.45)
    snip('Grass','Flutter',15.74,18.95,.96)
    snip('Touch','Cabin',14.005,14.805,1, hp=50)
    snip('Scrape','Cabin',12.125,12.755)
    snip('Handle','Cabin',8.81,9.475)
    for name,start,end,hp,lp in [('Rumble',.77,6.96,44,2470),('Door',7.94,14.64,57,6620),('Wind',15.4,22.93,72,10310)]:
        put(name,loop(band(stream('Airstream',start,end),hp,lp)),.638,True)
    put('Rustle',loop(band(stream('Flutter',9.34,13.94),93,8755)),.684,True)
def actions():
    for name,a,b in [('Eject',.808,1.122),('Seat',1.125,1.428),('Lock',1.431,1.958),
                   ('Slide',3.813,4.424),('Drum',4.553,5.338),('Ratchet',5.392,6.937),
                   ('Belt',8.493,9.703),('Belt2',9.745,10.709),
                   ('Foot',11.642,12.283),('Tripod',12.313,13.192),('Fold',14.034,15.029),
                   ('Cover',15.895,16.389),('Link',16.454,17.712),('Brass',19.711,20.763),('Shell',23.039,23.746)]:
        snip(name,'Action',a,b)
    for name,t0,t1 in [('KiteBolt',9.43,10.044),('KestrelBolt',12.384,12.557)]:
        snip(name,'Reports',t0,t1,hp=48)
    snip('Distant','Range',15.93,16.971,.94)

def outdoor():
    from reports import reports
    reports(stream,put,band,trim,join,norm,r)

def section():
    """Edit our existing field, mechanism and fabric recordings into new
    perspectives. No looping noise, synthesized substitute shots or extra DSP.
    Every cut here is a single event, even at the fastest allowed cadence.
    """
    def part(stem,a,b,rate=1,hp=60,lp=13940,decay=.019):
        raw=band(stream(stem,a,b,rate),hp,lp)
        onset=int(np.argmax(np.abs(raw)>.096*np.max(np.abs(raw))))
        start=max(0,onset-round(r*.0013))
        return norm(trim(raw[start:],.00054,decay))
    def mech(a,b,rate=1,hp=210,lp=12800):
        return part('Action',a,b,rate,hp,lp)
    def body(x,hz):
        return norm(band(x,42,hz))
    def mix(name,*items):
        # Gentle compression on coincident impacts. Keep levels below the
        # existing per-source headroom and avoid offset on the large hits.
        x=band(np.tanh(join(*items)*1.39),38,14400)
        put(name,x)
    latch=mech(15.967,16.272,.96)
    link=mech(8.59,9.206,1.11,340)
    box=mech(16.401,16.81,.841,72,7220)
    lever=mech(1.449,1.88,.929,113)
    slide=mech(1.093,1.418,.887)
    metal=mech(23.023,23.355,1.11,726)
    arm=part('Cabin',.193,.397,.786,100)
    knock=part('Cabin',1.103,1.305,.869,71,7430)
    fabric=part('Cabin',3.059,3.539,.844,200,5110)
    # Hand contacts. The game triggers short, discrete sounds from reload
    # progress, including when a reload pauses for cover or a missing helper.
    mix('CylinderOpen',(0,mech(.901,1.076,1.219),.48),(.029,arm,.35),
        (.08,mech(4.607,4.974,1.34,248),.265),(.186,box,.43))
    mix('CylinderOut',(0,knock,.44),(.012,metal,.6),(.061,mech(19.847,20.268,.894),.29))
    for i,(a,b) in enumerate(((3.826,3.934),(4.061,4.182),(5.644,5.792))):
        rim=mech(a,b,.77+.053*i,427)
        glide=mech(1.123+.032*i,1.283+.048*i,1.33+.073*i,457,8400)
        mix('RoundIn'+str(i),(0,glide,.22),(.022+.003*i,trim(box[:4900]),.49),
            (.042+.005*i,rim,.66),(.077,metal,.122))
    mix('CylinderClose',(0,arm,.55),(.009,lever,.71),(.053,latch,.34))
    mix('TrayLift',(0,latch,.69),(.04,slide,.25),(.151,arm,.42))
    mix('BoxOff',(0,lever,.6),(.049,link,.35),(.087,fabric,.22))
    mix('FeedLay',(0,mech(9.712,10.259,1.158,442),.79),(.134,link,.371))
    mix('BoxOn',(0,arm,.62),(.013,lever,.53),(.08,metal,.225))
    mix('TrayClose',(0,box,.48),(.008,knock,.58),(.024,latch,.75))
    mix('Charge',(0,mech(1.11,1.873,1.48,86),.675),(.052,slide,.332))
    mix('Catch',(0,mech(15.967,16.27,.791),.8),(.06,box,.4))
    mix('DrumOff',(0,knock,.6),(.07,slide,.43),(.214,fabric,.141),(.206,metal,.117))
    mix('DrumOn',(0,mech(16.401,16.935,.699,56),.64),(.021,arm,.51),
        (.03,lever,.52),(.162,metal,.22))
    mix('Clamp',(0,part('Cabin',.196,.631,.825,73),.49),(.014,latch,.71),(.221,box,.45))
    # Three lighter foot contacts on the tripod, two broader thuds from
    # the wheels followed by the carriage trail settling onto its stop.
    mix('StandOpen',(0,mech(12.325,12.535,.854),.64),(.076,slide,.31),
        (.202,mech(12.549,12.883,.91),.44))
    mix('StandSet',(0,arm,.49),(.063,box,.57),(.134,knock,.56),(.15,metal,.19))
    mix('CarriageOpen',(0,mech(11.68,11.918,.70,120),.65),(.125,slide,.36),
        (.24,part('Cabin',.388,.627,.764,68),.67))
    rubber=part('Cabin',6.434,6.787,.813,50,3900)
    mix('CarriageSet',(0,rubber,.67),(.074,body(rubber,316),.46),
        (.139,arm,.45),(.19,mech(11.916,12.009,.804),.34))

# One command voice and one section voice. Ranges include the breaths of
# the intended take only. The clipped opening syllable in A is not used.
calls=[
    ('Go','B',.73,2.10,.998),('Forward','B',3.00,4.91,1.013),
    ('Sky','A',4.963,6.60,.942),('Rotor','A',7.624,9.42,.948),
    ('Shelter','A',10.432,12.29,.947),('Down','A',13.308,15.56,.947),
    ('Wound','A',16.591,18.27,.964),('Breath0','A',19.55,20.89,.972),
    ('Breath1','B',20.49,21.98,1.023),('Breath2','A',24.57,25.66,.946),
    ('Breath3','B',25.51,26.91,1.009),('Breath4','A',21.606,23.61,.957),
    ('Taken','B',27.938,29.56,1),
    ('SkyAlt','B',5.963,7.65,.992),('RotorAlt','B',8.568,10.50,.991),
    ('ForwardAlt','A',2.219,4.04,.95),('TakenAlt','A',26.92,28.49,.959)
]
def voices():
    for name,t,a,b,tempo in calls:
        x=band(stream('Spoken/LineActor'+t,a,b,tempo),68,14200)
        x=trim(x,.012,.08)
        assert np.max(np.abs(x))>.005,name
        # Retain consonants and plosives. Round only the short peaks.
        front=np.argmax(np.abs(x)>.025*np.max(np.abs(x)))
        x=x[max(0,front-round(r*.029)):]
        active=x[np.abs(x)>.021*np.max(np.abs(x))]
        envelope=max(.001,np.sqrt((active*active).mean()))
        x=.915*np.tanh(x*.189/envelope)
        # Common active level rather than forcing breaths as loud as yells.
        strength=.885 if name.startswith('Breath') else .98
        put(name,x,min(.85,strength*np.max(np.abs(x))))
    if logs.exists():
        cuts=['Go','Forward','Sky','Rotor','Shelter','Down','Wound','Breath0','Breath2','Breath1','Breath4','Taken']
        # Preview recorded directly from the decoded game resources.
        track=np.concatenate([np.r_[np.zeros(int(.25*r),dtype='<i2'),pieces[c],np.zeros(int(.115*r),dtype='<i2')] for c in cuts])
        sf.write(logs/'Infantry-Voices.wav',track,r)

if __name__=='__main__':
    if sys.argv[1:]==['--reports']:
        outdoor()
        print(len(pieces),'outdoor effects',sum(2*len(x) for x in pieces.values()),'bytes')
        sys.exit(0)
    if sys.argv[1:]==['--section']:
        outdoor()
        section()
        print(len(pieces),'section effects',sum(2*len(x) for x in pieces.values()),'bytes')
        sys.exit(0)
    fabric()
    actions()
    outdoor()
    section()
    voices()
    print(len(pieces),'effects', sum(2*len(x) for x in pieces.values()),'bytes')
    if logs.exists():
        with (logs/'foley.csv').open('w') as f:
            f.write('name,seconds,first,rms,peak\n')
            for key,x in pieces.items():
                y=x/32768
                f.write(f'{key},{len(x)/r:.5f},{np.argmax(abs(y)>.065)/r:.5f},{20*np.log10(np.sqrt(np.mean(y*y))):.2f},{20*np.log10(np.max(abs(y))):.2f}\n')
        sf.write(logs/'jump-slate.wav',np.concatenate([np.r_[x,np.zeros(2048,dtype=x.dtype)] for key,x in list(pieces.items())[:20]]),r)
