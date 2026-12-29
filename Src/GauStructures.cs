using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace AH16N {
    // Scoped hit effects. Keep the shared WeaponInfo and energy carried
    // onward to other parts intact.
    internal static class GauStructures {
        const float StructureBonus=.30f,DepotBonus=1.10f,SamBonus=.50f;
        // Apply the same adjustment to all non-personnel GAU-19 impacts.
        // Scale the per-projectile cap as well, so softer vehicles see it too.
        const float DamageScale=1.06f;
        struct Contact {
            internal Unit recipient;
            internal float bonus,samScale,impact;
            internal bool vehicle,window;
            internal float hullLoss;
        }
        [ThreadStatic] static Contact contact;

        static bool OwlGun(Unit owner,WeaponInfo info)=>
            owner is Aircraft a&&LittleOwl.IsBird(a)&&IsOwlMount(info);

        internal static bool IsOwlMount(WeaponInfo info){
            if(!info||info.shortName!="GAU-19")return false;
            var mounts=Encyclopedia.WeaponLookup;
            return mounts!=null&&((mounts.TryGetValue("LB_GAU19_L",out var left)&&left&&left.info==info)
                               ||(mounts.TryGetValue("LB_GAU19_R",out var right)&&right&&right.info==info));
        }

        static float Adjust(IDamageable part,float pierce,float extra,float scale=DamageScale){
            float armor=part.GetArmorProperties().pierceArmor;
            return pierce>armor?armor+(pierce-armor)*(1f+extra)*scale:pierce;
        }

        // A plate can consume more energy than the bullet has left. The
        // native negative multiplier then retraces the ray straight back
        // through the shooter. Exhaust a crew round at that plate instead.
        internal static float Remaining(float scale)=>scale<0&&contact.window?0:scale;

        // RegisterHit traces multiple parts synchronously. Only parts of
        // the original target qualify, including for nested hit callbacks.
        static void Hit(Unit owner,Unit target,Vector3 offset,Vector3 velocity,WeaponInfo info,BulletSim.Bullet round){
            bool window=owner!=target&&Airborne.FieldGunner.WindowRound(owner,info,round);
            if(!window&&!contact.window&&ReferenceEquals(contact.recipient,null)&&(ReferenceEquals(info,null)||info.shortName!="GAU-19")){
                owner.RegisterHit(target,offset,velocity,info);
                return;
            }
            var previous=contact;
            contact=default;
            contact.window=window;
            if(!window&&target&&OwlGun(owner,info)){
                string key=target.definition?target.definition.jsonKey:null;
                if(target is GroundVehicle)
                    contact.impact=Mathf.Clamp(velocity.magnitude/info.muzzleVelocity,.72f,1f);
                if(key=="VehicleDepot1")contact.bonus=DepotBonus;
                else if(key=="Linebreaker_SAM"){
                    contact.bonus=SamBonus;
                    // Otherwise even direct hull hits do zero in the Brawler
                    // assist window. Scale the local damage threshold with
                    // impact speed, retaining angle loss and a distant cutoff.
                    contact.samScale=contact.impact;
                }else if(target is Building)contact.bonus=StructureBonus;
                contact.vehicle=target is GroundVehicle||target is Aircraft||target is Ship;
                contact.recipient=target;
            }
            try{owner.RegisterHit(target,offset,velocity,info);}
            finally{contact=previous;}
        }

        // Only this part's health response changes. The game still uses the
        // original projectile energy for ricochets and subsequent layers.
        internal static float PartHit(IDamageable part,float pierce){
            if(ReferenceEquals(contact.recipient,null)||!ReferenceEquals(part.GetUnit(),contact.recipient))return pierce;
            if(part is Pilot)return Adjust(part,pierce,0f,.90f);
            float scale=contact.vehicle?DamageScale*.80f:DamageScale;
            if(contact.recipient is GroundVehicle){
                var plate=part.GetArmorProperties();
                float armor=plate.pierceArmor;
                float threshold=contact.samScale>0f?armor*contact.samScale:armor;
                // The old hard cutoff made an angled strike on a lightly
                // armored hull go from full damage to none. Blend a reduced
                // surface loss into normal penetration across vehicle types.
                // Thick tank hulls and low-energy hits stay below this band.
                float plateLoad=armor*contact.impact;
                if(pierce<=.46f*plateLoad)return pierce;
                // The game divides excess pierce by part tolerance. Compress large
                // health losses smoothly, retaining weak hits and nonpenetrations.
                float tol=Mathf.Max(.01f,plate.pierceTolerance);
                float excess=(pierce-threshold)*(1f+contact.bonus);
                if(contact.samScale>0f)excess*=1.75f;
                float surface=.22f*plateLoad*Mathf.Sqrt(Mathf.InverseLerp(.46f*plateLoad,1.10f*plateLoad,pierce));
                float loss=Mathf.Max(excess,surface)*scale/tol;
                // In-game hull ratings span 50 for trucks, 75 for light
                // utility vehicles and 100+ for the APC families.
                float hardness=Mathf.InverseLerp(50f,100f,armor);
                // A strafe spreads hits between the hull and separate modules.
                // Allow more loss on solid hits without changing what penetrates.
                float limit=(Mathf.Lerp(7.0f,5.35f,hardness)+.30f*Mathf.InverseLerp(75f,100f,armor))*(DamageScale/.90f);
                // Leave smaller losses alone. Above 80% of the limit, roll
                // smoothly into it with matching value and slope at the join.
                float tail=.2f*limit;
                if(loss>limit-tail)loss=limit-tail*tail/(loss-limit+2f*tail);
                // RegisterHit can cross several colliders on the same vehicle.
                // Share the allowance across that one hit, never across rounds.
                loss=Mathf.Min(loss,Mathf.Max(0f,limit-contact.hullLoss));
                contact.hullLoss+=loss;
                return armor+tol*loss;
            }
            if(!(part is UnitPart))return Adjust(part,pierce,0f,scale);
            return Adjust(part,pierce,contact.bonus,scale);
        }

        // Scenery has no owning Unit. The game dispatches this hit directly.
        static void Direct(IDamageable part,float pierce,float blast,float area,float fire,float impact,
                           PersistentID dealer,WeaponInfo info,Unit owner){
            if(part is MapBuilding m&&OwlGun(owner,info)&&IsStructure(m))pierce=Adjust(part,pierce,StructureBonus);
            part.TakeDamage(pierce,blast,area,fire,impact,dealer);
        }

        // Tree rows also use MapBuilding, on the default layer. Only static
        // structures use the game's dedicated scenery collision layer.
        static bool IsStructure(MapBuilding m)=>m.gameObject.layer==PhysicsLayers.Statics;

        internal static void Install(Harmony h){
            var method=AccessTools.Method(typeof(BulletSim.Bullet),nameof(BulletSim.Bullet.TrajectoryTrace));
            var args=method?.GetParameters();
            if(method==null||method.IsStatic||args.Length<4||args[1].ParameterType!=typeof(WeaponInfo)||args[2].ParameterType!=typeof(Unit)){
                LittleOwl.Log.LogWarning("Unknown projectile signature. Keeping stock structure damage.");
                return;
            }
            h.Patch(method,transpiler:new HarmonyMethod(typeof(GauStructures),nameof(Route)));
        }

        // A dismount's native collision proxy is a cargo unit. Its material
        // otherwise yields a metal ricochet against clothing. Reuse the part
        // the game already hit, without another ray or a damage override.
        static void Solid(ParticleEffectManager.PrefabEffect effect,Vector3 point,Quaternion rotation,Unit owner,
            ParticleEffectManager.PrefabEffect[] set,IDamageable part,WeaponInfo info){
            if(owner is Container&&owner&&owner.definition&&owner.definition.jsonKey==Transport.GuardId&&
               info&&info.blastDamage<=0&&part!=null&&part.GetUnit() is Container target&&target&&target.definition&&
               target.definition.jsonKey==Transport.GuardId&&Airborne.Flight.action){
                Airborne.Flight.action.sound?.Cue(Airborne.Noise.Pack,null,point,.43f,30,(int)target.NetId,true);
                return;
            }
            Airborne.FieldGunner.ContactEffect(effect,point,rotation,owner,set);
        }
        static IEnumerable<CodeInstruction> Route(IEnumerable<CodeInstruction> body){
            var code=new List<CodeInstruction>(body);
            var register=AccessTools.Method(typeof(Unit),nameof(Unit.RegisterHit),
                new[]{typeof(Unit),typeof(Vector3),typeof(Vector3),typeof(WeaponInfo)});
            var damage=AccessTools.Method(typeof(IDamageable),nameof(IDamageable.TakeDamage),
                new[]{typeof(float),typeof(float),typeof(float),typeof(float),typeof(float),typeof(PersistentID)});
            int hit=register==null?-1:code.FindIndex(c=>c.Calls(register));
            int direct=damage==null?-1:code.FindIndex(c=>c.Calls(damage));
            if(hit<0||direct<0||code.FindLastIndex(c=>c.Calls(register))!=hit||code.FindLastIndex(c=>c.Calls(damage))!=direct
                ||code[direct].blocks.Count!=0){
                LittleOwl.Log.LogWarning("Unknown projectile contacts. Keeping stock structure damage.");
                return code;
            }
            code[hit].opcode=OpCodes.Call;
            code[hit].operand=AccessTools.Method(typeof(GauStructures),nameof(Hit));
            var info=new CodeInstruction(OpCodes.Ldarg_2);
            info.labels.AddRange(code[direct].labels);
            code[direct]=info;
            code.Insert(direct+1,new CodeInstruction(OpCodes.Ldarg_3));
            code.Insert(direct+2,new CodeInstruction(OpCodes.Call,AccessTools.Method(typeof(GauStructures),nameof(Direct))));
            // Both windows share a WeaponInfo. Pass the actual projectile so
            // a player at one door cannot change the AI at the other door.
            int call=hit>direct?hit+2:hit;
            var round=new CodeInstruction(OpCodes.Ldarg_0);
            round.labels.AddRange(code[call].labels);
            code[call].labels.Clear();
            code.Insert(call,round);
            // Intercept only effect playback on a contact, never a flight
            // step. Keep the game's own surface selection and orientation.
            var play=AccessTools.Method(typeof(ParticleEffectManager.PrefabEffect),"Play",new[]{typeof(Vector3),typeof(Quaternion)});
            var show=AccessTools.Method(typeof(Airborne.FieldGunner),"ContactEffect");
            if(play!=null&&show!=null&&AccessTools.Method(typeof(BulletSim.Bullet),nameof(BulletSim.Bullet.TrajectoryTrace)).GetParameters()[3].ParameterType==typeof(ParticleEffectManager.PrefabEffect[])){
                var getUnit=AccessTools.Method(typeof(IDamageable),nameof(IDamageable.GetUnit));
                var solid=AccessTools.Method(typeof(GauStructures),nameof(Solid));
                for(int i=code.Count-1;i>=0;i--)if(code[i].Calls(play)){
                    var fx=new CodeInstruction(OpCodes.Ldarg_S,(byte)4);
                    fx.labels.AddRange(code[i].labels);
                    code[i].labels.Clear();
                    // Only the solid hit path tests the cached damageable
                    // then calls GetUnit. Water and airbursts stay native.
                    bool surface=getUnit!=null&&solid!=null&&i+4<code.Count&&code[i+1].IsLdloc()&&
                        (code[i+2].opcode==OpCodes.Brfalse||code[i+2].opcode==OpCodes.Brfalse_S)&&
                        code[i+3].IsLdloc()&&code[i+1].opcode==code[i+3].opcode&&
                        Equals(code[i+1].operand,code[i+3].operand)&&code[i+4].Calls(getUnit);
                    code[i].opcode=OpCodes.Call;code[i].operand=surface?solid:show;
                    int at=i;
                    code.Insert(at++,new CodeInstruction(OpCodes.Ldarg_3));
                    code.Insert(at++,fx);
                    if(surface){
                        var part=code[at+1];
                        code.Insert(at++,new CodeInstruction(part.opcode,part.operand));
                        code.Insert(at,new CodeInstruction(OpCodes.Ldarg_2));
                    }
                }
            }
            Transport.ObserveFlight(code);
            return code;
        }
    }
}
