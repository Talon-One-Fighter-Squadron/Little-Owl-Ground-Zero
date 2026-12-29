using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using NuclearOption.SavedMission;
using UObject=UnityEngine.Object;

namespace AH16N.Airborne {
    /// <summary>
    /// Register only local cargo descriptions. There is no new network unit,
    /// weapon, or purchasable vehicle. All loadouts pass the native space,
    /// mass and budget checks. Both the flight and the preview use the same
    /// CarriedUnit initialization path, including its real mass owner.
    /// </summary>
    internal static partial class AirCargo {
        static readonly Dictionary<string,Manifest> menu=new Dictionary<string,Manifest>(80);
        // Menu names identify the aircraft and full equipment. A status tile
        // only has the width of a single weapon icon.
        static readonly Dictionary<string,string> statusNames=new Dictionary<string,string>(84,StringComparer.Ordinal);
        static void CompactCargoName(TMPro.TMP_Text label){
            if(statusNames.Count!=0&&label&&label.text!=null&&statusNames.TryGetValue(label.text,out var text))
                label.text=text;
        }
        static void TileName(TMPro.TextMeshProUGUI ___nameText)=>CompactCargoName(___nameText);
        static void StationName(TMPro.TextMeshProUGUI ___weaponName)=>CompactCargoName(___weaponName);
        static void CockpitName(TMPro.TextMeshPro ___weaponNameText)=>CompactCargoName(___weaponNameText);
        static void RadialName(RadialMenuAction __instance){
            if(__instance.DisplayName!=null&&statusNames.TryGetValue(__instance.DisplayName,out var text))
                __instance.DisplayName=text;
        }
        static readonly List<Cabin> introduced=new List<Cabin>(3);
        static GameObject hardware;
        static Sprite badge;
        internal static Sprite SquadBadge(){
            if(badge)return badge;
            Sprite art=null;
            if(Encyclopedia.WeaponLookup!=null&&Encyclopedia.WeaponLookup.TryGetValue(Transport.Id,out var squad)&&squad&&squad.info)
                art=squad.info.weaponIcon;
            if(!art&&Encyclopedia.Lookup.TryGetValue(Transport.GuardId,out var guard)&&guard)
                art=guard.mapIcon?guard.mapIcon:guard.friendlyIcon;
            // Trim the transparent sides of the wide weapon strip for the
            // square cargo slot. Reuse its texture. Preserve custom artwork.
            if(!art||art.packed||art.name!="weaponIcon_troops1"||art.rect.width!=512||
               art.rect.height!=256||!art.texture)return art;
            var rect=art.rect;
            rect.x+=104;rect.width=304;
            badge=Sprite.Create(art.texture,rect,new Vector2(.5f,.5f),art.pixelsPerUnit,0,SpriteMeshType.FullRect);
            if(!badge)return art;
            badge.name="Little Owl infantry";
            badge.hideFlags=HideFlags.HideAndDontSave;
            return badge;
        }
        internal static Transform model;
        internal static bool Ready=>AirNetwork.Playing&&model;
        static bool CanPack=>Ready||GameManager.gameState==GameState.Editor&&model;
        internal static void Install(Harmony h){
            void Hook(Type owner,string entry,string name,bool post=false){
                var m=AccessTools.DeclaredMethod(owner,entry);
                var cb=new HarmonyMethod(typeof(AirCargo),name);
                if(m==null)throw new MissingMethodException(owner.Name,entry);
                if(post)h.Patch(m,postfix:cb);else h.Patch(m,prefix:cb);
            }
            if(AccessTools.DeclaredMethod(typeof(DynamicMap),"SelectFromMap") is System.Reflection.MethodInfo select)
                h.Patch(select,prefix:new HarmonyMethod(typeof(MapInput),nameof(MapInput.NativePick)));
            if(AccessTools.DeclaredMethod(typeof(DynamicMap),"MapControls") is System.Reflection.MethodInfo controls)
                h.Patch(controls,prefix:new HarmonyMethod(typeof(MapInput),nameof(MapInput.Controls)));
            MapInput.BindLook(h);
            Hook(typeof(UnitMapIcon),"UpdateColor",nameof(PassengerColor),true);
            Hook(typeof(UnitMapIcon),"ClickIcon",nameof(PassengerClick));
            if(AccessTools.DeclaredMethod(typeof(Turret),"AssessTargetPriority",new[]{typeof(Unit),typeof(float).MakeByRefType()}) is System.Reflection.MethodInfo assess)
                h.Patch(assess,prefix:new HarmonyMethod(typeof(AirCargo),nameof(FocusBefore)),postfix:new HarmonyMethod(typeof(AirCargo),nameof(FocusAfter)));
            Hook(typeof(UnitRegistry),"Clear",nameof(Purge));
            Hook(typeof(GroundVehicle),"UpdateJobFields",nameof(YieldLane),true);
            Hook(typeof(GroundVehicle),"UpdateJobFields_Pathfinder",nameof(TurnLane),true);
            Hook(typeof(LoadoutSelector),"AssignAircraft",nameof(Prepare));
            Hook(typeof(WeaponSelector),"PopulateOptions",nameof(SquadOptions),true);
            Hook(typeof(WeaponSelector),"SetValue",nameof(SquadChoice));
            Hook(typeof(CargoManagerUI),"AddFromList",nameof(ClickCargo));
            Hook(typeof(UnitCargo),"RecalcCentering",nameof(SeatForward),true);
            Hook(typeof(UnitCargo),"TryGetCargoRects",nameof(PlanForward),true);
            Hook(typeof(UnitCargo),"SetLimits",nameof(Configure),true);
            Hook(typeof(CargoManagerUI),"AllowedAndFits",nameof(MatchCabin),true);
            Hook(typeof(CargoManagerUI),"GetUnitsThatFit",nameof(Trim),true);
            Hook(typeof(CargoManagerUI),"Initialize",nameof(BuildPanel),true);
            Hook(typeof(CargoManagerUI),"DisplayNumAvailable",nameof(Change),true);
            Hook(typeof(CargoManagerUI),"DisplayCargo",nameof(FitCargoTiles),true);
            h.Patch(AccessTools.DeclaredMethod(typeof(WeaponStatus),"UpdateDisplay",new[]{typeof(WeaponStation)}),
                postfix:new HarmonyMethod(typeof(AirCargo),nameof(TileName)));
            Hook(typeof(WeaponCMStatus),"RefreshStation",nameof(StationName),true);
            Hook(typeof(NuclearOption.PhysicalHUD.PhysicalWeaponIndicator),"RefreshStationVisuals",nameof(CockpitName),true);
            Hook(typeof(RadialMenuAction),"RefreshCargo",nameof(RadialName),true);
            Hook(typeof(WeaponChecker),"VetCargo",nameof(Price));
            Hook(typeof(WeaponManager),"GetCurrentValue",nameof(Value),true);
            Hook(typeof(WeaponChecker),"GetLoadoutFullValue",nameof(FullValue),true);
            Hook(typeof(UnitCargo),"TryAddUnit",nameof(Fits));
            Hook(typeof(CarriedUnit),"Initialize",nameof(OnRack),true);
            Hook(typeof(UnitCargo),"Clear",nameof(Empty));
            Hook(typeof(UnitCargo),"Fire",nameof(Request));
            Hook(typeof(UnitCargo),"ServerCargoDrop",nameof(Drop));
            Hook(typeof(UnitCargo),"DeployNext",nameof(ReleaseFreight));
            Hook(typeof(UnitCargo),"DeployNext",nameof(ContinueLane),true);
            Hook(typeof(GroundVehicle),"DeployFromRamp",nameof(RampVehicle),true);
            Hook(typeof(GroundVehicle),"RpcAirdrop",nameof(ChuteVehicle),true);
            Hook(typeof(Pilot),"Fire",nameof(AllowPilotFire));
            Hook(typeof(WeaponManager),"Fire",nameof(Trigger));
            Hook(typeof(WeaponManager),"ToggleGunsLinked",nameof(Switch));
            Hook(typeof(UnitCargo),"SetAmmoLevel",nameof(KeepRig));
            Hook(typeof(UnitCargo),"RemoveUnitsWithoutDeploy",nameof(RestoreFreight));
            InstallRampGuard(h);
            InstallShore(Hook);
            InstallRoster(Hook);
            InstallSorties(h,Hook);
            InstallFoot(h);
            InstallRideCargo(h);
        }
        internal static void Shutdown(){
            Purge();
            // NewUnitPanel caches these definitions across Play and Return to Editor.
            // Keep their identity until plugin shutdown. FootCatalog rebinds the
            // scene-specific prefabs and indices each time the editor opens.
            foreach(var f in FootRoster.Types){
                if(f.definition)UObject.Destroy(f.definition);
                f.definition=null;
            }
        }
        static void Purge(){
            AirNetwork.MapCleared();
            pilotStationId=0;pressFrame=-100;boardingPress=false;
            ReleaseFootIndex();
            Flight.Clear();
            Deck.ClearAll();
            PurgeRideCargo();
            AirObjects.Release();
            foreach(var pair in menu){
                var def=pair.Value.definition;
                if(Encyclopedia.Lookup!=null&&Encyclopedia.Lookup.TryGetValue(pair.Key,out var val)&&ReferenceEquals(def,val))Encyclopedia.Lookup.Remove(pair.Key);
                if(def)UObject.Destroy(def);
            }
            menu.Clear();statusNames.Clear();introduced.Clear();model=null;
            if(badge)UObject.Destroy(badge);
            badge=null;
            if(hardware)UObject.Destroy(hardware);
            hardware=null;
        }
        static void Prepare(Aircraft __0){
            if(!AirNetwork.Playing)return;
            var c=Cabin.Find(__0);if(c!=null)Register(c);
        }
        // Editor selectors have no aircraft reference. Filter only their UI lists
        // (including the optional mixed-selection prefix), never global hardpoints.
        static bool OldBench(WeaponMount m)=>m&&!Transport.HasBenches(m)&&(m.Troops||m.info&&m.info.troops);
        static bool LocalLoadout=>GameManager.gameState==GameState.Editor||AirNetwork.Playing;
        static void SquadOptions(TMPro.TMP_Dropdown ___dropdown,
            List<WeaponMount> ___getCache,System.Collections.IList ___dropdownOptions){
            if(!LocalLoadout||!___dropdown||___dropdownOptions.Count!=___dropdown.options.Count)return;
            int first=___dropdownOptions.Count-___getCache.Count;
            if(first<1)return;
            for(int i=___getCache.Count-1;i>=0;i--){
                var option=___getCache[i];
                // The native hover preview resolves the visible text against the mount name.
                // Only our own bench mount owns this label. Its serialized key stays unchanged.
                if(Transport.HasBenches(option)){
                    option.mountName=option.jsonKey==Transport.EmptyId?Transport.EmptyName:"8 INF · Ground Zero";
                    ___dropdown.options[first+i].text=option.mountName;
                }
                if(!OldBench(option))continue;
                ___dropdownOptions.RemoveAt(first+i);
                ___dropdown.options.RemoveAt(first+i);
            }
        }
        static void SquadChoice(ref WeaponMount __0){
            // A saved bench mount has no matching row. Fall back to Empty,
            // never to the next item (which could be a live weapon).
            if(LocalLoadout&&OldBench(__0))__0=null;
        }
        static void Configure(UnitCargo __instance,CargoLimits __0,UnitPart __1){
            if(!__1||!AirNetwork.Playing&&GameManager.gameState!=GameState.Editor)return;
            var c=Cabin.Find(__0);
            var plane=__1.parentUnit as Aircraft;
            if(c==null||c!=Cabin.Find(plane))return;
            Register(c);
            if(c==Cabin.Mercator)MercatorLights.Bind(plane,__1);
        }
        internal static void Register(Cabin cabin){
            if(Encyclopedia.Lookup==null||!Encyclopedia.i)return;
            if(!model&&Encyclopedia.WeaponLookup!=null&&Encyclopedia.WeaponLookup.TryGetValue(Transport.Id,out var passengers)&&passengers&&passengers.prefab)
                model=passengers.prefab.transform.Find("LB_Rider");
            if(cabin!=Cabin.Shore&&(!model||!Encyclopedia.Lookup.ContainsKey(Transport.GuardId)))return;
            if(introduced.Contains(cabin))return;
            if(!hardware){
                hardware=new GameObject("Removable troop rack"){hideFlags=HideFlags.HideAndDontSave};
                hardware.SetActive(false);
            }
            foreach(int count in cabin.counts)for(int i=0;i<(cabin==Cabin.Mercator&&count<=32?12:6);i++){
                var fit=new Manifest(cabin,count,(Detail)(i%3),hardware,i%6>=3,i>=6);
                if(Encyclopedia.Lookup.ContainsKey(fit.id)){
                    LittleOwl.Log.LogWarning("Airborne cargo name already in use "+fit.id);
                    UObject.Destroy(fit.definition);continue;
                }
                menu.Add(fit.id,fit);
                string role=fit.detail==Detail.Ground?"GND":fit.detail==Detail.Air?"AIR":"MIX";
                statusNames.Add(fit.definition.unitName,(fit.packed?"OWL + ":"")+count+" INF "+role+(fit.armed?"+":""));
                Encyclopedia.Lookup.Add(fit.id,fit.definition);
            }
            introduced.Add(cabin);
        }
        internal static Manifest Get(string key)=>key!=null&&menu.TryGetValue(key,out var fit)?fit:null;
        internal static Manifest Get(UnitDefinition d)=>d?Get(d.jsonKey):null;
        internal static Manifest At(Cabin c,int n,Detail d,bool armed=false)=>Get(Manifest.Prefix+c.key+"_"+n+"_"+(int)d+(armed?"_JAS":""));
        internal static Manifest At(Cabin c,int n,Detail d,bool armed,bool packed){
            var plain=At(c,n,d,armed);
            return !packed||plain==null?plain:Get(plain.id+"_OWL");
        }
        internal static Manifest Loaded(UnitCargo bay){
            var list=bay?bay.GetCargoDefinitions():null;
            return list!=null&&list.Count>0?Get(list[0]):null;
        }
        static bool IsPrivate(UnitDefinition d)=>d&&d.jsonKey!=null&&d.jsonKey.StartsWith(Manifest.Prefix,StringComparison.Ordinal);
        static void MatchCabin(CargoLimits __0,UnitDefinition __2,ref bool __result){
            if(!__result||menu.Count==0||!IsPrivate(__2))return;
            // A smaller aircraft's rack also passes the stock dimensional
            // test in a larger bay, but cannot attach to that bay's seat rig.
            var fit=Get(__2);
            __result=CanPack&&fit!=null&&fit.definition==__2&&fit.cabin==Cabin.Find(__0);
        }
        static void Trim(CargoLimits cargo,float currentMass,List<UnitDefinition> outList){
            if(menu.Count==0)return;
            for(int i=outList.Count-1;i>=0;i--)if(IsPrivate(outList[i]))outList.RemoveAt(i);
            var c=Cabin.Find(cargo);
            if(c==null||!CanPack)return;
            // Leave the entry discoverable when ordinary cargo blocks the aisle.
            // The panel explains the conflict and prevents adding a second load.
            var p=At(c,c.counts[0],Detail.Mixed);
            if(p!=null)outList.Add(p.definition);
        }
        static void BuildPanel(CargoManagerUI __instance,UnitCargo unitCargo){
            var old=__instance.GetComponent<ManifestView>();
            Cabin c=unitCargo?Cabin.Find(unitCargo.CargoLimits):null;
            if(c==null||!CanPack||Cabin.Find(unitCargo.GetAircraft())!=c){
                if(old)old.Close();
                return;
            }
            (old?old:__instance.gameObject.AddComponent<ManifestView>()).Bind(__instance,c);
        }
        static void Change(CargoManagerUI __instance){
            if(menu.Count!=0&&__instance.TryGetComponent<ManifestView>(out var card))card.RefreshList();
        }
        // Native cargo labels have a fixed vertical rectangle. Use the final
        // packed bounds once, after the UI rebuild, without touching the
        // cargo prefab, its click area, the loads or the packing algorithm.
    static void FitCargoTiles(CargoManagerUI __instance,UnitCargo ___unitCargo,List<GameObject> ___cargoVisObjects){
        // Stock FilterList creates the rows here, then matches the old selection by
        // caption on the next frame. Restore the group title before that match.
        if(menu.Count!=0&&__instance.TryGetComponent<ManifestView>(out var card))card.LabelPicker();
            if(!CanPack||___cargoVisObjects.Count==0||!___unitCargo)return;
            if(Loaded(___unitCargo)==null){
                bool packed=false;
                foreach(var d in ___unitCargo.GetCargoDefinitions())
                    if(RideInfo(d,out _,out _,out _,out _,out _)){packed=true;break;}
                if(!packed)return;
            }
            foreach(var tile in ___cargoVisObjects){
                var label=tile.GetComponentInChildren<TMPro.TMP_Text>();
                if(!label||!label.enabled||label.transform==tile.transform||string.IsNullOrEmpty(label.text))continue;
                var area=((RectTransform)tile.transform).rect;
                float w=Math.Max(1f,area.width-10f),h=Math.Max(1f,area.height-10f);
                var rt=label.rectTransform;
                label.margin=Vector4.zero;
                label.alignment=TMPro.TextAlignmentOptions.Center;
                label.enableWordWrapping=false;
                float ceiling=Math.Min(18f,label.fontSize);
                label.enableAutoSizing=false;
                label.fontSize=ceiling;
                float need=label.GetPreferredValues(label.text).x;
                bool turn=h>w*1.32f&&need>w;
                rt.pivot=rt.anchorMin=rt.anchorMax=new Vector2(.5f,.5f);
                rt.anchoredPosition=Vector2.zero;
                rt.localScale=Vector3.one;
                rt.localRotation=turn?Quaternion.Euler(0,0,90):Quaternion.identity;
                rt.sizeDelta=turn?new Vector2(h,w):new Vector2(w,h);
                label.fontSizeMin=Math.Min(7f,ceiling);
                label.fontSizeMax=ceiling;
                label.enableAutoSizing=true;
                label.overflowMode=TMPro.TextOverflowModes.Truncate;
            }
        }
        static bool Fits(UnitCargo __instance,UnitDefinition unit,ref bool __result){
            if(!IsPrivate(unit)){
                return true;
            }else{
                var p=Get(unit);
                if(CanPack&&p!=null&&p.cabin==Cabin.Find(__instance.GetAircraft())&&p.cabin==Cabin.Find(__instance.CargoLimits)
                    &&__instance.GetCargoDefinitions().Count==0&&unit==p.definition)return true;
            }
            __result=false;return false;
        }
        static void Price(CargoLimits cargo,ref float costPerUnit,string carriedUnit){
            if(menu.Count==0||!Ready)return;
            var p=Get(carriedUnit);
            if(p!=null&&p.cabin==Cabin.Find(cargo))costPerUnit=p.price;
        }
        static void Value(WeaponManager __instance,bool includeCargo,ref float __result){
            if(includeCargo&&menu.Count!=0)Adjust(__instance,false,ref __result);
        }
        static void FullValue(WeaponManager weaponManager,bool includeCargo,ref float __result){
            if(includeCargo&&menu.Count!=0)Adjust(weaponManager,true,ref __result);
        }
        static void Adjust(WeaponManager wm,bool full,ref float cost){
            if(!wm||!Ready)return;
            var sets=wm.hardpointSets;
            if(sets==null)return;
            for(int i=0;i<sets.Length;i++){
                var set=sets[i];if(set.mount.MountType!=MountType.Cargo||Cabin.Find(new CargoLimits(set.dimensions,set.massLimit))==null)continue;
                var root=set.hardpoints[0].GetSpawnedPrefab();
                if(!root||!root.TryGetComponent<UnitCargo>(out var bay)||!Deck.Find(bay,out var rack)||rack.manifest==null)continue;
                var mount=set.mount.WeaponMount;
                // TryAddUnit updates capacity before UpdateAmmo. Account for every
                // native item once even while the preview station is still at zero.
                int booked=full?rack.bay.GetCargoDefinitions().Count:physical(rack.bay).Count;
                int quoted=full?mount.ammo:rack.bay.ammo;
                float adjustment=mount.info?(Math.Max(0,booked-1)-quoted)*mount.info.costPerRound:0;
                cost+=(full&&!rack.recoveryRig?rack.manifest.price:rack.CurrentValue)+adjustment;
            }
        }
        static void OnRack(CarriedUnit __instance,UnitDefinition definition,UnitCargo unitCargo,UnitPart part){
            if(menu.Count==0||!Ready)return;
            var p=Get(definition);
            if(p==null||p.cabin!=Cabin.Find(unitCargo.CargoLimits))return;
            var a=part.parentUnit as Aircraft;
            if(!a||Cabin.Find(a)!=p.cabin)return;
            var d=unitCargo.gameObject.AddComponent<Deck>();
            d.Fit(a,part,unitCargo,__instance,p,unitCargo==fittingEmpty);
        }
        static void Empty(UnitCargo __instance){
            if(menu.Count!=0&&Deck.Find(__instance,out var deck))deck.DisposeRack();
        }
        static bool KeepRig(UnitCargo __instance)=>menu.Count==0||Loaded(__instance)==null;
        internal static Deck Selected(WeaponStation station){
            if(station==null||!station.Cargo||menu.Count==0)return null;
            var weapons=station.Weapons;
            for(int i=0;i<weapons.Count;i++){
                var c=weapons[i] as UnitCargo;
                if(c&&Deck.Find(c,out var d)&&d.live&&!d.disposed&&d.plane&&GameManager.IsLocalAircraft(d.plane))return d;
            }
            return null;
        }
        // PilotPlayerState polls a held Fire every frame. A button that was
        // already down in the inventory must not empty the first station on
        // gaining control. Let normal weapon stations and AI pilots through.
        static WeaponStation playerPress;
        static int playerFrame=-1;
        static bool OccupiedVehicleAtRamp(UnitCargo bay){
            if(rides.Count==0)return false;
            var list=physical(bay);
            if(list==null||list.Count==0)return false;
            var rear=list.Count==1?list[0]:Rear(bay);
            return rear&&RideOf(rear.GetDefinition())!=null;
        }
        static bool AllowPilotFire(Pilot __instance){
            if(!AirNetwork.Playing||menu.Count==0)return true;
            var a=__instance.aircraft;
            if(!a||!GameManager.IsLocalAircraft(a)||!a.weaponManager)return true;
            var station=a.weaponManager.currentWeaponStation;
            if(station==null)return true;
            var item=station.Weapons.Count>0?station.Weapons[0]:null;
            if(item is MountedTroops){
                if(!LittleOwl.IsBird(a))return true;
            }else if(item is UnitCargo bay){
                // A held trigger from the previous station cannot deploy an
                // occupied vehicle on selection. Preserve ordinary freight.
                if(!Selected(station)&&(bay.currentMass>.01f||!PassengerAircraft(a))&&
                   !OccupiedVehicleAtRamp(bay))return true;
            }else if(!a.TryGetComponent<RescueWinch>(out var hoist)||!hoist.Equipped||!hoist.HoistSelected())return true;
            var input=GameManager.playerInput;
            if(input==null||!input.GetButton("Fire"))return true;
            int frame=Time.frameCount;
            if((station!=playerPress||frame-playerFrame>1)&&!input.GetButtonDown("Fire"))return false;
            playerPress=station;playerFrame=frame;
            return true;
        }
        static bool Trigger(WeaponManager __instance,Aircraft ___aircraft){
            var station=__instance.currentWeaponStation;
            Deck d=Selected(station);
            if(PickupPress(___aircraft,station,d))return false;
            if(AirNetwork.Client&&___aircraft&&station!=null&&GameManager.IsLocalAircraft(___aircraft)){
                if(!d&&station.Weapons.Count>0&&station.Weapons[0] is MountedTroops team&&
                    ___aircraft.TryGetComponent<Transport>(out var owl)&&owl.team==team)d=owl.squad;
                if(d){
                    if(!station.SafetyIsOn(___aircraft)&&!___aircraft.disabled)d.PilotTrigger(station);
                    return false;
                }
            }
            if(!d)return true;
            if(!__instance.currentWeaponStation.SafetyIsOn(d.plane)&&!d.plane.disabled)d.Trigger();
            return false;
        }
        static bool Switch(WeaponManager __instance){
            Deck d=Selected(__instance.currentWeaponStation);
            if(!d)return true;
            if(AirNetwork.Client){AirNetwork.Press(d.plane,__instance.currentWeaponStation,true,false);return false;}
            d.SwitchOrder();return false;
        }
        static bool Request(UnitCargo __instance,Unit owner,WeaponStation weaponStation){
            if(KeepRig(__instance))return true;
            if(AirNetwork.Client||AirNetwork.Host&&owner is Aircraft aircraft&&aircraft.Player!=null&&!GameManager.IsLocalAircraft(aircraft))return false;
            if(Ready&&Deck.Find(__instance,out var deck)){
                if(deck.plane&&deck.plane.Player==null&&deck.plane.SavedUnit is NuclearOption.SavedMission.SavedAircraft)
                    deck.AutomaticDrop();
                else deck.Command();
            }
            return false;
        }
        static bool Drop(UnitCargo __instance){
            if(KeepRig(__instance))return true;
            // Never allow CarriedUnit.Deploy on a roster, even on a delayed RPC.
            return Ready&&NextFreight(__instance);
        }
    }
}
