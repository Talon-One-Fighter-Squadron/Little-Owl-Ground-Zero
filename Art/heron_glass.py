"""One static RGBA mask, centered between texels to avoid asymmetric cross wires."""
def plate():
    from shapes import OUT, Image, np
    n=1024
    xy=np.arange(n,dtype=np.float32)-.5*(n-1)
    x,y=np.meshgrid(xy,xy)
    u,v=np.abs(x),np.abs(y)
    r=np.hypot(x,y)
    def smooth(a,b,q):
        f=np.clip((q-a)/(b-a),0,1)
        return f*f*(3-2*f)
    # Darken only the outer third of the glass, add two recessed retention
    # rings and a faint cold reflection high on the lip of the objective.
    shade=(.015+.14*smooth(265,448,r)+.84*smooth(394,452,r))
    rim=smooth(447,449,r)
    lit=np.clip(.5-(x*.36+y*.6)/630,.15,1)
    intensity=(.32*np.exp(-((r-450)/1.15)**2)+.18*np.exp(-((r-457)/2.8)**2)
        +.11*np.exp(-((r-476)/4.6)**2))*lit
    # Subtle grind marks follow the edge of the retaining ring. Keep the
    # optical center clear. A cool crescent and a warmer return sit opposite.
    angle=np.arctan2(y,x)
    grain=(.006*np.sin(221*angle+1.1*np.sin(r*.37))+.004*np.sin(157*angle-3*r))
    intensity+=grain*smooth(427,448,r)
    rgb=np.stack((.065-.049*rim+intensity*.78,.095-.078*rim+intensity*.95,.11-.086*rim+intensity),axis=-1)
    phase=np.cos(angle+2.12)
    bloom=np.exp(-((r-392)/43)**2)*np.maximum(0,phase)**8
    bounce=np.exp(-((r-421)/19)**2)*np.maximum(0,-phase)**12
    rgb+=bloom[:,:,None]*np.array([.11,.225,.27])+bounce[:,:,None]*np.array([.18,.095,.055])
    # Wire distances in the virtual focal plane. Heavy taper fades to fine
    # milled lines with an open central aiming point. No target assistance.
    thin=np.maximum(np.minimum(u,v)-.80,5.-np.maximum(u,v))
    outer=np.minimum(np.maximum(229-u,v-np.clip(.8+.13*(u-229),.8,6)),
                     np.maximum(244-y,u-np.clip(.8+.12*(y-244),.8,6)))
    d=np.minimum(thin,outer)
    def ticks(h,k,along):
        i=np.rint(h/21)
        return np.maximum.reduce([np.abs(h-i*21)-.82,k-np.where(i%2==0,10,5),21-h-3,h-along])
    d=np.minimum(d,np.minimum(ticks(u,v,218),ticks(y,u,239)))
    for i in (2,4,6,8,10):
        j=np.rint(u/21)
        d=np.minimum(d,np.maximum(np.hypot(u-j*21,y-i*21)-1.44,np.maximum(16-u,u-21*(1+i*.5)-4)))
    d=np.maximum(d,r-435)
    shade=np.maximum(shade,smooth(440,455,r))
    outline=smooth(1.65,.1,d)*.44
    a=smooth(.61,-.56,d)
    b=(1-outline)*shade
    rgb=(rgb*b[:,:,None]+outline[:,:,None]*.89)/np.maximum(.001,b+outline)[:,:,None]
    shade=b+outline
    b=(1-a)*shade
    rgb=(rgb*b[:,:,None]+a[:,:,None]*.012)/np.maximum(.001,b+a)[:,:,None]
    shade=b+a
    dot=smooth(2.7,1.2,r)
    rgb=rgb*(1-dot[:,:,None])+np.array([1,.14,.04])*dot[:,:,None]
    shade=np.maximum(shade,dot)
    # Let the actual eyecup cast the silhouette outside the etched glass.
    shade*=1-smooth(453,472,r)
    rgba=np.concatenate((rgb,shade[:,:,None]),axis=-1)
    Image.fromarray(np.clip(rgba*255+.5,0,255).astype('uint8')).save(OUT/'HeronGlass.png')

def clear_pupil(model,front):
    # Partition once at export. Keep the eyepiece shell, knobs and mount.
    # The bolt remains its own independent child. Only the local Heron
    # uses this split, so there is no additional draw on exterior rifles.
    import numpy as np
    xyz=np.frombuffer(b''.join(model.v),'<8f')[:,:3].astype(float)
    xyz-=[0,.195,-.236]
    idx=np.asarray(model.f).reshape(-1,3)
    tri=xyz[idx]
    xy=tri[:,:,:2]/np.maximum(tri[:,:,2:],.015)
    delta=np.roll(xy,-1,axis=1)-xy
    t=np.clip(-(xy*delta).sum(2)/np.maximum((delta*delta).sum(2),1.e-14),0,1)
    d2=((xy+t[:,:,None]*delta)**2).sum(2)
    cross=xy[:,:,0]*delta[:,:,1]-xy[:,:,1]*delta[:,:,0]
    centre=(cross.min(1)>0)|(cross.max(1)<0)
    # A 19 mm radius recess at 138.6 mm from the camera. Keep its
    # short inward-facing rolled lip and remove the opaque cap itself.
    aperture=(d2.min(1)<(.01955/.1386)**2)|centre
    # Two spanner recesses on the closed front glass extend back to
    # .1366. Partition them with the cap; leave the rolled lip in place.
    hidden=aperture & (tri[:,:,2].min(1)>.1364)
    for part,select in ((front,hidden),(model,~hidden)):
        ids,inv=np.unique(idx[select].reshape(-1),return_inverse=True)
        part.v=[model.v[i] for i in ids]
        part.f=inv.reshape(-1).tolist()
