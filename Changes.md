# Ground Zero Infantry + Little Owl

## v1.2.0.28 · Helicopter exits and map markers

[Release and install ZIP](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.2.0.28) · [Install both files](README.md#install)

- **Helicopter rollover** — If you spawned with an infantry kit and survive a crash on your side or upside down, wait for the helicopter to settle on dry ground. Press **F** at **DISEMBARK**. The game checks both sides for clear footing and keeps your soldier and gear.
- **Eject** — If there’s no safe exit, the aircraft’s **Eject** control still works after a rollover. This starts the normal ejection sequence. Use **F** to continue on foot with your kit.
- **Infantry map markers** — Open the full map with the **INF** orders panel closed. Click a marked unit again to remove its marker. **Shift-click** adds or removes one unit at a time. Use **Cancel** on the full map to clear all selected targets. With the map closed, **Backspace** still leaves your soldier by default.

## v1.2.0.27 · Deployment and JLTV hotfix

[Release and install ZIP](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.2.0.27) · [Install both files](README.md#install)

- Fixed a blank screen when switching from **Pilot** to **Infantry** or **Ground vehicles** with the Little Owl blueprint missing. The aircraft picker stays open and shows which file to restore. **Back** still returns to the map.
- If a role switch is interrupted, the temporary overlay clears so you can use the map again.
- Fixed a startup conflict that could hide both deployment buttons. Ground Zero now handles turret control without reapplying other plugins’ patches to the main turret update.
- **JLTV drivers** can check an attached gun sight with right-click even when the gun is damaged. The dashboard and sight show the damage. A fully repaired gun can respond again without a seat swap. Release and press Fire again to resume shooting.

## v1.2.0.26 · Crewed aircraft, ground vehicles and forward bases

[Release and install ZIP](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.2.0.26) · [Player guide](Guide.md) · [Installation](README.md#install)

At a friendly base, choose **Pilot**, **Infantry** or **Ground vehicles**. These changes cover the builds since v1.2.0.18. Multiplayer remains experimental. Use the same release on every client and server.

### Rebuilt infantry weapons and animations

- The infantry weapon models have been rebuilt from the ground up. The new first- and third-person animations cover movement, aiming and reloading. You can see the changes in your own hands and watch squadmates handle their weapons.
- The SCAR-L keeps its chambered round when you swap magazines early. A full magazine gives you **30 + 1** on a partial reload or **30** after running empty.

### Change aircraft loadouts on foot

- Park your aircraft or find an unclaimed friendly one in range of a stocked friendly **munitions truck or bunker**. A standard bunker serves aircraft within **300 m**. Walk up, look at the fuselage, pylon or ramp and press **K**.
- Compare **Fitted** and **Selected** station by station. Preview stores on the aircraft, adjust fuel and see total mass, standard munitions prices, the charge or credit and remaining stock. **Reset** restores the original fit. **Cancel** exits without applying the preview.
- An overweight fit shows a warning. Stores that would interfere with troops on board stay unavailable. **Apply** rechecks access, clearance, stock and cost. Changing only fuel preserves the racks.
- Little Owl **GAU-19** capacity rises from **400 to 600 rounds per gun**, or **1,200** with both fitted. The extra rounds count toward price and weight.

### Move between the cockpit and the ground

- Choose **Infantry kit** above Livery to set your pilot’s primary weapon, launcher, signals and smoke color. **F** lets you disembark and reboard at a parked aircraft with the same soldier and kit.
- Crew supported two-seat aircraft together. The pilot flies and fires while the copilot tracks targets and operates the laser. **H** raises or lowers the display, **V** changes zoom, left click tracks and right click toggles the laser.
- Little Owl skids now absorb up to **30%** of impact damage on an upright touchdown, up from 15%, and up to **45%** in a controlled slide, up from 30%. Hard or angled impacts can still break them.
- At your Little Owl cockpit, use **J** to choose Pilot or Copilot, then **F** to enter. The copilot can use the observation display while the aircraft stays parked. Pilot reentry restores the flight controls and instrument displays.
- The Ibis can pick up as many as four troops in the rear small cargo bay by the ramp when it is available.
- Spawning a separate aircraft hands your previous soldier back to the squad AI. Cancelling the selection keeps that soldier under your control.
- **Eject on foot kills your soldier** and returns you to the spawn map. After ejecting from an aircraft, selecting a base brings back Infantry, Ground vehicles and the pilot kit selector, even while the old aircraft is being removed.

### Lead squads in first person

- Open **Quick Orders** with **Backquote**. Scroll through available squads or press **1–5** to select a visible row. The list shows callsign, AI count and distance. A green chevron marks the squad and an edge arrow points to it off screen.
- Issue **Follow Me** or **Hold** immediately. For **Move**, **Attack** or **Defend**, aim at a point within 400 m and confirm with left click. The wheel remembers your selection while the squad stays available.
- The new heading tape shows azimuth. Select a unit or base on the map to see its direction and range on foot. Enemy markers use your side’s last reported track.
- Set aim and look sensitivity separately. Gear shortcuts close gaps as equipment runs out.

### Drive and crew ground vehicles

- Deploy from a working, staffed depot or walk up to an available vehicle. Use **F** to enter or leave and **J** to change seats where supported.
- Drivers can hold **right mouse** to aim a free turret while steering with **WASD**. A seated gunner has priority. **V** changes gunner zoom and **R** or **Tab** cycles available stations.
- The JLTV accelerates faster, turns more tightly at low speed and reaches **80 mph** on flat pavement or grass. Off-road terrain alone no longer cuts acceleration, grip or top speed. A destroyed JLTV now shows a damaged body, blast, fire and smoke.
- Updated vehicle interiors include working gauges, front and reverse views, clearer gunner symbology and steadier sights while turning. Driver impacts now credit the player correctly.

### Build and supply forward bases

- Press **F8** for the full Command map or use the compact **INF** panel. Preview orders, place a new FOB, manage crews and arrange freight by truck or helicopter.
- Engineer teams can build at captured objectives. Staffed supply yards generate stock for construction, repairs, defenses and support missions. Squads can request onward transport after a capture.
- New supply yards and motor pools allow more room around walls. Trucks can try an alternate unloading spot, yield to workers and reuse a clear return route. A destroyed or persistently stuck automatic truck releases the route. A replacement can be requested after 30 seconds of game time if supplies, crew and a route are available. Lost cargo earns no credit.
- Call **VL-49 gunship support** from Command or Quick Orders. Mark a target area one nautical mile across. A staffed site needs a working helipad, space to launch, 72 supplies and two crew.

#### Limit automatic FOB activity

Hosts can set **Command → Field Support → CALL → Automatic FOB units**. On a dedicated server, run the mod once, stop the server and edit the existing section in `BepInEx/config/local.littleowl.flightdeck.cfg` before restarting. For example, to allow 16 active automatic units, use

```ini
[FOB]
MaxAutonomousUnits = 16
```

The default `-1` leaves automatic dispatches uncapped. `0` pauses new ones. A positive limit is shared across all bases and factions. An engineer flight needs nine free slots for the aircraft and eight engineers. Lowering the cap leaves existing units in place. **Manual orders, personal deployments and player-carried or dropped troops stay exempt.**

### Rendering and reliability

- Improved infantry and vehicle preview lighting, restored the standard spawn circle and cleared clothing from the first-person camera when going prone or leaving the Little Owl.
- Fixed the Little Owl’s external 7.62 mm gun detail and a missing-airbrake error on damaged aircraft. Walking into parked aircraft no longer pushes them over or damages them.
- Distant vehicle and infantry models use less detail while close and magnified views retain higher detail. Improved dedicated server discovery and multiplayer handoffs.

## v1.2.0.18 · First-person infantry and air support

> [!WARNING]
> **Steam multiplayer is experimental.** Install the same release ZIP on both PCs. Preview builds can have a different multiplayer build ID even if the version number matches.

This release includes the earlier 1.2 changes below. Start with [field controls](Guide.md#field-controls), [the C-75 launch](Guide.md#launch-a-little-owl-from-a-c-75) or [medic and evacuation procedures](Docs/Medical.md).

* First-person Stinger lock range is now 3 NM on foot and from the Little Owl's gunner seats. AI gunners retain their 2 NM limit.
* Use the game's controls menu to rebind 32 infantry actions and the separate pilot shortcuts for Quick orders and Laser code. Aircraft shortcuts yield to existing flight bindings.
* Updated the Kestrel automatic rifle and the Clove revolver launcher. Clove's 2× sight has 100, 200 and 300 m marks.
* The Peregrine has an open stock, a top-mounted 4× optic, a moving feed cover and a linked belt that feeds from a pouch. A short slotted flash hider finishes the barrel.
* Condor now fires in a staggered left-right rhythm from a folding tripod. Each shot spends one round and plays its own report. The two drums reload separately. The ring sight stays clear of the hip-fire dot.
* Updated close and distant weapon sounds. Nearby surfaces add a short reflection that fades back out in the open. The GAU-19 uses its original recordings.
* Tern, Heron, Kestrel, Clove and Peregrine use a live magnified picture inside the sight. The Condor retains its open ring.
* Matching laser codes add ground marks to airborne laser guidance. Your own targets stay selected. The Owl can use both onboard channels alongside up to three distinct contacts per ground designator. Per-target rocket limits still apply.
* A visible, identified enemy soldier on foot can be designated. When cover breaks sight, that mark drops independently.
* The game prepares first-shot effects earlier, skips work on hidden UI and reuses calculations for moving squads.
* Smoothed first-person rope release, casualty dragging and the view during the C-75 handoff. Fixed clouds drawing over the magnified sight picture.

## v1.2.0.17 · Private test

* **INF → FPS** opens a soldier list that fits the selected team. Back returns to the same team. The picker uses the map's own panel and type, shows unavailable soldiers in place, and displays the aircraft parking message only when control is blocked.

## v1.2.0.16 · Private test

* The C-75 can carry a Little Owl and up to 32 infantry. A teammate can [take the Owl seat](Docs/Door-guns.md#little-owl-launch-from-a-c-75) and take flight after the helicopter clears the ramp. Dispatch the troops separately.
* A passenger controlled in first person jumps with the squad on a C-75 parachute drop. The cabin lights dim under night vision.

* Press **B** at a supported vehicle to board, dismount or fast rope. A nearby AI pickup can wait for you. During a group unload, move clear of the exit after the first departure. See [passenger controls](Docs/First-person.md#ride-with-the-squad).
* Press **J** to switch to a free Ibis door gun from the cabin. Stinger-equipped passengers can use an eligible Little Owl side seat.
* Door panels retain their vehicle paint. Enclosed seats have dim red cabin lighting and the soldiers darken as they cross the threshold.
* Point orders preview a translucent circle on the terrain. Full-map base symbols give way to units under the pointer. Hover over the free part of a base to see the full respawn symbol.
* Revised the Heron optic and mount and reduced highlights on first-person weapons. Use the rangefinder on **3** in place of the separate binoculars. Other equipment shortcuts are unchanged.

## v1.2.0.15 · Private test

* Hold **Backquote** to give quick orders on foot, on the map or in the cockpit. Scroll in flight to change teams. The wheel and infantry readouts use the flight HUD typeface. Most control prompts fade after you equip an item. Follow Me keeps squadmates on the flanks and behind the leader.
* Choose **Ride** and click a friendly carrier or drag over it. The INF selection takes priority over aircraft targeting while you pick. Loaded vehicle options in the cargo screen carry passengers with their kits.
* APCs get closer to quiet objectives and dismount earlier when the team has spotted more threats. Soldiers keep moving into the objective after leaving the vehicle.
* Soldiers check alternate routes around blocked approaches. Cover and medical changes include a planted firing stance, revised treatment contacts, fabric IFAK and medic sleeve bands.
* Rifle recoil kicks and settles faster. Equipment swaps lower the current item before raising the next one. The rangefinder rests with its lenses down.
* Equip **3** and hold **Aim** and **Fire** while sweeping across up to three targets. A blocked target drops independently. Allied Little Owl pilots can match the code for additional guided shots. Per-target limits still apply.
* Hold **F** with the designator out to check tripod placement. Release on a white outline to deploy. Use the phone from up to 120 m away. The remote picture picks up static as the signal weakens. See [field signals](Docs/Signals.md).
* Night vision uses green phosphor shading with a wider peripheral view and less grain in flight. The original camera settings return when you switch it off.

## v1.2.0.5

### Ibis gunner audio

- Turning across the door gun now keeps the helicopter sound steadier. The gunner hears less stereo movement from the Ibis’s own rotors, fans and turbines, with no Doppler shift on those loops.
- Engine speed still controls pitch. Other aircraft, gunfire and impacts retain their directional cues. Leaving the seat restores normal sound settings.

## v1.2.0.4 · Ibis impact visibility

- Distant shots use the game's own ground, concrete, armor and water effects. The extra particle appears only for the gunner and scales with distance. The game chooses the surface for each hit, including hits on buildings and vehicles.
- The host attaches a distant strike to the gunner’s existing seat updates so the effect follows the host’s shot. No new target markers or hit sounds are added.

## v1.2.0.3

## Ibis gunner controls and reloads

- Smooth changes of direction, circular tracking and stops with the mouse. During a moving burst, a client sends aim updates more often.
- The sight and grenade range marks now account for part of the helicopter’s movement. Rounds retain their normal spread, drop and inherited speed. The sight has no target tracking. AI aim is unchanged.
- Press **R** for a manual reload on either gun. Change it in Controls under **INF · Gunner reload**. Your infantry reload binding stays separate.
- The support hand opens, takes the feed box and returns to the grip as the belt changes. Reloads preserve remaining rounds and use the same timer when changing gunners.

## v1.2.0.2 · Ibis door gunner fixes

- Keep firing while moving the mouse with either the 12.7 mm or 40 mm gun. The sight shows ammunition during normal movement and warns when a shot is blocked.
- Smoothed the sight, grips and recoil between physics updates. The mount eases into motion and responds sooner when you reverse direction.
- Fixed a case where hitting the helipad sent penetration damage backward into the Ibis, destroying the mount and removing the seat. Very close obstructions pause fire until the barrel clears.

## v1.2.0.1

**Private development build based on v1.1.0.11.** Keep a backup of your missions. Multiplayer remains experimental. Everyone in a session needs the same player DLL and AH-16N blueprint.

## Take control on the ground

- Open **INF**, select one friendly team, choose **FPS** and pick an available soldier. Park your aircraft first. **Tab** moves between soldiers and **Backspace** returns to your previous view. The AI resumes with the same team, orders and kit.
- Walk, sprint, crouch, go prone and lean. Weight affects speed. The weapon lowers near obstructions and while sprinting. The firing check uses the actual muzzle, including when you can see over cover.
- Use iron sights or optics, reload, shoulder a launcher or set up a crew weapon with an assistant. Aiming a launcher alone never commands a launch.
- First-person arms use the faction uniform. Sights, recoil, breathing, ejected cases, magazine movement and sight alignment respond to your weapon and stance.
- Rebind infantry actions in the native controls menu. Field of view and sensitivity have separate settings. See the [mouse and keyboard guide](Docs/First-person.md).

## Mark a target or pickup site

- Carry binoculars, a laser designator, smoke, an IR strobe and chem lights. Use **N** for night vision. The sight reports the target, range and nearby aircraft with relevant equipment.
- Eligible AI observers can illuminate a tracked threat for friendly aircraft. They break off for danger or a lost sight line. Multiple observers avoid duplicating the same assignment.
- Teams can mark an approaching AI pickup, wave the aircraft in and signal short final. Wind and rotor wash move the smoke. Night extractions favor IR and boundary lights. Concealed teams skip smoke and chem lights. They can still use IR and hand signals.
- Supplies follow the soldier through a trip, split or change of control. Read [field signals](Docs/Signals.md) for controls and limits.

## Treat and evacuate casualties

- Survivable wounds can incapacitate a soldier. Untreated casualties deteriorate. The **+ MED** role gives existing team members a medical kit while retaining their original weapons and seats.
- Teammates wait for a break in fighting, move a casualty toward nearby cover where possible, and stabilize them. A player medic can use **8**, hold **G** to drag or hold Fire to treat.
- The INF map distinguishes urgent and stable casualties. A text radio call and alert tone help pilots find a team requesting pickup. Transport them by vehicle, AI or player helicopter, or use the Little Owl rescue basket.
- Stabilized patients use one passenger seat and walk on and off. Deliver them to a friendly land base to recover. A soldier can earn one evacuation award. See [medical care and CASEVAC](Docs/Medical.md) for the distance and credit rules.

## Crew an Ibis

- A human UH-90 pilot can open fitted windows through **INF → CREW**. Another friendly player can join an available 12.7 mm machine gun or 40 mm grenade launcher.
- Each window has its own sight, traverse limits, ammunition and obstruction checks. The pilot retains aircraft control and can close the seats. Leaving hands the gun back to its original mode. See [door guns](Docs/Door-guns.md).

## Fixes and performance work

- Returning to INF restores the map and prior team selection. Equipment prompts reflect the selected soldier's kit.
- Corrected first-person sight housings that obscured the aim point, matched the throwing hand across views and improved transitions between weapons and tools.
- Separated aim updates from reliable button presses. Late or duplicate input cannot replay an accepted press. Lost input stops held fire and eventually returns the soldier to AI.
- When a player takes an Ibis door gun, the original seated figure steps out of view. Exiting restores it. The other gun, gun mount and pilots stay visible.
- A truck receiving **Unload** on a steep bank during an active squad drive can follow its current route a little farther to brake safely. It uses no new route and respects player Hold. If it still stops on a bank, select every rider and use **Move** to redirect it while the hatch is closed and everyone remains seated.
- Fixed orders refused immediately after dismounting. The last passenger now frees the team's vehicle assignment and their seat together.
- Improved boot placement during large toe rolls on supported ground. This uses the existing foot surface and leaves step timing and movement unchanged.
- Fixed a medical Ibis sitting at base with a fully open ramp and passengers inside. A shallow ramp can now unload once its door reaches its stop and the exit passes the ground and clearance checks.
- Added checks against duplicate occupancy, passenger or ammunition credit and evacuation rewards. Friendly occupancy and treatment state travel with the existing roster updates.
- Releasing a soldier or restarting a mission clears the old camera, player control and roster references. The parked aircraft retains its firing interlock until you release the trigger.
- Added a live tracking cue to launcher sights. A nearby AI aircraft keeps detailed physics briefly if you exit a soldier's view just as their Stinger reaches it. This prevents an impact and a camera-driven physics change from replacing the same aircraft part in one frame.
- A disabled transport clears its occupied seats and medical cases. A canceled hoist cannot award evacuation credit. A disconnected pilot can still return to an intact aircraft.
- Enemy markers respect the same visibility limits for the host and guests. Delayed network updates retain the timing of a throw. Nearby medical markers use a grid to reduce overlap checks.
- Folded Javelins and Stingers on wounded soldiers follow the slope of the ground beside the leg.
- A team called to a pickup can still aid a teammate wounded on the approach. Assigned passengers keep their seats and medics still wait for danger to pass.
- Releasing Fire on the same frame as an unavailable soldier switch stops firing immediately. A guest waiting for local target identification sees **TRACK PENDING**.
- A guest recovering from a brief faction link interruption can request the roster again. The sight prompts you to release Fire after a gap in controls. A fresh press resumes firing.
- An AI signaler can cancel a pending throw if a threat appears before release.
- Only active player views build first-person rigs. Marker effects use pooled objects and distance limits. Medic and signal decisions reuse the squad's threat information and run at intervals.

---

# Ground Zero Infantry + Little Owl v1.1.0.11

## Group targeting

On the **INF** map, select friendly infantry, ground vehicles or both. Choose **ATTACK** or **FIRE** and left-drag the orange box over up to 32 visible enemies. Release to split fire across those targets. For example, six armed vehicles facing three contacts will initially assign two vehicles to each.

- **ATTACK** gives the group a shared approach toward ground contacts. Vehicles spread out at the destination. If every target is airborne or at sea, units stay in place.
- **FIRE** keeps units in position. They can switch to another contact in the box if they lose their target. Range, line of sight, ammunition and weapon type still matter.

## Fixes since v1.1.0.7

- **Guest vehicle orders.** Players using INF from the cockpit can now direct friendly ground vehicles against air and ground contacts. Map orders stay separate from aircraft targeting. Guests also get route and target indicators.
- **Little Owl APKWS.** Fixed a multiplayer issue where firing as a guest spent a rocket without launching it.
- **Little Owl skids.** Upright sliding landings and rough touchdowns on terrain and decks are more forgiving for players. Hard impacts can still break the skids. Flight handling is unchanged.
- **Lobby browser.** The browser hides stale listings and waits for Steam to confirm matching game, Blueprinter, blueprint and Ground Zero build information. Other plugins can differ. This check uses lobby metadata only. Private invites and password checks still work as before. **Dedicated servers without a Ground Zero build tag stay hidden.**

**Multiplayer is VERY EXPERIMENTAL.** The host and every guest need the same v1.1.0.11 build. The APKWS fix was confirmed in multiplayer. The order, skid and browser changes passed local checks. A full two-PC playtest of this exact release is still pending. Please [report issues](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues/new?template=bug-report.yml) with the steps to reproduce, who hosted and what each player saw.

[Download v1.1.0.11](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.1.0.11) · [Compare with v1.1.0.7](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/compare/v1.1.0.7...v1.1.0.11)

# Ground Zero Infantry + Little Owl v1.1.0.7

## Mission Editor infantry placement

**We found and patched the exact cause of the Mission Editor placement bug.** After **Play → Return to Editor**, troops you had already placed were still visible, but selecting another soldier or squad showed only a circle. Clicking placed nothing.

The editor kept its infantry list between sessions. When Play started, the mod deleted the unit definitions that list still referenced. Existing troops loaded from the mission, but the placement tool had no model to preview or place.

The fix keeps those definitions alive and refreshes their preview models each time the editor opens. You can keep editing the same mission without restarting the game or replacing existing troops.

We reproduced the failure on v1.1.0.6 and verified the fix across two Play → Return cycles. Checks covered all 12 infantry types, single clicks, repeated placement, saving and reopening, and the earlier MSV flatbed issue.

**Multiplayer is VERY EXPERIMENTAL.** The host and all players need the same v1.1.0.7 build.

[Download v1.1.0.7](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.1.0.7) · [Compare with v1.1.0.6](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/compare/v1.1.0.6...v1.1.0.7)

---

# Ground Zero Infantry + Little Owl v1.1.0.6

> [!WARNING]
> **Multiplayer is VERY EXPERIMENTAL. Expect bugs.** Start with a friend and back up your missions. [Report issues here](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues/new?template=bug-report.yml) so we can reproduce and fix them. Tell us who hosted, which factions you chose and what each player saw.

## Play together over Steam

- Host a mission from **Multiplayer → Create New Lobby**. Join the same faction to share command of friendly squads or take opposite sides. The host runs infantry AI, combat, passenger assignments and objective progress.
- Give teams separate orders on the INF map. When both players order the same team, the last order accepted by the host takes effect. Enemy squads cannot receive your orders.
- Coordinate vehicle pickups, AI helicopter landings and escorts, rappelling, C-75 drops, beach landings and Little Owl rescues. Passengers keep their equipment and ammunition when changing rides.
- Rejoin a running game and recover the current squads, orders, passengers and rescue status. Both players need the **same release ZIP**.

## Fixes in this update

- **Mission Editor** — Placing infantry could show an MSV flatbed. All 12 infantry types now use dedicated previews that keep the truck mesh out, even after the editor refreshes visibility. The ordinary MSV is still available.
- **Soldiers and equipment** — Fixed a material issue that could turn fallen soldiers pink after the other side lost contact. Corrected remote soldier positions, weapon effects and rope and parachute displays.
- **Boarding and deployment** — Fixed an inherited Fire input that could send Little Owl riders out on spawn. Corrected split-team labels and passenger state after reconnecting. Fixed stale cargo prompts and repeated freight after a vehicle had already unloaded.
- **Rescue and resupply** — Restored the Little Owl rescue count after reconnecting and checked that replenishing seated troops charges the AMMO truck only once for the same expenditure.

## What to expect

We tested two Windows PCs on the same network through Steam. Each hosted in turn. Both players joined from the in-game browser in separate tests, once with a password and once without. We also tested private passworded sessions. Dedicated servers, direct IP, large lobbies and high-latency play are unverified.

- A split team can lose its selection when it reunites after a reconnect. Click the combined team again.
- Vehicles and infantry can land far apart on a mixed C-75 drop. Allow time for the vehicle to reach the team or issue a movement order.

[Player guide](Guide.md#steam-multiplayer) · [Download v1.1.0.6](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.1.0.6)

---

# Ground Zero Infantry + Little Owl v1.1.0.5

**First public release · Single-player · Windows x64**

These notes cover changes since [v1.1.0.4-beta.1](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.1.0.4-beta.1). The [installation instructions](README.md#install) and [player guide](Guide.md) cover the combined package.

## Fly an extraction yourself

- The AH-16N Little Owl now carries Ground Zero infantry in place of its separate squad. The staffed **8 INF · Ground Zero** load starts with two Javelin and two Stinger operators. Only exposed Owl gunners with the right launcher can fire Stingers in flight. Passengers inside the Ibis, Tarantula and Mercator keep launchers stowed.
- Added **Cabin → Empty troop benches** to start with eight seats and no passengers. The load has its own saved selection and starts without passenger mass or capture strength. Plain **Empty** removes the benches. The rescue basket remains a separate option.
- With no riders, land, stop, select **SQUAD** on the Owl or the empty cargo station on the Ibis or Tarantula, then tap **Fire**. This calls eligible friendly teams within 100 m, including soldiers placed in the editor or deployed by another vehicle. Holding that same press cannot immediately unload a new arrival.
- Added **INF → HELI → MY HELI** with **AUTO PICKUP** and **BOARD SELECTED**. Check the counts for riders aboard, open seats and pending boarding. **AI** switches to orders for AI pilots. **MINE** returns to your helicopter. The prompt to select an AI helicopter appears only on the AI page.
- Added **Toggle Infantry Menu** under **Controls → Edit Bindings**. It starts unbound. From flight it opens the map and infantry panel together. When the map is already open it toggles only the panel.

## Build a mission

- Place individual riflemen, automatic riflemen, marksmen, grenadiers, Javelin and Stinger operators, two-person heavy machine gun or 20 mm crews, or formations of **4, 8, 16 or 32**.
- Choose BDF or PALA. Opposing teams can engage each other. PALA troops wear the same uniform style with charcoal fabric and subdued red accents.
- Choose Mixed, Rifle, Assault, Anti-armor, Air defense or Fire support, then change individual roles within a team. Weapon crews occupy two slots.
- Added **Hold position**, **Move**, **Defend area**, **Attack point**, **Attack unit** and **Capture** for soldiers and groups. Click the terrain, a named enemy or a capture zone. Capture orders wait for ownership before continuing. Holding preserves the route and allows a defensive response.
- Saved orders retain their positions and targets after reopening a mission. Attack orders can refer to a named unit that spawns later. Supported ground vehicles use their waypoint orders.
- Added named soldiers and groups as **Destroy** objective targets. A group counts when its last surviving member dies. Boarding a transport leaves the objective active.
- Set an aircraft delivery position by clicking in the world. Give passengers a separate order and destination for after they get out. Helicopters can land or rappel. The Ibis, Tarantula and C-75 can airdrop. The C-75 can also deliver at an airfield.

## Load troops and cargo

- Moved supported transport passenger settings into the loadout or cargo controls. Open **Cargo Bay → Manage Cargo → Ground Zero Infantry** on the Ibis, Tarantula and Mercator. Use **Cabin** on the Owl and **Manage Cargo** for supported ground transports and landing craft.
- Removed the redundant Infantry selector and stock squad choices from single-player loadouts and the editor. The main cargo picker shows one configurable Ground Zero entry. Expanded lists identify the aircraft, headcount, role and launcher option.
- Changing or removing a squad preserves compatible freight. Conflicting equipment requires confirmation before replacement. The picker keeps a valid selection after removal. Deck space and weight are checked separately.
- Shortened the in-flight labels to keep the role and launcher indicator inside the cargo box. **16 INF AIR+** means 16 troops with the Air cover preset and launchers. **MIX** means Mixed and **GND** means Ground heavy.
- Ordinary AI traffic and vehicles leaving depots continue to spawn without extra infantry. Player loadouts and explicit mission assignments decide who starts aboard.

## Command AI helicopters

- Use **INF → HELI** to select a friendly pilot. Choose **AUTO** and mark a pickup site, or choose **LAND** and use **BOARD** to decide who gets in. **DROP** can queue the onward destination while pickup is underway. **RELEASE** ends the assignment when the ramp is clear.
- **AUTO** calls eligible nearby teams during the approach. **LAND** calls only teams selected when the site is set. They wait outside the landing area until boarding. The aircraft keeps existing passengers, unloads equipment or vehicle cargo on the ground and fills free seats. Automatic pickup can retry one interrupted reservation.
- After automatic boarding finishes, the pilot gives you **30 seconds** to issue another order. Without one, the pilot looks for a clear landing about **600 m** from a reachable enemy objective, with alternatives at 550 and 650 m. A queued drop takes priority. Manual **LAND** waits for instructions.
- Troops follow their assigned order after delivery. Without one they advance toward a reachable enemy objective or defend locally if no objective is available.
- **ESCORT** assigns a suitably armed helicopter to a friendly team or ground vehicle. The pilot follows the unit and can engage known threats nearby, subject to safety and fuel.
- Right-drag pans the INF map while keeping the camera still and preserving the pending order. A short right-click cancels. A small **LZ** marker clears on arrival or release.

## Preserve survivors and equipment

- Friendly survivors from several teams can share a vehicle or aircraft. They retain their team identity, equipment, health, remaining rounds and recovered launchers. Orders to one team stay with that team.
- Automatic pickup favors whole teams before filling spare seats. When space runs out, eligible riders can split into **A** and **B** elements. Crews stay together. The part left behind can receive independent orders. Bring the parts close together and let both hold or settle at the same Move point to regroup.
- Revised passenger reservations, interrupted boarding and reboarding to avoid duplicate seats and leftover passenger mass. Teams can board again and deploy from another carrier.
- Friendly **AMMO** trucks can resupply riders in stopped ground transports and landed aircraft. Launcher rounds take priority over small arms. Stock and funds are charged for the ammunition actually supplied. Moving away interrupts service.

## Landing, movement and visual fixes

- Landing checks preserve roof height and look for space on the selected roof. Ground sites can use nearby alternatives. Checks account for rotor space and obstacles without counting the aircraft’s own attached guns or ECM pods. A blocked set of saved sites leaves riders aboard.
- Adjusted AI Little Owl braking and final approach. Improved skid support detection during boarding so a brief weight shift is less likely to interrupt the entire pickup. Player flight controls are unchanged.
- Revised C-75 airfield rollout, ramp timing and passenger clearance. Improved spacing around the Tarantula ramp and Little Owl skids. Ibis and Tarantula passengers approach around the hull and form a narrower boarding line.
- Cabin seats follow the moving floor. Adjusted seating, feet, carried equipment and mixed freight spacing to reduce overlap, boots protruding through the Ibis floor, launcher tips through vehicle roofs and panels sticking through vehicle sides.
- Defenders settle at their posts with less circling and repeated turning. Scouts sometimes raise binoculars. Troops assigned to defend near a Tarantula exit clear the sides of the ramp before taking positions.

## Performance and compatibility

- The editor checks landing sites when you assign them and saves alternatives. Live map orders check the requested site when clicked. A short traffic check can redirect the pilot if the approach becomes blocked.
- Distant occupants of closed cabins reuse their seated pose until needed. The Owl’s exposed gunners remain active. Player pickup searches run on command. Pickup controls are created when a pilot opens the helicopter page. Passenger resupply checks run at intervals while stopped.
- Keep a backup when loading older missions. Reassign stock troop slots in the main bay and set both rooftop positions again if necessary. Disable standalone Little Owl before loading the combined release.
- Blocked routes, crowded cover and difficult terrain can still delay movement or prevent a delivery. Large battles remain demanding. Version 1.1.0.5 supports single-player only.

[Download v1.1.0.5](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.1.0.5) · [Full source comparison](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/compare/v1.1.0.4-beta.1...v1.1.0.5) · [Report an issue](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues/new?template=bug-report.yml)
