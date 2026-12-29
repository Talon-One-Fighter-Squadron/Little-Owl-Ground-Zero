using UnityEngine;
using NuclearOption.Networking;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        // Each firing report is cosmetic and expendable. A full packet can
        // drop effects without holding back an order or delaying the roster.
        internal sealed partial class Peer {
            internal readonly Packet reports=new Packet();
            partial void ResetEffects(){reports.used=0;ResetGear();}
            partial void ResetGear();
        }
        internal static void Gunshot(Person shooter,V muzzle,V velocity,bool trace){
            for(int i=0;i<peers.Count;i++){
                var g=peers[i];
                if(!g.ready||!g.known.TryGetValue(shooter.id,out var record)||!record.linked||
                    !View(g.side,shooter))continue;
                var m=g.reports;
                if(m.used==0){m.Begin(g.epoch);m.B(1);}
                if(m.Space<27)continue;
                m.U((uint)shooter.id);m.U(record.info.body);
                m.B((trace?128:0)|(shooter.stores.shots&127));
                m.At(muzzle.ToGlobalPosition().AsVector3());m.Short(velocity,24);
            }
        }
        static partial void EmitEffects(Peer g,Player player,float now){
            var m=g.reports;
            if(m.used>5){
                m.Post(g.connection,Kind.Effect,false);
                g.credit-=m.used;m.used=0;
            }
            EmitGear(g,now);
        }
        static partial void EmitGear(Peer g,float now);
        static partial void ListenEffect(Kind k,ref Input p){
            if(k!=Kind.Effect)return;
            int code=p.B();
            if(code!=1){ListenGear(code,ref p);return;}
            if(!Client||!Flight.action)return;
            var bank=Flight.action.arsenal;
            if(bank==null||!bank.available)return;
            while(p.Left>=27){
                int id=(int)p.U();uint body=p.U();int count=p.B();
                V at=new GlobalPosition(p.At()).ToLocalPosition(),speed=p.Short(24);
                if(!p.ok||!copies.TryGetValue(id,out var actor)||!actor.active||actor.info.body!=body)continue;
                var s=actor.member;
                if(s==null||s.state!=State.Field||!s.rig.Exists||!s.body||s.body.disabled||s.body.IsServer||s.body.NetId!=body)continue;
                var a=bank.Get(s.role);
                if(a==null||speed.sqrMagnitude<1||!a.template||!a.template.ForceServerAuthority)continue;
                if((s.point-at).sqrMagnitude>20*20)continue;
                s.stores.shots=count&127;
                float time=Time.time;
                s.lastBurst=at;s.reportAt=time;
                s.Report(a,time,at);bank.light.Start(s,a);
                bank.fired++;
                // The same native shot renderer as the host. ForceServerAuthority
                // + a non-server owner selects the game's visual-only path.
                bool trace=(count&128)!=0;
                bool personal=ReferenceEquals(s,FieldControl.local);
                if(!trace&&!personal)continue;
                var cam=CameraStateManager.i;
                if(cam&&(cam.transform.position-at).sqrMagnitude>3600*3600)continue;
                if(!s.simulation)s.simulation=BulletSim.Create(s.body,a.template,null);
                if(!s.simulation)continue;
                bank.emitter.SetPositionAndRotation(at,Q.LookRotation(speed));
                s.simulation.AddBullet(bank.emitter,speed,0,a.timeOut,trace,a.light?.055f:a.lob?.098f:a.fuse?.127f:.082f,a.color,0,null);
                if(personal)FieldControl.SeeRound(s.simulation,at);
            }
        }
        static partial void ListenGear(int code,ref Input p);
    }
}
