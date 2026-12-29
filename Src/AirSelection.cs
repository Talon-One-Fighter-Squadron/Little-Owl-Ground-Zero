using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using P=UnityEngine.Vector2;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class ConsolePage {
        internal readonly List<GroundVehicle> vehicles=new List<GroundVehicle>(12);
        internal struct Plot {
            internal UnitMapIcon icon;
            internal GroundVehicle friendly;
            internal Unit carrier;
            internal Aircraft pilot;
            internal P at;
            internal bool selected,hostile;
        }
        internal readonly List<Plot> plots=new List<Plot>(96);
        readonly HashSet<Unit> directed=new HashSet<Unit>();
        readonly List<GroundVehicle> underCursor=new List<GroundVehicle>(6);
        readonly List<Unit> boxedTargets=new List<Unit>(32);
        OrderSymbols contactGraphic;
        RectTransform selection;
        Image selectionFill,selectionEdge;
        bool TargetBox=>!airPage&&Any&&(pending==Directive.Attack||pending==Directive.Fire);
        float scanAt,oldScale;
        V oldCenter;
        int repeatVehicle;
        P lastCar;
        float carTime;
        internal bool DragActive=>selection&&selection.gameObject.activeSelf;
        bool Any=>chosen.Count+vehicles.Count>0;
        void ClearSelection(){
            chosen.Clear();vehicles.Clear();scanAt=0;
        }
        void SelectAll(bool yes){
            ClearSelection();
            if(yes)foreach(var g in visible)chosen.Add(g);
            Cancel();
        }
        void AddSelection(){
            var tr=Node("Contacts",surface,900,900);
            tr.SetAsFirstSibling();
            contactGraphic=tr.gameObject.AddComponent<OrderSymbols>();
            contactGraphic.raycastTarget=false;contactGraphic.items=plots;
            selection=Node("Selection",surface,1,1);
            selectionFill=Tint(selection,new Color32(66,170,102,44));
            selectionEdge=Box(Node("Edge",selection,1,1),lit);
            selectionEdge.raycastTarget=false;
            HideBox();
        }
        internal void HideBox(){if(selection)selection.gameObject.SetActive(false);}
        P Local(P screenPos){
            P p=surface.InverseTransformPoint(screenPos);
            return new P(Clamp(p.x,-450,450),Clamp(p.y,-450,450));
        }
        Rect Region(P a,P b){
            a=Local(a);b=Local(b);
            return Rect.MinMaxRect(Min(a.x,b.x),Min(a.y,b.y),Max(a.x,b.x),Max(a.y,b.y));
        }
        internal void BoxDrag(P a,P b){
            Rect box=Region(a,b);
            if(!DragActive){
                bool targeting=TargetBox;
                selectionFill.color=targeting?new Color32(225,99,47,44):new Color32(66,170,102,44);
                selectionEdge.color=targeting?caution:lit;
                selection.SetAsLastSibling();
                selection.gameObject.SetActive(true);
            }
            selection.anchoredPosition=box.center;
            selection.sizeDelta=((RectTransform)selection.GetChild(0)).sizeDelta=box.size;
        }
        internal void BoxFinish(P a,P b,bool add){
            HideBox();
            if(!Visible||!Flight.action)return;
            if((a-b).sqrMagnitude<100)return;
            Rect rect=Region(a,b);
            if(Boarding){
                PositionContacts(true);
                ChooseCarrier(rect.center,rect,false);
                return;
            }
            if(TargetBox){
                // Refresh the displayed tracks once on release. Keep the
                // selected friendlies and the armed directive for IssueGroup.
                Decide(false);
                PositionContacts(true);
                boxedTargets.Clear();
                foreach(var plot in plots){
                    if(!plot.hostile||!rect.Contains(plot.at))continue;
                    var unit=plot.icon.unit;
                    if(boxedTargets.Contains(unit))continue;
                    boxedTargets.Add(unit);
                    if(boxedTargets.Count==32)break;
                }
                if(boxedTargets.Count>0)IssueGroup(boxedTargets);
                else Show(compact?"No hostiles\nin box":"No hostile contacts in box",true);
                return;
            }
            // Refresh both lists and their clusters before sampling. A single
            // +N badge represents every team in it, including later pages.
            PositionContacts(true);
            PlaceSymbols();
            bool ground=false;
            for(int i=0;i<markCount;i++)if(rect.Contains(marks[i].rect.anchoredPosition)){ground=true;break;}
            if(!ground)foreach(var plot in plots)if(plot.friendly&&rect.Contains(plot.at)){ground=true;break;}
            if(!ground&&pending==Directive.None&&airPick==0&&ChooseCarrier(rect.center,rect,true))return;
            Cancel();
            if(!add)ClearSelection();
            int first=-1;
            for(int i=0;i<cluster.Count;i++){
                int n=cluster[i];
                if(n<0||!rect.Contains(marks[n].rect.anchoredPosition))continue;
                chosen.Add(visible[i]);
                if(first<0)first=i;
            }
            if(first>=0)rowPage=first/lines;
            foreach(var p in plots)if(p.friendly&&rect.Contains(p.at)&&!vehicles.Contains(p.friendly))vehicles.Add(p.friendly);
            cycleAt=carTime=0;
            Cancel();
            if(!Any)Show("No friendlies in box",true);
        }
        bool Shown(UnitMapIcon i){
            if(!i||!i.isActiveAndEnabled||!i.iconImage||!i.iconImage.isActiveAndEnabled||
               i.iconImage.color.a<.01f||i.iconImage.canvasRenderer.GetAlpha()<.01f||
               !i.unit||!i.unit.isActiveAndEnabled||i.unit.disabled||!i.unit.NetworkHQ||!i.unit.definition)return false;
            return map.TryGetIcon(i.unit,out var bound)&&bound==i;
        }
        bool Hostile(Unit u){
            if(u.NetworkHQ==side||!u.NetworkHQ.faction||
               FactionHelper.EmptyOrNoFactionOrNeutral(u.NetworkHQ.faction.factionName)||
               side.GetTrackingData(u.persistentID)==null)return false;
            if(u is GroundVehicle||u is Aircraft)return true;
            if(u is Ship)return Sentry.CanEngage(u);
            if(!(u is Building))return false;
            var record=Flight.action.world.For(u);
            return record!=null?record.armed:Candidate.Weapon((Building)u)!=null;
        }
        bool LostVehicle(){
            foreach(var v in vehicles)if(!v||v.disabled||v.NetworkHQ!=side||!v.isActiveAndEnabled)return true;
            return false;
        }
        void PruneVehicles(){
            for(int i=vehicles.Count-1;i>=0;i--){
                var car=vehicles[i];
                if(!Flight.action.AvailableCar(car,side))vehicles.RemoveAt(i);
            }
        }
        // Run only while INF is visible. Read positions from the game's
        // plotted tracks, never a hidden enemy Transform.
        void PositionContacts(bool force=false){
            var tr=map.mapImage.transform;
            if(!force&&Time.unscaledTime<scanAt&&(oldCenter-tr.position).sqrMagnitude<1&&oldScale==tr.lossyScale.x)return;
            oldCenter=tr.position;oldScale=tr.lossyScale.x;scanAt=Time.unscaledTime+.092f;
            plots.Clear();directed.Clear();plottedAllies.Clear();
            var f=Flight.action;
            foreach(var t in chosen)if(t.goal.target)directed.Add(t.goal.target);
            foreach(var car in vehicles)if(car){
                var target=AirNetwork.RoadTarget(f,car);
                if(target)directed.Add(target);
            }
            foreach(var raw in map.mapIcons){
                if(!(raw is UnitMapIcon icon)||!icon)continue;
                var u=icon.unit;
                if(!(u is GroundVehicle||u is Aircraft||u is Building||u is Ship)||!u||!icon.iconImage)continue;
                if(u.NetworkHQ==side){
                    if(u is GroundVehicle||u is Aircraft)PlotAlly(u);
                    continue;
                }
                P pt=surface.InverseTransformPoint(icon.iconImage.transform.position);
                if(Abs(pt.x)>447||Abs(pt.y)>447||!Shown(icon))continue;
                if(!Hostile(u))continue;
                plots.Add(new Plot{at=pt,icon=icon,hostile=true,selected=directed.Contains(u)});
            }
            AlliedFallback(force);
            contactGraphic.SetVerticesDirty();
        }
        // A friendly centre wins a tie. Focusing an enemy obscured by
        // friendlies is still possible with FIRE and the contact chooser.
        bool PickContact(P pixel,P pt,bool add,float badge){
            PositionContacts(true);
            float blue=19*19,red=19*19,sky=float.PositiveInfinity;
            bool vehicle=false,enemy=false;
            foreach(var p in plots){
                float d=(pt-p.at).sqrMagnitude;
                if(p.friendly&&d<=blue){vehicle=true;blue=d;}
                if(p.hostile&&d<=red){enemy=true;red=d;}
                if(p.pilot&&d<=19*19)sky=Min(sky,d);
            }
            if(!airPage&&sky<badge&&(!vehicle||sky<blue)&&(!enemy||sky<=red))
                return ChooseCarrier(pt,null,true);
            if(!airPage&&!add&&Any&&enemy&&red<badge&&(!vehicle||red<blue)){
                pending=Directive.Fire;
                Click(pixel,false);
                return true;
            }
            if(!vehicle||blue>=badge)return false;
            underCursor.Clear();
            GroundVehicle nearest=null;
            foreach(var p in plots){
                if(!p.friendly)continue;
                float d=(pt-p.at).sqrMagnitude;
                if(d>19*19)continue;
                if(!nearest&&d<=blue)nearest=p.friendly;
                else underCursor.Add(p.friendly);
            }
            if(!nearest)return false;
            underCursor.Insert(0,nearest);
            repeatVehicle=Time.unscaledTime<carTime&&(pt-lastCar).sqrMagnitude<64?(repeatVehicle+1)%underCursor.Count:0;
            lastCar=pt;carTime=Time.unscaledTime+2.6f;
            var pick=underCursor[repeatVehicle];
            if(!add)ClearSelection();
            if(!add||!vehicles.Remove(pick))vehicles.Add(pick);
            Cancel();
            if(underCursor.Count>1)Show(pick.definition.code+"   "+(repeatVehicle+1)+" / "+underCursor.Count+"   CLICK TO CYCLE");
            return true;
        }
    }

    // One mesh, no per-unit GameObjects or input intercepts. Square brackets
    // for friendly vehicles, diamonds for hostile tracks, bright outer ring
    // for selected units. Keep the underlying native icons legible.
    internal sealed class OrderSymbols:MaskableGraphic {
        internal List<ConsolePage.Plot> items;
        static readonly Color32 ally=new Color32(107,218,255,238),selected=new Color32(139,255,142,255),
            enemy=new Color32(255,107,91,255);
        static void Ring(VertexHelper vh,P center,bool foe,float size,float width,Color32 c){
            // One continuous colour stroke, no dark outer pass. Share
            // corners to avoid seams at fractional map scales.
            int start=vh.currentVertCount;
            P x=foe?new P(0,1):new P(-1,1);
            float pad=foe?width*1.41421356f:width;
            for(int i=0;i<4;i++){
                vh.AddVert(center+x*(size+pad),c,P.zero);
                vh.AddVert(center+x*(size-pad),c,P.zero);
                x=new P(x.y,-x.x);
            }
            for(int i=0;i<4;i++){
                int a=start+2*i,b=start+2*((i+1)&3);
                vh.AddTriangle(a,b,b+1);vh.AddTriangle(a,b+1,a+1);
            }
        }
        protected override void OnPopulateMesh(VertexHelper vh){
            vh.Clear();
            if(items==null)return;
            for(int pass=0;pass<2;pass++)foreach(var p in items){
                if(p.selected!=(pass==1)||vh.currentVertCount>64800)continue;
                if(pass==0&&vh.currentVertCount>=48000)break;
                float r=p.hostile?13.2f:10;
                if(p.selected)r+=3;
                Ring(vh,p.at,p.hostile,r,p.selected?1.23f:.76f,p.hostile?enemy:p.selected?selected:ally);
                if(p.selected&&p.hostile)Ring(vh,p.at,true,r+4,.83f,selected);
            }
        }
    }
}
