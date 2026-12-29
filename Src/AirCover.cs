using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;
using static AH16N.Airborne.Person;

namespace AH16N.Airborne {
    internal sealed partial class Flight {
        float coverCredit;
        internal void CoverTick(float dt){coverCredit=Min(6,coverCredit+dt*88);fitCredit=Min(5,fitCredit+dt*71);}
        internal bool CanSeek(){
            if(coverCredit<1)return false;
            coverCredit--;return true;
        }
    }
    internal sealed partial class Person {
        internal enum Shelter:byte { Open, Enter, Wait, Lean, Look, Hide }
        internal Shelter shelter;
        internal int peeks,withdrawals,covers,lowPeeks,peekShots;
        internal float peekSide,lean;
        float peekNext,peekLimit,coverAgain,checkCover;
        bool overTop;
        Candidate danger;
        Contact observed;
        GlobalPosition haven,edge;
        internal bool Sheltered=>shelter!=Shelter.Open;
        internal bool Hidden=>shelter==Shelter.Wait||shelter==Shelter.Hide;
        static bool Lip(V a,V heading,float dist,out RaycastHit h){
            bool face=Physics.Raycast(a,heading,out h,dist,PhysicsLayers.StaticsMask,QueryTriggerInteraction.Ignore);
            if(FieldBarricade.Count>0&&FieldBarricade.Face(a,heading,face?h.distance:dist,ref h))face=true;
            return face&&Abs(h.normal.y)<.415f;
        }
        bool ProtectedAt(V at,V threat,out RaycastHit h){
            V chest=at+V.up*1.028f;
            return Lip(chest,(threat-chest).normalized,2.2f,out h);
        }
        bool GunLane(V at,V forward,Contact contact){
            V stock=at+V.up*1.327f;
            if(Protected(stock,forward,4.3f))return false;
            return Window(stock,stock+forward*.694f,contact,false);
        }
        // Search faces from the shooter's side. A wall is useful only if
        // there is room to crouch and a reachable, clear firing position.
        bool QuietMarch(float now)=>team.order==Instruction.Advance&&team.moving&&
            team.alarm<=now&&fear<.074f&&now-blink>1.02f;
        internal bool FindCover(Contact c,float now){
            // An armed vehicle in view warrants attention. On the move,
            // reserve wall cover for an actual attack or nearby impacts.
            // A mission guard holds its scripted point. GuardPosition owns the
            // movement goal and skips ShelterPlan, so it cannot enter a peek cycle.
            if(team.guardPost||QuietMarch(now))return false;
            if(Sheltered||now<coverAgain||Shifting(now)||state!=State.Field||advancing&&!team.StepIntoCover(this,now)||time<1.12f||
                RaisingOrder||collect!=null||stationKeeping||Armament.belt||c==null||c.source==null||
                c.source.flying||now-c.updated>.91f||team.order==Instruction.Ride||team.order==Instruction.Recall)return false;
            V here=point,target=c.last.ToLocalPosition();
            V f=Flat(target-here).normalized;
            if(f.sqrMagnitude<.99f||!Flight.action.CanSeek())return false;
            bool urgent=advancing&&team.alarm>now&&(fear>.074f||team.incoming==c.source);
            coverAgain=now+(urgent?.68f:1.93f)+.55f*Abs(Sin(seed+now));
            V right=new V(f.z,0,-f.x);
            V onward=advancing?Flat(meeting-boots).normalized:V.zero;
            for(int i=0;i<(advancing&&!urgent?3:5);i++){
                float sign=((i+id+withdrawals)&1)==0?1:-1;
                V test=here+right*(i==0?0:i<3?sign*1.52f:sign*3.77f);
                if(i>0&&!Footing.Leg(here,test,out test))continue;
                if(!Lip(test+V.up*1.028f,f,urgent?7.55f:5.35f,out var h))continue;
                bool panel=FieldBarricade.Profile(h,test,right,out float middle,out float extent);
                // Keep enough space for the shouldered barrel and a short
                // sidestep. A narrow plate needs less room than a blind corner.
                V basePoint=test+f*(h.distance-(panel?.875f:1.34f));
                if(advancing&&V.Dot(onward,basePoint-here)<(urgent?-1.14f:.36f))continue;
                if(!Footing.Leg(here,basePoint,out var safe)||!TerrainFit.Free(safe,this,null,1.13f)||
                    !ProtectedAt(safe,target,out _))continue;
                // A low parapet can be used without stepping out.
                if(GunLane(safe,f,c)&&!Lip(safe+V.up*1.236f,f,2.4f,out _)){
                    // A shot can pass above a narrow rail. Require a solid
                    // lower face across the torso and somewhere to set the knee.
                    if(!Lip(safe+V.up*.69f+right*.188f,f,2.24f,out _)||
                       !Lip(safe+V.up*.69f-right*.188f,f,2.24f,out _)||!KneeRoom(safe,f))continue;
                    SetShelter(c,safe,safe,0,now);return true;
                }
                if(panel)middle-=V.Dot(safe-test,right);
                for(int k=0;k<8;k++){
                    float side=(k%2==0?sign:-sign);
                    float lateral=side*(.69f+.477f*(k/2));
                    // The generic wall search advances in 48 cm increments.
                    // Try the actual lip first, leaving most of the body in cover.
                    if(panel&&k<2)lateral=middle+side*(extent+.034f);
                    V pos=safe+right*lateral;
                    if(!Footing.Leg(safe,pos,out var corner)||!TerrainFit.Free(corner,this,null,1.034f))continue;
                    if(!GunLane(corner+right*(.079f*side),f,c))continue;
                    SetShelter(c,safe,corner,side,now);return true;
                }
            }
            return false;
        }
        void SetShelter(Contact c,V safe,V corner,float side,float now){
            advancing=regaining=false;
            shelter=Shelter.Enter;
            danger=c.source;observed=c;peekSide=side;
            haven=safe.ToGlobalPosition();edge=corner.ToGlobalPosition();
            meeting=haven;peekNext=now+5.72f;
            peekLimit=now+9.4f+2.71f*Sin(seed+now);
            overTop=side==0;checkCover=now+.62f;covers++;
            lastPost=now;standing=false;seekUntil=-1;
        }
        internal void LeaveShelter(float now){
            if(!Sheltered)return;
            observed=null;danger=null;
            if(shelter==Shelter.Look&&team.order==Instruction.Advance&&
               !stores.changing&&tuck<.64f)releaseAt=now+.655f+.142f*Sin(seed);
            shelter=Shelter.Open;peekSide=0;
            coverAgain=now+1.08f+.47f*Sin(seed+now);
            standing=false;traceHold=now;
        }
        internal void ShelterPlan(float now){
            if(!Sheltered)return;
            if(QuietMarch(now)&&!stores.changing&&now-lastPost>1.23f||
                team.order==Instruction.Recall||team.order==Instruction.Ride||stationKeeping||collect!=null||
               RaisingOrder||!danger.Valid(team.faction)||observed.source!=danger||now-observed.updated>3.98f||
               now>peekLimit&&team.order==Instruction.Advance){
                LeaveShelter(now);return;
            }
            if(now>=checkCover){
                checkCover=now+.51f;
                // Several vehicles can alternate within one planning tick.
                // Recheck protection against a seen flanker. Do not abandon
                // a useful position when another source shares its bearing.
                if(team.alarm>now&&team.incoming!=null&&team.incoming!=danger){
                    var other=team.Memo(team.incoming);
                    if(other.source==team.incoming&&now-other.updated<1.02f&&
                        !ProtectedAt(haven.ToLocalPosition(),other.last.ToLocalPosition(),out _)){
                        LeaveShelter(now);return;
                    }
                }
                if(!ProtectedAt(haven.ToLocalPosition(),observed.last.ToLocalPosition(),out _)){
                    LeaveShelter(now);return;
                }
            }
            float delta=Flat(meeting-boots).sqrMagnitude;
            bool close=delta<.044f&&pace<.51f;
            if(shelter==Shelter.Enter||shelter==Shelter.Hide){
                if(close){
                    shelter=Shelter.Wait;
                    peekNext=now+.33f+fear*.82f+.39f*Abs(Sin(now*2+seed));
                    lowRest=(overTop||fear>.138f||team.alarm>now||peekNext-now>.603f)&&
                        CheckRest(Flat(observed.last-boots).normalized);
                    if(overTop&&!lowRest){LeaveShelter(now);return;}
                    if(lowRest)peekNext=Max(peekNext,now+.97f+.17f*Abs(Sin(seed)));
                }else if(now>peekNext)LeaveShelter(now);
            }else if(shelter==Shelter.Wait){
                if(now<peekNext||stores.changing)return;
                V f=Flat(observed.last-boots).normalized;
                if(!GunLane(edge.ToLocalPosition()+new V(f.z,0,-f.x)*(.079f*peekSide),f,observed)){
                    LeaveShelter(now);return;
                }
                meeting=edge;shelter=Shelter.Lean;shiftAt=now;peekNext=now+3.4f;
            }else if(shelter==Shelter.Lean){
                // Let the second boot land before the rifle comes fully up.
                // Keep the existing exit timer if the ground cannot fit a brace.
                if(close&&(overTop||pace<.08f&&SwingSet()||now-shiftAt>1.95f)){
                    // Do not restart the sidestep to chase the few centimetres
                    // between the planted pose and the ideal peek location.
                    meeting=boots;
                    shelter=Shelter.Look;
                    peeks++;if(overTop)lowPeeks++;
                    peekNext=now+1.13f+1.29f*Abs(Cos(seed+now))-.53f*fear;
                }else if(now>peekNext)LeaveShelter(now);
            }else if(now>=peekNext||stores.changing||fear>.44f&&now-blink<.28f){
                shelter=Shelter.Hide;shiftAt=now;withdrawals++;
                peekNext=now+3.44f;meeting=haven;standing=false;
            }
        }
        void ShelterMotion(float now,float dt,ref float sense,ref float crouch){
            float amount=0;
            if(Sheltered){
                V past=Flat(observed.last-boots).normalized;
                float yaw=V.SignedAngle(direction,past,V.up);
                sense=Clamp(yaw*.71f,-44,44);
                if(!CrossStep&&pace<.38f&&!Follows&&Abs(yaw)>4)
                    facing=Q.RotateTowards(facing,Q.LookRotation(past),dt*135);
                if(shelter==Shelter.Look){
                    amount=peekSide;
                    crouch=Max(fear*.5f,overTop?0:.306f);
                }else{
                    if(shelter!=Shelter.Lean||overTop||raiseBlend<.46f)wantShoulder=false;
                    if(!CrossStep||overTop)crouch=Max(crouch,overTop?.82f:pace>.71f?.255f:.168f);
                    GuardStep(now,dt,ref amount,ref crouch);
                }
            }
            lean=MoveTowards(lean,amount,dt*3.27f);
        }
    }
}
