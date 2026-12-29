using NuclearOption.MissionEditorScripts;
using NuclearOption.UI;
using UnityEngine;

namespace AH16N.Airborne {
    internal static class QuickMap {
        static readonly Directive[] actions={Directive.Move,Directive.Attack,Directive.Hold,
            Directive.Defend,Directive.Embark,Directive.Fire};
        static readonly string[] titles={"MOVE","ATTACK","HOLD","DEFEND","RIDE","FIRE"};
        static ConsolePage Page=>Flight.action?Flight.action.page:null;
        internal static bool Available=>Page?.QuickReady==true;
        internal static bool Site(Vector2 saved)=>Page?.QuickSite(saved)==true;
        internal static bool Unload=>Page?.QuickUnload==true;
        internal static string Title(int index)=>(uint)index>=titles.Length?"":index==4&&Unload?"UNLOAD":titles[index];
        internal static bool Slice(int index)=>(uint)index<actions.Length&&Page.QuickEnabled(actions[index]);
        internal static bool Enabled(int index)=>Available&&Slice(index);
        internal static void Choose(int index,Vector2 savedMouse){
            if((uint)index<actions.Length)Page?.QuickChoose(actions[index],savedMouse);
        }
    }

    internal sealed partial class ConsolePage {
        // Keep the wheel available while it owns the pointer. Confirmations,
        // crew selection, FPS selection and HELI each own a separate interaction.
        internal bool QuickReady {
            get {
                if(!Visible||airPage||!Any||DragActive||matches.Count!=0||
                   fieldMenu&&fieldMenu.gameObject.activeSelf||crewPanel&&crewPanel.gameObject.activeSelf||
                   !AirCargo.Ready||!GameManager.flightControlsEnabled||GameplayUI.GameIsPaused||
                   InputFieldChecker.InsideInputField||LeaderboardMenu.IsOpen()||
                   (CursorManager.GetFlags()&(CursorFlags.Chat|CursorFlags.Loading|CursorFlags.GameMenu|
                       CursorFlags.Dialogue|CursorFlags.SelectionMenu|CursorFlags.CameraControlUI))!=0||
                   !(AirNetwork.Client?AirNetwork.CanSend:AirNetwork.Authority)||
                   !GameManager.GetLocalHQ(out var owner)||owner!=side)return false;
                foreach(var g in chosen)if(g.faction==side&&Alive(g))return true;
                return vehicles.Count!=0&&!LostVehicle();
            }
        }
        internal bool QuickSite(Vector2 p)=>!RectTransformUtility.RectangleContainsScreenPoint(root,p)&&
            RectTransformUtility.RectangleContainsScreenPoint(surface,p);
        internal bool QuickUnload=>Riding();
        internal bool QuickEnabled(Directive task){
            var button=orders[(int)task];
            return button&&button.isActiveAndEnabled&&button.interactable;
        }
        internal void QuickChoose(Directive task,Vector2 pixel){
            if(!QuickReady)return;
            // A mount, dismount or death may have changed the roster since opening.
            Refresh();
            if(!QuickReady||!QuickEnabled(task))return;
            gestures.Stop();
            if(pending==task)Cancel();
            Arm(task);
            // HOLD and UNLOAD have already dispatched. Over the roster or
            // outside the map leave the order armed for the next map click.
            if(pending!=task||RectTransformUtility.RectangleContainsScreenPoint(root,pixel)||
               !RectTransformUtility.RectangleContainsScreenPoint(surface,pixel))return;
            if(task==Directive.Attack)PlaceFields();
            Click(pixel,false);
        }
    }
}
