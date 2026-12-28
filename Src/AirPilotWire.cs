using System.Collections.Generic;
using NuclearOption.Networking;
using UnityEngine;

namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        internal static bool AskBoard(Aircraft a,HashSet<Team> teams,out string note){
            note="Choose a friendly team";
            if(!CanSend||!a||teams!=null&&(teams.Count<1||teams.Count>MaxOrder))return false;
            var p=Request(Command.Pilot);p.Id(a);WriteList(p,teams,null);
            Submit(p);note="Pickup requested";return true;
        }
        static partial void PilotNotice(string message,bool ok){
            AircraftActionsReport.i?.ReportText(message,2.35f);
        }
        static partial void PilotOrder(Peer g,Player player,Command kind,ref Input p,ref bool ok,ref string note){
            if(kind!=Command.Pilot&&kind!=Command.Fire&&kind!=Command.Select&&kind!=Command.Hoist){
                HeloOrder(g,kind,ref p,ref ok,ref note);return;
            }
            uint uid=p.U();
            var a=player.Aircraft;
            if(!p.ok||!a||a.disabled||!a.rb||a.NetId!=uid||a.Player!=player||a.NetworkHQ!=g.side||!a.IsServer)return;
            if(kind==Command.Hoist){
                int index=p.B();
                if(p.Done&&LittleOwl.IsBird(a)&&a.TryGetComponent<RescueWinch>(out var winch))
                    ok=winch.FromPilot(index,out note);
                return;
            }
            if(kind==Command.Pilot){
                if(!ReadList(g,ref p)||g.orderCars.Count>0)return;
                var cabin=Cabin.Find(a);
                if(cabin!=Cabin.Ibis&&cabin!=Cabin.Tarantula&&!LittleOwl.IsBird(a))return;
                ok=AirCargo.BoardPilot(a,g.chosen.Count==0?null:g.chosen,out note);
                return;
            }
            FireOrder(g,a,kind,ref p,ref ok,ref note);
        }
        static partial void FireOrder(Peer g,Aircraft a,Command kind,ref Input p,ref bool ok,ref string note);
        static partial void HeloOrder(Peer g,Command kind,ref Input p,ref bool ok,ref string note);
    }
}
