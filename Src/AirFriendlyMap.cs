using System.Collections.Generic;
using UnityEngine;
using P=UnityEngine.Vector2;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class ConsolePage {
        // The map may hide overlapping icons or rebuild them as the player
        // zooms. Bind friendly selections to the unit for their whole lifetime.
        // Enemy contacts always stay tied to the displayed tracking icon.
        readonly HashSet<Unit> plottedAllies=new HashSet<Unit>();
        readonly List<Unit> motorRoster=new List<Unit>(64);
        float rosterAt;
        bool Boarding=>!airPage&&(pending==Directive.Embark||pending==Directive.Pickup);
        bool Friendly(Unit u)=>u&&u.NetworkHQ==side&&u.definition&&!u.disabled&&u.gameObject.activeInHierarchy;
        bool FriendlyFix(Unit u,out P pt){
            pt=default;
            if(!Friendly(u))return false;
            if(map.TryGetIcon(u,out var icon)&&Shown(icon)){
                pt=surface.InverseTransformPoint(icon.iconImage.transform.position);
                if(Abs(pt.x)<=449&&Abs(pt.y)<=449)return true;
            }
            // A newly spawned friendly can still have the pooled icon's
            // off-map location until DynamicMap lays it out.
            pt=Project(u.GlobalPosition());
            return Abs(pt.x)<=449&&Abs(pt.y)<=449;
        }
        bool EligibleCarrier(Unit u){
            if(!Friendly(u))return false;
            if(airPage)return u is Aircraft h&&h.isActiveAndEnabled&&AirCargo.FriendlyPilot(h,side);
            if(pending==Directive.Embark)return u is GroundVehicle g&&Truck.CanOffer(g);
            return pending==Directive.Pickup&&u is Aircraft a&&a.isActiveAndEnabled&&AirCargo.PassengerAircraft(a);
        }
        void PlotAlly(Unit u){
            if(!u||!plottedAllies.Add(u)||!FriendlyFix(u,out var pt))return;
            if(Boarding){
                // Include occupied vehicles here. A squad can fill spare seats
                // even when the carrier cannot be selected as a separate driver.
                if(EligibleCarrier(u))plots.Add(new Plot{at=pt,carrier=u});
                return;
            }
            if(u is GroundVehicle car){
                if(Flight.action.AvailableCar(car,side))
                    plots.Add(new Plot{at=pt,friendly=car,selected=vehicles.Contains(car)});
            }else if(u is Aircraft a&&a.isActiveAndEnabled&&AirCargo.FriendlyPilot(a,side))
                plots.Add(new Plot{at=pt,pilot=a,selected=a==flyer});
        }
        void AlliedFallback(bool force){
            if(force||Time.unscaledTime>=rosterAt){
                rosterAt=Time.unscaledTime+.65f;
                motorRoster.Clear();
                var ids=side.factionUnits;
                for(int k=0;k<ids.Count;k++)
                    if(UnitRegistry.TryGetUnit(ids[k],out var u)&&(u is GroundVehicle||u is Aircraft)&&u.NetworkHQ==side)
                        motorRoster.Add(u);
            }
            for(int i=0;i<motorRoster.Count;i++)PlotAlly(motorRoster[i]);
        }
        // Reuse the existing confirm/cycle controls and retain the selected
        // squads on both a successful pick and an empty box.
        bool ChooseCarrier(P centre,Rect? box,bool pilot){
            Decide(false);
            float best=float.PositiveInfinity;
            int nearest=0;
            foreach(var p in plots){
                Unit u=pilot?p.pilot:p.carrier;
                if(!u)continue;
                float d=(centre-p.at).sqrMagnitude;
                if(box.HasValue?!box.Value.Contains(p.at):d>23*23)continue;
                if(u is GroundVehicle van&&!Truck.OnRoadSurface(van))continue;
                if(d<best){best=d;nearest=matches.Count;}
                matches.Add(u);
            }
            if(matches.Count==0){
                if(!pilot)Show(pending==Directive.Embark?"Pick a friendly APC or truck":"Pick a friendly transport aircraft",true);
                return false;
            }
            if(pilot&&!airPage){
                airPage=true;flyer=null;shownFlight=null;shownEscort=null;pilotOnly=false;airPick=0;
            }
            candidate=nearest;
            if(matches.Count==1&&pending!=Directive.Embark){Accept();return true;}
            Decide(true);Cycle(0);return true;
        }
        void CarrierInfo(Unit u,bool force){
            if(u is GroundVehicle car)Available(car,force);
            else if(!airPage&&u is Aircraft a)Available(a,force);
            else if(force)Show((matches.Count>1?(candidate+1)+"/"+matches.Count+"  ":"")+u.definition.code);
        }
        void UseCarrier(Unit u){
            if(!EligibleCarrier(u)||!FriendlyFix(u,out _)){Show("Carrier unavailable",true);return;}
            if(airPage){PickPilot((Aircraft)u);return;}
            if(u is GroundVehicle v){
                if(!Truck.Still(v)){Show("Stop the carrier first",true);return;}
                if(!Truck.OnRoadSurface(v)){Show("Carrier needs solid ground",true);return;}
                if(lastCall&&!v.isActiveAndEnabled){Show("Clear the ramp to call",true);return;}
            }
            Issue(new Goal{task=pending,target=u,fixedPoint=true,marker=u.GlobalPosition()});
        }
    }
}
