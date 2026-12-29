using System.Collections.Generic;
using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal static partial class FieldBarricade {
        const int Limit=24;
        const float Span=1.65f;
        static int revision;
        static uint next;
        sealed class Screen {
            internal int owner;
            internal Person person;
            internal FactionHQ side;
            internal uint serial;
            internal float start;
            internal GlobalPosition spot;
            internal Q facing;
            internal bool placed,done;
            internal Transform root;
            internal BoxCollider wall;
            internal void Drop(){
                if(!root)return;
                root.gameObject.SetActive(false);
                Object.Destroy(root.gameObject);
            }
            internal void Show(float progress){
                if(!placed){
                    placed=true;
                    root=FieldBarricadeArt.Create(null,false);
                    if(!root)root=new GameObject("Cover").transform;
                    root.SetPositionAndRotation(spot.ToLocalPosition(),facing);
                    wall=root.gameObject.AddComponent<BoxCollider>();
                    wall.enabled=false;
                    wall.center=new V(0,.64f,0);wall.size=new V(1.55f,1.28f,.103f);
                }
                if(done)return;
                FieldBarricadeArt.Pose(root,InverseLerp(.45f,1,progress));
                if(progress>=1){
                    done=true;wall.enabled=true;
                    person?.Foley(Noise.Lock,.32f,18);
                }
            }
        }
        static readonly List<Screen> screens=new List<Screen>(4);
        internal static int Count=>screens.Count;
        // The panel is a runtime prop. Check only the raised panel colliders
        // so that bodies, loose props and triggers cannot count as hard cover.
        internal static bool Blocks(V origin,V delta,bool wallOnly=false){
            if(screens.Count==0)return false;
            float length=delta.magnitude;
            if(length<.001f)return false;
            var ray=new Ray(origin,delta/length);
            float reach=length+1.1f;
            for(int i=0;i<screens.Count;i++){
                var screen=screens[i];
                if(!screen.done||(screen.spot.ToLocalPosition()-origin).sqrMagnitude>reach*reach)continue;
                var plate=screen.wall;
                if(plate&&plate.enabled&&plate.Raycast(ray,out var hit,length)&&
                    (!wallOnly||Abs(hit.normal.y)<.52f))return true;
            }
            return false;
        }
        // Only the optional final-leg shortcut needs this test. The native
        // driver keeps control when a raised panel overlaps the lane.
        internal static bool AcrossLane(V start,V end){
            if(screens.Count==0)return false;
            V d=end-start;float sq=d.sqrMagnitude;
            if(sq<.001f)return false;
            foreach(var s in screens){
                if(!s.done||!s.wall||!s.wall.enabled)continue;
                V p=s.spot.ToLocalPosition()-start;
                if((p-d*Clamp01(V.Dot(p,d)/sq)).sqrMagnitude<2.8f*2.8f)return true;
            }
            return false;
        }
        // AirCover looks for a vertical face at chest height. The panel
        // lives on Default for native rounds. Only consider our solid plates,
        // never every loose prop or soldier on that layer.
        internal static bool Face(V start,V forward,float reach,ref RaycastHit nearest){
            if(screens.Count==0)return false;
            var ray=new Ray(start,forward);
            bool found=false;
            for(int i=0;i<screens.Count;i++){
                var s=screens[i];
                if(!s.done||(s.spot.ToLocalPosition()-start).sqrMagnitude>(reach+1.6f)*(reach+1.6f))continue;
                var plate=s.wall;
                if(!plate||!plate.enabled||!plate.Raycast(ray,out var hit,reach))continue;
                reach=hit.distance;nearest=hit;found=true;
            }
            return found;
        }
        // Project the two ends onto the shooter's lateral axis. This handles
        // off-centre approaches without taking extra steps to probe the edge.
        internal static bool Profile(RaycastHit hit,V from,V right,out float center,out float half){
            center=half=0;
            if(screens.Count==0)return false;
            var face=hit.collider;
            foreach(var s in screens){
                if(!s.done||s.wall!=face||!s.wall)continue;
                center=V.Dot(s.spot.ToLocalPosition()-from,right);
                half=.5f*(s.wall.size.x*Abs(V.Dot(right,s.root.right))+s.wall.size.z*Abs(V.Dot(right,s.root.forward)));
                return true;
            }
            return false;
        }
        internal static Transform Panel(int i)=>screens[i].root;
        static Screen Find(Person p){
            if(p==null)return null;
            for(int i=0;i<screens.Count;i++)if(screens[i].owner==p.id)return screens[i];
            return null;
        }
        internal static bool Owns(Person p)=>Find(p)!=null;
        internal static float Active(Person p){
            var s=Find(p);
            return s==null||s.done?-1:Clamp01((Time.time-s.start)/Span);
        }
        // Only while the support kit is in hand. Preview probes are throttled
        // and never trusted by the simulation. The host recomputes on press.
        static bool Fit(Person p,Q yaw,out V spot){
            spot=default;
            if(p==null||p.role!=Job.Automatic||p.state!=State.Field||p.health<=0||
               !p.body||p.body.disabled||p.on||p.ride||p.van!=null||p.vaulting||
               p.stationKeeping||p.DirectLow>.15f||p.pace>.65f||
               FieldMedical.Wounded(p)||FieldMedical.Busy(p))return false;
            var f=yaw*V.forward;
            var start=p.point;
            V aim=start+f*1.46f;
            if(!Transport.Support(aim+V.up*.46f,.91f,out spot,out var normal)||
                normal.y<.97f||spot.y<Datum.LocalSeaY+.05f||Abs(spot.y-start.y)>.23f)return false;
            // Sample the ends and both rear feet. Reject ledges and narrow tops.
            for(int j=0;j<4;j++){
                V corner=spot+yaw*new V((j%2==0?-1:1)*(j<2?.74f:.24f),.31f,j<2?0:-.42f);
                if(!Transport.Support(corner,.62f,out var support,out var slope)||
                   Abs(support.y-spot.y)>.068f||slope.y<.92f)return false;
            }
            if(FieldMotor.Clearance(p,start+V.up*.47f,start+V.up*1.055f,.17f,f,1.39f)<1.389f)return false;
            if(Physics.CheckBox(spot+V.up*.72f,new V(.815f,.606f,.66f),
                yaw,Person.ray,QueryTriggerInteraction.Ignore))return false;
            for(int j=0;j<screens.Count;j++)
                if((screens[j].spot.ToLocalPosition()-spot).sqrMagnitude<2.72f)return false;
            return true;
        }
        internal static bool Preview(Person p)=>p!=null&&screens.Count<Limit&&Find(p)==null&&
            Fit(p,Q.Euler(0,Q.LookRotation(p.direction).eulerAngles.y,0),out _);
        internal static void Use(Person p,FieldMotor m,float yaw,bool pack){
            if(!AirNetwork.Authority||!p.directControlled||p.role!=Job.Automatic||p.stores.changing)return;
            var s=Find(p);
            if(pack){
                if(s!=null&&s.done&&(s.spot.ToLocalPosition()-p.point).sqrMagnitude<2.55f*2.55f){
                    V offset=s.spot.ToLocalPosition()+V.up*.77f-p.DirectEye;
                    FieldMotor.Ray(p,p.DirectEye,offset.normalized,offset.magnitude+.13f,out var hit);
                    if(hit.collider==s.wall){Remove(screens.IndexOf(s));p.Foley(Noise.Fold,.27f,10);return;}
                }
                m.Tell(FieldControl.Msg.NearPanel);return;
            }
            if(s!=null||screens.Count>=Limit){m.Tell(FieldControl.Msg.PanelUsed);return;}
            var q=Q.Euler(0,yaw,0);
            if(!Fit(p,q,out V at)){m.Tell(FieldControl.Msg.Floor);return;}
            if(++next==0)next++;
            screens.Add(new Screen{owner=p.id,person=p,side=p.team.faction,serial=next,
                start=Time.time,spot=at.ToGlobalPosition(),facing=q});
            p.Foley(Noise.Tug,.25f,10);revision++;
        }
        internal static void Tick(float now){
            for(int i=screens.Count-1;i>=0;i--){
                var s=screens[i];
                var p=s.person;
                float age=now-s.start;
                if(AirNetwork.Authority){
                    if(age>=240||p==null||p.health<=0||p.team==null||p.team.faction!=s.side||
                       (!s.placed&&(!p.directControlled||p.state!=State.Field||FieldMedical.Wounded(p)))){
                        Remove(i);continue;
                    }
                }
                if(!s.placed&&age>=.45f*Span){
                    if(AirNetwork.Authority){
                        // Re-check occupancy when the pack touches ground.
                        V origin=s.spot.ToLocalPosition();
                        if(Physics.CheckBox(origin+V.up*.72f,
                            new V(.815f,.606f,.66f),s.facing,Person.ray,QueryTriggerInteraction.Ignore)){
                            Remove(i);continue;
                        }
                        revision++;p.Foley(Noise.Tripod,.30f,14);
                    }
                    s.Show(Clamp01(age/Span));
                }
                if(!s.placed)continue;
                if(!s.done)s.Show(Clamp01(age/Span));
                // Local coordinates shift occasionally on long flights.
                var point=s.spot.ToLocalPosition();
                if(s.root&&(s.root.position-point).sqrMagnitude>.001f)s.root.position=point;
            }
        }
        static void Apply(int i,int owner,uint serial,float age,GlobalPosition spot,Q facing){
            var s=i<screens.Count?screens[i]:null;
            if(s==null||s.serial!=serial){
                s?.Drop();
                s=new Screen{serial=serial,spot=spot,facing=facing,start=Time.time-age};
                if(i==screens.Count)screens.Add(s);else screens[i]=s;
            }
            s.owner=owner;s.start=Min(s.start,Time.time-age);
            if(age>=Span*.45f)s.Show(Clamp01(age/Span));
        }
        static void Trim(int count){
            for(int i=screens.Count-1;i>=count;i--){
                screens[i].Drop();screens.RemoveAt(i);
            }
        }
        static void Remove(int i){
            screens[i].Drop();screens.RemoveAt(i);revision++;
        }
        internal static void Reset(){
            Trim(0);revision++;
            FieldBarricadeArt.Release();
        }
    }
}
