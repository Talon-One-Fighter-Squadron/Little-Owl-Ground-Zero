using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        // 0.35.4 waits for the aircraft to leave the truck's ramp area.
        // Exiting the mission also ends that wait, after Unity has destroyed
        // the vehicle. Guard just the two final calls on that instance.
        static void InstallRampGuard(Harmony h){
            var entry=AccessTools.Method(typeof(GroundVehicle),"RampDeploySequence");
            var state=entry?.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType;
            if(state==null)return;
            var advance=AccessTools.Method(state,"MoveNext");
            if(advance==null)return;
            h.Patch(advance,transpiler:new HarmonyMethod(typeof(AirCargo),nameof(GuardRampExit)));
        }
        static IEnumerable<CodeInstruction> GuardRampExit(IEnumerable<CodeInstruction> body,ILGenerator generator){
            var code=new List<CodeInstruction>(body);
            var enable=AccessTools.PropertySetter(typeof(Behaviour),nameof(Behaviour.enabled));
            var restore=AccessTools.Method(typeof(GroundVehicle),nameof(GroundVehicle.SetTangible));
            var live=AccessTools.Method(typeof(UnityEngine.Object),"op_Implicit",new[]{typeof(UnityEngine.Object)});
            if(enable==null||restore==null||live==null)return code;
            for(int i=2;i+3<code.Count;i++){
                if(!code[i].Calls(enable)||!code[i+2].Calls(restore)||code[i-1].opcode!=OpCodes.Ldc_I4_1||
                   code[i-2].opcode!=OpCodes.Ldloc_1||code[i+1].opcode!=OpCodes.Ldloc_1||
                   code[i-2].blocks.Count!=0||code[i+3].opcode!=OpCodes.Ldarg_0)continue;
                var skip=generator.DefineLabel();
                code[i+3].labels.Add(skip);
                var vehicle=new CodeInstruction(OpCodes.Ldloc_1);
                vehicle.labels.AddRange(code[i-2].labels);
                code[i-2].labels.Clear();
                code.InsertRange(i-2,new[]{vehicle,new CodeInstruction(OpCodes.Call,live),
                                             new CodeInstruction(OpCodes.Brfalse,skip)});
                return code;
            }
            LittleOwl.Log.LogWarning("Unrecognized ramp cleanup. Keeping native behavior.");
            return code;
        }
    }
}
