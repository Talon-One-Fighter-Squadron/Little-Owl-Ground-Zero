using System;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using P=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldGunner {
        static bool sentTrigger,latched;
        static int windowExit=-1;
        internal static bool LeftWindowThisFrame=>Time.frameCount==windowExit;
        static P lastSent;
        static float nextAim,nextHold,aimBlend;
        static GunnerSight sight;
        static NearHands hands;
        static P visual;
        static Transform drawnBase,drawnBarrel;
        static Q baseRotation,barrelRotation;
        // Render the mount and its child grips in step with the eye. No writes
        // to the joint angles, no smoothing of the aircraft's world position.
        static void DrawMount(ScriptableRenderContext context,Camera camera){
            var s=mine;
            if(s==null||camera!=FieldView.Lens||!s.turret||!s.barrel||drawnBase||
                (visual-s.Angles).sqrMagnitude<.000001f)return;
            drawnBase=s.turret.transform;drawnBarrel=s.barrel;
            baseRotation=drawnBase.localRotation;barrelRotation=drawnBarrel.localRotation;
            drawnBase.localRotation=Q.Euler(0,visual.x,0);
            drawnBarrel.localRotation=Q.Euler(visual.y,0,0);
        }
        static void EndDraw(ScriptableRenderContext context,Camera camera){
            if(camera==FieldView.Lens)RestoreMount();
        }
        static void RestoreMount(){
            if(drawnBase)drawnBase.localRotation=baseRotation;
            if(drawnBarrel)drawnBarrel.localRotation=barrelRotation;
            drawnBase=drawnBarrel=null;
        }
        static bool Enter(Seat s){
            if(mine!=null||FieldControl.Active||!s.Valid)return false;
            if(s.viaPassenger){
                if(FieldPassenger.Carrier!=s.air||!FieldPassenger.HideViewForGun())return false;
            }else if(FieldPassenger.Active||!FieldView.Claim())return false;
            mine=s;
            try{
                CabinAudio.Enter(s.air);
                RenderPipelineManager.beginCameraRendering+=DrawMount;
                RenderPipelineManager.endCameraRendering+=EndDraw;
                sentTrigger=false;latched=true;nextAim=nextHold=aimBlend=0;
                hands=new NearHands();
                hands.Build(s);
                sight=new GunnerSight();
                sight.Build(s);
                Look(s,Time.unscaledTime);
                return true;
            }catch(Exception ex){
                LittleOwl.Log.LogWarning("Window sight unavailable: "+ex.Message);
                Exit();return false;
            }
        }
        static void Exit(){
            if(mine==null)return;
            bool passenger=mine.viaPassenger;
            RenderPipelineManager.beginCameraRendering-=DrawMount;
            RenderPipelineManager.endCameraRendering-=EndDraw;
            CabinAudio.Exit();
            RestoreMount();
            mine=null;
            hands?.Destroy();hands=null;
            sight?.Destroy();sight=null;
            if(passenger){
                windowExit=Time.frameCount;
                FieldPassenger.ReturnFromGun();
            }else FieldView.Release();
        }
        static void Control(float now,float dt){
            var s=mine;
            if(!s.Valid||!FieldView.Active||
               !FieldView.Blocked&&FieldKeys.Down(FieldKey.Exit)){Leave();return;}
            bool accept=!FieldView.Blocked&&(!s.viaPassenger||!FieldPassenger.ChangingWindow);
            bool aim=accept&&FieldKeys.Held(FieldKey.Aim);
            bool fire=accept&&FieldKeys.Held(FieldKey.Fire);
            if(!accept)latched=true;
            else if(!fire)latched=false;
            fire&=!latched;
            aimBlend=MoveTowards(aimBlend,aim?1:0,dt*5.8f);
            if(accept){
                if(s.viaPassenger&&FieldKeys.Down(FieldKey.Night)&&NightVision.i&&!(GameManager.playerInput?.GetButtonDown("Night Vis")??false))
                    NightVision.Toggle();
                var move=FieldView.LookDelta(dt,Lerp(1,GunnerRules.SightFov/FieldView.fieldOfView.Value,SmoothStep(0,1,aimBlend)));
                var joint=s.Angles;
                var request=s.aim;
                GunnerRules.Input(joint.x,joint.y,move.x,move.y,s.yawRate,s.pitchRate,ref request.x,ref request.y);
                s.aim=Constrain(s,request);
            }
            bool change=accept&&FieldKeys.Down(FieldKey.GunnerReload)&&CanReload(s);
            if(change)fire=false;
            bool edge=sentTrigger!=fire||change;
            if(AirNetwork.Authority||edge||now>=nextHold||now>=nextAim&&(lastSent-s.aim).sqrMagnitude>.0004f){
                // Leave headroom under the 48/s peer budget for reliable edges.
                nextAim=now+(fire?1f/40f:1f/30f);
                nextHold=now+(fire?.06f:.30f);
                lastSent=s.aim;sentTrigger=fire;
                SendAim(s,s.aim,fire,edge,now,change);
            }
        }
        static P Constrain(Seat s,P requested){
            // Apply native azimuth, positive and negative firing cones, then
            // keep at least three degrees of toe-out at the forward jamb.
            var actual=s.Angles;
            // Keep input within the moving gunner's natural field of view.
            float tilt=Clamp(Clamp(requested.y,actual.y-12,actual.y+12),-19.9f,29.9f);
            float yaw=Clamp(requested.x,actual.x-18,actual.x+18);
            return new P(GunnerRules.Traverse(yaw,tilt,s.side),tilt);
        }
        static void Look(Seat s,float now){
            float a=SmoothStep(0,1,aimBlend),time=now-s.lastShot;
            float kick=time>=0&&time<.32f?Exp(-time*22)*Sin(Min(PI*.5f,time*53)):0;
            float rise=(s.fit==Fit.Grenade?.76f:.31f)*kick;
            float fraction=(float)((Time.timeAsDouble-Time.fixedTimeAsDouble)/Time.fixedDeltaTime);
            fraction=Clamp01(fraction);
            var joint=s.Angles;
            visual=new P(GunnerRules.Between(s.previous.x,joint.x,s.stepIn.x,s.stepOut.x,fraction),
                         GunnerRules.Between(s.previous.y,joint.y,s.stepIn.y,s.stepOut.y,fraction));
            // Sight over the 25 cm feed box. Keep the real spade grips in
            // the wider view and the muzzle below the reticle when leaning in.
            GunnerRules.SightOffset(visual.x*s.side,a,out float right,out float aft);
            var eye=new V(right,Lerp(GunnerRules.RestHeight,GunnerRules.SightHeight,a),-aft-.012f*kick);
            var frame=s.pivot.rotation*Q.Euler(visual.y,visual.x,0);
            var rot=frame*Q.Euler(-rise,0,0);
            float fov=Lerp(FieldView.fieldOfView.Value,GunnerRules.SightFov,a);
            if(s.viaPassenger)FieldPassenger.CabinPose(s.barrel.position+frame*eye,rot,fov);
            else FieldView.Pose(s.barrel.position+frame*eye,rot,fov);
            hands?.Pose(s);
            sight?.Refresh(s,now,a,rise,fov,frame,eye);
        }
        // A single canvas exists only while this machine is on a gun.
        sealed class GunnerSight {
            GameObject root;
            RectTransform canvas,ladder,reticle;
            TMP_Text belt,total,notice;
            TMP_FontAsset font;
            Material lettering;
            Texture2D gunMask;
            WindowPipper pipper;
            float next;
            P drift;
            bool tracking;
            int shownBelt=-1,shownTotal=-1,shownTime=-1;
            Gate shownGate=(Gate)255;
            const float referenceRange=200f;
            const float maxSlope=.14054083f; // tan(8 degrees)
            Color green,amber,empty;
            static readonly Color32 ink=new Color32(4,10,8,215);
            RectTransform Place(string name,P anchor,P center,float w,float h){
                var node=new GameObject(name,typeof(RectTransform));
                var r=(RectTransform)node.transform;
                r.SetParent(canvas,false);r.anchorMin=r.anchorMax=anchor;r.anchoredPosition=center;r.sizeDelta=new P(w,h);
                return r;
            }
            Image Stroke(P anchor,P at,float w,float h,Color tint){
                var image=Place("Window sight",anchor,at,w,h).gameObject.AddComponent<Image>();
                image.color=tint;image.raycastTarget=false;return image;
            }
            TMP_Text Text(P anchor,P at,float w,float size,TextAlignmentOptions alignment){
                var t=Place("Window status",anchor,at,w,size+8).gameObject.AddComponent<TextMeshProUGUI>();
                if(font)t.font=font;
                // A single local SDF outline keeps type legible on sky and snow.
                // Never edit the game's font material.
                if(!lettering&&t.fontSharedMaterial&&t.fontSharedMaterial.HasProperty("_OutlineWidth")){
                    lettering=new Material(t.fontSharedMaterial);
                    lettering.SetColor("_OutlineColor",ink);
                    lettering.SetFloat("_OutlineWidth",.23f);
                    lettering.EnableKeyword("OUTLINE_ON");
                }
                if(lettering)t.fontSharedMaterial=lettering;
                t.fontSize=size;t.raycastTarget=false;t.richText=false;t.color=green;
                t.alignment=alignment;t.textWrappingMode=TextWrappingModes.NoWrap;
                return t;
            }
            // The stock line art has an opaque, slightly green black level.
            // Make a private alpha mask once on entry, before mip filtering.
            // No additive quad, shared material changes or per-frame copies.
            void GunIcon(Sprite sprite,P corner){
                if(!sprite||!sprite.texture)return;
                var previous=RenderTexture.active;
                RenderTexture temp=null;
                try{
                    const int w=512,h=256;
                    var uv=UnityEngine.Sprites.DataUtility.GetOuterUV(sprite);
                    temp=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                    Graphics.Blit(sprite.texture,temp,new P(uv.z-uv.x,uv.w-uv.y),new P(uv.x,uv.y));
                    RenderTexture.active=temp;
                    gunMask=new Texture2D(w,h,TextureFormat.RGBA32,true,false){
                        name="Ibis / weapon mask",hideFlags=HideFlags.HideAndDontSave,
                        filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp};
                    gunMask.ReadPixels(new Rect(0,0,w,h),0,0,false);
                    var pixels=gunMask.GetPixelData<Color32>(0);
                    for(int i=0;i<pixels.Length;i++){
                        var c=pixels[i];
                        int light=(c.r+2*c.g+c.b)>>2;
                        int alpha=Clamp((light-16)*3/2,0,255);
                        pixels[i]=new Color32(255,255,255,(byte)(alpha*c.a/255));
                    }
                    gunMask.Apply(true,true);
                    var icon=Place("Window weapon",corner,new P(-234,59),140,70).gameObject.AddComponent<RawImage>();
                    icon.raycastTarget=false;icon.color=green;icon.texture=gunMask;
                }catch(Exception ex){
                    LittleOwl.Log.LogWarning("Window weapon icon: "+ex.Message);
                }finally{
                    RenderTexture.active=previous;
                    if(temp)RenderTexture.ReleaseTemporary(temp);
                }
            }
            void Readout(Seat s){
                // Borrow only the typeface and weapon art. The pilot's station
                // combines two guns, while these figures belong to one window.
                var hud=SceneSingleton<CombatHUD>.i;
                var station=hud?hud.GetComponentInChildren<WeaponStatus>(true):null;
                var sample=station?station.GetComponentInChildren<TextMeshProUGUI>(true):null;
                if(sample)font=sample.font;
                if(!font&&Flight.action&&Flight.action.page?.CrewFont)font=Flight.action.page.CrewFont;
                var theme=NuclearOption.UIStyleSystem.ThemeManager.Active;
                var palette=theme?theme.ColorTheme:null;
                green=palette?palette.AllClear:(Color)new Color32(145,255,148,255);
                amber=palette?palette.Warning:(Color)new Color32(255,193,111,255);
                empty=palette?palette.Alert:amber;
                P corner=new P(1,0);
                GunIcon(s.gun.info.weaponIcon,corner);
                var label=Text(corner,new P(-110,43),148,18,TextAlignmentOptions.MidlineRight);
                label.text=(s.side<0?"LEFT  ":"RIGHT  ")+(s.fit==Fit.Grenade?"40mm":"12.7mm");
                belt=Text(corner,new P(-140,61),74,32,TextAlignmentOptions.BaselineRight);
                total=Text(corner,new P(-61,61),70,21,TextAlignmentOptions.BaselineLeft);
                notice=Text(corner,new P(-154,105),236,19,TextAlignmentOptions.MidlineRight);
                notice.text=string.Empty;
            }
            internal void Build(Seat s){
                root=new GameObject("INF / Window station",typeof(RectTransform),typeof(Canvas));
                canvas=(RectTransform)root.transform;
                var ui=root.GetComponent<Canvas>();ui.renderMode=RenderMode.ScreenSpaceOverlay;ui.sortingOrder=98;
                var scale=root.AddComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scale.referenceResolution=new P(1920,1080);scale.matchWidthOrHeight=1;
                Readout(s);
                P center=new P(.5f,.5f);
                canvas=reticle=Place("Bore",center,P.zero,38,38);
                pipper=reticle.gameObject.AddComponent<WindowPipper>();
                pipper.raycastTarget=false;pipper.color=green;
                if(s.fit==Fit.Grenade){
                    // Holdover marks for a level, stationary aircraft. They
                    // contain no ranging, terrain sampling or target knowledge.
                    ladder=Place("GMG scale",center,P.zero,1,1);
                    canvas=ladder;
                    var info=s.gun.info;
                    for(int m=200;m<=600;m+=200){
                        // DropRatio already includes sight height. The moving
                        // parent applies the 200 m parallax to every mark.
                        float drop=GunnerRules.DropRatio(m,info.muzzleVelocity,info.dragCoef,info.gravMult);
                        float y=((GunnerRules.SightHeight-GunnerRules.MuzzleHeight)/referenceRange-drop)*540/Tan(GunnerRules.SightFov*Deg2Rad*.5f);
                        float w=m==400?22:14;
                        Stroke(center,new P(0,y),w+1.5f,3,ink);
                        Stroke(center,new P(0,y),w,1.5f,green);
                        var mark=Text(center,new P(33,y),36,15,TextAlignmentOptions.MidlineLeft);
                        mark.text=m.ToString();
                    }
                    ladder.gameObject.SetActive(false);
                }
            }
            internal void Refresh(Seat s,float now,float aim,float rise,float fov,Q frame,V eye){
                bool show=!FieldView.Blocked&&(!s.viaPassenger||!FieldPassenger.ChangingWindow);
                if(!root)return;
                if(root.activeSelf!=show)root.SetActive(show);
                if(!show){tracking=false;return;}
                // Follow the inherited velocity used by Gun.SpawnBullet in
                // the same interpolated frame as the rendered barrel. Filter
                // only the motion cue so the sight still reacts to recoil.
                var g=s.gun;
                var body=g.velocityInherit;
                var v=body?Q.Inverse(frame)*body.linearVelocity:V.zero;
                var slope=new P(v.x,v.y)*(.75f/Max(1f,g.info.muzzleVelocity+v.z));
                slope=P.ClampMagnitude(slope,maxSlope);
                drift=tracking?P.LerpUnclamped(drift,slope,1-Exp(-30*Time.unscaledDeltaTime)):slope;
                tracking=true;
                var ray=new V(drift.x-eye.x/referenceRange,
                    drift.y+(GunnerRules.MuzzleHeight-eye.y)/referenceRange,1);
                if(rise!=0)ray=Q.Euler(rise,0,0)*ray;
                var offset=new P(ray.x,ray.y)*(540/(ray.z*Tan(fov*Deg2Rad*.5f)));
                if((offset-reticle.anchoredPosition).sqrMagnitude>.0004f)reticle.anchoredPosition=offset;
                if(ladder&&ladder.gameObject.activeSelf!=(aim>.99f))ladder.gameObject.SetActive(aim>.99f);
                if(now<next)return;
                next=now+.08f;
                // Sampling stays at the old cadence. Only changes dirty text meshes.
                int loaded=g.GetAmmoLoaded(),remaining=g.ammo;
                if(loaded!=shownBelt){shownBelt=loaded;belt.SetText("{0}",loaded);}
                if(remaining!=shownTotal){shownTotal=remaining;total.SetText("/ {0}",remaining);}
                var state=s.gate==Gate.Firing?Gate.Ready:s.gate;
                if(state==Gate.Traverse)state=Gate.Structure;
                if(state!=shownGate){
                    shownGate=state;shownTime=-1;
                    var tint=state==Gate.Ready?green:state==Gate.Empty?empty:amber;
                    pipper.color=tint;
                    notice.color=tint;
                    belt.color=state==Gate.Empty?empty:green;
                    if(state!=Gate.Reload)
                        notice.text=state==Gate.Safe?"SAFE":state==Gate.Structure?"BLOCKED":state==Gate.Empty?"EMPTY":string.Empty;
                }
                if(state==Gate.Reload){
                    int time=CeilToInt(Max(0,reload(g))*10);
                    if(time!=shownTime){
                        shownTime=time;
                        if(time>0)notice.SetText("RELOAD {0:1}s",time*.1f);
                        else notice.text="RELOAD";
                    }
                }
            }
            internal void Destroy(){
                if(root){root.SetActive(false);UnityEngine.Object.Destroy(root);}root=null;
                if(lettering)UnityEngine.Object.Destroy(lettering);lettering=null;
                if(gunMask)UnityEngine.Object.Destroy(gunMask);gunMask=null;
            }
        }
        static void DrawCrew(Seat s,float now){
            if(s.badFigure||!AirCargo.model||!CameraStateManager.i||now<s.nextPose)return;
            float dist=(CameraStateManager.i.transform.position-s.barrel.position).sqrMagnitude;
            // While a remote leave is in flight, show the original seated
            // gunner. Unbind destroys this rig before the next occupant.
            if(s!=mine&&(dist>450*450||s.figure?.windowShadowOnly==true)){
                s.stock?.Cover(false);
                if(s.figure!=null&&s.figure.Exists&&s.figure.Root.gameObject.activeSelf)s.figure.Root.gameObject.SetActive(false);
                s.nextPose=now+.35f;return;
            }
            if(s.figure==null){
                try{
                    var crew=s.figure=new Rider(AirCargo.model,s.air.transform,true,Rider.IsPala(s.air));
                    crew.Root.name="Ibis "+s.Door+" crew";
                    crew.AirFit(Job.Automatic);crew.InWorld();
                    crew.kit.weapon.gameObject.SetActive(false);
                    crew.kit.pack.gameObject.SetActive(false);
                    // Preserve the full-body shadow underneath the close rig.
                    if(s==mine){
                        crew.windowShadowOnly=true;
                        foreach(var r in crew.Root.GetComponentsInChildren<Renderer>(true))
                            r.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
                    }
                    s.stock=new WindowBody(s);
                }catch(Exception ex){
                    s.stock?.Release();s.stock=null;
                    if(s.figure!=null&&s.figure.Exists)s.figure.Root.gameObject.SetActive(false);
                    LittleOwl.Log.LogWarning("Window crew art: "+ex.Message);
                    s.badFigure=true;return;
                }
            }
            var rig=s.figure;
            if(!rig.Exists){s.stock?.Cover(false);return;}
            if(!rig.Root.gameObject.activeSelf)rig.Root.gameObject.SetActive(true);
            s.nextPose=now+(dist>145*145?.12f:dist>28*28?.033f:0);
            var air=s.air.transform;
            var origin=s.point.transform.position;
            var barrel=s.barrel;
            V grip=barrel.TransformPoint(spade);
            V chair=origin-air.right*(s.side*.708f)-air.forward*.226f-air.up*.201f;
            V reach=V.ProjectOnPlane(grip-chair,air.up);
            V transfer=reach.normalized*Clamp(reach.magnitude-.535f,-.045f,.14f);
            var frame=Q.LookRotation(reach,air.up);
            rig.Place(chair+transfer,frame);
            var local=Q.Inverse(frame)*barrel.rotation;
            var localGrip=rig.Root.InverseTransformPoint(grip);
            float kick=Max(0,1-(now-s.lastShot)*14);
            float yaw=Clamp(DeltaAngle(0,local.eulerAngles.y),-80,80);
            float tilt=DeltaAngle(0,local.eulerAngles.x);
            float lean=Clamp(9+(localGrip.z-.45f)*58-kick*2,4,26);
            float feed=Feed(s);
            GripAt(feed,out var gripL,out var wristL);
            if(feed>0)lean=Min(30,lean+Clamp01((gripL.z+.331f)/.236f)*6);
            var pose=new Posture{
                time=now,seat=1,cabinSeat=true,pitch=lean,twist=yaw*.2f,look=yaw*.7f,nod=tilt*.65f-lean,
                brace=1,release=1,leftFacing=local*wristL,rightFacing=local*RightWrist,
                leftGoal=localGrip+local*(gripL-spade),rightGoal=localGrip+local*(RightHand-spade),
                footL=new V(-.14f,-.40f,.225f),footR=new V(.16f,-.40f,.258f),
                rotL=Q.Euler(0,-10,0),rotR=Q.Euler(0,10,0)
            };
            rig.AirPose(ref pose);
            s.stock?.Cover(true);
        }
    }
    // One small mesh travels with the bore. Rebuilt only for a colour or
    // canvas change, with a fine edge for contrast against light terrain.
    internal sealed class WindowPipper:MaskableGraphic {
        // Feather both sides of each contour across one display pixel.
        // The bore can still move by fractions of a pixel without snapping.
        static void Ring(VertexHelper vh,int first,int count){
            for(int k=0;k<count;k++){
                int i=first+k,j=first+(k+1)%count;
                vh.AddTriangle(i,i+count,j+count);vh.AddTriangle(i,j+count,j);
            }
        }
        static void Corners(VertexHelper vh,P dir,float pad,Color32 c){
            var side=new P(-dir.y,dir.x);
            var a=dir*(7-pad);var b=dir*(17+pad);
            var inner=side*(.95f+pad);var outer=side*(.85f+pad);
            vh.AddVert(a-inner,c,P.zero);vh.AddVert(a+inner,c,P.zero);
            vh.AddVert(b+outer,c,P.zero);vh.AddVert(b-outer,c,P.zero);
        }
        static void Arm(VertexHelper vh,P dir,float pad,float half,Color32 c){
            int i=vh.currentVertCount;
            Corners(vh,dir,pad-half,c);
            vh.AddTriangle(i,i+1,i+2);vh.AddTriangle(i,i+2,i+3);
            c.a=0;
            Corners(vh,dir,pad+half,c);
            Ring(vh,i,4);
        }
        static void Face(VertexHelper vh,float pad,float half,Color32 c){
            Arm(vh,P.left,pad,half,c);Arm(vh,P.right,pad,half,c);
            Arm(vh,P.up,pad,half,c);Arm(vh,P.down,pad,half,c);
            const int n=20;
            int first=vh.currentVertCount;
            for(int layer=0;layer<2;layer++){
                float radius=1.6f+pad+(layer==0?-half:half);
                for(int i=0;i<n;i++){
                    float a=-i*(2*PI/n);
                    vh.AddVert(new P(Cos(a),Sin(a))*radius,c,P.zero);
                    if(layer==0&&i>1)vh.AddTriangle(first,first+i-1,first+i);
                }
                c.a=0;
            }
            Ring(vh,first,n);
        }
        protected override void OnPopulateMesh(VertexHelper vh){
            vh.Clear();
            float half=Clamp(.52f/(canvas?canvas.scaleFactor:1f),.1f,.8f);
            Face(vh,.85f,half,new Color32(5,13,10,180));
            Face(vh,0,half,color);
        }
    }
}
