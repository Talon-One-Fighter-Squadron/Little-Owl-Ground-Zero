"""Original infantry reports. Build offline into the 32 kHz mono effect pool.

Use only the direct portion of each field take. Close, repeated wall returns
are cut before adding the action and the diffuse return of an open landscape.
The distant versions retain the same event with softer detail at the source.
"""
import numpy as np
from scipy.signal import fftconvolve


def reports(stream, put, band, trim, join, norm, r):
    def time(x):
        return np.arange(len(x))/r
    def hit(source,a,b,speed=1.0):
        v=stream(source,a,b,speed)
        i=int(np.argmax(abs(v)>.115*abs(v).max()))
        return norm(trim(v[max(0,i-25):],.00038,.012))
    def level(x,gain,span=.018):
        head=x[:round(r*span)]
        return x*(gain/max(1.e-7,np.sqrt(np.mean(head*head))))
    def direct(x,bass,bite,air,weight):
        t=time(x)
        # Match pressure, crack and upper edge independently. Keep the
        # lower midrange well behind the attack but retain the real transient.
        def layer(lo,hi,vol,knee,decay):
            wave=band(x,lo,hi)*np.exp(-np.maximum(t-knee,0)/decay)
            return level(wave,vol)
        core=(layer(47,225,bass,.015*weight,.023*weight)
                +layer(240,970,.066,.009,.013*weight)
                +layer(1040,4750,bite,.011,.017*weight)
                +layer(4810,13200,air,.004,.014*weight))
        # Prevent a delayed second lobe in a field take from overpowering
        # the first pressure wave or making one variant much louder in bursts.
        late=core[round(.018*r):round(.075*r)]
        ratio=min(1.,.085*weight/np.sqrt(np.mean(late**2)))
        return core*(1+(ratio-1)*np.clip((t-.012)/.015,0,1))
    def field(x,duration,volume,seed):
        # Diffuse irregular returns far past the original short room reflections.
        # Each clip has a different spatial response to avoid combing on bursts.
        rng=np.random.default_rng(40158+seed)
        t=np.arange(round(r*duration))/r
        cloud=rng.standard_normal(len(t))
        scatter=cloud*(.19+.81*(rng.random(len(t))<.078))
        result=np.zeros_like(t)
        for lo,hi,delay,decay,part in ((61,295,.114,.347,.66),(600,2350,.102,.264,.47),
                                      (2200,6950,.083,.140,.31)):
            s=np.maximum(0,t-delay-rng.uniform(-.009,.009))
            env=(1-np.exp(-s/.022))*np.exp(-s/(decay*duration))
            # Ridge and distant tree line, not delayed copies of the direct shot.
            for d in (.17,.31,.54):
                env*=1+.57*np.exp(-((t-d-rng.uniform(-.03,.03))/.035)**2)
            kernel=env*scatter
            ret=fftconvolve(band(x,lo,hi)[:730],kernel)[:len(t)]
            result+=ret*(part*volume/np.sqrt(np.mean(ret[3500:7200]**2)))
        # Blend the distant wash of the field microphone into the scatter.
        # Use no recorded attacks or early room reflections in this layer.
        wash=band(stream('Range',.552,1.441,.94+(seed%4)*.033),85,4120)
        wash=trim(wash,.051,.249)
        n=min(len(wash),len(result)-round(.059*r))
        result[round(.059*r):round(.059*r)+n]+=level(wash,.32*volume,.190)[:n]
        return trim(result,0,.125)
    def action(a,b,speed=1,source='Action'):
        x=hit(source,a,b,speed)
        return norm(band(x,480,10600)*np.exp(-time(x)/.047))
    def finish(name,x,length):
        x=band(x[:round(r*length)],39,13900)
        # Leave the decay uncompressed. Tame just the crest, then taper
        # each end for safe interruption or pitch variation in the pool.
        x=np.sign(x)*np.where(abs(x)<.395,abs(x),.395+.327*np.tanh((abs(x)-.395)/.327))
        put(name,trim(x,.0004,.083),.82)
    def take(key,i,x,seconds,level_db,seed,mechanisms,remote=None):
        space=field(x,seconds,10**(level_db/20),seed)
        finish(key+str(i),join((0,x,1),(0,space,1),*mechanisms),seconds)
        if remote:
            duration=max(seconds,1.01)
            distant=field(x,duration,10**((level_db+2)/20),seed+100)
            finish(remote,join((0,band(x,59,8540),.82),(0,distant,1)),duration)

    shots=[hit('Range',a,b,s) for a,b,s in
           ((.204,.463,1.031),(5.076,5.28,.991),(10.069,10.35,1.022),(10.979,11.28,.967))]
    burst=[hit('Reports',a,b,s) for a,b,s in
           ((3.451,3.63,.994),(3.633,3.802,1.017),(3.805,4.12,1.039),(3.451,3.63,.933))]
    for i in range(4):
        slide=action(9.44,9.66,1.05-.03*i,'Reports')
        cam=action(12.34,12.54,1.088-.016*i,'Reports')
        strip=action(4.648,4.865,.91+.036*i)
        x=direct(join((0,shots[i],1),(.0009,burst[i],.43)),.175,.154,.110,1.07)
        take('Tern',i,x,.765,-29.3,i,[(.034+i*.001,slide,.148)],'Small'+str(i))
        x=direct(join((0,burst[i],1),(.0018,shots[(i+1)%4],.56)),.130,.190,.127,.82)
        take('Kestrel',i,x,.647,-31.8,10+i,[(.025,cam,.129),(.060,slide,.085)])
        x=direct(join((0,burst[(i+1)%4],1),(.003,shots[i],.85)),.211,.181,.094,1.37)
        take('Peregrine',i,x,.755,-29.4,20+i,
             [(.033,slide,.157),(.066+.001*i,strip,.124)],'Burst'+str(i))
    for i in range(2):
        rifle=hit('Reports',.106,.458,.952+.044*i)
        catch=action(15.946,16.25,.95+.055*i)
        spring=action(3.821,4.097,.855+.022*i)
        x=direct(join((0,rifle,1),(.001,shots[1+i],.52)),.206,.192,.154,1.59)
        take('HeronNear',i,x,1.495,-26.3,30+i,[(.068,catch,.079)],'Heron' if not i else None)
        pop=hit('Reports',6.475,6.788,.968+.051*i)
        x=direct(pop,.231,.102,.056,1.45)
        take('CloveNear',i,x,.840,-33.1,40+i,[(.021,spring,.115),(.121,catch,.187)],'Clove' if not i else None)
        # One discharge per callback. The left carrier has a heavier low
        # clack, the right has a brighter, quicker return. Keep the mechanism
        # clear of the next alternating attack, even at the new cadence.
        body=hit('Reports',.106,.457,(.622,.702)[i])
        breech=hit('Reports',*((15.51,15.96),(18.05,18.44))[i],(.84,1.038)[i])
        core=join((0,body,1),((.0036,.0018)[i],breech,(.79,.94)[i]))
        x=direct(core,*((.302,.132,.074,1.71),(.251,.187,.112,1.42))[i])
        x+=level(band(body,48,(141,177)[i]),(.114,.096)[i])*np.exp(-time(body)/.056)
        rack=action(1.431,1.655,.77) if not i else action(12.34,12.54,1.031,'Reports')
        cam=action(3.821,4.097,.807) if not i else action(15.946,16.25,1.082)
        mech=join(((.032,.024)[i],rack,.246),((.069,.061)[i],cam,.201))
        mech=trim(mech[:round(.099*r)],0,.021)
        # Shorten and soften the remote wash for overlapping bursts. Both
        # perspectives remain mono for the existing cache and voice budget.
        for local in (True,False):
            name=('CondorNear'+str(i)) if local else ('Condor2' if i else 'Condor')
            duration=.868 if local else .942
            wash=field(x,duration,10**((-30.5 if local else -28.8)/20),(50 if local else 150)+i)
            shot=x if local else .82*band(x,59,8540)
            gear=mech if local else .33*band(mech,425,4890)
            finish(name,join((0,shot,1),(0,wash,1),(0,gear,1)),duration)
    # The native motor continues away in 3D. Only the local tube, initial
    # gas pulse and the receding wash belong on the first-person channel.
    for i,name in enumerate(('JavelinNear','StingerNear')):
        pop=hit('Reports',6.475,6.795,.842+.245*i)
        x=direct(pop,.191,.109,.074,1.12)
        air=stream('Airstream',15.77+i,16.86+i,1+.145*i)
        t=time(air)
        body=level(band(air,69,855),.098-.036*i,.34)
        edge=level(band(air,1770,10200),.051+.058*i,.34)
        rush=(body+edge)*(1-np.exp(-t/(.051-.035*i)))*np.exp(-t/(.281-.092*i))
        wash=field(x,1.10,10**(-33/20),60+i)
        finish(name,join((0,x,1),(.072-.056*i,rush,1),(0,wash,1)),1.10)
    # Separate wall response. Runtime supplies the distance-dependent delay.
    # Dense early diffusion, no copy of the muzzle transient or periodic IR.
    for i in range(2):
        t=np.arange(round(r*(.328+.037*i)))/r
        scatter=np.random.default_rng(3547+i).standard_normal(len(t))
        body=band(scatter,120,7300)*np.exp(-t/(.043+.005*i))
        low=band(scatter,88,1420)*np.exp(-t/(.074+.011*i))
        impulse=(body+low)*(1-np.exp(-t/.0028))
        reflection=fftconvolve(impulse,shots[i][:1280])[:len(t)]
        put("FieldReturn"+str(i),trim(band(reflection,108,7250),.002,.068),.71)
