"""One baked eyecup and etched subtensions. Dynamic readouts use the HUD font."""
def survey():
    from shapes import OUT, Image, np
    # Wide, gently clipped rectangle with a rubber lip. Pixel-centred
    # distance fields keep both eyes and fine reticle strokes symmetrical.
    y,x=np.mgrid[-384:384,-768:768].astype(np.float32)+.5
    def ease(a,b,x):
        t=np.clip((x-a)/(b-a),0,1)
        return t*t*(3-2*t)
    u,v=np.abs(x),np.abs(y)
    a,b=u-308,v-157
    d=np.hypot(np.maximum(a,0),np.maximum(b,0))+np.minimum(np.maximum(a,b),0)-142
    shade=.023+.16*ease(-145,0,d)+.82*ease(-28,1,d)
    edge=(1.12-.0013*y-.00042*x)*(.16*np.exp(-((d-4)/1.7)**2)+.037*np.exp(-((d-12)/5)**2)
        +.095*np.exp(-((d-20)/2)**2)+.033*np.exp(-((d-38)/10)**2))
    rgb=np.stack([.025+.85*edge,.038+edge,.043+edge],axis=-1)
    # A sparse optical scale etched into one plate. Dynamic acquisition
    # corners and range readouts are drawn separately at screen resolution.
    def stroke(a,b,low,high,half):return np.maximum.reduce([a-high,low-a,b-half+np.zeros_like(a)])
    line=np.minimum(stroke(u,v,5.5,13,.72),stroke(v,u,5.5,13,.72))
    line=np.minimum(line,np.hypot(u,v)-1.08)
    # Small, graduated points along the horizon and elevation axis.
    ix=np.rint(u/26)
    h=np.maximum(np.abs(u-ix*26)-.74,v-np.where(ix%5==0,3.15,1.16))
    h=np.maximum(h,np.maximum(24-u,u-365))
    iy=np.rint(v/24)
    vert=np.maximum(np.abs(v-iy*24)-.76,u-1.08)
    vert=np.maximum(vert,np.maximum(22-v,v-169))
    ladder=stroke(y,u,30,141,.6)
    cross=stroke(y,np.abs(u),31,141,np.where(iy%2,4,7))
    ladder=np.minimum(ladder,np.maximum(cross,np.abs(y-iy*24)-.69))
    # Recessed border marks stay clear of the acquisition frame.
    corner=np.minimum(stroke(np.abs(u-374),abs(v-217),0,20,.61),
                      stroke(np.abs(v-211),abs(u-394),0,6,.61))
    line=np.minimum(line,np.minimum(np.minimum(h,vert),np.minimum(ladder,corner)))
    for q,t in ((ease(1.7,.18,line)*.76,[.011,.022,.03]),(ease(.81,-.39,line),[.86,.962,1])):
        behind=shade*(1-q)
        shade=q+behind
        rgb=(rgb*behind[:,:,None]+q[:,:,None]*t)/shade[:,:,None]
    plate=np.concatenate([rgb,shade[:,:,None]],axis=-1)
    Image.fromarray(np.clip(plate*255+.5,0,255).astype('uint8')).save(OUT/'SurveyGlass.png')
