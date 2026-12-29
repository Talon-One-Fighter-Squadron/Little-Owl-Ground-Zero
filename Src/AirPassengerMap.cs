using UnityEngine;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        // UpdateColor also runs when a marker is created or deselected.
        // A ride can outlive the current map and its entire set of icons.
        static void PassengerColor(UnitMapIcon __instance){
            Flight.Passenger(__instance.unit)?.MaskPassenger(__instance);
        }
        static bool PassengerClick(UnitMapIcon __instance,MapIcon.ClickSource __0){
            // A pointer may already have gone down before the boarding event.
            if(Flight.Passenger(__instance.unit)!=null)return false;
            if(__0!=MapIcon.ClickSource.Mouse||!Flight.action)return true;
            var page=Flight.action.page;
            return page==null||!page.RouteVehicleClick(__instance);
        }
    }
    internal sealed partial class ConsolePage {
        // The native icon sometimes owns the raycast. While INF is open
        // consume its mouse click even when the proposed order is invalid.
        // Controller selection and the closed tactical map stay native.
        internal bool RouteVehicleClick(UnitMapIcon icon){
            if(!Visible||map!=DynamicMap.i)return false;
            if(QuickWheel.Busy||DragActive||Input.GetKey(KeyCode.LeftAlt)||Input.GetKey(KeyCode.RightAlt)||
               !icon||!icon.unit||!icon.iconImage||!map.TryGetIcon(icon.unit,out var bound)||bound!=icon)return true;
            var unit=icon.unit;
            bool add=Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);
            Vector2 at=icon.iconImage.transform.position;
            if(unit.NetworkHQ==side){
                if((unit is GroundVehicle||unit is Aircraft)&&!Shown(icon))at=surface.TransformPoint(Project(unit.GlobalPosition()));
                if(!RectTransformUtility.RectangleContainsScreenPoint(surface,at))return true;
                if(!airPage&&pending==Directive.None){
                    if(unit is Container box&&Flight.action.FindPatient(box,out var person)&&
                       person.team!=null&&person.team.faction==side&&visible.Contains(person.team)){
                        Pick(person.team,add);return true;
                    }
                    if(unit is Aircraft h&&h.isActiveAndEnabled&&AirCargo.FriendlyPilot(h,side)){
                        airPage=true;pilotOnly=false;shownFlight=null;shownEscort=null;PickPilot(h);return true;
                    }
                    if(unit is GroundVehicle car&&Flight.action.AvailableCar(car,side)){
                        if(!add)ClearSelection();
                        if(!add||!vehicles.Remove(car))vehicles.Add(car);
                        Cancel();return true;
                    }
                    return true;
                }
            }else if(!Shown(icon))return true;
            Click(at,add);
            return true;
        }
    }
    internal sealed partial class Flight {
        internal static Person Passenger(Unit u){
            if(u is Container box && action && action.outboard.TryGetValue(box,out var p)
               &&p.roadWeight>0&&p.van!=null)return p;
            return null;
        }
    }
    internal sealed partial class Person {
        UnitMapIcon passengerIcon;
        bool allowPick;
        float previousAlpha;
        internal void MaskPassenger(UnitMapIcon icon){
            if(!icon||!icon.iconImage||icon.unit!=body)return;
            var img=icon.iconImage;
            if(!ReferenceEquals(icon,passengerIcon)){
                passengerIcon=icon;
                previousAlpha=img.canvasRenderer.GetAlpha();
                allowPick=img.raycastTarget;
            }
            if(img.raycastTarget){allowPick=true;img.raycastTarget=false;}
            img.canvasRenderer.SetAlpha(0f);
        }
        internal void SeatMap(bool aboard){
            if(aboard){
                if(body&&DynamicMap.i&&DynamicMap.i.TryGetIcon(body,out var icon))MaskPassenger(icon);
                return;
            }
            var previous=passengerIcon;
            passengerIcon=null;
            if(!previous||previous.unit!=body||!previous.iconImage)return;
            var img=previous.iconImage;
            if(allowPick&&(!DynamicMap.i||!DynamicMap.i.selectedIcons.Contains(previous)))img.raycastTarget=true;
            if(img.canvasRenderer.GetAlpha()==0f)img.canvasRenderer.SetAlpha(previousAlpha);
        }
    }
}
