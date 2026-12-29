using UnityEngine;
using UnityEngine.Rendering;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using U=UnityEngine.Object;
using Read=AH16N.Airborne.FieldControl.Reading;
namespace AH16N.Airborne {
    // Draw only one set of local arms. The normal rig stays on the same pose
    // path and casts the player's shadow in the world.
    internal sealed partial class FieldArms {
        readonly Person who;
        readonly Gear kit;
        readonly Transform root,left,right,armL,armR,mag,cover,bolt;
        readonly Transform[] props=new Transform[9];
        readonly Renderer[] body;
        readonly ShadowCastingMode[] previous;
        static Mesh sleeve,supportMesh,triggerMesh;
        static JavelinHands.WindowHand fingers,triggerHand;
        static readonly Material[] uniforms=new Material[2];
        static readonly System.Collections.Generic.Dictionary<Material,Material> eyeMaterials=
            new System.Collections.Generic.Dictionary<Material,Material>(12);
        static AssetBundle eyeBundle;
        static Shader eyeShader;
        static bool eyeTried;
        static void EyeLighting(Renderer r){
            var source=r.sharedMaterial;
            if(!source||source.renderQueue>2500||!source.HasProperty("_Surface")||source.GetFloat("_Surface")!=0)return;
            // One opaque draw for this local mesh. Preserve the depth of the
            // moving arms without sampling screen-space occlusion or
            // the color under the gun. The glass stays on its own shader.
            if(!eyeTried){
                eyeTried=true;
                try{
                    using(var f=AirObjects.Data("owleye.bundle"))
                    using(var reader=new System.IO.BinaryReader(f))
                        eyeBundle=AssetBundle.LoadFromMemory(reader.ReadBytes((int)f.Length));
                    var program=eyeBundle?eyeBundle.LoadAsset<Shader>("Assets/Eye.shader"):null;
                    if(program&&program.isSupported)eyeShader=program;
                }catch(System.Exception e){
                    LittleOwl.Log.LogWarning("Retained original field lighting: "+e.Message);
                }
            }
            if(!eyeShader)return;
            if(!eyeMaterials.TryGetValue(source,out var local)){
                local=new Material(eyeShader){name=source.name+" / first person"};
                local.CopyPropertiesFromMaterial(source);
                // The opaque near pass has no screen-space occlusion. Pull
                // down the sunlit finish of equipment only. Skin, optics,
                // world materials and night-vision exposure stay independent.
                if(source==AirObjects.finish){
                    var dye=source.GetColor("_BaseColor");
                    local.SetColor("_BaseColor",new Color(dye.r*.79f,dye.g*.775f,dye.b*.76f,dye.a));
                    local.SetFloat("_Smoothness",source.GetFloat("_Smoothness")*.76f);
                    local.SetFloat("_Metallic",source.GetFloat("_Metallic")*.83f);
                }
                local.renderQueue=(int)RenderQueue.Geometry;
                eyeMaterials.Add(source,local);
            }
            r.sharedMaterial=local;
        }
        internal static void Release(){
            ReleaseScreen();
            foreach(var m in eyeMaterials.Values)if(m)U.Destroy(m);
            eyeMaterials.Clear();
            if(eyeBundle)eyeBundle.Unload(true);
            eyeBundle=null;eyeShader=null;eyeTried=false;
            ReleaseTraces();
            ReleaseGlass();
            fingers?.Release();fingers=null;supportMesh=null;
            triggerHand?.Release();triggerHand=null;triggerMesh=null;
            if(sleeve)U.Destroy(sleeve);sleeve=null;
            for(int i=0;i<uniforms.Length;i++){
                var m=uniforms[i];
                if(m){U.Destroy(m.GetTexture("_BaseMap"));U.Destroy(m);}
                uniforms[i]=null;
            }
        }
        HandItem active;
        internal bool TubeRaised=>active==HandItem.Tube&&swap<.42f;
        float swap,down,sway,check,empty,sprint,sideways,forward,loadTime,lowerRate;
        bool dryReload,caseDue;
        float heronShot=-4f;
        float lateral,drive,sprintRate,brace,braceRate;
        bool openGlove;
        Transform ring;
        float attending,hauling;
        Transform Child(string name){
            var t=new GameObject(name){layer=root.gameObject.layer}.transform;t.SetParent(root,false);return t;
        }
        static void NearOnly(Transform t){
            if(!t)return;
            foreach(var l in t.GetComponentsInChildren<LODGroup>(true))l.ForceLOD(0);
            foreach(var r in t.GetComponentsInChildren<Renderer>(true)){
                r.shadowCastingMode=ShadowCastingMode.Off;r.allowOcclusionWhenDynamic=false;
                EyeLighting(r);
                r.motionVectorGenerationMode=MotionVectorGenerationMode.Object;
            }
        }
        internal FieldArms(Person p):this(p,false){}
        internal FieldArms(Person p,bool bench,bool line=false){
            who=p;kit=p.rig.kit;
            var source=p.rig.Root;
            // The passenger view already owns concealment. Do not take a
            // second snapshot or construct an unused rifle on the bench.
            body=bench?System.Array.Empty<Renderer>():source.GetComponentsInChildren<Renderer>(true);
            previous=new ShadowCastingMode[body.Length];
            for(int i=0;i<body.Length;i++)previous[i]=body[i].shadowCastingMode;
            root=new GameObject("INF / Arms"){layer=source.gameObject.layer}.transform;
            if(!bench){
                var gun=props[0]=AirObjects.FirstPerson(kit.key,root);
                if(kit.job==Job.Marksman)bolt=gun.GetChild(0);
                if(kit.job==Job.Gunner){
                    cover=AirObjects.FirstPerson(kit.SecondKey,gun);
                    cover.localPosition=kit.SecondHome;
                }
                if(Prism(kit)||kit.job==Job.Marksman)MountGlass(gun,kit.sight.x);
                if(kit.job==Job.Cannon||kit.job==Job.Gunner){
                    cradleHead=AirObjects.Attach("Carriage",gun);
                    cradleStem=AirObjects.Attach("PostSlide",cradleHead);
                    cradleStem.localScale=new V(1,.34f,1);
                    cradleStem.localPosition=V.down*.34f;
                    if(kit.job==Job.Gunner)cradleHead.localScale=new V(.78f,.78f,1);
                    AirObjects.Set(cradleHead,false);
                }
                if(kit.job==Job.Cannon){
                    mag=AirObjects.FirstPerson("CondorDrum",gun);mag.localPosition=kit.feed;
                    cover=AirObjects.FirstPerson("CondorDrum",gun);cover.localPosition=kit.SecondHome;
                }else if(kit.job==Job.Gunner)mag=FitBelt(gun);
                else mag=AirObjects.Attach(kit.key+"Mag",gun,kit.feed);
                if(kit.job==Job.Grenadier)FitCylinder(gun);
                if(kit.tern)bolt=AirObjects.Attach("TernLatch",gun,Gear.LatchRest);
            }
            left=Gear.Glove(root,true);right=Gear.Glove(root,false);
            if(!left||!right)throw new System.InvalidOperationException("Grip unavailable");
            if(line||kit.vertical||kit.heavy||kit.job==Job.Marksman||FieldMedical.Medic(who))FitWorkingHand();
            // Cache local high-detail gloves for the mission. No finger
            // simulation on remote bodies or allocation per magazine.
            var detail=left.GetChild(0).GetComponent<MeshFilter>();
            if(!supportMesh){
                fingers=new JavelinHands.WindowHand(detail,true);
                supportMesh=detail.sharedMesh;
            }else detail.sharedMesh=supportMesh;
            fingers.Flex(0,kit.rvg?1:0);
            if(!sleeve)sleeve=Sleeve();
            int index=Rider.IsPala(bench?FieldPassenger.Carrier:p.body)?1:0;
            var cloth=uniforms[index];
            if(!cloth){
                cloth=uniforms[index]=new Material(left.GetComponentInChildren<Renderer>().sharedMaterial){name="Field sleeve"};
                cloth.SetTexture("_BaseMap",Fabric(index==1));cloth.SetFloat("_Smoothness",.17f);
            }
            Transform Arm(string name){
                var a=Child(name);a.gameObject.AddComponent<MeshFilter>().sharedMesh=sleeve;
                a.gameObject.AddComponent<MeshRenderer>().sharedMaterial=cloth;return a;
            }
            armL=Arm("Forearm L");armR=Arm("Forearm R");
            NearOnly(root);swap=.9f;Conceal();
            if(line){active=HandItem.HandsFree;fingers.Flex(0,0);return;}
            if(bench){
                swap=1;Select(HandItem.Tube);
                if(!BenchTube)AirObjects.Set(root,false);
            }
        }
        bool workingHand;
        void FitWorkingHand(){
            if(workingHand)return;
            var palm=right.GetChild(0).GetComponent<MeshFilter>();
            if(!triggerMesh){
                triggerHand=new JavelinHands.WindowHand(palm,false,false);
                triggerMesh=palm.sharedMesh;
            }else palm.sharedMesh=triggerMesh;
            triggerHand.Flex(0);
            workingHand=true;
        }
        void Conceal(){
            for(int i=0;i<body.Length;i++)if(body[i]&&body[i].shadowCastingMode!=ShadowCastingMode.ShadowsOnly)
                body[i].shadowCastingMode=ShadowCastingMode.ShadowsOnly;
        }
        void Select(HandItem next){
            Transform t=props[(int)next];
            if(!t){
                if(next==HandItem.Tube){
                    if(who.launcher==TubeRole.Stinger){
                        t=StingerArt.Create(root,false,out tubeFold);if(t)tubeFold.Set(1);
                    }else{t=JavelinArt.Create(root,false);if(t)JavelinArt.SetCover(t,1);}
                }else if(next==HandItem.Cover)t=FieldBarricadeArt.Create(root,true);
                else if(next==HandItem.Aid){
                    FitWorkingHand();
                    t=AirObjects.Dressing(root);
                    compress=AirObjects.FoldedPad(root);
                    NearOnly(compress);
                }
                else t=FieldSignals.Model((byte)next,root)?.transform;
                if(!t)return;
                if(next==HandItem.Smoke){ring=FieldSignals.Ring(t);FitWorkingHand();}
                NearOnly(t);props[(int)next]=t;
            }
            fingers.Flex(0,next==HandItem.Weapon&&kit.rvg?1:0);openGlove=false;
            if(workingHand)triggerHand.Flex(0);
            if(active==HandItem.Aid)ResetCare();
            if(active==HandItem.Laser&&phone){AirObjects.Set(phone,false);wasLinked=false;}
            empty=0;
            AirObjects.Set(props[(int)active],false);AirObjects.Set(t,true);active=next;
        }
        void Hand(Transform glove,Transform arm,int side,V grip,Q turn){
            glove.SetLocalPositionAndRotation(grip,turn);
            var wrist=grip+turn*new V(side*.032f,-.010f,-.061f);
            bool supported=side<0&&active==HandItem.Weapon&&kit.rvg;
            float hold=supported?1-Smooth(.014f,.196f,loadTime)+
                (kit.section?Smooth(dryReload?.882f:.742f,dryReload?.995f:.934f,loadTime):Smooth(.728f,dryReload?.804f:.928f,loadTime)):0;
            var elbow=new V(side*(.271f+.037f*hold),-.319f-.038f*hold,-.069f);
            if(supported&&kit.job==Job.Gunner){
                // The hanging box sits directly across a straight reach from
                // the camera. Drop the elbow forward of its bottom corner.
                // Follow the weapon through recoil and sight alignment, then
                // swing outside the pouch on the way to the cover latch.
                float lift=Smooth(.009f,.072f,loadTime);
                float back=Smooth(dryReload?.882f:.824f,dryReload?.995f:.966f,loadTime);
                float clear=1-Smooth(.19f,.73f,lift)+Smooth(.32f,.74f,back);
                if(clear>0){
                    Q basis=loadTime>0?props[0].localRotation:turn;
                    elbow=V.Lerp(elbow,wrist+basis*new V(-.254f,-.239f,-.024f),clear);
                }
            }
            if(supported&&kit.tern&&dryReload&&loadTime>.728f){
                float arch=Smooth(.728f,.824f,loadTime)*(1-Smooth(.898f,.999f,loadTime));
                elbow+=new V(-.095f,-.092f,.114f)*arch;
            }
            V fore=wrist-elbow;
            float n=Max(.02f,fore.magnitude);
            arm.SetLocalPositionAndRotation(wrist,Q.LookRotation(fore/n,V.up));
            float cuff=active==HandItem.Laser&&wasLinked?.89f:1-.102f*hold;
            arm.localScale=new V(cuff,cuff,Max(.235f,n));
        }
        static float Smooth(float a,float b,float u)=>SmoothStep(0,1,InverseLerp(a,b,u));
        internal void Update(V eye,Q rotation,in Read r,FootIntent c,float dt,float aim,float walk,float step,float impulse,V lag,bool shot){
            if(!root)return;
            if(check<=Time.unscaledTime){check=Time.unscaledTime+.3f;Conceal();}
            StepSwap(c.item,dt);
            bool cart=kit.job==Job.Cannon;
            bool block=r.joined&&!r.set&&!cart;
            down=SmoothDamp(down,block?1:r.lower,ref lowerRate,.049f,18,dt);
            bool rushing=r.running&&!block;
            sprint=SmoothDamp(sprint,rushing?1:0,ref sprintRate,rushing?.119f:.089f,12,dt);
            bool tool=active!=HandItem.Weapon,launcher=active==HandItem.Tube;
            bool optic=active==HandItem.Laser||launcher||!tool&&kit.job==Job.Marksman;
            bool precision=!tool&&kit.job==Job.Marksman;
            if(precision&&shot){heronShot=Time.time;caseDue=true;}
            if(!precision)caseDue=false;
            bool openSight=launcher&&who.launcher==TubeRole.Stinger;
            if(launcher&&shot&&r.tubes==0)spentAt=Time.time;
            bool visible=!FieldView.Blocked&&(openSight||precision||!optic||aim<.84f);
            AirObjects.Set(root,visible);
            if(visible)Carry(eye,rotation);
            // Cases already in flight stay in world space as the arms turn.
            if(cases!=null)StepCases(dt,visible);
            if(!visible){
                if(caseDue&&Time.time-heronShot>=.340f)caseDue=false;
                return;
            }
            var item=props[(int)active];
            float u=Time.time;
            if(active==HandItem.Laser){
                float range=FieldStand.Distance(who);
                if(range>=0){
                    wasLinked=true;
                    float standAge=FieldStand.Since(who);
                    Terminal(item,standAge,aim,step,walk,lag);
                    UpdateScreen(range,c.color,standAge<FieldStand.Span,c.yaw);
                    return;
                }
                if(wasLinked){
                    AirObjects.Set(phone,false);AirObjects.Set(item,true);
                    wasLinked=false;packedAt=Time.time;fingers.Flex(0);triggerHand.Flex(0);
                }
            }
            if(active==HandItem.Cover){
                float progress=FieldBarricade.Active(who);
                bool away=progress<0&&FieldBarricade.Owns(who);
                FieldBarricadeArt.Hands(away?1:Max(0,progress),out var pack,out var facing,
                    out var gloveL,out var wristL,out var gloveR,out var wristR);
                V offset=V.down*(.065f*sprint)+
                    new V(-lag.x*.004f,.006f*walk*Sin(step)-lag.y*.004f,0);
                item.SetLocalPositionAndRotation(pack+offset,facing);
                AirObjects.Set(item,!away&&progress<.45f);
                Hand(left,armL,-1,gloveL+offset,wristL);
                Hand(right,armR,1,gloveR+offset,wristR);
                return;
            }
            // Do not displace the glass from the reticle when the sight
            // is still up. Ease into the tucked pose as the stock drops.
            float lower=down*(1-Smooth(.52f,.96f,aim));
            float eased=SmoothStep(0,1,swap);
            // Blend irregular network samples only for the rendered hands.
            // The actual exchange and sounds are driven by Stores.Tick.
            if(!r.loading){loadTime=0;priorRounds=r.mag;}
            else{
                if(loadTime<=0)loadCount=AirNetwork.Client?Clamp(6-priorRounds,1,6):Max(1,who.stores.replenish);
                dryReload=r.spent;
                loadTime=AirNetwork.Client?Lerp(loadTime,r.reload,1-Exp(-dt*32)):r.reload;
            }
            if(!tool&&kit.job==Job.Gunner)StepBelt(dt,shot,r.mag,loadTime);
            if(AirNetwork.Client)MirrorSectionAudio(in r);
            bool charge=kit.tern&&dryReload&&loadTime>0;
            float recoverAt=kit.tern?(charge?.852f:.681f):kit.job==Job.Cannon?.866f:kit.job==Job.Grenadier?.825f:(dryReload?.828f:.734f);
            float busy=tool?0:Smooth(0,kit.tern?.211f:.222f,loadTime)*(1-Smooth(recoverAt,.999f,loadTime));
            bool tossed=active==HandItem.Chem||active==HandItem.Smoke||active==HandItem.IR;
            bool inHand=!tossed||FieldSignals.InHand(who,(byte)active);
            if(tossed)AirObjects.Set(item,inHand);
            if(active==HandItem.Smoke)FieldSignals.Tint(item,who);
            // Use the accepted throw clock, including replicated releases.
            // A denied throw must not mime an object leaving the hand.
            var signals=who.signals;
            float age=tossed&&signals!=null&&signals.tool==(byte)active&&signals.release>0?
                u-signals.release:2;
            // Retract after the follow-through. Pick up the next item
            // below frame, even if fire was tapped again immediately.
            if(tossed&&age>=0&&age<.38f)empty=Smooth(.079f,.308f,age);
            else empty=MoveTowards(empty,inHand?0:1,dt*(inHand?6.4f:4.65f));
            float pullPin=0,draw=0,open=0,primeReach=0,commit=0;
            bool smoke=active==HandItem.Smoke;
            if(tossed&&age<.38f){
                pullPin=smoke?Smooth(-.275f,-.205f,age):0;
                draw=Smooth(smoke?-.264f:-.297f,-.135f,age)*(1-Smooth(-.135f,.015f,age));
                open=Smooth(-.024f,.037f,age)*(1-Smooth(.121f,.33f,age));
                primeReach=smoke?Smooth(-.328f,-.265f,age)*(1-Smooth(-.225f,-.103f,age)):0;
                commit=Smooth(-.245f,-.009f,age)*(1-Smooth(.033f,.293f,age));
            }
            V grip=kit.grip,trigger=V.zero,pose=new V(.145f,-.232f,.27f),sight=-kit.sight;
            if(precision){
                pose=new V(.151f,-.245f,.354f);
                // Slide the supporting palm under the rear of the handguard
                // as the stock comes up. Keep the thumb below the sightline.
                grip+=new V(0,-.039f,-.064f)*Smooth(.28f,.876f,aim);
            }
            if(!tool&&kit.job==Job.Gunner)pose=new V(.129f,-.239f,.325f);
            if(!tool&&kit.tern){grip=new V(0,.031f,.215f);pose.z+=.016f;pose.y-=.006f;}
            if(!tool&&kit.section)pose=kit.job==Job.Grenadier?
                new V(.178f,-.236f,.314f):new V(.146f,-.238f,.305f);
            // Keep a clear line over the mechanical sight housing.
            if(Prism(kit)){
                float half=Tan(FieldView.fieldOfView.Value*(Deg2Rad*.5f))*.5f;
                sight=PrismSight(half);
                if(!tool)FocusGlass(aim);
            }else if(precision){
                // Keep the axis through the 38 mm rear aperture in heron.py.
                sight=new V(0,-.195f,.236f);
                FocusGlass(aim);
            }else{
                if(kit.job==Job.Cannon&&!tool){
                    pose=new V(.118f,-.285f,.373f);
                    sight.z+=.049f;
                }
                sight.z+=.067f;
            }
            CareStroke care=default;
            Q rest=Q.Euler(2,-11,-4);
            if(launcher){
                bool aa=who.launcher==TubeRole.Stinger;
                trigger=aa?StingerArt.FiringHand:JavelinArt.FiringHand;
                grip=aa?StingerArt.SupportHand:JavelinArt.SupportHand;
                sight=-(aa?StingerArt.Eyepiece:JavelinArt.Eyepiece)+V.forward*.105f;
                pose=sight+new V(.063f,-.129f,.085f);rest=Q.Euler(8,-8,-4);
            }else if(tool){
                pose=new V(.113f,-.15f,.367f);rest=Q.Euler(-5,-22,-6);
                sight=V.forward*.154f;
                if(active==HandItem.Laser){
                    // Rest with the objectives hanging down, thumbs under
                    // the bench and elbows tucked at the ribs.
                    pose=new V(.024f,-.198f,.406f)+V.down*(.34f*(1-Smooth(0,.34f,Time.time-packedAt))+(FieldControl.Planning?.086f:0));
                    rest=Q.Euler(69,-4,-2);
                    sight=new V(0,-.004f,.178f);
                }else if(optic){
                    grip=new V(-.068f,-.026f,0);trigger=new V(.068f,-.026f,0);
                }else if(active==HandItem.Aid){
                    care=LiftPouch(item,c.Has(FieldBits.Drag),r.treatment,dt,out pose,out rest);
                }else{
                    // The world rig releases the marker from its left hand.
                    // Keep the contact point and follow-through on that side.
                    grip=new V(-.013f,-.012f,0);trigger=new V(.048f,.043f,-.001f);
                    if(!smoke)grip.y=active==HandItem.IR?-.023f:-.032f;
                    CastPose(age,smoke,primeReach,draw,open,walk*Sin(step),out pose,out rest);
                }
            }
            bool direct=!tool||optic;
            V at=V.Lerp(pose,sight,direct?aim:0);
            Q turn=Q.Slerp(rest,Q.identity,direct?aim:0);
            if(active==HandItem.Laser){
                // Rotate about the elbows. First lift clear of the chest,
                // then roll the cups level as the device comes back in.
                float lift=Smooth(0,.98f,aim);
                float arc=4*lift*(1-lift);
                at=V.Lerp(pose,sight,lift)+new V(-.004f,-.012f,.066f)*arc;
                turn=Q.Slerp(rest,Q.identity,Smooth(.025f,.89f,aim));
            }
            if(openSight){
                // Pivot about the real rear aperture, keeping both sights
                // coaxial. Cant the tube without rolling the player's head.
                Q cant=Q.Euler(0,0,-21);
                V peep=StingerArt.Eyepiece+V.forward*.020f;
                at=V.Lerp(pose,V.forward*.130f-cant*peep,aim);
                turn=Q.Slerp(rest,cant,aim);
            }
            float guide=launcher?ExchangeTube(item,openSight,r.tubeUntil,r.tubes,u,ref at,ref turn):0;
            float follow=1-Exp(-dt*(kit.heavy?10:14));
            sway=LerpUnclamped(sway,walk,follow);
            float sweep=Sin(step)*sway;
            float breath=Sin(u*1.63f);
            bool firing=!tool&&(shot||c.Has(FieldBits.Fire))&&!r.loading&&!r.wall;
            brace=SmoothDamp(brace,firing?1:0,ref braceRate,firing?.076f:.148f,18,dt);
            float supportFire=brace*(1-aim)*(1-busy)*(1-lower)*(1-eased);
            float run=SmoothStep(0,1,sprint)*(1-lower)*(1-aim)*(1-busy)*(1-supportFire);
            float weight=kit.heavy?1.24f:kit.job==Job.Marksman?1.13f:tool?1:
                kit.job==Job.Grenadier?1.17f:kit.job==Job.Automatic?1.06f:1;
            float drift=(1-.96f*aim)*(1-.66f*busy)*(1-.52f*supportFire);
            var pace=Q.Euler(0,-c.yaw,0)*r.velocity;
            float strafe=Clamp(pace.x*.33f,-1,1),advance=Clamp(pace.z*.27f,-1,1);
            // The waist leads the weapon. Deceleration produces a short
            // counter-swing on the loaded side instead of snapping to rest.
            float lead=1-Exp(-dt*29);
            lateral=LerpUnclamped(lateral,strafe,lead);
            drive=LerpUnclamped(drive,advance,lead);
            sideways=LerpUnclamped(sideways,lateral,follow);
            forward=LerpUnclamped(forward,drive,follow);
            float brake=forward-drive;
            float swing=sideways-lateral;
            float bounce=Cos(2*step+.47f)*sway;
            float plant=(Abs(swing)+Abs(brake))*(1-aim)*(1-busy);
            float strideSide=Sin(step+.31f);
            if(!tool){
                // Keep the sight clear in a hip burst. Retain a smaller
                // running rhythm instead of freezing the rifle mid-step.
                at+=new V(.006f,.016f,.014f)*supportFire;
                turn*=Q.Euler(-2.1f*supportFire,3.1f*supportFire,1.6f*supportFire);
            }
            float recoil=impulse*(1-.51f*aim);
            if(busy>0){
                // Counter the pull, then start shouldering as the magazine seats.
                float seat=Smooth(.677f,.731f,loadTime)-Smooth(.731f,.82f,loadTime);
                float pull=Smooth(.169f,.307f,loadTime)-Smooth(.307f,.51f,loadTime);
                float arc=Smooth(.13f,.795f,loadTime);
                float rollBack=Sin(2*PI*arc);
                V cradle;
                Q tilt;
                if(kit.tern){
                    // Keep the rifle over the right shoulder during the
                    // swap. Ease it back in line as the left hand returns.
                    float rise=Smooth(.07f,.39f,loadTime)-Smooth(.57f,.9f,loadTime);
                    float settle=charge?Smooth(.646f,.868f,loadTime):0;
                    float tug=charge?Smooth(.846f,.903f,loadTime)-Smooth(.903f,.974f,loadTime):0;
                    // Let the stock follow the support hand with a slight
                    // delay. Weight shifts back as the magazine seats.
                    float catchUp=Smooth(.25f,.474f,loadTime)-Smooth(.474f,.712f,loadTime);
                    float give=Smooth(.707f,.751f,loadTime)-Smooth(.751f,.835f,loadTime);
                    cradle=new V(.141f+.016f*rise+.011f*rollBack-.157f*settle-.013f*catchUp+.005f*seat,
                        -.19f+.018f*seat-.015f*pull+.014f*settle-.009f*tug+.013f*catchUp-.008f*give,
                        .329f+.012f*rise+.036f*settle-.018f*tug+.016f*catchUp-.009f*seat);
                    tilt=Q.Euler(-21-4*rise-3.4f*seat+2.1f*pull+7*settle+1.7f*give-2*catchUp,
                        -11-3*rise+3.4f*rollBack+18*settle+1.4f*give,
                        -41-8*rise+4.4f*rollBack+54*settle+2*tug-2.1f*pull+2.4f*seat-1.5f*give);
                }else if(precision){
                    HeronShoulder(loadTime,pull,seat,rollBack,out cradle,out tilt);
                }else SectionShoulder(loadTime,pull,seat,rollBack,out cradle,out tilt);
                at=V.Lerp(at,cradle,busy);
                turn=Q.Slerp(turn,tilt,busy);
            }
            // Locomotion leads the windup and recovery, but the glove must
            // meet the same socket even when turning or changing stride.
            if(tossed){drift*=1-commit;run*=1-commit;lower*=1-commit;}
            float inertia=launcher?1.36f:weight;
            at+=new V(sweep*(.0105f+.010f*run)-lag.x*.010f*inertia+.017f*swing-.007f*sideways,
                breath*.0024f+bounce*(.0054f+.0072f*run)+lag.y*.007f*inertia+.008f*brake-.008f*plant,
                .0046f*Cos(step)*sway+.019f*brake+.004f*strideSide*sideways)*drift;
            at+=new V(.048f*lower+.016f*run,-.049f*lower-.032f*run,
                -.037f*lower-.05f*run-recoil*.023f);
            turn*=Q.Euler(12*lower+2*run-recoil*1.72f+(bounce*.55f+1.6f*brake-lag.y*inertia+.92f*plant)*drift,
                -33*lower-26*run+(sweep*.63f-1.22f*lag.x*inertia+swing*1.4f)*drift,
                24*lower+17*run+(sweep*(1.1f+1.42f*run)+sideways*2.15f+lag.x*1.82f+strideSide*plant*2.1f)*drift);
            if(!tool){
                // The actual shot and hip dot use the camera ray. Steer
                // the visible bore around the back of the receiver after
                // the walk/turn offsets. Stock lag and roll remain free.
                float followDot=(1-Smooth(.005f,.90f,aim))*(1-run)*(1-lower)*(1-busy)*(1-eased);
                if(followDot>.0001f){
                    V baseOfBore=V.up*kit.muzzle.y;
                    V pivot=at+turn*baseOfBore;
                    V focus=new V(0,.017f*recoil,3);
                    Q correction=Q.FromToRotation(turn*V.forward,focus-pivot);
                    turn=Q.SlerpUnclamped(Q.identity,correction,followDot)*turn;
                    at=pivot-turn*baseOfBore;
                }
            }
            if(precision&&aim>.69f){
                // The shell reaches the eye first. Keep the glass concentric
                // as focus clears and let the camera carry the firing kick.
                float seat=Smooth(.69f,.944f,aim);
                at=V.Lerp(at,sight,seat);
                turn=Q.Slerp(turn,Q.identity,seat);
            }
            if(!tool&&cart&&r.joined){
                // Anchor the twin cradle on its centreline. The ring rises
                // straight up to the eye without rolling the whole carriage.
                float seated=(r.set?1:Smooth(.812f,.983f,setup))*(1-busy)*(1-lower);
                var bed=V.Lerp(new V(.080f,-.284f,.433f),sight,aim);
                // Kick against the trunnion first, settle off the backstop
                // and let the grips follow the receivers into battery.
                if(shot){cradleAge=0;cradleSide=(r.shots&1)==0?-1:1;}
                else cradleAge=Min(.22f,cradleAge+dt);
                float drive=1-Smooth(.021f,.153f,cradleAge);
                float rebound=Smooth(.077f,.157f,cradleAge)*(1-Smooth(.157f,.21f,cradleAge));
                float strike=(.83f+.17f*Smooth(0,.021f,cradleAge))*drive-.137f*rebound;
                float rock=strike*(1-.28f*aim);
                float swayBack=Sin(cradleAge*55f)*drive*cradleSide;
                var pivot=new V(-.080f,.033f,.192f);
                var tilt=Q.Euler(-3.42f*rock,.26f*cradleSide*rock,.57f*swayBack);
                var stroke=new V(.0024f*swayBack,-.005f*rock,-.048f*strike);
                at=V.Lerp(at,bed+pivot-tilt*pivot+stroke,seated);
                turn=Q.Slerp(turn,tilt,seated);
                if(cradleHead){
                    bool joined=r.set||setup>.85f;
                    AirObjects.Set(cradleHead,joined);
                    if(joined){
                        var downAxis=Q.Inverse(turn)*Q.Euler(-c.pitch,0,0);
                        cradleHead.SetLocalPositionAndRotation(pivot-Q.Inverse(turn)*stroke,downAxis);
                    }
                }
                if(!r.set)StageCarriage(ref at,ref turn);
            }
            if(kit.job==Job.Gunner&&cradleHead){
                // Use the feed tray's underside socket, never the camera-relative
                // position of the world gun. The support remains below the belt
                // even as the lid swings or the box is pulled down.
                bool joined=r.set&&r.joined&&!tool;
                AirObjects.Set(cradleHead,joined);
                if(joined){
                    var pivot=new V(0,.027f,.204f);
                    var bed=V.Lerp(new V(.083f,-.251f,.342f),sight,aim);
                    float mounted=(1-busy)*(1-lower);
                    var tilt=Q.Euler(-1.7f*recoil,0,0);
                    at=V.Lerp(at,bed+pivot-tilt*pivot-V.forward*(.021f*recoil),mounted);
                    turn=Q.Slerp(turn,tilt,mounted);
                    cradleHead.SetLocalPositionAndRotation(pivot,Q.Inverse(turn)*Q.Euler(-c.pitch,0,0));
                }
            }
            if(cart&&(!r.joined||tool))AirObjects.Set(cradleHead,false);
            item.SetLocalPositionAndRotation(at,turn);
            if(!tool&&kit.job==Job.Grenadier&&loadTime<=0)CloseCylinder(shot,u);
            if(shot&&!tool&&!precision&&kit.job!=Job.Grenadier)CastCase(item,r.shots,r.velocity);
            Q support=precision?turn*Gear.HeronPalm:turn;
            if(!tool)Exchange(at,turn,loadTime,ref grip,ref support);
            V a=at+turn*grip,b=at+turn*trigger;
            if(!tool&&kit.job==Job.Cannon){
                float opened=Gear.Twin(loadTime,true,cover,V.zero,out var rp,out var rightTurn);
                if(!r.set){
                    b=at+turn*rp;turn*=rightTurn;
                    triggerHand.Flex(opened);
                }
            }
            if(launcher&&guide>0){
                a+=turn*new V(-.066f,-.042f,.091f)*guide;
                support*=Q.Euler(-17*guide,23*guide,-29*guide);
            }
            if(!tool&&kit.vertical){
                V palm=Gear.TriggerGrip;
                Q facing=Gear.TriggerAngle;
                if(charge){
                    float stroke=Gear.Stroke(loadTime);
                    bolt.localPosition=Gear.Carriage(stroke);
                    triggerHand.Flex(Gear.TernRight(loadTime,stroke,out palm,out facing));
                }
                b+=turn*palm;
                turn*=facing;
            }
            if(precision){
                // The visible action and firing hand use one clock. Opening
                // the map or changing items cannot queue a delayed ejection.
                b+=turn*Gear.HeronGrip;
                float cycle=(u-heronShot)/.82f;
                // On the last shot leave the bolt open until a fresh box
                // seats. Do not run a second extraction on the empty reload.
                bool emptyBolt=r.loading?dryReload:r.mag==0;
                if(emptyBolt)cycle=Min(cycle,.47f)+.53f*Smooth(.816f,.988f,loadTime);
                if(caseDue&&cycle>=.415f){
                    if(cycle<.55f)CastCase(item,r.shots,r.velocity);
                    caseDue=false;
                }
                float reach=Smooth(.04f,.22f,cycle)-Smooth(.76f,.98f,cycle);
                if(emptyBolt)reach*=1-Smooth(.43f,.62f,u-heronShot)+Smooth(.736f,.817f,loadTime);
                float bend=Sin(PI*reach);
                triggerHand.Flex(.63f*bend+.12f*reach);
                float lift=Smooth(.204f,.302f,cycle)-Smooth(.656f,.763f,cycle);
                float back=Smooth(.29f,.455f,cycle)-Smooth(.482f,.674f,cycle);
                var axis=new V(0,.107f,.012f);
                var twist=Q.Euler(0,0,46*lift);
                V shift=axis-twist*axis-V.forward*(back*.086f);
                bolt.SetLocalPositionAndRotation(shift,twist);
                if(reach>0){
                    V knob=shift+twist*new V(.068f,.069f,-.009f);
                    b=V.Lerp(b,at+turn*(knob+new V(.009f,-.004f,0)),reach)+turn*new V(.039f,.014f,-.014f)*bend;
                    turn*=Q.Slerp(Gear.HeronAngle,Q.Euler(-11-14*lift+6*back,-16-7*back,18+19*lift-4*back),reach);
                }else turn*=Gear.HeronAngle;
            }
            if(active==HandItem.Aid)
                Dress(in care,eye,rotation,at,turn,step,(1-eased)*(1-lower),dt,out a,out b,out support,out turn);
            else if(tool&&!launcher)GripTools(at,draw,open,primeReach,pullPin,age,sweep,bounce,eased,ref a,ref b,ref support,ref turn);
            Hand(right,armR,1,b,turn);
            Hand(left,armL,-1,a,support);
        }
        // Work in the view frame. The right grip carries the heavy end.
        // Leave the middle clear for the helper, then lift both grips over
        // the socket, settle into the saddle and take the weight off the arms.
        Transform cradleHead,cradleStem;
        float setup,cradleAge=1,cradleSide;
        internal float CarriageLook(in Read r,float dt,float pitch){
            if(kit.job!=Job.Cannon)return 0;
            float goal=r.joined?(r.set?1:r.lift):0;
            setup=AirNetwork.Client?MoveTowards(setup,goal,dt*(Abs(goal-setup)>.08f?3f:.55f)):goal;
            float look=Smooth(.06f,.41f,setup)*(1-Smooth(.73f,.967f,setup));
            return look*Clamp(23-pitch,-6,23);
        }
        void StageCarriage(ref V at,ref Q turn){
            float clear=Smooth(.005f,.292f,setup);
            float cross=Smooth(.522f,.802f,setup);
            float lower=Smooth(.782f,.916f,setup);
            float release=Smooth(.876f,.993f,setup);
            float arc=4*cross*(1-cross);
            float amount=clear*(1-release);
            var side=new V(-.145f,-.299f,.338f);
            var above=new V(.098f,-.211f,.363f);
            var seat=V.Lerp(side,above,cross)+new V(0,.045f*arc-.084f*lower,.034f*arc);
            var cant=Q.Slerp(Q.Euler(12,-12,14),Q.Euler(6,0,0),cross);
            at=V.Lerp(at,seat,amount);
            turn=Q.Slerp(turn,cant,amount);
        }
        bool handled;
        void SectionShoulder(float t,float pull,float seat,float roll,out V cradle,out Q tilt){
            // Let the shoulder settle a beat after the left hand takes the
            // weight. Preserve the stride underneath this local movement.
            float carry=Smooth(.225f,.471f,t)-Smooth(.481f,.727f,t);
            float give=Smooth(.717f,.763f,t)-Smooth(.763f,.836f,t);
            float press=dryReload?Smooth(.777f,.864f,t)-Smooth(.874f,.957f,t):0;
            if(kit.job==Job.Cannon){
                float latch=Smooth(.025f,.127f,t)-Smooth(.82f,.95f,t);
                float rock=Sin(t*PI*4);
                cradle=new V(.104f+.013f*rock,-.271f-.015f*latch+.008f*roll,.407f-.017f*pull);
                tilt=Q.Euler(-4+2.2f*rock,-7+5*roll,-4-4*roll);
            }else if(kit.heavy){
                float lid=Gear.FeedOpen(t);
                float catchUp=Smooth(.142f,.246f,t)-Smooth(.668f,.84f,t);
                cradle=new V(.065f+.013f*roll+.009f*lid,-.207f-.016f*lid+.013f*carry-.010f*pull+.009f*seat,
                    .401f+.021f*catchUp-.006f*give);
                tilt=Q.Euler(-9-3*carry+2.4f*lid+1.7f*give,-15+4*roll-2*press,
                    -17-6*lid+4*roll+2*give);
            }else if(kit.job==Job.Grenadier){
                cradle=new V(.158f+.021f*roll+.022f*pull-.014f*press,
                    -.167f+.016f*carry-.013f*pull+.012f*seat-.007f*give,
                    .365f+.023f*carry-.011f*pull-.008f*seat);
                tilt=Q.Euler(-14+3*pull-5*carry-2*seat+2*give,-17-3*roll+4*press,
                    -29-8*pull-7*carry+3.5f*seat+6*press);
            }else{
                cradle=new V(.131f+.014f*roll-.012f*carry-.011f*press,
                    -.171f+.010f*carry-.015f*pull+.017f*seat-.008f*give,
                    .350f+.019f*carry+.009f*roll-.013f*seat);
                tilt=Q.Euler(-21-4*carry+2.4f*pull-3*seat+2*give,
                    -14+3.5f*roll+7*press,-37-6*carry+4*roll+3*seat+10*press);
            }
        }
        void Exchange(V at,Q turn,float t,ref V grip,ref Q support){
            if(t<=0){
                if(!handled)return;
                handled=false;fingers.Flex(0,kit.rvg?1:0);
                mag.SetLocalPositionAndRotation(kit.feed,Q.identity);
                if(cover)cover.SetLocalPositionAndRotation(kit.SecondHome,Q.identity);
                if(kit.tern){bolt.localPosition=Gear.LatchRest;triggerHand.Flex(0);}
                AirObjects.Set(mag,true);return;
            }
            handled=true;
            if(kit.job==Job.Marksman){
                HeronExchange(at,turn,t,ref grip,ref support);
                return;
            }
            if(kit.job==Job.Grenadier||kit.job==Job.Cannon){
                float mount=0;
                Q hand;
                float flex=kit.job==Job.Grenadier?
                    Gear.Cylinder(t,loadCount,grip,mag,swingArm,shells,out grip,out hand,out mount):
                    Gear.Twin(t,false,mag,grip,out grip,out hand);
                support=turn*hand;fingers.Flex(flex,mount);
                return;
            }
            bool box=kit.heavy;
            // Free the well before turning the magazine. The pocket is
            // camera-relative so the returning hand enters from below left.
            float clear=kit.tern?Smooth(.202f,.312f,t)-Smooth(.626f,.732f,t):
                Smooth(.219f,.305f,t)-Smooth(.643f,.732f,t);
            float stow=kit.tern?Smooth(.271f,.471f,t)-Smooth(.482f,.668f,t):
                Smooth(.277f,.449f,t)-Smooth(.508f,.657f,t);
            float retrieve=Smooth(.385f,.564f,t);
            V axis=box?new V(-.034f,-.100f,.007f):new V(-.006f,-.127f,.003f);
            var inverse=Q.Inverse(turn);
            V pocket=inverse*(new V(-.187f-.051f*retrieve,-.428f,.251f+.039f*retrieve)-at);
            V socket=V.Lerp(kit.feed+axis*clear,pocket,stow);
            socket+=inverse*new V(-.082f-.037f*retrieve,.029f,.046f*retrieve)*Sin(PI*stow);
            var held=Q.Slerp(Q.identity,inverse*Q.Euler(-12+9*retrieve,-19+13*retrieve,
                18-10*retrieve),stow);
            bool visible=kit.tern?t<.454f||t>=.499f:t<.43f||t>=.528f;
            AirObjects.Set(mag,visible);
            if(visible)mag.SetLocalPositionAndRotation(socket,held);
            if(kit.tern){
                float open=Gear.TernLeft(t,dryReload,grip,socket,held,out var palm,out var facing,out float mount);
                grip=palm;
                support=turn*facing;
                fingers.Flex(open,mount);
                return;
            }
            if(box)cover.localRotation=Q.Euler(88*Gear.FeedOpen(t),0,0);
            float spread=Gear.SectionLeft(kit.job,t,dryReload,grip,socket,held,
                out var leftPalm,out var leftFacing,out float contact);
            grip=leftPalm;
            if(kit.job==Job.Gunner){
                // Round the forward corner only while the palm is free.
                // Both the foregrip and the latch stay at their actual sockets.
                float lift=Smooth(.009f,.072f,t);
                float back=Smooth(dryReload?.882f:.824f,dryReload?.995f:.966f,t);
                V arc=dryReload&&back>0?new V(-.102f,.068f,.057f):new V(-.071f,.029f,.057f);
                grip+=arc*(4*(lift*(1-lift)+back*(1-back)));
            }
            support=turn*leftFacing;
            fingers.Flex(spread,contact);
        }
        // Elliptical forearm with a rolled seam, raised keeper and articulated
        // folds. One indexed mesh and one woven material shared across both arms.
        internal static Mesh Sleeve(){
            const int n=21,k=17;
            float[] z={.035f,.028f,.018f,.005f,-.016f,-.024f,-.066f,-.077f,-.105f,-.114f,-.16f,-.185f,-.22f,-.257f,-.279f,-.31f,-.36f,-.42f,-.53f,-.83f,-1.37f};
            float[] r={.026f,.036f,.041f,.042f,.045f,.042f,.042f,.05f,.049f,.044f,.055f,.06f,.054f,.059f,.053f,.061f,.056f,.065f,.064f,.079f,.088f};
            var verts=new V[n*k];var uv=new Vector2[n*k];var tri=new int[(n-1)*(k-1)*6];
            int a=0;
            for(int i=0;i<n;i++)for(int j=0;j<k;j++){
                float q=2*PI*j/(k-1);int b=i*k+j;
                float seam=i<10?0:Sin(q*2+i*.8f);
                float radius=r[i]+.0029f*seam;
                verts[b]=new V(Cos(q)*radius,Sin(q)*radius*.92f,z[i]+seam*.022f);
                uv[b]=new Vector2(j/(k-1f),i<10?i*.021f:.25f-z[i]*.55f);
                if(i==0||j==0)continue;
                tri[a++]=b-k-1;tri[a++]=b-1;tri[a++]=b;
                tri[a++]=b;tri[a++]=b-k;tri[a++]=b-k-1;
            }
            var mesh=new Mesh{name="Field cuffs",vertices=verts,uv=uv,triangles=tri};
            mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.UploadMeshData(true);
            return mesh;
        }
        internal static Texture2D Fabric(bool dark){
            var tex=new Texture2D(128,256,TextureFormat.RGBA32,true){name="Ripstop"};
            var pixels=new Color32[128*256];uint seed=77;
            for(int y=0;y<256;y++)for(int x=0;x<128;x++){
                seed=unchecked(seed*1664525u+1013904223u);
                int patch=((x/8)*323+(y/6)*541+((x/16)^(y/19))*713)&15;
                int shade=((int)(seed>>29)-3)+((x+y)&1)*4+(x%16==0||y%15==0?6:0);
                int tone=y<55?(y==12||y==43||y==46?73:y<17?43:34):dark?28+patch:54+patch*3;
                int light=Clamp(tone+shade,0,255);
                pixels[y*128+x]=new Color32((byte)light,(byte)(light+(dark?1:8)),(byte)(light+(dark?4:-8)),255);
            }
            tex.SetPixels32(pixels);tex.Apply(true,true);return tex;
        }
        void CastPose(float t,bool smoke,float reach,float draw,float open,float stepSide,out V at,out Q turn){
            float tuck=SmoothStep(0,1,empty);
            V ready=new V(-.122f,smoke?-.154f:-.121f,.396f);
            V wind=smoke?new V(-.221f,.014f,.267f):new V(-.194f,-.192f,.29f);
            wind+=new V(.018f*sideways+.012f*stepSide,.015f*drive,-.009f*forward);
            // Wind up around the elbow. The two cubics share position and
            // velocity at t=0 so the wrist never stops to release the prop.
            V release=FieldSignals.ThrowSocket((byte)active);
            V tangent=smoke?new V(.94f,-.82f,1.48f):new V(.84f,.68f,1.36f);
            V through=smoke?new V(-.014f,-.117f,.555f):new V(-.022f,-.074f,.542f);
            if(t<-.135f)at=V.Lerp(ready,wind,draw)+new V(.019f,.022f,.011f)*reach;
            else if(t<0){
                float x=1+t/.135f;
                at=V.LerpUnclamped(wind,release,x*x*(3-2*x))-tangent*(.135f*x*x*(1-x));
            }else if(t<.092f){
                float x=t/.092f;
                at=V.LerpUnclamped(release,through,x*x*(3-2*x))+tangent*(.092f*x*(1-x)*(1-x));
            }else at=V.Lerp(through,ready,Smooth(.092f,.316f,t));
            at+=new V(-.054f,-.351f,-.104f)*tuck;
            float snap=Smooth(-.096f,.055f,t)*(1-Smooth(.087f,.315f,t));
            turn=Q.Euler(-7+(smoke?-39:23)*draw+(smoke?41:-28)*snap+15*tuck,
                16-12*reach-24*draw-16*snap,5+8*reach+22*draw-26*snap-12*open);
        }
        // Called once on a newly visible throw, before this frame's Late
        // pose. Use the last rendered grip so the object leaves that hand.
        internal bool Handoff(FieldSignals.Marker m,out V offset,out Q orientation){
            offset=V.zero;orientation=Q.identity;
            var k=who.signals;
            if((byte)active!=m.tool||k==null||k.tool!=m.tool||k.state!=FieldSignals.Response.Thrown||
               Abs(m.released-k.release)>.105f||!root||!root.gameObject.activeInHierarchy)return false;
            var held=props[(int)active];
            if(!held||!held.gameObject.activeSelf)return false;
            V delta=held.position-m.origin.ToLocalPosition();
            if(delta.sqrMagnitude>.67f*.67f)return false;
            offset=V.ClampMagnitude(delta,.145f);orientation=held.rotation;
            return true;
        }
        public void Dispose(){
            DisposeOptic();
            for(int i=0;i<body.Length;i++)if(body[i])body[i].shadowCastingMode=previous[i];
            if(root){root.gameObject.SetActive(false);U.Destroy(root.gameObject);}
        }
    }
}
