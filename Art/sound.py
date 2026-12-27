"""Non-destructive edit list for original Little Owl airborne effects.
The existing game mixer, distance falloff and voice budget remain in charge.
Source: effects and two isolated voice sessions by Sound, directed from supplied performances.
PCM output is packed using the Owl's existing 32kHz resource path.
"""
from pathlib import Path
import numpy as np, soundfile as sf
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
    for name,t0,t1 in [('Heron',.106,1.759),('Clove',6.48,7.237),('KiteBolt',9.43,10.044),
                       ('KestrelBolt',12.384,12.557),('Condor',15.49,16.292),('Condor2',18.044,18.732)]:
        snip(name,'Reports',t0,t1,hp=48)
    for k,(a,b) in enumerate([(.204,1.537),(5.076,6.062),(10.069,10.983),(10.979,11.942)]):
        x=cut('Range',a,b,1,56)
        i=np.argmax(abs(x)>.084)
        hit=x[max(0,i-298):]
        put('Small'+str(k),hit)
        a,b=[(3.42,3.598),(3.609,3.85),(3.86,4.58),(3.433,3.588)][k]
        bark=cut('Reports',a,b,1.044-.033*k,46)
        j=np.argmax(abs(bark)>.12)
        put('Burst'+str(k),join((.004,bark[max(0,j-132):],.872),(0,hit,.58)))
    snip('Distant','Range',15.93,16.971,.94)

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
    fabric()
    actions()
    voices()
    print(len(pieces),'effects', sum(2*len(x) for x in pieces.values()),'bytes')
    if logs.exists():
        with (logs/'foley.csv').open('w') as f:
            f.write('name,seconds,first,rms,peak\n')
            for key,x in pieces.items():
                y=x/32768
                f.write(f'{key},{len(x)/r:.5f},{np.argmax(abs(y)>.065)/r:.5f},{20*np.log10(np.sqrt(np.mean(y*y))):.2f},{20*np.log10(np.max(abs(y))):.2f}\n')
        sf.write(logs/'jump-slate.wav',np.concatenate([np.r_[x,np.zeros(2048,dtype=x.dtype)] for key,x in list(pieces.items())[:20]]),r)
