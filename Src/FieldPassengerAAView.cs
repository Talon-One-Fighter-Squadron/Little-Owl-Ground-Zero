using UnityEngine;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using static UnityEngine.Mathf;

namespace AH16N.Airborne {
    internal sealed partial class FieldArms {
        internal bool BenchTube=>active==HandItem.Tube;
        // Drop the existing rig below the frame without drawing a rifle.
        // A quick reversal carries the same swap phase into StepSwap.
        internal void LowerBenchTube(V eye,Q turn,float dt){
            if(!root||swap>=1)return;
            swap=MoveTowards(swap,1,dt*stowRate);
            swapRate=swap<1?stowRate:0;
            if(swap>=1||FieldView.Blocked)AirObjects.Set(root,false);
            else Carry(eye,turn);
        }
    }
    internal sealed partial class FieldHUD {
        // The host supplies the seek result for this seat. No target object
        // needs to be disclosed to a guest for the tone or status text.
        internal bool benchTrack;
        internal void HideBenchSight(){
            StopActiveTone();
            if(root&&root.activeSelf)root.SetActive(false);
        }
    }
    internal static partial class FieldPassenger {
        static FieldArms aaArms;
        static FieldHUD aaHud;
        static float aaBlend,aaRate,aaKick;
        static int aaRounds;
        internal static void StowAA(){
            aaHud?.Dispose();aaHud=null;
            aaArms?.Dispose();aaArms=null;
            aaBlend=aaRate=aaKick=0;aaRounds=0;
        }
        internal static void PresentAA(float dt){
            if(viewer==null||viewer.launcher!=TubeRole.Stinger||!AirReady||!FieldView.Lens){
                if(aaArms!=null)StowAA();
                return;
            }
            // Do not construct the wearable kit for a passenger who never
            // selects it. Reuse it through each subsequent draw in this seat.
            bool raised=AirRaised;
            if(!raised&&aaArms==null)return;
            var lens=FieldView.Lens.transform;
            int tubes=Max(0,AirAmmo);
            if(aaArms==null){
                aaArms=new FieldArms(viewer,true);
                aaHud=new FieldHUD(viewer){benchTrack=true};
                aaRounds=tubes;
            }
            float remaining=tubes>0?Max(0,AirReload):0;
            bool aim=raised&&AirAim&&remaining<=0&&tubes>0&&!FieldView.Blocked&&aaArms.TubeRaised;
            float target=aim?1:0;
            aaBlend=SmoothDamp(aaBlend,target,ref aaRate,aim?.085f:.065f,20,dt);
            if(Abs(aaBlend-target)<.0005f){aaBlend=target;aaRate=0;}
            bool shot=tubes<aaRounds;
            aaRounds=tubes;
            if(!raised){
                aaKick=0;
                aaHud.HideBenchSight();
                aaArms.LowerBenchTube(lens.position,lens.rotation,dt);
                return;
            }
            aaKick=shot?1.3f:aaKick*Exp(-dt*17);
            bool locked=aim&&AirLocked;
            var status=new FieldControl.Reading{
                // The bench feed takes eight seconds. Scale only the hand
                // animation's clock to the on-foot exchange phase.
                tubes=tubes,tubeUntil=remaining>0?Time.time+remaining*(Person.TubeCycle(TubeRole.Stinger)/8f):0,
                tracking=aim&&(AirSeeking||locked),locked=locked
            };
            var intent=new FootIntent{item=HandItem.Tube,keys=aim?FieldBits.Aim:0};
            if(aaArms.BenchTube)aaArms.Update(lens.position,lens.rotation,in status,intent,dt,aaBlend,0,0,aaKick,V.zero,shot);
            aaHud.Update(viewer,in status,intent,aaBlend,Time.unscaledTime,0,FieldControl.Msg.None);
        }
    }
}
