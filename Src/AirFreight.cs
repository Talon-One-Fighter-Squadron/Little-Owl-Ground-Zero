using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using V=UnityEngine.Vector3;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // The rack is booked first, full beam. Its length is the actual row footprint
    // plus clearance for packs. Native freight uses the remaining full-width bay.
    internal static partial class AirCargo {
        internal static readonly AccessTools.FieldRef<UnitCargo,List<CarriedUnit>> physical=
            AccessTools.FieldRefAccess<UnitCargo,List<CarriedUnit>>("carriedUnits");
        static readonly AccessTools.FieldRef<UnitCargo,bool> pending=
            AccessTools.FieldRefAccess<UnitCargo,bool>("serverDropPending");
        static readonly AccessTools.FieldRef<UnitCargo,CarriedUnit> rolling=
            AccessTools.FieldRefAccess<UnitCargo,CarriedUnit>("currentlyDeployingUnit");

        // Run a throwaway copy of the game's packer only when editing. No changes
        // to price, supplies, stock unit definitions, or the live packer on failure.
        internal static bool Room(UnitCargo bay,Manifest plan,UnitDefinition extra,out float free,out string hold){
            var limits=bay.CargoLimits;
            var list=bay.GetCargoDefinitions();
            return Room(limits.dimensions,limits.massLimit,list,plan,extra,out free,out hold);
        }
        internal static bool Room(V size,float capacity,List<UnitDefinition> list,Manifest plan,UnitDefinition extra,out float free,out string hold){
            float beam=size.x,run=size.z;
            free=run;hold=null;
            var layout=new RectPacker(beam,run);
            float kg=0;
            for(int i=-1;i<=list.Count;i++){
                var d=i<0?plan?.definition:i==list.Count?extra:list[i];
                if(!d||i>=0&&i<list.Count&&Get(d)!=null)continue;
                kg+=d.mass;
                if(kg>capacity){hold="Above payload limit";return false;}
                if(d.height>size.y){hold="Above cabin height";return false;}
                var tile=layout.Insert(d.width,d.length);
                if(!tile.HasValue){hold="Too little deck space";return false;}
                free=Min(free,run-tile.Value.yMax);
            }
            return true;
        }
        // Repacking temporarily clears the bay. Only the final contents can retire a landing order.
        static bool changingRack;
        internal static bool Repack(CargoManagerUI ui,Manifest plan){
            if(changingRack)return false;
            changingRack=true;
            try{return RepackBay(ui,plan);}
            finally{
                changingRack=false;
                if(GameManager.gameState==GameState.Editor&&ui)ui.GetComponentInParent<InfantryPanel>()?.CargoEdited();
            }
        }
        static bool RepackBay(CargoManagerUI ui,Manifest plan){
            UnitCargo bay=ui.GetUnitCargo();
            if(!bay||!CanPack||plan!=null&&plan.cabin!=Cabin.Find(bay.GetAircraft())||
               !Room(bay,plan,null,out _,out _))return false;
            var prior=bay.GetCargoDefinitions().ToArray();
            if(prior.Length>0)ui.ClearCargo();
            bool ok=plan==null||ui.TryAddToCargo(plan.definition);
            if(ok)foreach(var d in prior){
                if(Get(d)==null&&!ui.TryAddToCargo(d)){ok=false;break;}
            }
            if(ok)return true;
            ui.ClearCargo();
            foreach(var d in prior)if(!ui.TryAddToCargo(d))LittleOwl.Log.LogError("Could not restore "+d.jsonKey);
            return false;
        }
        static bool ClickCargo(CargoManagerUI __instance){
            return !CanPack||!__instance.TryGetComponent<ManifestView>(out var card)||!card.TryConfirm();
        }
        // Native placement uses a world spawn offset. It can leave a wheel
        // below the cargo deck or hold a crate above the rail. The stock
        // carried model has one direct child per rigid piece. Project only
        // their cached local bounds, once when the loadout changes.
        static bool CargoBounds(Transform root,out V low,out V high){
            low=V.positiveInfinity;high=V.negativeInfinity;
            for(int n=0;n<root.childCount;n++){
                var child=root.GetChild(n);
                if(!child.gameObject.activeSelf||!child.TryGetComponent<MeshFilter>(out var filter)||!filter.sharedMesh)continue;
                var b=filter.sharedMesh.bounds;
                var m=Matrix4x4.TRS(child.localPosition,child.localRotation,child.localScale);
                var c=m.MultiplyPoint3x4(b.center);var e=b.extents;
                V ext=new V(0,Abs(m.m10)*e.x+Abs(m.m11)*e.y+Abs(m.m12)*e.z,
                              Abs(m.m20)*e.x+Abs(m.m21)*e.y+Abs(m.m22)*e.z);
                low=V.Min(low,c-ext);high=V.Max(high,c+ext);
            }
            return low.y<high.y;
        }

        // RecalcCentering starts from placedCargo every time, so reflection is
        // idempotent. Never change the rectangles used by the native packer.
        static void SeatForward(UnitCargo __instance){
            if(menu.Count==0||Loaded(__instance)==null)return;
            var cargo=physical(__instance);
            if(cargo==null||cargo.Count<2||!Deck.Find(__instance,out var d)||d.sent>0)return;
            float left=float.PositiveInfinity,right=float.NegativeInfinity;
            for(int i=1;i<cargo.Count;i++){
                float x=cargo[i].transform.localPosition.x;
                float half=cargo[i].GetDefinition().width*.5f;
                left=Min(left,x-half);right=Max(right,x+half);
            }
            d.centerFreight=-(left+right)*.5f;
            // Doors, handles and mirrors can extend past the packing rectangle.
            // Share only unused beam between lanes and retain a wall margin.
            // This runs once per layout change, never in the flight update.
            float span=right-left;
            d.laneSpread=cargo.Count>2&&span>.01f?Clamp((d.cabin.size.x-.22f-span)/span,0,.054f):0;
            var lip=d.FreightLip;
            float aft=float.PositiveInfinity,fore=float.NegativeInfinity;
            bool measured=true;
            for(int i=0;i<cargo.Count;i++){
                var tr=cargo[i].transform;
                var pos=tr.localPosition;
                pos.z=-pos.z;
                if(i>0){
                    pos.x=(pos.x+d.centerFreight)*(1+d.laneSpread);
                    if(CargoBounds(tr,out var low,out var high)){
                        float height=lip.y-low.y+.004f;
                        if(Abs(height-cargo[i].GetDefinition().spawnOffset.y)<.14f)pos.y=height;
                        aft=Min(aft,pos.z+low.z);
                        fore=Max(fore,pos.z+high.z);
                    }else measured=false;
                }
                tr.localPosition=pos;
            }
            // If a long load crosses the sill, use the reserved space aft
            // of the first row. Move all freight together, retaining the
            // same separation, load limits and exit order.
            if(measured&&aft<lip.z+.039f){
                float row=d.rack.transform.localPosition.z+d.cabin.Seat(0,d.seats.Length).z+lip.z-d.cabin.sill;
                float offset=Min(lip.z+.039f-aft,row-.63f-fore);
                if(offset>0)for(int i=1;i<cargo.Count;i++)cargo[i].transform.localPosition+=V.forward*offset;
            }
            d.Shift(d.rack.transform.localPosition.z);
        }
        static void PlanForward(UnitCargo __instance,ref IReadOnlyList<Rect> rects){
            if(menu.Count==0||rects==null||rects.Count<2||Loaded(__instance)==null)return;
            float extent=__instance.CargoLimits.dimensions.z-2*__instance.centeringOffset.y;
            var mapped=new Rect[rects.Count];
            float center=Deck.Find(__instance,out var deck)?deck.centerFreight:0;
            float spread=deck?deck.laneSpread:0;
            float mid=__instance.CargoLimits.dimensions.x*.5f-__instance.centeringOffset.x;
            for(int i=0;i<rects.Count;i++){
                var r=rects[i];r.y=extent-r.yMax;
                if(i>0)r.x+=center+(r.center.x-mid+center)*spread;
                mapped[i]=r;
            }
            rects=mapped;
        }
        // The stock drop restarts at the centerline. In a split load this would
        // jump through the next vehicle. Preserve the actual row and lane on
        // the first coroutine yield. The game handles all subsequent motion,
        // unit creation, ramp contact, chute, ammunition and supply accounting.
        internal struct Release {
            internal CarriedUnit unit;
            internal V position;
        }
        // On a late join, stock ApplyDroppedCargo replays the count of
        // previously unloaded freight against the original loadout. Let it
        // remove the same rear items and mass while retaining the troop rack.
        static bool RestoreFreight(UnitCargo __instance,ref int __0){
            if(KeepRig(__instance))return true;
            if(!AirNetwork.Client||__0<=0)return false;
            var cargo=physical(__instance);
            if(cargo==null||cargo.Count<2||!cargo[0]||Get(cargo[0].GetDefinition())==null)return false;
            float front=cargo[0].transform.localPosition.z;
            int safe=0;
            for(int i=1;i<cargo.Count;i++){
                var item=cargo[i];
                if(item&&item.transform.localPosition.z<front&&Get(item.GetDefinition())==null)safe++;
            }
            __0=Min(__0,safe);
            return __0>0;
        }
        static bool ReleaseFreight(UnitCargo __instance,out Release __state){
            __state=default;
            if(KeepRig(__instance))return true;
            if(!Ready||Occupied(__instance))return false;
            var item=Rear(__instance);
            if(!item||Get(item.GetDefinition())!=null)return false;
            __state.unit=item;__state.position=item.transform.localPosition;
            return true;
        }
        static void ContinueLane(UnitCargo __instance,Release __state){
            var item=__state.unit;
            if(!item||item!=rolling(__instance)||!item.gameObject.activeSelf)return;
            var pos=__state.position;
            pos.z-=Min(.012f,Time.deltaTime*Time.deltaTime*9.81f);
            item.transform.localPosition=pos;
        }
        internal static bool Occupied(UnitCargo bay){
            var unit=rolling(bay);
            return pending(bay)||unit&&unit.gameObject.activeSelf;
        }
        static CarriedUnit Rear(UnitCargo bay){
            var list=physical(bay);
            if(list==null||list.Count<2)return null;
            CarriedUnit next=null;
            float z=float.PositiveInfinity;
            for(int i=0;i<list.Count;i++){
                var p=list[i];
                if(!p)continue;
                float at=p.transform.localPosition.z;
                if(at<z){z=at;next=p;}
            }
            return next;
        }
        internal static UnitDefinition NextFreight(UnitCargo bay){
            var next=Rear(bay);
            var def=next?next.GetDefinition():null;
            return Get(def)==null?def:null;
        }
    }
    internal sealed partial class Deck {
        internal float seatOffset,centerFreight,laneSpread;
        internal V FreightLip=>floorOrigin+floorHeading*new V(0,cabin.deck,cabin.sill);
        internal static bool Find(UnitCargo bay,out Deck d){
            if(bay.TryGetComponent(out d)&&!d.disposed)return true;
            // A previous rack can wait for end-of-frame disposal after a resize.
            for(int i=active.Count-1;i>=0;i--){
                var next=active[i];
                if(next&&!next.disposed&&next.bay==bay){d=next;return true;}
            }
            d=null;return false;
        }
        internal void Shift(float offset){
            if(disposed||!frames||Abs(offset-seatOffset)<.0001f)return;
            seatOffset=offset;
            frames.localPosition=floorOrigin+floorHeading*(V.forward*offset);
            for(int i=0;i<seats.Length;i++){
                var s=seats[i];
                if(s==null||s.on!=this||s.state!=State.Seated)continue;
                s.SetSeat(this,i);s.SitStill(Time.time,sway);
            }
        }
        string freightNotice;
        void FinishFreight(){
            if(!bay||AirCargo.Occupied(bay))return;
            if(status==freightNotice)Notify("Clear · "+aboard+" aboard",false);
            freightNotice=null;
        }
        internal bool ServiceFreight(){
            if(OwlAboard){carriedOwl.Dispatch();return true;}
            if(AirCargo.Occupied(bay)){Notify(freightNotice="Ramp in use");return true;}
            var freight=AirCargo.NextFreight(bay);
            if(!freight){
                if(AirCargo.physical(bay).Count<2)return false;
                Notify("Check cargo · aisle blocked");return true;
            }
            if(!Grounded&&!freight.IsAirdroppable){Notify("Land to unload "+freight.code);return true;}
            if(!plane.IsServer)return true;
            Notify(freightNotice="Unload "+freight.code+" · "+aboard+" seated");
            bay.ServerCargoDrop();
            return true;
        }
    }
}
