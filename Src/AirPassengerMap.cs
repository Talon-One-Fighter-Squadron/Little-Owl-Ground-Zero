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
        // When a native icon wins the mouse raycast, Unity dispatches to that
        // icon instead of our map surface. Keep an active vehicle order out of
        // the pilot's weapon target list. Controller and normal map stay native.
        internal bool RouteVehicleClick(UnitMapIcon icon){
            if(vehicles.Count==0||airPage||!Visible||map!=DynamicMap.i||!icon.unit||
               !map.TryGetIcon(icon.unit,out var bound)||bound!=icon)return false;
            Vector2 at=Input.mousePosition;
            if(!RectTransformUtility.RectangleContainsScreenPoint(surface,at))return false;
            if(!DragActive&&!Input.GetKey(KeyCode.LeftAlt)&&!Input.GetKey(KeyCode.RightAlt))
                Click(at,Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift));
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
