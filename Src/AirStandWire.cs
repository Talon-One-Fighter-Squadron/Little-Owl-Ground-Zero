using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
namespace AH16N.Airborne {
    internal static partial class AirNetwork {
        // Follow the actual host pivot and its three foot contacts, including
        // the moving cart. No second crew AI, placement search or raycasts.
        internal struct SupportPose {
            internal bool set,cart,backpack;
            internal V place,left,right,pad0,pad1,pad2;
            internal Q turn;
            internal float height,open,roll,lift,spinL,spinR;
            internal static void Send(Packet p,Crew pair){
                var gun=pair.stand;
                var at=gun.head.position;
                p.B(gun.wheels?1:0);
                p.At(at.ToGlobalPosition().AsVector3());p.Turn(gun.head.rotation);
                p.Unit(pair.height);p.Unit(pair.opened);p.Unit(pair.rolling);p.Unit(pair.slide);
                for(int j=0;j<3;j++)p.Small(gun.pad[j],235);
                if(!gun.wheels)return;
                p.Short(pair.barL-at);p.Short(pair.barR-at);
                p.Unit(Repeat(gun.travel[0],360)/360);p.Unit(Repeat(gun.travel[1],360)/360);
            }
            internal void Get(ref Input p){
                set=true;cart=p.B()!=0;
                place=p.At();turn=p.Turn();
                height=p.Unit();open=p.Unit();roll=p.Unit();lift=p.Unit();
                pad0=p.Small(235);pad1=p.Small(235);pad2=p.Small(235);
                if(!cart)return;
                left=p.Short();right=p.Short();spinL=p.Unit()*360;spinR=p.Unit()*360;
            }
        }
        internal sealed partial class Mirror {
            internal GunStand post;
            internal bool stowed;
            internal void ReleaseStand(){
                if(post!=null&&post.head)Object.Destroy(post.head.gameObject);
                post=null;
            }
            internal void ShowStand(float t){
                ref var a=ref before.support;
                ref var b=ref latest.support;
                if(b.backpack!=stowed){
                    var kit=member.rig.kit;
                    if(kit!=null&&kit.stand)AirObjects.Set(kit.stand,!b.backpack);
                    stowed=b.backpack;
                }
                if(!b.set){
                    if(post!=null&&post.head)AirObjects.Set(post.head,false);
                    return;
                }
                if(post==null||!post.head||post.wheels!=b.cart){
                    ReleaseStand();
                    post=new GunStand(b.cart,Flight.action.transform);
                }
                if(!a.set||a.cart!=b.cart)t=1;
                post.GunView(member);
                AirObjects.Set(post.head,true);
                post.pad[0]=b.pad0;post.pad[1]=b.pad1;post.pad[2]=b.pad2;
                var at=new GlobalPosition(V.LerpUnclamped(a.place,b.place,t)).ToLocalPosition();
                var q=t>=1?b.turn:Q.Lerp(a.turn,b.turn,t);
                if(b.cart){
                    post.travel[0]=LerpAngle(a.spinL,b.spinL,t);
                    post.travel[1]=LerpAngle(a.spinR,b.spinR,t);
                }
                post.Pose(at,q,Lerp(a.height,b.height,t),Lerp(a.open,b.open,t),Lerp(a.roll,b.roll,t),
                    at+V.LerpUnclamped(a.left,b.left,t),at+V.LerpUnclamped(a.right,b.right,t),Lerp(a.lift,b.lift,t));
            }
        }
    }
}
