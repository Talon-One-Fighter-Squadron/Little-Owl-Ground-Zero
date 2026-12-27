using NuclearOption.Networking;
using UnityEngine;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    // Passengers in a closed hold cannot spend ammunition. Arm this check
    // only on recovery of a rider who has actually used some of their kit.
    // No per-soldier Update, proximity search or new list in flight.
    internal struct SeatSupply {
        internal bool needed;
        Rearmer source;
        float poll,ready;

        internal void Changed(Person rider){
            source=null;ready=poll=0;
            if(rider!=null&&Missing(rider))needed=true;
        }
        static bool Missing(Person r)=>r.stores.shots>r.stores.issued||
            (r.launcher!=TubeRole.None&&r.remainingTubes<Passenger.FullLoad);

        // Each service transaction is priced against the remaining stock and
        // allocation. Preserve original magazine indices and lifetime shots.
        internal static void TopUp(Person r,float stock,float budget,ref float mass,ref float cost,ref int count){
            var s=r.stores;
            if(s.shots<=s.issued||s.changing||!Flight.action||Flight.action.arsenal==null)return;
            var info=r.Armament.data;
            float kg=info.massPerRound,price=info.costPerRound;
            if(!(kg>0&&price>=0))return;
            int n=Min(s.shots-s.issued,FloorToInt(Max(0,stock-mass)/kg));
            if(price>0&&price*n>budget-cost)n=Min(n,FloorToInt(Max(0,budget-cost)/price));
            if(n<=0)return;
            for(int i=-1;i<s.remaining.Length&&n>0;i++){
                int k=i<0?s.mounted:i;
                if(k<0||k>=s.remaining.Length||(i>=0&&k==s.mounted))continue;
                int take=Min(n,s.capacity-s.remaining[k]);
                if(take<=0)continue;
                while(take>0&&(mass+take*kg>stock||cost+take*price>budget))take--;
                s.remaining[k]+=take;s.issued+=take;count+=take;n-=take;
                mass+=kg*take;cost+=price*take;
            }
        }
        struct Ticket {
            internal float stock,budget,mass,cost;
            internal int count;
            internal bool more;
            internal void Visit(Person p,int pass){
                if(p==null||p.health<=0||!Missing(p))return;
                if(pass==Passenger.FullLoad){
                    TopUp(p,stock,budget,ref mass,ref cost,ref count);
                    more|=Missing(p);return;
                }
                if(p.launcher==TubeRole.None||p.remainingTubes!=pass)return;
                var round=p.launcher==TubeRole.Stinger?AirWatch.Round():Sentry.AntiTankRound();
                if(!round||!(round.mass>0&&round.value>=0)||mass+round.mass>stock||cost+round.value>budget)return;
                mass+=round.mass;cost+=round.value;p.remainingTubes++;count++;
            }
        }
        internal void Tick(float now,Unit carrier,Deck deck,Truck truck,bool stopped){
            if(!stopped||!carrier||carrier.disabled||!carrier.IsServer||GameManager.gameState!=GameState.SinglePlayer){
                source=null;return;
            }
            if(now<poll)return;
            poll=now+.32f;
            var hq=carrier.NetworkHQ;
            if(!hq||!hq.RearmMissionController){source=null;return;}
            var stations=hq.RearmMissionController.Rearmers;
            if(stations==null||stations.Count==0){source=null;return;}
            var here=carrier.GlobalPosition();
            if(!source||!stations.Contains(source)||!Transport.InServiceRange(source,hq,here,out _)){
                source=null;
                float best=float.MaxValue;
                foreach(var station in stations){
                    if(!Transport.InServiceRange(station,hq,here,out float d)||station.attachedUnit==carrier||d>=best)continue;
                    source=station;best=d;
                }
                if(source)ready=now+Transport.RearmSeconds;
                else poll=now+.65f;
                return;
            }
            if(now<ready)return;
            var provider=source;source=null;
            var player=PlayerHelper.GetPlayer(carrier);
            var bill=new Ticket{stock=provider.Capacity,budget=player?Max(0,player.Allocation):float.MaxValue};
            // Read the live seats, never a cached list of passengers. Empty
            // launchers get a round before anyone takes a second one.
            for(int pass=0;pass<=Passenger.FullLoad;pass++){
                if(deck){
                    foreach(var r in deck.seats)if(r!=null&&r.on==deck&&r.state==State.Seated)bill.Visit(r,pass);
                }else{
                    foreach(var team in truck.row)if(team!=null&&!team.dismount)
                        foreach(var r in team.members)if(r!=null&&r.van==truck&&r.state==State.Road&&r.roadWeight>0)bill.Visit(r,pass);
                }
            }
            needed=bill.more;
            if(bill.count==0)return;
            provider.attachedUnit.RpcUpdateRearmerCapacity(Max(0,bill.stock-bill.mass));
            if(player&&bill.cost>0)player.AddAllocation(-bill.cost);
            LittleOwl.Log.LogDebug($"Passenger resupply {carrier.definition.jsonKey}: {bill.count} rounds, stock {bill.mass}, cost {bill.cost}");
        }
    }
}
