using System;
using System.Collections.Generic;
using HarmonyLib;
using NuclearOption.MissionEditorScripts;
using NuclearOption.MissionEditorScripts.Buttons;
using NuclearOption.SavedMission;
using NuclearOption.SavedMission.Objectives;
using UnityEngine;
using U=UnityEngine.Object;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;

namespace AH16N.Airborne {
    internal static partial class AirCargo {
        static void InstallFoot(Harmony h){
            // Keep the same editor registration, clipboard, deletion, objective
            // references and waypoints as other surface units. The private
            // placement list is built once, without extending supply catalogues.
            HarmonyMethod Patch(string name)=>new HarmonyMethod(typeof(AirCargo),name);
            void Before(Type t,string name,string callback)=>h.Patch(AccessTools.DeclaredMethod(t,name),prefix:Patch(callback));
            void After(Type t,string name,string callback)=>h.Patch(AccessTools.DeclaredMethod(t,name),postfix:Patch(callback));
            var panel=typeof(NewUnitPanel);
            h.Patch(AccessTools.DeclaredMethod(panel,"Awake"),prefix:Patch(nameof(FootOptions)),finalizer:Patch(nameof(FootRestore)));
            After(panel,"SpawnUnit",nameof(FootCursor));
            After(panel,"FactionChanged",nameof(FootColor));
            After(typeof(Spawner),"SpawnFromUnitDefinitionInEditor",nameof(FootPlaced));
            Before(typeof(Spawner),"TrySpawnVehicle",nameof(FootRestoreMarker));
            After(typeof(UnitPanel),"SetUnitFaction",nameof(FootChange));
            After(typeof(UnitCopyPaste),"CopyPaste",nameof(FootPasted));
            After(typeof(MissionEditor),"OnDestroy",nameof(ReleaseFootIndex));
            Before(typeof(Spawner),"TrySpawnSavedUnitInternal",nameof(FootSpawn));
            Before(typeof(DestroyUnitObjective),"CheckComplete",nameof(FootKilled));
            Before(typeof(DestroyUnitObjective),"TryGetPosition",nameof(FootLocation));
        }
        // Editor faction changes and deletion serialize local counts too.
        // Append private indices only while editing. Never renumber stock
        // entries, or make our handles available to logistics / AI spawners.
        static List<INetworkDefinition> indexed;
        static int indexStart;
        static GameObject footTemplates;
        static void ReleaseFootIndex(){
            FootMarker.ReleasePreviews();
            if(footTemplates){
                foreach(var f in FootRoster.Types)if(f.definition)f.definition.unitPrefab=null;
                U.Destroy(footTemplates);
            }
            footTemplates=null;
            if(indexed==null)return;
            var list=indexed;
            indexed=null;
            if(list.Count!=indexStart+FootRoster.Types.Length)return;
            for(int i=0;i<FootRoster.Types.Length;i++)
                if(!ReferenceEquals(list[indexStart+i],FootRoster.Types[i].definition))return;
            list.RemoveRange(indexStart,FootRoster.Types.Length);
            foreach(var f in FootRoster.Types)((INetworkDefinition)f.definition).LookupIndex=null;
        }
        static bool FootCatalog(){
            if(!Encyclopedia.i||Encyclopedia.Lookup==null)return false;
            var pool=Encyclopedia.i.IndexLookup;
            if(pool==null||GameManager.gameState!=GameState.Editor)return false;
            if(ReferenceEquals(pool,indexed))return true;
            Register(Cabin.Ibis);
            if(!model||!Encyclopedia.Lookup.TryGetValue("Truck2-L",out var origin)||!(origin is VehicleDefinition template))return false;
            // The editor needs a GroundVehicle for selection and SavedVehicle
            // records. Never hand out the stock truck as an infantry prefab.
            // Strip only private instances, before Awake, LOD or batching can
            // see them. The inactive parent keeps the templates off the map.
            if(!footTemplates){
                footTemplates=new GameObject("Ground Zero editor templates"){hideFlags=HideFlags.HideAndDontSave};
                footTemplates.SetActive(false);
            }
            foreach(var f in FootRoster.Types){
                var d=f.definition;
                if(!d)d=f.definition=U.Instantiate(template);
                d.name=d.jsonKey=f.id;d.unitName=d.bogeyName=f.label;
                d.hideFlags=HideFlags.HideAndDontSave;
                d.code="INF";d.description="Ground Zero infantry";
                d.ShowInEncyclopedia=false;d.dontAutomaticallyAddToEncyclopedia=true;
                d.mapIcon=d.friendlyIcon=d.hostileIcon=SquadBadge();
                d.IsObstacle=false;d.width=.6f;d.length=.45f;d.height=1.7f;d.spawnOffset=V.zero;
                d.value=0;d.manpower=f.size;d.captureCapacity=f.size;d.captureStrength=f.size;
                var go=U.Instantiate(template.unitPrefab,footTemplates.transform,false);
                go.name=f.id;
                go.GetComponent<GroundVehicle>().definition=d;
                foreach(var group in go.GetComponentsInChildren<LODGroup>(true))group.enabled=false;
                foreach(var mesh in go.GetComponentsInChildren<MeshFilter>(true))mesh.sharedMesh=null;
                foreach(var draw in go.GetComponentsInChildren<Renderer>(true)){
                    if(draw is SkinnedMeshRenderer skin)skin.sharedMesh=null;
                    draw.enabled=false;draw.forceRenderingOff=true;
                }
                foreach(var col in go.GetComponentsInChildren<Collider>(true))col.enabled=false;
                foreach(var audio in go.GetComponentsInChildren<AudioSource>(true))audio.enabled=false;
                go.AddComponent<FootMarker>();
                d.unitPrefab=go;
            }
            indexStart=pool.Count;
            foreach(var f in FootRoster.Types){
                var d=(INetworkDefinition)f.definition;
                d.LookupIndex=pool.Count;
                pool.Add(d);
            }
            indexed=pool;
            return true;
        }
        static void FootOptions(out List<UnitDefinition> __state){
            __state=null;
            if(!FootCatalog())return;
            __state=Encyclopedia.i.otherUnits;
            var list=new List<UnitDefinition>(__state);
            foreach(var f in FootRoster.Types)list.Add(f.definition);
            Encyclopedia.i.otherUnits=list;
        }
        static void FootRestore(List<UnitDefinition> __state){
            if(__state!=null&&Encyclopedia.i)Encyclopedia.i.otherUnits=__state;
        }
        static void FootCursor(UnitDefinition __0,GameObject ___placingObject){
            var f=FootRoster.Find(__0?__0.jsonKey:null);
            if(f!=null&&___placingObject)
                FootMarker.Create(___placingObject,f,f.initial,MissionEditor.i.stickyFaction,true);
        }
        static void FootColor(GameObject ___placingObject){
            if(___placingObject&&___placingObject.TryGetComponent<FootMarker>(out var mark))
                mark.Paint(MissionEditor.i.stickyFaction);
        }
        static void FootPlaced(UnitDefinition __0,Unit __result){
            var f=FootRoster.Find(__0?__0.jsonKey:null);
            if(f==null||!__result||GameManager.gameState!=GameState.Editor)return;
            FootMarker.Create(__result.gameObject,f,f.initial,__result.NetworkHQ?.faction?.factionName,false);
        }
        static bool FootRestoreMarker(Spawner __instance,SavedVehicle __0,ref GroundVehicle __1,ref bool __result){
            var f=FootRoster.Find(__0?.type);
            if(f==null)return true;
            __1=null;__result=false;
            if(GameManager.gameState!=GameState.Editor||!FootCatalog())return false;
            // Only the editor uses a parked vehicle as a selectable handle.
            // Never register its prefab under an infantry key in the game.
            __1=__instance.SpawnVehicle(f.definition.unitPrefab,__0.globalPosition,__0.rotation,V.zero,
                FactionRegistry.HqFromName(__0.faction),__0.UniqueName,__0.skill,false,null);
            if(__1){
                FootMarker.Create(__1.gameObject,f,f.Read(__0),__0.faction,false);
                __result=true;
            }
            return false;
        }
        static void FootChange(SavedUnit __0){
            if(FootRoster.Find(__0?.type)!=null&&__0.Unit&&__0.Unit.TryGetComponent<FootMarker>(out var m))
                m.Paint(__0.faction);
        }
        static void FootPasted(SavedUnit __3){
            var f=FootRoster.Find(__3?.type);
            if(f!=null&&__3.Unit&&__3.Unit.TryGetComponent<FootMarker>(out var m))
                m.Show(f.Read(__3),__3.faction);
        }
    }

