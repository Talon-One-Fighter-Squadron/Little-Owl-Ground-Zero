using UnityEngine;
using NuclearOption.PhysicalHUD;
using System;
using System.Reflection;
using System.Collections.Generic;

namespace AH16N {
    // Warm only what this seated pilot will need. The panel resources move
    // to the real cockpit once, or are released on cancellation.
    internal sealed partial class FlightDeck {
        static readonly string[] sounds={
            "Disc","Headset","Turbine","Tail","Lightoff","RunDown","Slide","Contact",
            "Zip0","Zip1","Zip2","Zip3","Whir"
        };
        static readonly string[] pages={"PRIMARY","NAVIGATION","SYSTEMS","GROUND TRACK"};
        static readonly Instrument[] staged=new Instrument[5];
        static int warmed,screenStep;
        // Unity's Mono player normally compiles the cockpit and flight code
        // on the first live frame. Request small slices of that work while
        // stowed. No aircraft, HUD or flight methods are invoked here.
        static readonly Type[] flightTypes={
            typeof(FlightDeck),typeof(Instrument),typeof(CameraCockpitState),typeof(PilotPlayerState),
            typeof(FlightHud),typeof(StatusDisplay),typeof(CombatHUD),typeof(GLOC),typeof(RotorShaft),
            typeof(HUDAppManager),typeof(MFDAppManager),typeof(PhysicalHUDAppManager),
            typeof(Airborne.OwlInterlock),typeof(FlightDeck.Runner),typeof(OwlLaser),typeof(SurfaceWash),
            typeof(AeroPart),typeof(SwashRotor),typeof(ControlsFilter),typeof(DuctedFan),typeof(Cockpit),
            typeof(CountermeasureIndicator),typeof(CockpitWarningLights),typeof(HUDUnitMarker),typeof(TacScreen),
            typeof(AircraftActionsReport),typeof(ThreatList),typeof(HeadMountedDisplay),typeof(PowerSupply),
            typeof(TurbineEngine),typeof(GauDrive),typeof(Crew),typeof(DentBuffer),
            typeof(Aircraft),typeof(WeaponManager),typeof(Pilot),typeof(CameraStateManager),
            typeof(Transmission),typeof(CountermeasureManager),typeof(ControlSurface),
            typeof(WeaponStation),typeof(MountedMissile),typeof(Gun),typeof(Hardpoint),
            typeof(PartStatusDisplay),typeof(GroundRecovery),typeof(RotorVisual)
        };
        static int typeIndex,methodIndex;
        static List<Type> componentTypes;
        static void CollectComponents(){
            componentTypes=new List<Type>();
            if(Encyclopedia.Lookup==null||!Encyclopedia.Lookup.TryGetValue(LittleOwl.Key,out var def)||
                !def||!def.unitPrefab)return;
            var seen=new HashSet<Type>(flightTypes);
            void Index(GameObject root){
                if(!root)return;
                foreach(var c in root.GetComponentsInChildren<MonoBehaviour>(true)){
                    if(!c)continue;
                    var type=c.GetType();
                    if(type.Assembly==typeof(Aircraft).Assembly&&seen.Add(type))componentTypes.Add(type);
                }
            }
            Index(def.unitPrefab);
            if(def is AircraftDefinition model&&model.aircraftParameters){
                var config=model.aircraftParameters;
                Index(config.StatusDisplay);Index(config.HUDExtras);Index(config.physicalHUDExtras);
                // The drop kit is instantiated separately from the airframe.
                // Inspect each unique mount once, without creating live stores.
                var mounts=config.DefaultPlayerLoadout?.mounts;
                if(mounts!=null){
                    var indexed=new HashSet<WeaponMount>();
                    for(int i=0;i<mounts.Count;i++){
                        var mount=Airborne.OwlArrival.CargoStore(i);
                        if(mount&&indexed.Add(mount))Index(mount.prefab);
                    }
                }
            }
        }
        static MethodInfo[] methods;
        static void PrepareCockpit(){
            if(componentTypes==null){CollectComponents();return;}
            if(typeIndex>=flightTypes.Length+componentTypes.Count)return;
            long begin=System.Diagnostics.Stopwatch.GetTimestamp();
            const BindingFlags flags=BindingFlags.DeclaredOnly|BindingFlags.Static|BindingFlags.Instance|
                BindingFlags.Public|BindingFlags.NonPublic;
            for(int n=0;n<12;n++){
                if(methods==null){
                    var type=typeIndex<flightTypes.Length?flightTypes[typeIndex]:componentTypes[typeIndex-flightTypes.Length];
                    methods=type.GetMethods(flags);
                    methodIndex=0;
                }
                if(methodIndex>=methods.Length){
                    methods=null;typeIndex++;return;
                }
                var method=methods[methodIndex++];
                if(typeIndex>=flightTypes.Length){
                    // Only the Unity entry points that run on first use of this prefab.
                    switch(method.Name){
                        case "Awake":case "OnEnable":case "Start":case "Update":
                        case "LateUpdate":case "FixedUpdate":case "Initialize":
                        case "OnStartClient":case "RefreshSettings":case "Refresh":break;
                        default:continue;
                    }
                }
                if(method.IsAbstract||method.IsSpecialName||method.ContainsGenericParameters||
                   method.Name[0]=='<'||method.GetMethodImplementationFlags()!=MethodImplAttributes.IL)continue;
                try{
                    // GetFunctionPointer prepares the managed body on Mono. Do
                    // not retain, modify or call the returned entry point.
                    method.MethodHandle.GetFunctionPointer();
                }catch(NotSupportedException){methods=null;typeIndex=flightTypes.Length+componentTypes.Count;return;}
                 catch(InvalidOperationException){}
                if(System.Diagnostics.Stopwatch.GetTimestamp()-begin>System.Diagnostics.Stopwatch.Frequency/1500)return;
            }
        }
        static float panelAt;
        // The carrier host attaches a remote Owl but never enters StageSeat.
        // Spread the first-use cost of that small set of methods across the
        // rollout. No components are created and no flight code is executed.
        static readonly string[] mountMethods={
            nameof(Attach),nameof(IndexHelmet),nameof(LinkGauges),nameof(LinkStructure),
            nameof(LinkRotors),nameof(FitCassettes),nameof(ConnectSensors),nameof(FindHelmet),
            nameof(LinkEdges),nameof(LinkShoes),nameof(FitFlightSound)
        };
        static int mountStep,mountFrame=-1,prepFrame=-1;
        static void StageMount(){
            if(mountStep>=mountMethods.Length+2||mountFrame==Time.frameCount)return;
            mountFrame=Time.frameCount;
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.DeclaredOnly;
            int step=mountStep++;
            try{
                MethodBase member;
                if(step<mountMethods.Length)member=typeof(FlightDeck).GetMethod(mountMethods[step],flags);
                else if(step==mountMethods.Length)member=typeof(Runner).GetMethod(nameof(Runner.Initialize),flags);
                else{
                    var init=typeof(Crew).GetConstructors(flags);
                    member=init.Length==1?init[0]:null;
                }
                if(member!=null&&!member.ContainsGenericParameters)member.MethodHandle.GetFunctionPointer();
            }catch(NotSupportedException){mountStep=mountMethods.Length+2;}
             catch(InvalidOperationException){}
             catch(AmbiguousMatchException){}
        }
        internal static void StageAirframe(){
            StageMount();
            // Hosts also construct the newly released airframe. Bound the
            // compilation slice even with several occupied carriers.
            if(Airborne.AirNetwork.Authority&&!Airborne.OwlSeat.Active&&prepFrame!=Time.frameCount){
                prepFrame=Time.frameCount;PrepareCockpit();
            }
            if(warmed<sounds.Length)OwlAudio.Get(sounds[warmed++]);
        }
        internal static void StageSeat(MeshRenderer[] faces,float t){
            if(screenStep==0){DentBuffer.Prepare();screenStep++;return;}
            if(screenStep<=5){
                int i=screenStep++-1;
                int w=i<2?480:i<4?300:320,h=i<2?396:i<4?354:132;
                staged[i]=new Instrument(faces[i],w,h);
                return;
            }
            // Use the real cockpit startup page as the rotor train comes up.
            PrepareCockpit();
            if(t<=0)return;
            if(Time.time<panelAt)return;
            panelAt=Time.time+.0625f;
            for(int i=0;i<4;i++){
                var face=staged[i];
                if(face==null)continue;
                face.Clear();Boot(face,pages[i],t);face.Flush();
            }
        }
        internal static void DropSeat(){
            for(int i=0;i<staged.Length;i++){staged[i]?.Dispose();staged[i]=null;}
            screenStep=0;panelAt=0;
        }
        static Instrument Transfer(int i,MeshRenderer surface,int w,int h){
            var page=staged[i];
            if(page==null)return new Instrument(surface,w,h);
            staged[i]=null;
            page.Attach(surface);
            return page;
        }
    }
}
