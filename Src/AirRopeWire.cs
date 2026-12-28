using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;
using V=UnityEngine.Vector3;
namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        // Only a paying-out or retracting line has traffic. Samples are in the
        // same moving reference frame as the rider so Steam latency does not
        // detach the top from the door. The host owns every physical contact.
        static partial void EmitGear(Peer g,float now){
            for(int j=0;j<liveDecks.Count;j++){
                var d=liveDecks[j];
                if(!d||d.disposed)continue;
                var tail=d.lowering;
                var lines=d.owl?d.owl.ropes:null;
                if(tail==null&&lines==null)continue;
                var a=d.plane;
                if(!a||!a.networked||!a.IsServer||a.NetId==0||a.NetworkHQ!=g.side)continue;
                if(tail!=null)PutLine(g,a,0,tail.Hinge,tail.cord);
                if(lines!=null)for(int k=0;k<lines.Length&&k<2;k++)if(lines[k]!=null)PutLine(g,a,k+1,1,lines[k]);
            }
            OtherEffects(g,now);
        }
        static partial void OtherEffects(Peer g,float now);
        static void PutLine(Peer g,Aircraft a,int index,float hinge,FastLine line){
            var m=g.reports.Begin(g.epoch);
            m.B(2);m.Id(a);m.B(index);m.U((uint)g.tick);m.Unit(hinge);
            if(line!=null&&line.Paid>.06f){
                var t=a.transform;
                var start=t.position;var inverse=Quaternion.Inverse(t.rotation);
                for(int j=0;j<=FastLine.DisplaySteps;j++)
                    m.Short(inverse*(line.Sample(line.Paid*j/FastLine.DisplaySteps)-start),750);
            }
            m.Post(g.connection,Kind.Effect,false);g.credit-=m.used;m.used=0;
        }
        sealed class MirrorLine {
            internal Aircraft plane;
            internal byte index;
            internal uint stamp;
            internal float last,interval,angle,target;
            internal FastLine visual;
            internal TailLine arm;
            internal V[] previous=new V[FastLine.DisplaySteps+1],current=new V[FastLine.DisplaySteps+1];
            internal bool active;
            internal void Capture(uint seq,float amount,ref Input p){
                if(stamp!=0&&unchecked((int)(seq-stamp))<=0)return;
                float now=Time.unscaledTime;
                interval=Clamp(now-last,.025f,.14f);
                angle=stamp==0?amount:target;target=amount;
                stamp=seq;last=now;
                if(p.Done){active=false;visual?.Dispose();visual=null;return;}
                var swap=current;current=previous;previous=swap;
                for(int i=0;i<current.Length;i++){
                    current[i]=p.Short(750);
                    if(!active)previous[i]=current[i];
                }
                active=true;
            }
            internal bool Draw(float now){
                if(!plane||plane.disabled||now-last>.38f)return false;
                var progress=Clamp01((now-last)/interval);
                if(index==0){
                    var d=AirCargo.LiftDeck(plane);
                    if(!d||d.disposed)return false;
                    if(arm==null)arm=new TailLine(d);
                    arm.DisplayOnly(d,Lerp(angle,target,progress));
                }
                if(active&&AirObjects.finish){
                    if(visual==null)visual=new FastLine(plane.transform,FastLine.MaxLength,index==1?-1:1,AirObjects.finish,true);
                    visual.DisplayCopy(previous,current,progress);
                }
                return true;
            }
            internal void Close(){visual?.Dispose();arm?.Dispose();}
        }
        static readonly List<MirrorLine> linesInView=new List<MirrorLine>(4);
        static partial void ListenGear(int code,ref Input p){
            if(code!=2){OtherGear(code,ref p);return;}
            var a=Entity<Aircraft>(p.U());int index=p.B();uint seq=p.U();float amount=p.Unit();
            if(!p.ok||!a||index>2||!Flight.action||(!p.Done&&p.Left!=6*(FastLine.DisplaySteps+1)))return;
            for(int j=0;j<linesInView.Count;j++){
                var line=linesInView[j];
                if(line.plane!=a||line.index!=index)continue;
                line.Capture(seq,amount,ref p);return;
            }
            var added=new MirrorLine{plane=a,index=(byte)index};
            added.Capture(seq,amount,ref p);linesInView.Add(added);
        }
        static partial void OtherGear(int code,ref Input p);
        static partial void DisplayExtras(float now){
            for(int j=linesInView.Count-1;j>=0;j--){
                var line=linesInView[j];
                if(line.Draw(now))continue;
                line.Close();linesInView.RemoveAt(j);
            }
            OtherVisuals(now);
        }
        static partial void OtherVisuals(float now);
        static partial void ClearVisuals(){
            foreach(var line in linesInView)line.Close();
            linesInView.Clear();
            ClearOtherVisuals();
        }
        static partial void ClearOtherVisuals();
    }
}
