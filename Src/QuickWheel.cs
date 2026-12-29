using UnityEngine;
using UnityEngine.UI;
using TMPro;
using static UnityEngine.Mathf;
using P=UnityEngine.Vector2;
namespace AH16N.Airborne {
    internal static partial class QuickWheel {
        static readonly FieldOrders.Order[] commands={FieldOrders.Order.Move,FieldOrders.Order.Attack,FieldOrders.Order.Hold,
            FieldOrders.Order.Defend,FieldOrders.Order.Follow};
        static readonly string[] titles={"MOVE","ATTACK","HOLD","DEFEND","FOLLOW ME"};
        static GameObject root;
        static RectTransform disk;
        static OrderDial dial;
        static readonly TextMeshProUGUI[] labels=new TextMeshProUGUI[6];
        static TextMeshProUGUI center,subject,receipt,shade;
        static Material orderText,reportText;
        static string lastReport;
        static string squad;
        static TMP_FontAsset dialFace;
        static bool open,map,hit,pilot,reportVisible;
        static FieldKey trigger;
        internal static bool InFlight=>pilot&&Busy;
        static string pilotNote;
        static float noteUntil;
        // Ask the stock virtual joystick and free-look logic to hold the same
        // way they do during the aircraft radial. Physical axes remain live.
        internal static void Radial(ref bool __result){
            if(pilot&&Busy)__result=true;
        }
        static Person leader;
        static P anchor,last,offset;
        static GlobalPosition ground;
        static int choice=-1,closed=-1;
        static string range;
        internal static bool Busy=>open||Time.frameCount==closed;
        internal static void Reset(){
            HidePoint();marker=null;
            footprint?.Dispose();footprint=null;
            if(root)Object.Destroy(root);
            if(orderText)Object.Destroy(orderText);
            if(reportText)Object.Destroy(reportText);
            orderText=reportText=null;dialFace=null;lastReport=null;reportVisible=false;
            QuickPilot.Reset();root=null;leader=null;pilot=false;noteUntil=0;open=false;closed=-1;choice=-1;
        }
        static P Motion(){
            if(!map)return FieldView.WheelInput();
            P now=Input.mousePosition,step=now-last;last=now;return step;
        }
        internal static void Tick(){
            if(!open){
                Linger();
                if(root){
                    if(FieldControl.Active&&FieldOrders.Feedback(out string note,out bool ok)){
                        receipt.color=ok?Color.white:new Color32(255,194,122,255);
                        Report(note);
                    }else if(!FieldControl.Active&&noteUntil>Time.unscaledTime){
                        receipt.color=Color.white;Report(pilotNote);
                    }else ShowReport(false);
                }
                if(GameManager.IsHeadless||GameManager.playerInput==null||!Application.isFocused)return;
                bool cockpit=!FieldControl.Active&&!DynamicMap.mapMaximized;
                var key=cockpit?FieldKeys.FlightKey(FieldKey.Orders):FieldKey.Orders;
                if(!FieldKeys.Down(key)||!FieldControl.Active&&!FieldKeys.ShortcutFree(key))return;
                trigger=key;
                HidePoint();
                map=!FieldControl.Active&&DynamicMap.mapMaximized;
                pilot=!map&&!FieldControl.Active;
                if(pilot){
                    if(RadialMenuMain.i&&RadialMenuMain.IsInUse()||!QuickPilot.Begin())return;
                    FieldView.WheelAxes();
                }else if(map?!QuickMap.Available:FieldView.Blocked)return;
                leader=FieldControl.local;
                if(!root)Build();
                open=true;choice=-1;offset=P.zero;
                anchor=last=Input.mousePosition;
                float scale=root.GetComponent<Canvas>().scaleFactor;
                P space=new P(Screen.width,Screen.height)*.5f/Max(.01f,scale);
                P pos=anchor/Max(.01f,scale)-space;
                disk.anchoredPosition=map?new P(Clamp(pos.x,195-space.x,space.x-195),Clamp(pos.y,195-space.y,space.y-195)):P.zero;
                if(!map&&!pilot){
                    squad="TEAM "+leader.team.Callsign;
                    var view=FieldView.Lens.transform;
                    var ray=FieldSignals.SurveyRay(leader,view.position,view.forward);
                    hit=ray.collider&&ray.distance<=400;
                    if(hit)ground=ray.point.ToGlobalPosition();
                    range=hit?RoundToInt(ray.distance)+" m":"OUT OF RANGE";
                }
                ShowReport(false);disk.gameObject.SetActive(true);
                Refresh();
                return;
            }
            if(!Application.isFocused||(!pilot&&FieldKeys.Down(FieldKey.Exit))||Input.GetMouseButtonDown(1)||Input.GetKeyDown(KeyCode.Escape)||
               (pilot?!QuickPilot.Available:map?!QuickMap.Available||FieldControl.Active:FieldView.Blocked||leader!=FieldControl.local)){
                Close();HidePoint();return;
            }
            if(pilot&&Input.mouseScrollDelta.y!=0){QuickPilot.Cycle(Input.mouseScrollDelta.y>0?1:-1);Refresh();}
            offset=P.ClampMagnitude(offset+Motion()*(1080f/Max(1,Screen.height)),124);
            int count=map?6:5;
            int index=offset.sqrMagnitude<26*26?-1:RoundToInt(Repeat(Atan2(offset.x,offset.y),2*PI)*count/(2*PI))%count;
            if(index!=choice){choice=index;Refresh();}
            else if(dial.place&&!map&&!PlacePoint())HidePoint();
            if(FieldKeys.Held(trigger))return;
            int pick=choice;
            Close();
            if(pick<0||!Enabled(pick)){HidePoint();return;}
            if(dial.place)markUntil=Time.unscaledTime+(map?.70f:1.32f);
            if(pilot){
                pilotNote=QuickPilot.Choose(pick);noteUntil=Time.unscaledTime+2.3f;
            }else if(map)QuickMap.Choose(pick,anchor);
            else if(!FieldOrders.Issue(commands[pick],pick==2||pick==4?default:ground.ToLocalPosition(),out _))HidePoint();
        }
        static void Report(string line){
            if(lastReport!=line){lastReport=line;shade.text=receipt.text=line?.ToUpperInvariant()??"";}
            ShowReport(true);
        }
        static void ShowReport(bool visible){
            if(visible==reportVisible)return;
            receipt.enabled=shade.enabled=reportVisible=visible;
        }
        static void Close(){
            open=false;closed=Time.frameCount;leader=null;
            disk.gameObject.SetActive(false);
        }
        static bool Enabled(int i)=>pilot?QuickPilot.Enabled(i):map?QuickMap.Enabled(i):i==2||i==4||hit;
        static void Refresh(){
            bool layout=dial.count!=(map?6:5);
            dial.count=map?6:5;dial.current=choice;dial.disabled=0;
            // All slices share one synchronous eligibility check. Revalidate
            // independently at release even if this layout is still visible.
            bool ready=pilot?QuickPilot.Available:!map||QuickMap.Available;
            for(int i=0;i<labels.Length;i++){
                var t=labels[i];
                if(layout)t.enabled=i<dial.count;
                if(i>=dial.count)continue;
                bool enabled=ready&&(pilot?QuickPilot.Slice(i):map?QuickMap.Slice(i):Enabled(i));
                if(!enabled)dial.disabled|=1<<i;
                t.text=pilot?QuickPilot.Title(i):map?QuickMap.Title(i):titles[i];
                t.fontSize=t.text.Length>7?16:18;
                t.color=dial.Ink(enabled,choice==i);
                if(layout)t.rectTransform.anchoredPosition=OrderDial.Dir(i*2*PI/dial.count)*123+P.down*15;
            }
            dial.cycle=pilot;dial.place=PreviewPoint();dial.world=dial.place&&!map;
            if(!dial.place)HidePoint();
            subject.text=pilot?QuickPilot.Team:map?"INF":squad;
            center.text=choice<0?"CANCEL":(dial.disabled&(1<<choice))!=0?"UNAVAILABLE":
                !pilot&&!map&&choice!=2&&choice!=4?range:"";
            center.fontSize=center.text.Length>8?14:16;
            subject.rectTransform.anchoredPosition=dial.place?P.up*42:center.text.Length>0?P.up*11:P.zero;
            center.rectTransform.anchoredPosition=P.down*(dial.place?41:12);
            dial.SetVerticesDirty();
        }
        static TextMeshProUGUI Label(Transform parent,float width,int size){
            var go=new GameObject("Order",typeof(RectTransform));
            go.transform.SetParent(parent,false);
            var t=go.AddComponent<TextMeshProUGUI>();t.raycastTarget=false;
            if(dialFace)t.font=dialFace;
            if(orderText)t.fontSharedMaterial=orderText;
            t.fontSize=size;t.fontStyle=FontStyles.Normal;t.alignment=TextAlignmentOptions.Center;
            t.textWrappingMode=TextWrappingModes.NoWrap;t.richText=false;t.rectTransform.sizeDelta=new P(width,36);
            return t;
        }
        static void Build(){
            root=new GameObject("INF / Orders",typeof(RectTransform),typeof(Canvas));
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=196;
            var scale=root.AddComponent<CanvasScaler>();scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new P(1920,1080);scale.matchWidthOrHeight=1;
            marker=OrderMarker.Create(root.transform);
            disk=(RectTransform)new GameObject("Commands",typeof(RectTransform)).transform;
            disk.SetParent(root.transform,false);disk.sizeDelta=new P(368,368);
            dial=disk.gameObject.AddComponent<OrderDial>();dial.raycastTarget=false;
            dialFace=FieldInstruments.Font;
            if(dialFace&&dialFace.material){
                orderText=FieldInstruments.Ink(dialFace.material);
                // Do not inherit the luminous aircraft panel's bloom on top of a dark dial.
                orderText.DisableKeyword("GLOW_ON");
                orderText.DisableKeyword("UNDERLAY_ON");
                orderText.DisableKeyword("OUTLINE_ON");
                orderText.SetFloat("_OutlineSoftness",0);
                orderText.SetFloat("_OutlineWidth",0);
                orderText.SetFloat("_FaceDilate",.022f);
                if(orderText.HasProperty("_Sharpness"))orderText.SetFloat("_Sharpness",.33f);
                reportText=new Material(orderText);
                reportText.SetFloat("_FaceDilate",.28f);
            }
            var theme=NuclearOption.UIStyleSystem.ThemeManager.Active;
            if(theme&&theme.ColorTheme)dial.accent=theme.ColorTheme.AllClear;
            for(int i=0;i<labels.Length;i++)labels[i]=Label(disk,118,17);
            subject=Label(disk,132,20);
            subject.color=new Color32(243,246,234,255);
            center=Label(disk,126,16);center.color=new Color32(186,195,182,255);
            center.rectTransform.anchoredPosition=P.down*12;
            shade=Label(root.transform,700,20);shade.rectTransform.anchoredPosition=P.down*236.65f;
            if(reportText)shade.fontSharedMaterial=reportText;
            shade.color=new Color32(1,4,2,200);
            receipt=Label(root.transform,700,20);receipt.rectTransform.anchoredPosition=P.down*236;
            receipt.enabled=shade.enabled=false;
        }
    }
    internal sealed class OrderDial:MaskableGraphic {
        internal int count,current,disabled;
        internal static P Dir(float a)=>new P(Sin(a),Cos(a));
        // Identical angle sequence for the fixed rims at every resolution.
        static readonly P[] rim=Circle();
        static P[] Circle(){
            var points=new P[193];
            for(int k=0;k<=192;k++)points[k]=Dir(PI*2*k/192);
            return points;
        }
        internal bool cycle,place,world;
        internal Color32 accent=new Color32(151,246,146,255);
        internal Color32 Ink(bool live,bool chosen)=>!live?new Color32(134,140,133,245):chosen?accent:new Color32(237,241,230,255);
        protected override void OnPopulateMesh(VertexHelper v){
            v.Clear();if(count==0)return;
            float aa=.92f/Max(.5f,canvas?canvas.scaleFactor:1);
            void Edge(P a,P b,P c,P d,Color32 inner,Color32 outer){
                int n=v.currentVertCount;
                v.AddVert(a,inner,P.zero);v.AddVert(b,outer,P.zero);v.AddVert(c,outer,P.zero);v.AddVert(d,inner,P.zero);
                v.AddTriangle(n,n+1,n+2);v.AddTriangle(n,n+2,n+3);
            }
            Color32 Clear(Color32 c){c.a=0;return c;}
            void Stroke(P a,P b,float radius,Color32 c){
                var unit=(b-a).normalized;
                var n=P.Perpendicular(unit);
                var inside=n*Max(.025f,radius-.5f*aa);var outside=inside+n*aa;
                var blank=Clear(c);
                Edge(a+inside,a-inside,b-inside,b+inside,c,c);
                Edge(a+inside,a+outside,b+outside,b+inside,c,blank);
                Edge(a-inside,a-outside,b-outside,b-inside,c,blank);
                Edge(a+inside,a+inside-unit*aa,a-inside-unit*aa,a-inside,c,blank);
                Edge(b+inside,b+inside+unit*aa,b-inside+unit*aa,b-inside,c,blank);
            }
            void Face(P a,P b,P c,P d,Color32 ink){
                int n=v.currentVertCount;
                v.AddVert(a,ink,P.zero);v.AddVert(b,ink,P.zero);v.AddVert(c,ink,P.zero);v.AddVert(d,ink,P.zero);
                v.AddTriangle(n,n+1,n+2);v.AddTriangle(n,n+2,n+3);
            }
            void Arc(float a,float w,float r,float end,int steps,Color32 ink,bool fade=false){
                bool full=steps==192&&a==0&&w==PI*2;
                P prev=full?rim[0]:Dir(a);
                for(int k=1;k<=steps;k++){
                    P p=full?rim[k]:Dir(a+w*k/steps);
                    Edge(prev*r,prev*end,p*end,p*r,ink,fade?Clear(ink):ink);prev=p;
                }
            }
            // A continuous instrument ring. The sight remains visible in
            // the middle. Only the selected bearing gets the team's ink.
            if(world){
                // Leave the sight line clear all the way across the hub. Back
                // only the captions so the real footprint is visible below.
                Color32 Back(float y)=>new Color32(6,10,8,(byte)(204*SmoothStep(0,1,(Abs(y)-22)/16)));
                P prev=new P(0,-68);
                for(int i=1;i<=80;i++){
                    var p=Dir(PI*(80-i)/80)*68;
                    Edge(new P(-prev.x,prev.y),new P(-p.x,p.y),p,prev,Back(prev.y),Back(p.y));
                    prev=p;
                }
            }else if(place){
                Arc(0,PI*2,0,28,96,new Color32(6,10,8,21));
                Arc(0,PI*2,28,68,144,new Color32(6,10,8,186));
            }else Arc(0,PI*2,0,68,192,new Color32(6,10,8,207));
            Arc(0,PI*2,68,174,192,new Color32(9,12,10,232));
            var edge=new Color32(194,201,187,115);
            Arc(0,PI*2,68,68-aa,192,edge,true);
            Arc(0,PI*2,68,68+aa,192,edge,true);
            Arc(0,PI*2,174,174-aa,192,edge,true);
            Arc(0,PI*2,174,174+aa,192,new Color32(75,83,78,221),true);
            for(int i=0;i<count;i++){
                float theta=i*PI*2/count,w=PI/count;
                bool focus=i==current,live=(disabled&(1<<i))==0;
                var axis=Dir(theta-w);
                Stroke(axis*68,axis*174,.51f,edge);
                if(focus){
                    var mark=live?accent:new Color32(164,162,148,200);
                    var wash=mark;wash.a=live?(byte)32:(byte)16;
                    Arc(theta-w+.005f,2*w-.01f,68,173,30,wash);
                    Arc(theta-w+.009f,2*w-.018f,170,174,52,mark);
                    Arc(theta-w+.009f,2*w-.018f,170,170-aa,52,mark,true);
                    Arc(theta-w+.009f,2*w-.018f,174,174+aa,52,mark,true);
                    var dir=Dir(theta);var right=P.Perpendicular(dir)*6;
                    Face(dir*68-right,dir*76,dir*68+right,dir*68,mark);
                }
                var p=Dir(theta)*123+P.up*11;
                var ink=Ink(live,focus);
                void Line(float x,float y,float u,float z){
                    Stroke(p+new P(x,y),p+new P(u,z),1.12f,ink);
                }
                void Chevron(float y){Line(-11,y-6,0,y+1);Line(0,y+1,11,y-6);}
                switch(i){
                    case 0:Chevron(8);Line(0,9,0,-10);break;
                    case 1:Line(-10,0,0,10);Line(0,10,10,0);Line(10,0,0,-10);Line(0,-10,-10,0);Line(-2,0,2,0);break;
                    case 2:Line(-5,-9,-5,9);Line(5,-9,5,9);break;
                    case 3:Line(-9,8,9,8);Line(-9,9,-8,-4);Line(9,9,8,-4);Line(-8,-4,0,-10);Line(8,-4,0,-10);break;
                    case 4:if(cycle){
                            Line(-11,-6,-4,0);Line(-4,0,-11,6);
                            Line(0,-6,7,0);Line(7,0,0,6);break;
                        }
                        if(count==5){Chevron(9);Chevron(1);break;}
                        Line(-12,-5,12,-5);Line(-12,-5,-8,6);Line(-8,6,8,6);Line(8,6,12,-5);
                        Line(-9,-6,-9,-10);Line(9,-6,9,-10);break;
                    case 5:Line(-12,0,-4,0);Line(12,0,4,0);Line(0,-12,0,-4);Line(0,12,0,4);break;
                }
            }
        }
    }
}
