using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;
using static UnityEngine.Mathf;

namespace AH16N {
    internal sealed partial class FlightDeck {
        internal bool OwnRunner(AeroPart part)=>runners[0]?.carrier==part||runners[1]?.carrier==part;
    }

    // Keep the native contact solver, joint limits, dust and damage routing.
    // Scale only the impact value just before the local simulator reports it.
    internal static class SkidLanding {
        internal static void Install(Harmony harmony){
            var enter=AccessTools.DeclaredMethod(typeof(AeroPart),"OnCollisionEnter",new[]{typeof(Collision)});
            if(enter==null||enter.IsStatic){
                LittleOwl.Log.LogWarning("Unknown collision callback. Keeping native skid impact.");
                return;
            }
            harmony.Patch(enter,transpiler:new HarmonyMethod(typeof(SkidLanding),nameof(Adjust)));
        }
        static IEnumerable<CodeInstruction> Adjust(IEnumerable<CodeInstruction> instructions){
            var code=new List<CodeInstruction>(instructions);
            var impact=AccessTools.Field(typeof(UnitPart),"impactDamage");
            var multiplier=AccessTools.Field(typeof(ImpactDamage),nameof(ImpactDamage.multiplier));
            int cut=-1;
            for(int i=2;i+1<code.Count;i++){
                if(code[i].opcode!=OpCodes.Mul||code[i-1].opcode!=OpCodes.Ldfld||code[i-2].opcode!=OpCodes.Ldfld||
                    impact==null||multiplier==null||!impact.Equals(code[i-2].operand)||!multiplier.Equals(code[i-1].operand))continue;
                if(cut>=0||code[i].blocks.Count!=0||code[i+1].blocks.Count!=0||code[i+1].labels.Count!=0){cut=-1;break;}
                cut=i+1;
            }
            if(cut<0){
                LittleOwl.Log.LogWarning("Unknown impact calculation. Keeping native skid impact.");
                return code;
            }
            code.Insert(cut,new CodeInstruction(OpCodes.Ldarg_0));
            code.Insert(cut+1,new CodeInstruction(OpCodes.Ldarg_1));
            code.Insert(cut+2,new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(SkidLanding),nameof(Absorb))));
            return code;
        }
        static float Ramp(float start,float end,float x)=>SmoothStep(0,1,InverseLerp(start,end,x));
        internal static float SlideWindow(float speed)=>1f-Ramp(25f,40f,speed);
        static float Absorb(float damage,AeroPart part,Collision hit){
            if(damage<=0||!(part.parentUnit is Aircraft a)||!LittleOwl.IsBird(a)||!a.LocalSim||a.disabled||
                !GameManager.IsLocalAircraft(a)||!a.TryGetComponent<FlightDeck>(out var deck)||
                !deck.OwnRunner(part)||part.IsDetached()||hit.contactCount==0)return damage;
            int layer=hit.collider.gameObject.layer;
            if(layer!=PhysicsLayers.Statics&&layer!=PhysicsLayers.Ships)return damage;
            var up=a.transform.up;
            if(up.y<=.7f)return damage;
            var velocity=hit.relativeVelocity;
            float alignment=up.y,sink=0f;
            // A wall or lip on the same collider must not inherit floor relief.
            for(int i=0;i<hit.contactCount;i++){
                var n=hit.GetContact(i).normal;
                alignment=Min(alignment,Min(n.y,Vector3.Dot(up,n)));
                sink=Max(sink,Abs(Vector3.Dot(velocity,n)));
                if(alignment<=.7f||sink>=13f)return damage;
            }
            float slide=Sqrt(Max(0f,velocity.sqrMagnitude-sink*sink));
            float allowance=(.15f+.15f*Ramp(1f,6f,slide))*SlideWindow(slide);
            return damage*(1f-allowance*Ramp(.7f,.94f,alignment)*(1f-Ramp(8f,13f,sink)));
        }
    }
}
