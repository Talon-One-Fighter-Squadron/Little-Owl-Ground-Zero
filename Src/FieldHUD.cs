using TMPro;
using UnityEngine;
using UnityEngine.UI;
using P=UnityEngine.Vector2;
using U=UnityEngine.Object;
using static UnityEngine.Mathf;
using Read=AH16N.Airborne.FieldControl.Reading;

namespace AH16N.Airborne {
    internal sealed partial class FieldHUD {
        readonly Color green,amber,alert;
        static readonly Color ink=new Color32(4,9,8,231),pale=new Color32(242,244,232,255);
        static readonly Color secondary=new Color32(206,214,201,255);
        static readonly P center=new P(.5f,.5f),left=new P(0,0),right=new P(1,0);
        static readonly string[] labels={"PRIMARY","DESIGNATOR","SMOKE","IR STROBE","CHEM LIGHT","","MEDIC","LAUNCHER","FIELD COVER"};
        static readonly string[] weapons={Arm.ScoutLabel,"HERON","CLOVE","KESTREL","PEREGRINE",Arm.ScoutLabel,"CONDOR",Arm.ScoutLabel};
        readonly GameObject root;
        readonly RectTransform canvas,meter;
        readonly TMP_Text mode,supply,guide,notice,health;
        readonly RawImage scope,dot,etch;
        readonly TMP_FontAsset face;
        Material lettering;
        // Premarked glass, authored once at 2x density. The tip is the
        // optical centre. Keep the open daylight area around the tip clear.
        static Texture2D PrismChevron(){
            const int n=272;
            var texture=new Texture2D(n,n,TextureFormat.RGBA32,true){name="4x / chevron",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
            var pixels=new Color32[n*n];
            for(int i=0;i<pixels.Length;i++){
                float x=Abs((i%n-135.5f)*.5f),y=(135.5f-i/n)*.5f;
                float tip=Max(Abs(y-x*.72f-1.05f)*.81f-1.1f,x-9);
                float line=Max(Abs(y)-.58f,Max(17-x,x-59));
                line=Min(line,Max(Abs(y)-1.52f,Max(41-x,x-61)));
                line=Min(line,Max(x-.58f,Abs(y-34)-21));
                for(int k=0;k<4;k++)
                    line=Min(line,Max(x-(8-k*1.15f),Abs(y-21-k*10)-.61f));
                Color c=Color.Lerp(new Color(.034f,.042f,.037f),new Color(.95f,.16f,.072f),1-SmoothStep(0,1,InverseLerp(-.49f,.22f,tip)));
                c.a=.96f*(1-SmoothStep(0,1,InverseLerp(-.3f,.52f,Min(line,tip-.39f))));
                pixels[i]=c;
            }
            texture.SetPixels32(pixels);texture.Apply(true,true);return texture;
        }
        static Texture2D bead,pattern,precision,chevron;
        string coaching,medicalTips,smokeTips,setTips,packTips,laserTips,tubeTips,linkTips,recoverTips,placeTips;
        float hintsUntil;int helpMode=-1;
        internal static void Release(){
            ReleaseTone();ReleaseSeeker();FieldInstruments.Reset();ReleaseRadioNoise();
            if(survey)U.Destroy(survey);survey=null;
            if(precision)U.Destroy(precision);precision=null;
            if(bead)U.Destroy(bead);bead=null;
            if(pattern)U.Destroy(pattern);pattern=null;
            if(chevron)U.Destroy(chevron);chevron=null;
        }
        readonly string name,launcher;
        float next;
        int last=-1,lastMag=-1,lastStock=-1,lastHP=-1;
        bool reloading,showingScope,showingEtch,showingSurvey,showingDot=true;
        RectTransform Place(string title,P anchor,float x,float y,float w,float h){
            var r=(RectTransform)new GameObject(title,typeof(RectTransform)).transform;
            r.SetParent(canvas,false);r.anchorMin=r.anchorMax=anchor;r.anchoredPosition=new P(x,y);r.sizeDelta=new P(w,h);return r;
        }
        Image Line(P anchor,float x,float y,float w,float h,Color color){
            var r=Place("Ink",anchor,x,y,w,h).gameObject.AddComponent<Image>();
            r.raycastTarget=false;r.color=color;return r;
        }
        TMP_Text Text(P anchor,float x,float y,float width,float size,Color color,TextAlignmentOptions alignment){
            var t=Place("Data",anchor,x,y,width,Max(36,size*1.35f)).gameObject.AddComponent<TextMeshProUGUI>();
            if(face)t.font=face;
            if(!lettering&&t.fontSharedMaterial&&t.fontSharedMaterial.HasProperty("_OutlineWidth")){
                lettering=FieldInstruments.Ink(t.fontSharedMaterial);

                lettering.SetColor("_OutlineColor",new Color32(6,9,6,189));
                lettering.SetFloat("_OutlineWidth",.058f);
                lettering.SetFloat("_FaceDilate",.082f);
                lettering.EnableKeyword("OUTLINE_ON");
                // One SDF pass. Keep the shadow close to the type so it
                // holds up on bright pavement without a box behind it.
                if(lettering.HasProperty("_UnderlayColor")){
                    lettering.SetColor("_UnderlayColor",new Color32(3,5,3,188));
                    lettering.SetFloat("_UnderlayOffsetX",0);
                    lettering.SetFloat("_UnderlayOffsetY",-.26f);
                    lettering.SetFloat("_UnderlayDilate",.16f);
                    lettering.SetFloat("_UnderlaySoftness",.31f);
                    lettering.EnableKeyword("UNDERLAY_ON");
                }
            }
            if(lettering)t.fontSharedMaterial=lettering;
            t.raycastTarget=false;t.richText=false;t.fontSize=size;t.color=color;t.fontStyle=FontStyles.Normal;
            t.textWrappingMode=TextWrappingModes.NoWrap;t.alignment=alignment;
            return t;
        }
        internal FieldHUD(Person p){
            face=FieldInstruments.Font;
            if(!face&&Flight.action&&Flight.action.page?.CrewFont)face=Flight.action.page.CrewFont;
            var theme=NuclearOption.UIStyleSystem.ThemeManager.Active;
            var palette=theme?theme.ColorTheme:null;
            green=palette?palette.AllClear:(Color)new Color32(145,255,148,255);
            amber=palette?palette.Warning:(Color)new Color32(255,193,111,255);
            alert=palette?palette.Alert:(Color)new Color32(255,123,100,255);
            name=p.team.Callsign+"  "+p.role.ToString().ToUpperInvariant()+(FieldMedical.Medic(p)?"  +MED":"");
            launcher=p.launcher.ToString().ToUpperInvariant();
            root=new GameObject("INF / Field sight",typeof(RectTransform),typeof(Canvas));
            canvas=(RectTransform)root.transform;
            var ui=root.GetComponent<Canvas>();ui.renderMode=RenderMode.ScreenSpaceOverlay;ui.sortingOrder=97;
            var scale=root.AddComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new P(1920,1080);scale.matchWidthOrHeight=1;
            scope=Place("Optic",center,0,0,1024,1024).gameObject.AddComponent<RawImage>();scope.raycastTarget=false;
            // Only the survey and precision masks use this overlay. Bind
            // their actual glass on entry and leave it dormant until then.
            scope.enabled=false;
            if(p.role==Job.Marksman&&!precision){
                precision=AirObjects.Texture("HeronGlass.png",false);
                precision.wrapMode=TextureWrapMode.Clamp;
            }
            UpdateLabels(p);
            if(p.launcher!=TubeRole.None)BuildSeeker(p.launcher==TubeRole.Stinger);
            // A single small, feathered bead. Keep the physical iron sights clear.
            if(!bead){
                bead=new Texture2D(32,32,TextureFormat.RGBA32,false){name="Field point",wrapMode=TextureWrapMode.Clamp};
                var data=new Color[1024];
                for(int k=0;k<data.Length;k++){
                    float d=new P((k&31)-15.5f,(k>>5)-15.5f).magnitude;
                    var c=Color.Lerp(Color.white,ink,SmoothStep(0,1,InverseLerp(4.8f,8.3f,d)));
                    c.a*=1-SmoothStep(0,1,InverseLerp(9.1f,14,d));data[k]=c;
                }
                bead.SetPixels(data);bead.Apply(false,true);
            }
            dot=Place("Point",center,0,0,8,8).gameObject.AddComponent<RawImage>();
            dot.texture=bead;dot.raycastTarget=false;
            if(FieldArms.Prism(p.rig.kit)){
                // Fine illuminated circle and aiming point. The spacing is
                // defined in screen pixels so the center stays clear on zoom.
                if(p.role==Job.Gunner){
                    if(!chevron)chevron=PrismChevron();
                }else if(!pattern){
                    const int n=128;
                    pattern=new Texture2D(n,n,TextureFormat.RGBA32,true){name="2x / etched ring",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear};
                    var data=new Color32[n*n];
                    for(int j=0;j<data.Length;j++){
                        float x=((j%n)-63.5f)*.4375f,y=((j/n)-63.5f)*.4375f;
                        float r=Sqrt(x*x+y*y);
                        float edge=Min(r-1.73f,Abs(r-16.7f)-.75f);
                        float core=1-SmoothStep(0,1,InverseLerp(-.28f,.32f,edge));
                        var tone=Color.Lerp(new Color(.33f,.042f,.081f),new Color(1,.22f,.32f),core);
                        tone.a=.88f*(1-SmoothStep(0,1,InverseLerp(.08f,.88f,edge)));
                        data[j]=tone;
                    }
                    pattern.SetPixels32(data);pattern.Apply(true,true);
                }
                bool four=p.role==Job.Gunner;
                float size=four?136:56;
                etch=Place(four?"4x chevron":"Illuminated ring",center,0,0,size,size).gameObject.AddComponent<RawImage>();
                etch.texture=four?chevron:pattern;etch.raycastTarget=false;etch.enabled=false;
            }
            // Match the two lower baselines. Only formatted numbers use TMP
            // markup. Names, callsigns and key prompts remain literal text.
            var identity=Text(left,288,78,492,17,secondary,TextAlignmentOptions.MidlineLeft);
            identity.characterSpacing=.35f;identity.text=name;
            health=Text(left,170,36,256,41,pale,TextAlignmentOptions.BaselineLeft);
            health.richText=true;
            mode=Text(right,-206,78,328,17,secondary,TextAlignmentOptions.MidlineRight);
            mode.characterSpacing=.35f;
            supply=Text(right,-206,36,328,41,pale,TextAlignmentOptions.BaselineRight);
            supply.richText=true;
            health.fontStyle=supply.fontStyle=FontStyles.Normal;
            health.characterSpacing=supply.characterSpacing=-1f;
            meter=Line(right,-42,26,0,2,pale).rectTransform;meter.pivot=new P(1,.5f);
            guide=Text(left,356,103,628,16,secondary,TextAlignmentOptions.MidlineLeft);
            guide.enableAutoSizing=true;guide.fontSizeMin=13;guide.fontSizeMax=16;
            guide.overflowMode=TextOverflowModes.Ellipsis;
            notice=Text(right,-326,103,568,17,amber,TextAlignmentOptions.MidlineRight);
            root.SetActive(false);
        }
        internal void UpdateLabels(Person p){
            string Key(FieldKey k)=>FieldKeys.Label(k);
            coaching=Key(FieldKey.Next)+"  Switch    "+Key(FieldKey.Exit)+"  Leave    "+
                Key(FieldKey.Reload)+"  Reload"+(p.launcher==TubeRole.None?"":"    "+Key(FieldKey.Launcher)+"  Launcher")+
                (FieldMedical.Medic(p)?"    "+Key(FieldKey.Medical)+"  Aid":"");
            laserTips=Key(FieldKey.Aim)+" View   "+Key(FieldKey.Fire)+" Lase   "+Key(FieldKey.Colour)+" Zoom   "+Key(FieldKey.LaserCode)+" Code";
            linkTips=laserTips;
            recoverTips=linkTips+"   "+Key(FieldKey.Deploy)+" Pack";
            placeTips="Release "+Key(FieldKey.Deploy)+"  Place tripod     "+Key(FieldKey.Aim)+"  Cancel";
            laserTips+="   Hold "+Key(FieldKey.Deploy)+" Tripod";
            coaching+="    Hold "+Key(FieldKey.Orders)+"  Orders";
            coverTips=Key(FieldKey.Fire)+"  Place cover     "+Key(FieldKey.Reload)+"  Pack     "+Key(FieldKey.Rifle)+"  Rifle";
            if(p.role==Job.Automatic)coaching+="    "+Key(FieldKey.Cover)+"  Cover";
            tubeTips=Key(FieldKey.Aim)+"  Acquire     "+Key(FieldKey.Fire)+"  Launch"+(p.launcher==TubeRole.Javelin?"     "+Key(FieldKey.Colour)+"  Zoom":"");
            medicalTips="Hold "+Key(FieldKey.Fire)+" to treat    /    "+Key(FieldKey.Drag)+" to drag";
            smokeTips=Key(FieldKey.Colour)+"   Color    /    "+Key(FieldKey.Fire)+"   Throw";
            setTips=Key(FieldKey.Deploy)+"   Deploy with assistant";
            packTips=Key(FieldKey.Deploy)+"   Pack crew weapon";
        }
        internal void Update(Person p,in Read r,FootIntent i,float aim,float now,float age,FieldControl.Msg msg){
            bool shown=!FieldView.Blocked;
            if(root.activeSelf!=shown)root.SetActive(shown);
            if(!shown){StopActiveTone();return;}
            bool laser=i.item==HandItem.Laser;
            bool barrier=i.item==HandItem.Cover;
            bool tube=i.item==HandItem.Tube;
            bool longGlass=i.item==HandItem.Weapon&&p.role==Job.Marksman;
            bool lens=laser||longGlass;
            bool inView=lens&&aim>(longGlass?.918f:.68f);
            if(showingScope!=inView)scope.enabled=showingScope=inView;
            if(inView){
                if(laser&&!survey){
                    survey=AirObjects.Texture("SurveyGlass.png",false);
                    survey.wrapMode=TextureWrapMode.Clamp;
                }
                Texture2D field=laser?survey:precision;
                bool lensChanged=scope.texture!=field;
                if(lensChanged)scope.texture=field;
                if(longGlass){
                    // 450 px etched radius at the Heron exit pupil. The
                    // peripheral view is the same scene beyond the metal rim.
                    if(lensChanged){
                        scope.rectTransform.sizeDelta=new P(833,833);
                        scope.uvRect=new Rect(0,0,1,1);
                    }
                    scope.color=new Color(1,1,1,SmoothStep(0,1,InverseLerp(.918f,.989f,aim)));
                }else{
                    float w=1080f*Screen.width/Max(1,Screen.height);
                    if(lensChanged||Abs(scope.rectTransform.sizeDelta.x-w)>.005f){
                        scope.rectTransform.sizeDelta=new P(w,1080);
                        scope.uvRect=new Rect(.5f-w/4320,0,w/2160,1);
                    }
                    scope.color=new Color(1,1,1,InverseLerp(.68f,.9f,aim));
                }
            }
            bool cycling=tube&&r.TubeReload,emptyTube=tube&&r.tubes==0;
            bool loading=r.loading||cycling;
            bool cross=aim>.83f&&!loading&&!emptyTube;
            bool surveyUp=laser&&cross;
            if(surveyUp||showingSurvey){
                UpdateRadioNoise(p,surveyUp);
                UpdateSurvey(p,i,surveyUp,now);
                showingSurvey=surveyUp;
            }
            bool locked=cross&&tube&&r.locked&&!r.wall;
            if(air){
                // The local audio and small status cue follow the same
                // confirmed state the weapon uses to authorize a shot.
                bool track=tube&&!cycling&&aim>.63f&&r.tracking&&(benchTrack||r.tracked&&!r.tracked.disabled)&&r.tubes>0&&!r.wall;
                hadLock=track&&r.locked;
                UpdateTone(track,hadLock);
            }else if(seeker)UpdateSeeker(tube,aim,in r,msg,now);
            bool primary=i.item==HandItem.Weapon;
            bool glass=primary&&etch&&aim>.86f&&!r.loading&&!r.wall;
            if(etch){
                if(showingEtch!=glass)etch.enabled=showingEtch=glass;
                if(glass){
                    float a=SmoothStep(0,1,InverseLerp(.86f,.99f,aim));
                    if(etch.color.a!=a)etch.color=new Color(1,1,1,a);
                }
            }
            if(p.role==Job.Grenadier)CloveGlass(p,glass,aim);
            // The Condor has a physical open ring, not a texture in etch.
            // Suppress the hip marker through deployment, recoil and lowering.
            bool openRing=primary&&p.role==Job.Cannon;
            bool point=!openRing&&!QuickWheel.Busy&&!cycling&&!emptyTube&&!barrier&&!(laser&&aim>.63f)&&!(longGlass&&aim>.63f)&&!r.wall&&!r.loading&&(!primary||!etch||aim<.66f)&&(!tube||aim<.61f);
            if(showingDot!=point)dot.enabled=showingDot=point;
            bool changed=last!=(int)i.item;
            if(now<next&&!changed&&loading==reloading&&(!primary||r.mag==lastMag)&&(!tube||r.tubes==lastMag))return;
            next=now+.075f;last=(int)i.item;
            dot.color=tube&&!locked?amber:green;
            notice.color=locked?green:amber;
            bool medical=i.item==HandItem.Aid;
            float care=medical?r.treatment:-1;
            if(changed||reloading!=loading||tube&&r.tubes!=lastMag){
                reloading=loading;
                mode.text=cycling?"RELOADING":emptyTube?"EMPTY":primary?(reloading?"RELOADING":weapons[(int)p.role]):tube?launcher:labels[(int)i.item];
                mode.color=cycling||emptyTube||primary&&reloading?amber:secondary;
            }
            int hp=Clamp(RoundToInt(p.health*100),0,100);
            if(hp!=lastHP){
                health.SetText("{0}<size=49%><color=#D1D7CC> HP</color></size>",hp);
                health.color=hp<25?alert:hp<55?amber:pale;lastHP=hp;
            }
            int count=primary?r.mag:tube?r.tubes:care>=0?FloorToInt(care*100):-1;
            int stock=primary?r.total-r.mag:-1;
            if(changed||count!=lastMag||lastStock!=stock){
                // Right-align the entire readout. The reserve and slash
                // share a baseline with the magazine, including 1-digit counts.
                if(primary)supply.SetText("{0}<size=60%><color=#A8AFA2> / </color><color=#D9DFD2>{1}</color></size>",count,stock);
                else if(tube)supply.SetText(count==1?"{0}<size=48%>  TUBE</size>":"{0}<size=48%>  TUBES</size>",count);
                else if(count>=0)supply.SetText("{0}<size=61%> %</size>",count);
                else supply.text="";
                supply.color=(primary||tube)&&count==0?amber:pale;
                lastMag=count;lastStock=stock;
            }
            float amount=r.loading?0:medical?Max(0,care):primary&&r.heat>.6f?r.heat:0;
            float width=Round(144*amount);
            if(meter.sizeDelta.x!=width)meter.sizeDelta=new P(width,2);
            string info=barrier?CoverInfo(p):surveyUp?"":FieldSignals.Status(p);
            string status=loading||emptyTube||tube&&cross&&(msg==FieldControl.Msg.None||msg==FieldControl.Msg.Locks||msg==FieldControl.Msg.Cooling||msg==FieldControl.Msg.Empty||msg>=FieldControl.Msg.Still||msg==FieldControl.Msg.Raise)?"":care>=0?
                (care>=1?"STABLE  /  READY FOR PICKUP":care>.72f?"SECURING DRESSING":care>.25f?"DRESSING WOUND":"APPLYING PRESSURE"):
                msg!=FieldControl.Msg.None&&msg!=FieldControl.Msg.Cover?FieldControl.Notice(msg):
                locked?"LOCK":tube&&cross&&r.tracking?"TRACKING":info;
            if(air&&tube&&cross){
                status=hadLock?"LOCK":r.tracking&&!r.wall?"ACQUIRING":
                    msg==FieldControl.Msg.Locks||msg==FieldControl.Msg.None?"":FieldControl.Notice(msg);
            }
            float link=laser?FieldStand.Distance(p):-1;
            // The handset already shows distance, code and signal. Reserve
            // the warning line for actions that need the player's attention.
            bool planning=laser&&FieldControl.Planning;
            int context=planning?1:link<0?0:link<=FieldStand.Reach?2:3;
            if(changed||context!=helpMode){helpMode=context;hintsUntil=now+3.4f;}
            bool guidance=planning||now<hintsUntil;
            if(planning)status=FieldControl.Placeable?"":"NEED CLEAR, LEVEL GROUND";
            else if(link>=0&&!surveyUp&&(msg==FieldControl.Msg.None||msg==FieldControl.Msg.Floor)){
                status=link>FieldStand.Range?"LINK LOST":FieldStand.Since(p)<FieldStand.Span?"DEPLOYING":"";
            }
            if(laser){
                string title=surveyUp?"":link>=0?"TRIPOD":labels[(int)i.item];
                if(mode.text!=title)mode.text=title;
                if(status=="LASER OFF")status="";
            }
            bool numbered=primary||tube||count>=0;
            float line=numbered?78:45;
            if(mode.rectTransform.anchoredPosition.y!=line){
                mode.rectTransform.anchoredPosition=new P(-206,line);
                notice.rectTransform.anchoredPosition=new P(-326,line+25);
            }
            if(!string.Equals(notice.text,status))notice.text=status;
            string hint=barrier?coverTips:medical?medicalTips:
                i.item==HandItem.Smoke?smokeTips:
                laser?(FieldControl.Planning?placeTips:link<0?laserTips:link<=FieldStand.Reach?recoverTips:linkTips):tube?tubeTips:
                primary&&p.rig.kit.heavy?(r.set?packTips:setTips):
                age<4.5f&&!cross?coaching:"";
            if(QuickWheel.Busy||cross||!guidance&&!medical&&!barrier)hint="";
            if(!string.Equals(guide.text,hint))guide.text=hint;
        }
        public void Dispose(){
            StopTone();
            if(root){root.SetActive(false);U.Destroy(root);}
            if(lettering)U.Destroy(lettering);
            if(instrumentInk)U.Destroy(instrumentInk);
        }
    }
}