    // Editor visuals have no combat, Update, map contacts or moving physics.
    // Only replace changed slots when editing a large formation.
    internal sealed class FootMarker:MonoBehaviour {
        // The editor lights the equipment's Lit shader much more strongly
        // than the uniform. Batch against one preview per original material,
        // without changing the live pilot, weapons, atlas or gameplay lights.
        static readonly Dictionary<Material,Material> previews=new Dictionary<Material,Material>(4);
        static readonly List<MeshRenderer> parts=new List<MeshRenderer>(64);
        internal static void ReleasePreviews(){
            foreach(var m in previews.Values)if(m)U.Destroy(m);
            previews.Clear();parts.Clear();
        }
        static void PreviewGear(Transform root){
            root.GetComponentsInChildren(true,parts);
            foreach(var draw in parts){
                var source=draw.sharedMaterial;
                if(!source||!source.HasProperty("_BaseColor"))continue;
                bool glove=source.name=="Owl glove leather";
                if(!glove&&!source.IsKeywordEnabled("_METALLICSPECGLOSSMAP"))continue;
                if(!previews.TryGetValue(source,out var preview)||!preview){
                    float gain=glove?.68f:source==AirObjects.finish?.49f:.44f;
                    preview=new Material(source){name=source.name+" [editor]",hideFlags=HideFlags.HideAndDontSave};
                    preview.SetColor("_BaseColor",source.GetColor("_BaseColor")*new Color(gain,gain,gain,1));
                    previews[source]=preview;
                }
                draw.reflectionProbeUsage=UnityEngine.Rendering.ReflectionProbeUsage.Off;
                draw.sharedMaterial=preview;
            }
            parts.Clear();
        }
        internal string row;
        internal bool pala;
        Rider[] figures;
        BoxCollider[] picks;
        // Editor previews have no animator. Resolve the shared async rig once
        // for the first placement, then stop invoking this component.
        void LateUpdate(){
            if(figures==null)return;
            bool waiting=false;
            foreach(var r in figures)if(r!=null&&r.Root&&r.UniformPending){
                r.Render();waiting|=r.UniformPending;
            }
            enabled=waiting;
        }
        // Some editor tools instantiate a preview directly, outside SpawnUnit.
        // Let the normal placement callbacks set the actual loadout first.
        void Start(){
            if(figures!=null||!MissionEditor.i||!TryGetComponent<GroundVehicle>(out var unit))return;
            var f=FootRoster.Find(unit.definition.jsonKey);
            if(f!=null)Create(gameObject,f,f.initial,MissionEditor.i.stickyFaction,true);
        }
        internal static void Create(GameObject go,FootRoster spec,string row,string faction,bool ghost){
            var unit=go.GetComponent<GroundVehicle>();
            if(!unit)return;
            unit.definition=spec.definition;
            unit.SetUnitName();unit.maxRadius=.86f;
            if(unit.rb){unit.rb.useGravity=false;unit.rb.isKinematic=true;}
            var marker=go.GetComponent<FootMarker>();
            if(marker.figures==null)marker.figures=new Rider[spec.size];
            if(!ghost&&marker.picks==null){
                marker.picks=new BoxCollider[spec.size];
                for(int i=0;i<spec.size;i++){
                    var b=marker.picks[i]=go.AddComponent<BoxCollider>();
                    b.size=new V(.72f,1.69f,.61f);
                }
            }
            marker.Show(row,faction);
        }
        internal void Paint(string faction){if(row!=null)Show(row,faction);}
        internal void Show(string next,string faction){
            bool red=Rider.IsPala(faction);
            for(int i=0;i<figures.Length;i++){
                var r=figures[i];
                if(r!=null&&r.Root&&row[i]==next[i]&&red==pala)continue;
                if(r!=null&&r.Root){r.Root.gameObject.SetActive(false);Destroy(r.Root.gameObject);}
                r=figures[i]=new Rider(AirCargo.model,transform,true,red);
                r.EnableFormation();
                r.AirFit(FootRoster.Role(next[i]));
                var tube=FootRoster.Tube(next[i]);
                if(tube!=TubeRole.None)r.FitAirborneTube(tube==TubeRole.Stinger);
                r.InWorld();
                PreviewGear(r.Root);
                var at=FootRoster.Offset(i,next);
                if(picks!=null)picks[i].center=at+V.up*.82f;
                V loc=at+V.up*.797f;
                r.Place(transform.TransformPoint(loc),transform.rotation);
                var pose=new Posture{time=i*.71f,trail=1,pitch=3,twist=3,nod=2,
                    footL=new V(-.127f,-.70f,.145f),footR=new V(.127f,-.70f,-.104f),
                    rotL=Q.Euler(0,-7,0),rotR=Q.Euler(0,8,0)};
                r.AirPose(ref pose);
                if(r.UniformPending)enabled=true;
            }
            row=next;pala=red;
        }
    }
}
