# Ground Zero Infantry + Little Owl

**v1.2.0.28 · Single-player and experimental Steam multiplayer** · [Installation and rollback](README.md#install) · [Little Owl pilot notes](Pilot-notes.txt)

> [!WARNING]
> **Steam multiplayer is experimental.** Expect bugs and possible disconnects. Back up your missions and start with two players. Everyone needs the **exact same Ground Zero build**, even if both copies say v1.2.0.28. [Check your builds before joining](#steam-multiplayer).

The Little Owl, Ibis, Tarantula and C-75 Mercator all carry Ground Zero troops. The same people can leave an aircraft, fight, board a ground vehicle and return to a helicopter. Ordinary AI traffic and vehicles leaving a depot start without these passengers. Your existing player loadout controls still apply.

[Deploy](#deploy-from-a-base) · [Copilot](#pilot-and-copilot-seats) · [Rearm](#rearm-an-aircraft-on-foot) · [Vehicles](#drive-and-crew-ground-vehicles) · [FOBs](#forward-bases-and-supply) · [Gunship](#gunship-support) · [Host settings](#automatic-fob-units)

[Field controls](#field-controls) · [Quick orders](#quick-orders) · [Steam multiplayer](#steam-multiplayer) · [First flight](#first-flight) · [C-75 Owl launch](#launch-a-little-owl-from-a-c-75) · [Mission Editor](#set-up-infantry-in-the-mission-editor) · [Aircraft loads](#build-a-manifest) · [Orders](#direct-teams-and-ground-vehicles) · [My helicopter](#pick-up-troops-in-your-helicopter) · [AI airlift](#call-an-ai-helicopter) · [Ground transport](#ground-transport) · [Troubleshooting](#troubleshooting)

## Deploy from a base

Select a friendly base on the spawn map. **Pilot** opens the aircraft loadout. **Infantry** lets you choose a soldier and customize a kit. **Ground vehicles** opens the motor pool. If a vehicle cannot deploy, check the depot, staffing, supply level and clearance in front of the bay.

On the Pilot screen, enable **Infantry kit** above **Livery**. Select your weapon, launcher, signals and smoke color. Once landed and stopped, press **F** at the disembark prompt. You keep the same soldier and gear when you get back in and step out again.

- **After a rollover**, wait until the helicopter stops sliding and rotating. A surviving pilot with an infantry kit can press **F** to step onto clear, dry ground. Boarding and rearming still require a normally parked aircraft. If the way out is blocked, use the aircraft’s **Eject** control.
- **Clearing a target on foot** — Open the full map with the **INF** orders panel closed. Click the marked unit again to remove its marker. **Shift-click** adds or removes one unit at a time. Use **Cancel** on the full map to clear the selection. With the map closed, **Backspace** leaves your soldier by default.
- **Spawning another aircraft** returns your previous soldier to the original squad under AI control. Cancelling the spawn leaves you in control.
- **Eject on foot** kills your soldier. Select a friendly base on the map to choose a new role. After aircraft ejection, all three role tabs and the pilot’s kit selector are available again.

## Pilot and copilot seats

Approach a stopped, friendly aircraft on foot and look at the cockpit. Check the seat name in the prompt. Use **J** to cycle between available roles and **F** to enter. Use **B** for a troop seat. To crew an aircraft together, approach an available two-seat aircraft on foot and take separate seats before takeoff.

The copilot operates the observation display while the pilot flies and fires. A single-seat aircraft has no copilot position. If you spawned as the Little Owl pilot with a kit, you can disembark and choose the vacant copilot seat on your own parked Owl. The engine stays off until you return to the pilot seat.

| Copilot action | Default |
| --- | --- |
| Slew the sensor | Move the mouse |
| Track a point or target, or release the track | Left click |
| Toggle the laser | Right click. Check for **LASE** on the display. |
| Cycle zoom | **V** |
| Look around the cockpit | Hold **Left Alt** |
| Raise or lower the display | **H**. Stowing the display turns off the laser. |
| Leave the seat | **F** after landing and stopping |

## Rearm an aircraft on foot

1. Park within range of a stocked friendly **munitions truck** or **munitions bunker**. Range is measured from the aircraft. Standard bunkers serve aircraft within **300 m**.
2. On foot, face the fuselage, a pylon or the ramp of your aircraft or an unclaimed friendly aircraft. Press **K** when **Loadout** appears.
3. Compare **Fitted** and **Selected**. Pick a station to preview compatible stores on the aircraft. Set fuel and check mass, available stock and the charge or credit at the game’s munitions prices.
4. **Reset** restores the preview. **Cancel** leaves the aircraft unchanged. **Apply** checks access, stock, cost and troop clearance again.

An amber overweight warning still allows a compatible fit. Stores that would obstruct passengers remain unavailable. Changing fuel alone leaves the racks untouched. If the aircraft or supply changes while you edit, check the current fit before trying again.

The Little Owl’s GAU-19 carries **600 rounds per gun**, or **1,200** for both. The extra ammunition counts toward weight and cost. Its skids are more forgiving on upright touchdowns and controlled slides. High descent rates and angled impacts can still break them.

## Drive and crew ground vehicles

Face the door and check the prompt. Use **F** to enter or leave a crew position and **J** to change seats when available. A vehicle’s layout determines whether you can take a driver, gunner, observer or passenger position.

- **Driver.** Steer with **WASD**. If the turret is free, hold **right mouse** to aim it while driving and use **left mouse** to fire. Release right mouse to return to the road. Press **V** in the sight to cycle zoom. A seated gunner has priority. If the JLTV shows **GUN DAMAGED**, you can still check an attached sight. The gun cannot fire while disabled. After a full repair, release and press Fire again.
- **Gunner.** Aim with the mouse or use **W/S** for elevation and **A/D** to traverse. Press **V** for zoom and **R** or **Tab** to change weapon stations where available. Switching seats preserves reload time.
- **JLTV.** The truck can reach **80 mph** on level pavement and grass. It turns more tightly at low speed. Slopes, obstacles, braking and loss of wheel contact still affect speed.

## Forward bases and supply

Press **F8** to open the Command map. Select teams on the left, preview orders on the map and manage field support on the right. The compact **INF** panel also remains available. Select **New FOB**, check the footprint and confirm **Build** for manual placement.

Engineer teams can build at captured objectives. On a base you already hold, leave eligible troops available to work. A staffed supply yard produces stock. Use it for construction, repairs, vehicles, defenses and support missions. A command post alone produces no supplies. Damaged facilities lose their own services until repaired.

Use **By truck** or **By heli** for deliveries. Helicopters need working pads. Trucks yield to workers, check for a clear return route and can unload near the command post if the direct approach is blocked. New automatic sites allow extra space near walls.

A destroyed delivery gives the destination no credit. A persistently stuck truck can be retired after rerouting fails. The destination can retry a lost automatic delivery after 30 seconds of game time if it still needs supplies and has crew, stock, a route and room under the automatic limit.

### Gunship support

- **Command map.** Press **F8**, choose **Gunship support**, click a point on land and confirm **Call gunship**.
- **On foot.** Open **Quick Orders → Support → Gunship**. Aim at visible ground within 4.5 km. Left click to confirm or right click to cancel.

A staffed friendly site needs a working helipad, clear departure space, **72 supplies and two crew**. One mission per team can be active. The VL-49 Tarantula looks for reported hostile vehicles, parked aircraft and armed buildings inside a circle **one nautical mile across**. The crew can engage from outside that circle. Marking empty ground does not trigger a bombing run.

### Automatic FOB units

In single-player or as host, open **Command → Field Support → CALL → Automatic FOB units** or **INF → FOB → CALL → FOB AI**. The arrows change the setting by eight. Hold **Shift** for steps of one. Joining players use the host’s setting.

On a dedicated server, start the mod once to create `BepInEx/config/local.littleowl.flightdeck.cfg`. Stop the server, edit the existing entry under **[FOB]** and restart. This example allows 16 live automatic units across the mission.

```ini
[FOB]
MaxAutonomousUnits = 16
```

| Value | Effect |
| --- | --- |
| `-1` | Default. No additional cap on automatic dispatches. |
| `0` | Pause new automatic dispatches. Existing units stay in play. |
| Positive whole number | Share that many slots across all bases and factions. |

An automatic engineer flight needs **nine free slots** for the aircraft and eight engineers. A limit of eight keeps the flight waiting. Automatic defenses, follow-up transports and supply vehicles share the pool. Losses free slots. Lowering the cap leaves current units in place.

**Personal deployments, player-carried or dropped troops and manual orders** such as Assault, Airdrop and Gunship use no automatic slots. They still need the normal supplies, crew and launch space.

## Field controls

To take over an existing soldier, open the full map before spawning or with your aircraft parked, select **one friendly team on foot** under **INF** and choose **FPS**. Pick an available soldier. Use the mouse to look, **WASD** to move, **Tab** to switch soldiers and **Backspace** to hand control back to the AI.

Equipment numbers follow the items you carry. Check the on-screen gear row after a loadout change or when an item runs out. [Equipment order and keys](Docs/First-person.md#mouse-and-keyboard-defaults)

| Task | Default controls |
| --- | --- |
| [Fight on foot](Docs/First-person.md) | Hold **Left Shift** to sprint forward. Press **C** to crouch or **Z** to go prone. Hold right mouse to aim, left mouse to fire. **R** reloads. **1** selects your primary weapon. |
| Give [quick orders](#quick-orders) | Press **Backquote**, scroll or press **1–5** to choose a squad, then choose an order. Confirm a ground destination when prompted. |
| [Ride with the squad](Docs/First-person.md#ride-with-the-squad) | Approach a stopped friendly vehicle and press **B** at **BOARD**. Use **B** again to dismount at a stop or descend when **FAST ROPE** appears. On a C-75 parachute drop, wait for the pilot to dispatch your team. |
| Use a Stinger | On foot or in a Little Owl gunner seat, press **2** as a Stinger operator. Aim at an identified hostile aircraft, outboard if seated. Wait for **LOCK**, then hold **Fire**. Player range is **3 NM**. AI range is **2 NM**. |
| [Crew an Ibis door gun](Docs/Door-guns.md) | The pilot fits window guns and chooses **INF → CREW → OPEN SEATS**. A teammate can **JOIN** a free side under **CREW**. As a passenger, press **J** to switch to a free gun and again to return. **R** reloads a partial belt. |
| [Give first aid](Docs/Medical.md) | Pick a **+ MED** soldier and equip the medical kit from the gear row. Move within **1.55 m** of a wounded friendly. Hold **G** to drag them to cover, then release. Stand still and hold **Fire** for **4.8 seconds** until **STABLE**. Evacuate to a friendly land base. |
| [Signal at night](Docs/Signals.md) | Press **N** on foot to toggle night vision and see friendly laser beams and IR flashes. Choose smoke, an IR strobe or a chem light from the gear row. Press **Fire** to throw. |

### Guide a pilot with a laser

1. **Observer** — Equip the designator, hold **Aim** and use **V** to zoom. Tap **Semicolon** to choose a code from **1–4**. Tell the pilot your code.
2. **Pilot** — Select a laser-guided weapon and tap **Semicolon** to match the code. The receiver starts at **OFF** and cycles back to **OFF** after 4. The Owl keeps its two onboard channels alongside friendly marks.
3. **Observer** — Hold **Aim** and **Fire** together and sweep over up to three visible, identified enemies within **4.5 km**, including soldiers on foot. Keep both buttons held until impact. Cover can break an individual mark. Releasing either button clears all your marks.

For [remote designation](Docs/Signals.md#use-the-phone-and-tripod), equip the designator on level ground, hold **F** and release when the tripod outline turns white. Use the phone from up to **120 m** away. Return within **2.3 m**, lower the phone and tap **F** to pack up.

## Choose your bindings

Open **Controls → Edit Bindings** to change **INF** actions. Choose **INF · Command map** to rebind **F8** or **INF · Quick orders** for the squad wheel. **Flight · Raise / lower copilot MFD** defaults to **H**. The two pilot overrides below start unbound. Leave them empty to share your infantry shortcuts, or assign a separate key or controller button for either action.

| Action | Default key | Shared binding | Pilot override |
| --- | --- | --- | --- |
| Open the [order wheel](#quick-orders) | Hold **Backquote** | **INF · Quick orders** | **Flight · Quick orders** |
| Cycle the [laser code](Docs/Signals.md#share-a-laser-code) | Tap **Semicolon** | **INF · Laser code** | **Flight · Laser code** |

A pilot override applies to that action across all your flight controls. If you want both a keyboard key and a stick button in flight, bind both to the **Flight** action. Clear all its assignments to use the shared binding again. Clearing the **INF** binding restores the default key. The INF map always uses **INF · Quick orders**.

If an active game binding already uses the same input in flight, the game action takes priority. For example, if you use **Semicolon** for radar, leave radar as it is and assign **Flight · Laser code** to a free button. Use separate inputs for the two pilot actions. On the INF map, choose a free **INF · Quick orders** binding if an existing action blocks the wheel.

## Steam multiplayer

1. **Both players** install the same combined release ZIP, game build, Blueprinter version and aircraft files. Remove the standalone Owl and older copies. Compare the ID after `Ground Zero session build` in each BepInEx log. If the IDs differ, reinstall from the same ZIP. A local compilation can have a different ID even when the version number matches.
2. **Host** opens **Multiplayer → Create New Lobby**, chooses a multiplayer mission and sets the player limit. Start with two. A public lobby appears in search, even with a password. Anyone can attempt to join an unlocked public lobby.
3. **Guest** opens **Multiplayer**, sets Server Type to **Hosted**, Max Distance to **Global** and Mission Type to **All**. Turn off **Hide Requires Password**, enter the lobby name and press **Refresh**. Select the row, click **Join** and supply the password if prompted.
4. **For an invitation-only game**, set the lobby to **Private** and invite your teammate through Steam. These lobbies stay out of the public list. The Steam overlay invitation screen remains unverified.

If a public lobby is missing, clear the search and check the filters, available seats, installed versions and whether the host is on your in-game block list. The game hides lobbies from blocked hosts. The browser compares the lobby’s advertised game and Blueprinter version, blueprint signature and Ground Zero build. A lobby may take a moment to appear while Steam supplies that information. Other plugins can differ. The filter uses lobby metadata and does not inspect anyone’s computer. Listings without a matching Ground Zero build tag stay hidden. For a dedicated game, switch the browser to dedicated servers and check that the server is running the same release. Private invitations still use the usual join checks.

### Shared orders and reconnects

Each player controls their own aircraft and map selection. Teammates can command the same friendly units. The last order the host accepts for a team wins. If you need to move different elements, select different teams. Select every team aboard before ordering a shared vehicle to drive. A split such as **01A** and **01B** can receive separate orders.

If the guest disconnects, keep the host running. Rejoin the same mission and wait for the faction, roster and aircraft to appear. Reselect a reunited team if its highlight disappears. Enemy contacts can disappear when your faction loses sight of them.

Two-player tests on earlier builds covered hosted lobbies and private dedicated sessions. The final v1.2.0.28 checks were single-player. Larger groups, direct IP and high latency remain unverified. When [reporting an issue](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues/new?template=bug-report.yml), include who hosted, the factions and what each player saw. Omit passwords, Steam IDs and personal file paths.

## First flight

1. In a local single-player mission, select the **UH-90 Ibis**. Choose **Custom Cargo** in the main bay, open **Manage Cargo** and select **Ground Zero Infantry**. Try **4** people, **Mixed**, **Standard**. Check the price, weight and remaining space, then add the troops and buy the aircraft. If an older preset had a squad in a separate Ibis slot, that slot opens empty. Select the squad in the main bay.
2. Pick a land objective. Select the cargo station, take the safety off and fly a steady pass above clear ground. For a first test, leave plenty of altitude and use a gentle bank.
3. Tap **Fire**. The ramp opens, the team gets up and the jump begins when the path clears. On the ground, stop on a flat surface before giving the same command. The team walks out.
4. Open the map's **INF** page. Select a team, press **MOVE**, then click dry ground. To recover the team yourself, land the Ibis, come to a stop and select the team. Open **HELI → MY HELI**, then press **BOARD SELECTED**. Wait for **Secured**. A second drop uses the survivors and their remaining equipment.

## Launch a Little Owl from a C-75

1. **C-75 pilot** — Open **Manage Cargo → Ground Zero Infantry** in the main bay. Toggle **Little Owl ON**, choose **8, 16, 24 or 32** troops and add the load. The folded Owl occupies the rear of the bay.
2. **C-75 pilot** — Open **INF → CREW → OPEN SEATS**. Wait for **CREWED** before dispatch.
3. **Owl pilot** — Join the same faction. Before spawning an aircraft, open **INF → CREW** and select **JOIN** beside **C-75 / LITTLE OWL**. Your rank and the mission must allow the Owl. Leave any infantry or door gun position first. **Backspace** leaves the stowed seat before dispatch.
4. **C-75 pilot** — Fly straight and level above **120 m radar altitude** at **45–98 m/s** airspeed. Select the cargo station, take the safety off and tap **Fire** in **Deploy**. Hold steady while the ramp opens and the Owl rolls out. If launch pauses, check the altitude, speed and bank cues.
5. **Owl pilot** — Wait for the Owl to clear the ramp and unfold. Normal flight controls take over. Release any held fire or countermeasure buttons before pressing them again.
6. **C-75 pilot** — The troops are still aboard. When the [parachute pass](#parachute-pass) is safe, press **Fire** again to dispatch them.

## Set up infantry in the Mission Editor

### Place infantry on foot

1. In the unit list, look for entries beginning with **Infantry -**. Choose a rifleman, automatic rifle, marksman, grenadier, Javelin or Stinger operator. **Heavy MG** and **20 mm** place two-person crews.
2. For a larger formation choose **Fireteam (4)**, **Squad (8)**, **Section (16)** or **Platoon (32)**. Pick **Faction**. PALA uses dark fabric with subdued red details.
3. Pick a preset, then use the team and member dropdowns to change individual roles. The presets are Mixed, Rifle, Assault, Anti-armor, Air defense and Fire support. Assign a weapon crew only where the pair fits.
4. Use **Orders** in the unit panel below **Faction**. Choose **Move**, **Defend area** or **Attack point**, then click the ground. Click **Set Position** to change it. **Esc** cancels a pending click.
5. For **Attack unit**, click the enemy or choose its unique name. For **Capture**, click inside the base’s capture zone. The base name appears on the button. Clicking outside a capture zone leaves the picker active.
6. These controls edit the first **Unit Spawn** waypoint. Add waypoints below for a longer route. A capture order waits for ownership before continuing. **Hold position** keeps the unit at its post and leaves its route saved. Clear the native Hold Position toggle to resume a saved route. Supported ground vehicles keep their waypoint orders.
7. To make a mission objective, add a **Destroy** objective and choose the named placement. For one soldier it completes when that soldier dies. For a group it waits for the last survivor. Boarding a vehicle does not count as a kill.

Save, reopen and check the selected units and their orders. Test the mission in single-player with the same mod build.

### Assign passengers

Select a transport in the mission editor. Passenger controls are part of its loadout or cargo section.

- **Ibis, Tarantula and C-75 Mercator** — Open **Cargo Bay → Manage Cargo** in the main bay. Select **Ground Zero Infantry** in the cargo list. Choose the headcount, role and launcher option, then press **Add**. You can change the team or remove it while keeping compatible freight. If a station conflicts, review the list before pressing **Replace**. **Cancel** keeps the original load. Clear occupied split cargo bays before switching to the full bay.
- **Little Owl** — Under **Cabin**, choose **8 INF · Ground Zero**. If outboard stores block the benches, review the **Fit** prompt first. The initial eight include two Javelin and two Stinger operators. **Empty troop benches** fits eight seats for recovery with nobody aboard. **Empty** removes the benches.
- **Landing craft** — Open **Manage Cargo**. Select a four-person infantry team and press **Add**. Use **+** and **−** to adjust the number of teams. Leave room for any vehicles you want to bring.
- **Ground transports** — Open **Cargo Bay → Manage Cargo**. Choose a headcount and equipment. **None** removes the passengers. Seats depend on the chassis. When editing multiple vehicles, the list shows only counts they can all carry.

On aircraft and landing craft, look for **INF · Orders** after you add troops. Set the delivery mode where available and choose the order for the team after unloading. When updating an older mission that used a stock infantry station, use the main bay to assign Ground Zero troops and save a separate copy.

For a ground transport or landing craft to choose an objective on its own, leave **Hold Position** off and the waypoint list empty. A loaded vehicle uses the game’s driver or sea lanes. A ground squad can finish on foot. A safe route and an available hostile objective are required. Aircraft use their pilot and mission instructions. In a player aircraft, you still control the release.

Save a separate copy of a mission that uses these loads. Play it with this version of Little Owl installed. The assignments are stored in the mission and require the mod to interpret them.

### Set an AI delivery

Choose passengers first. Leave **AI · Automatic** for normal mission behavior or choose a delivery mode.

| Delivery | Where to set the position |
| --- | --- |
| Land at zone | Click **Set Position**, then click clear, level ground or a broad, flat roof for the Little Owl, Ibis or Tarantula. |
| Rappel instead of landing | Check this option under **Land at zone** to hover and use ropes. Leave space on the ground for the team. |
| Airdrop | Choose an open drop area for the Ibis, Tarantula or Mercator. Allow room for the approach and drift. |
| Land at airfield | Choose a suitable airfield for the Mercator. Leave the runway clear. |

For a **rooftop defense**, select **Land at zone** and click **Set Position**, then click the roof itself. Check the **Roof** coordinates and height. Set **After landing** to **Defend**, click **Troops** and click the same roof. Press **Esc** to cancel a placement. To change a roof, click its coordinates again.

The editor checks the landing area, including clearance around the rotor. If the roof is obstructed, it looks for a clear spot on the same roof. Choose another point if it cannot find one. **Older saves** may have stored a nearby street as the landing site. Set both points again and save a new copy.

For a ground landing, the editor checks the requested helicopter site and looks for a usable alternative within 360 m. Review the accepted position before saving. If you see **Check site**, pick the position again. The pilot can switch to another saved site if traffic moves in. If all saved sites are blocked, the pilot cancels the delivery and keeps the passengers aboard. This also applies to rappelling.

Use **After landing** and the troop position or target controls to direct the passengers once they get out. This is separate from the aircraft's destination. A player pilot still controls when to release.

## Build a manifest

| Aircraft | Available headcounts | Air cover configuration |
| --- | --- | --- |
| UH-90 Ibis | 4, 8, 12 | Heavy machine guns |
| VL-49 Tarantula | 8, 12, 16, 24 | Heavy machine gun and two-person mobile cannon crews |
| C-75 Mercator | 8, 16, 24, 32, 48, 64 · [With Little Owl](#launch-a-little-owl-from-a-c-75) up to 32 | Heavy machine gun and two-person mobile cannon crews |

The Ibis can also pick up as many as four troops in an available **rear small cargo bay** by the ramp. The forward small bay has no boarding aisle. The table above describes the main bay.

The stock cargo menu shows **Ground Zero Infantry** once. Select it to choose headcount, role and launchers. A list that exposes individual presets can show labels such as **8 INF · Mixed + AT/AA · C-75**. Use a preset for the aircraft you selected. Only one troop load fits at a time. You can still add compatible freight if space and weight allow.

To carry a team **inside a vehicle**, select the vehicle in the aircraft’s cargo list. In **PASSENGERS**, choose the number of occupied seats, team type and equipment before adding it. **Empty** is the default. Each addition applies to that vehicle alone. The load includes passenger weight. A vehicle with passengers still needs a parachute for airborne delivery. The team stays aboard until ordered out or until its mounted order calls for a dismount.

In flight, the compact cargo label shows the headcount and role. **MIX** means Mixed, **GND** means Ground heavy and **AIR** means Air cover. A **+** means the team has the launcher kit. For example, **16 INF AIR+** is a 16-person air cover load with launchers.

The label describes a loadout. Two aircraft can use the same one. On the **INF** map, find the numbered teams. A team that splits during pickup gets **A** and **B** suffixes until it regroups.

Only the Little Owl's outside gunners fire Stingers while riding. Each gunner covers their own side. Passengers in the Ibis, Tarantula and Mercator keep their launchers stowed.

To rearm passengers, stop the vehicle or land the aircraft within range of a friendly **AMMO** truck. Leave the passengers aboard and allow a few seconds for service. The truck supplies launcher rounds first, then small arms ammunition, subject to stock and available funds. Moving away interrupts service.

The cargo menu builds four-person teams. **Mixed** balances rifles, a grenade launcher and support weapons. **Ground heavy** adds grenadiers. **Air cover** gives more places to heavy weapons and their assistants. **Standard** keeps those weapons alone. The launcher option uses the existing Owl weapons and seats. Each eight-person section has **two Javelin operators and one Stinger operator**. A team of four, including the final four of a larger manifest, has **one of each**. Each operator starts with two shots. Check the weight and price again after changing the selection.

Space depends on the entire manifest. Read the fit message before buying. Use **Change manifest** to adjust the count and **Remove** to return to ordinary cargo. When supplies share the bay, unload the rear freight first. Each press handles the next item. Land if the game cannot drop that item from the air. Check the cargo cue before giving the troop command.

## Deploy and recover

These cargo controls apply to the Ibis, Tarantula and C-75. If the C-75 carries a [Little Owl](#launch-a-little-owl-from-a-c-75), launch it before deploying troops. The Little Owl uses **SQUAD** for its own passengers. See [pilot notes](Pilot-notes.txt) for dismount and rope cues.

| With the troop cargo station selected | Action |
| --- | --- |
| Tap Fire in Deploy | Send up to eight people from the current manifest. Repeat on another pass. |
| Hold Fire for more than 0.56 seconds | Queue everyone aboard for this pass. You can let go after the All teams cue. |
| Tap Fire while people are queued | Pause. A second tap continues. |
| Press Link Guns while paused | Cancel the queue and bring the people still aboard back to their seats. Jumpers who cleared the ramp continue. |
| Press Link Guns while idle | Cycle Deploy, Advance, Hold position, Recall to ramp and Use nearby transport. Fire sends the selected command. |

For a large drop, hold Fire on a steady forward pass. With more than eight aboard, the Mercator forms two moving lines and the Tarantula uses one. The next row starts standing while the row ahead walks, with a slight stagger between people. Slow flight, the narrower Ibis and ground unloading keep their normal spacing. Allow room for the jumpers to drift after they leave the ramp.

### Fast rope from a hover

On the **Ibis** or **Tarantula**, hover level over a clear patch of land and use **Deploy**. Start around 10–15 m above the ground. Below 31 m radar altitude the crew checks for a rope descent. The point that matters is the roller at the back of the aircraft. It needs 3.86–23.25 m of clearance, under 3.4 m/s of movement and under 1.75 m/s of vertical speed. Turning can move the roller faster than the cockpit. Follow the cue and keep the aircraft steady until everyone clears the line.

The line pays out behind the open ramp. People descend in sequence, step away and make room for the next person. Pause and cancel work on the queue. Wait for the rope to clear before moving off. The Mercator uses a ground exit or a parachute drop.

### Parachute pass

**The C-75 can drop troops away from capture points.** Select the troop cargo station, cycle to **Deploy** with **Link Guns** and tap **Fire** once. Allow time for the ramp to open and the team to reach it. A second tap while people are queued pauses the drop. Tap again to resume. **Continue** means the queue has restarted. A level pass at about 230 m radar altitude and 96 m/s worked in testing.

If the exit holds, read the short cue. The check uses the physical opening and projected path. For a jump it also checks radar altitude (at least 88 m), relative airspeed (at most 132 m/s), descent (at most 12 m/s), bank and rotation. A hill ahead or an obstruction can still delay release. On the ground, stop and level the aircraft with clear space behind it.

The cargo diagram shows the number of people followed by **INF**. For example, **8 INF** means eight soldiers. A vehicle in the same load gets a separate tile. The four-person squad symbol on the HUD identifies troop cargo at every squad size.

## Mixed vehicle and troop drops

The Ibis, Tarantula and Mercator can all unload on land. On level ground, stop and release the rear cargo first. Deploy the team and wait for everyone to clear the ramp. Move the empty aircraft clear when safe. The game holds ramp vehicles until the aircraft moves away.

On an airdrop, release the vehicles near the landing area and send the squad on the same pass. Vehicles dropped well ahead of the team may take time to catch up. The parachute symbol tells you whether the next item can drop in flight.

An eligible armed vehicle from the same load waits for a team on foot, then moves toward a position beside it. The vehicle keeps its usual weapon AI. It yields to friendly infantry and can stop if it cannot find a safe route. A direct vehicle order or hold takes precedence. Ordinary supply cargo stays under normal game control. The same escort behavior applies to mixed hovercraft landings.

## Beach landing

In the mission editor, select a landing hovercraft and open its inventory. Each infantry entry adds **four people**. Choose Mixed, Ground heavy or Air cover, with or without AT/AA. Combine entries to build the landing party. A clear deck holds up to **48**. The count next to each row is the number of people. The available space depends on deck length, weight and the other cargo already aboard.

Keep the bow facing a clear stretch of dry land. Stop with room for the ramp to open and use the craft’s normal cargo deployment order. Vehicles roll off first. Wait for the ramp cycle and allow the soldiers to clear the bow before getting underway. If the beach is too steep or the end of the ramp is over water, check the remaining inventory, reposition and deploy again. Keep a separate copy of any mission that uses these cargo entries.

## Direct teams and ground vehicles

### Quick orders

Hold **Quick orders** (default **Backquote**, below Esc on a US keyboard), move toward an order, then release. Release in the center to cancel. You can [choose separate pilot and infantry bindings](#choose-your-bindings).

* **Piloting** — Look at the destination and hold **Quick orders**. The center shows the team. Scroll to change teams, or release on **Next Team** to select without ordering. While the wheel is open, the view stays steady as you move the pointer and scroll. Your flight axes stay live. The wheel remembers your INF selection. Otherwise it picks the available team closest to the point in view, or to your aircraft if you are looking at the sky. Move and Defend use the original ground point. Attack uses a spotted enemy, an enemy objective or the aircraft’s selected hostile track. Hold stops the team.
* **On foot** — Scroll or press **1–5** to choose a squad on the left. Its callsign, green chevron or edge arrow identifies the selection. **Follow Me** and **Hold** act immediately. For **Move**, **Attack** or **Defend**, aim at dry ground within **400 m** and left click to confirm. Right click or Escape cancels. [More on squad selection](Docs/First-person.md#give-squad-orders)
* **On the INF map** — Select units first. Open the wheel over the intended destination or contact. Move, Attack, Hold, Defend, Ride or Unload, and Fire use the map’s usual selection and confirmation rules.

Open **INF** on the map. For a shortcut, open **Controls → Edit Bindings** and assign **Toggle Infantry Menu** to an unused key or button. It starts unbound. From flight the shortcut opens the map and infantry panel together. Press it again to return to flight. With the map already open the shortcut toggles just the infantry panel.

Click a team in the roster, its numbered badge, or a friendly vehicle square. Drag a box with the left button to select several teams and vehicles. Cyan squares are friendly, green outlines mark your selection and red diamonds mark enemy contacts. A badge such as **+3** represents three teams. Drag over it to select the whole stack, or click it repeatedly to cycle through the teams.

To select an AI helicopter from **INF**, click its icon or drag a box around just the helicopter. **HELI** opens with that pilot selected. Press **BACK** to return to the same infantry team. Mouse clicks on unit icons stay in **INF** while the panel is open. Close it to select aircraft weapon targets as usual.

**Shift-click** adds or removes one selection. **Shift-drag** adds a group. **ALL** selects every infantry team across roster pages. **CLEAR** clears the selection and leaves existing orders in force. **Right-drag** pans the map without moving the camera or losing a pending order. **Alt-drag** still works. Right-click cancels a pending order or a box in progress. Closing INF restores the regular aircraft map controls.

**Split fire across a group.** Select friendly infantry, vehicles or both. Choose **ATTACK** or **FIRE**, then hold the left mouse button and drag the orange box over up to 32 visible enemy contacts. Release to issue one group order. An empty box leaves your selection and order ready to try again.

**ATTACK** uses a shared approach near the center of the ground contacts, with separate stopping points for vehicles. **FIRE** keeps units in position. An attack containing only airborne or sea contacts also holds position. Units can switch priority to another tracked contact in the box without replanning the approach. When the last contact disappears, attacking infantry spread out to defend the marked area. Teams on **FIRE** stay put. With six armed vehicles and three contacts, two vehicles initially prioritize each contact. Range, ammunition, weapon type and sight lines still determine who can shoot.

**Click a red diamond to focus fire from here.** If markers overlap, use **FIRE** first to filter out friendlies, then check the contact and range with the arrows before pressing **CONFIRM**. The closest selected unit determines the displayed range. An accepted order sets a priority. A unit may wait for sight, range or a safe shot, or use a different weapon against an immediate threat. Choose **HOLD** to clear that priority.

| Order | What to select |
| --- | --- |
| MOVE | Dry ground. Vehicles use separate stopping points and the game's pathfinding. |
| ATTACK | A capturable base, a spotted ground contact or a group of contacts to approach. Airborne and sea contacts get fire priority from here. |
| FIRE | Click a hostile marker or drag across several. Dismounted troops and armed vehicles hold position and prioritize those contacts. |
| DEFEND | Ground for the group to hold after arrival |
| HOLD | No second click. The team stops where it is. |
| PICKUP | Click or drag over a friendly landed aircraft with troop seats. If several overlap, use the arrows to choose one and confirm. |
| RIDE | Click or drag over a parked APC or truck. Check its name and free seats, then press **CONFIRM**. The button changes to UNLOAD when the selected teams have a carrier. |

For **PICKUP** or **RIDE**, select just the infantry first. Command an occupied vehicle through its passengers. Select all teams to move a shared carrier. Check the available passenger places before confirming. Check the accepted count after a group order. A blocked route or a vehicle in the middle of a bridge can prevent a vehicle order. Embarked infantry normally dismount to fight. A Stinger operator on a Little Owl gunner seat can engage aircraft in flight.

### Recover survivors from more than one team

On **INF**, select the teams on foot. Use **PICKUP** for a compatible landed aircraft with a troop deck, or **RIDE** for a friendly ground vehicle. Select only teams on foot before arming either order. If the box misses the carrier, the order stays active so you can try again. Keep the sides and ramp clear. Let everyone finish boarding before moving off. If a stopped APC shows **Exit blocked**, move it a few metres away from the obstacle, leave space behind its ramp and issue **Unload** again. An aircraft unloading a vehicle should taxi clear once the vehicle has rolled out.

One survivor can share four places with three from a different team. A group of one, a pair and another single can also ride together. They keep their own weapons, remaining ammunition, health and team membership. The new passengers do not replace missing specialists with fresh ones.

Automatic pickup tries intact teams first, then fills leftover seats with eligible members of a larger team. Manual pickup can also split a team. The two parts appear with **A** and **B** after their number. A gun crew stays together. People left on the ground can receive a separate order. Bring the two parts back together and let both hold nearby, or move both to the same marker and wait for them to settle. Different teams sharing a ride keep separate identities.

## Pick up troops in your helicopter

Use **MY HELI** when flying a Little Owl with troop benches, an Ibis or a Tarantula. Eligible friendly troops can come from the Mission Editor, another aircraft or a ground vehicle. They must be on foot and free to board. You can collect survivors from several teams in one trip.

1. **Prepare the cabin.** On the Owl, select **Cabin → Empty troop benches** for eight free seats, or fly out with **8 INF · Ground Zero** and pick up troops after deploying. On the Ibis or Tarantula, make sure you have a compatible bay and room for passengers.
2. **Land and stop.** Choose level ground. Leave space around both skids on the Owl or behind the ramp on larger helicopters. Stay still while the passengers approach.
3. **Call the riders.** Choose one of the methods below. A newly fitted empty helicopter waits for your command.
4. **Check the count.** Wait for **Secured** and confirm the headcount before lifting off. Reserved seats can fill on the display while a rider is still climbing in. With passengers aboard, **Fire** can deploy them. Use the panel to fill spare seats.

| Method | How it works |
| --- | --- |
| Quick call with Fire | With no passengers, select **SQUAD** on the Owl or the empty troop cargo station on the Ibis or Tarantula. Close the map, check weapon safety and tap **Fire**. Keep the eligible team together within 25 m. Map pickup has a wider search range. |
| Automatic pickup from the map | Open **INF → HELI → MY HELI**. Press **AUTO PICKUP** to fill free seats from nearby teams. Existing passengers stay aboard. |
| Manual pickup | Open **INF** and select the infantry you want. **Shift-click** adds teams. Press **HELI**, check **MY HELI** and press **BOARD SELECTED**. Clear any selected vehicles first. |

![MY HELI showing eight free seats, one selected team and both boarding controls](Docs/My-Heli.png)

The compact panel shortens the buttons to **AUTO** and **BOARD**. The **AI** button switches to orders for other pilots. **MINE** returns to your helicopter. **BACK** returns to the ground orders.

For the **C-75** or another compatible landed transport, select the infantry on the map, press **PICKUP**, then click the aircraft. For a parked ground vehicle use **RIDE**.

## Call an AI helicopter

Open **INF → HELI** on the full map. If you see **MY HELI**, press **AI**. Click a friendly AI helicopter and check its aircraft type and free seats. **PILOT** lets you choose another pilot when you have no personal helicopter. **MINE** returns to your aircraft when available. **BACK** returns to ground orders.

![AI airlift and escort page before a helicopter has been selected](Docs/AI-Heli.png)

- **AUTO** → click a pickup site. Eligible teams within 100 m start moving toward the edge of the LZ while the helicopter approaches. Only whole teams with room aboard move early. If there is no clear waiting spot, they wait for touchdown. The pilot unloads equipment and vehicles, keeps current passengers and fills free seats. Full cabins need a **DROP** first. After the last rider boards and the ramp clears, the pilot waits 30 seconds for your order. Without one, the pilot looks for a safe landing **600 m from the center** of a nearby enemy objective. Alternative sites are 550 or 650 m out. The troops advance from there. A queued **DROP** takes priority. **LAND** has no automatic follow-up. An expired automatic boarding reservation gets one retry. If pickup stays incomplete, use **BOARD** or **DROP**.
- **LAND** → select the teams you want to call, then click a pickup site. Only those teams approach early. Leave the selection empty to land without calling anyone. Once the helicopter settles, select the teams and press **BOARD**. You can pick up part of a team if only a few seats remain.
- **DROP** → click the destination. Set this while a pickup is underway to queue the next leg, or use it on a helicopter already carrying troops. The LZ sets where troops get out. Their own orders take priority. Without orders, they advance to a reachable enemy objective or defend locally if none is available.
- **ESCORT** → select one friendly team or ground vehicle, then press **ESCORT** on an armed AI helicopter. The pilot follows that unit and engages known threats nearby. A pilot can still break off for safety or fuel. For a Little Owl with the troop cabin, choose the compatible inboard GAU-19s. A transport with no usable weapons cannot escort.
- **RELEASE** ends the map assignment once the ramp is clear. Closing the map leaves the order active.

The small **LZ** marker shows the approved destination and clears on arrival or release. When you queue the next drop, it shows that destination. Choose dry, level ground away from trees and vehicles. A click checks the landing footprint and nearby alternatives. If another unit moves in, the pilot can use an alternate. A rooftop request must have room on the same roof.

## Movement and cover

An anti-vehicle team can engage a spotted armed building, including an armed vehicle depot. A vehicle firing on the team takes priority over the building. A direct fire order still has first priority. Range, visibility, backblast, and the risk to friendlies can delay a shot. A launcher already committed to an inbound shot keeps its original target.

On the way to a capture point, infantry choose a side to pass a transport or remaining wreck. An armed escort moves forward on the flank as the team advances. Its own turret still decides when it can fire.

On a clear advance, the team takes the open route when there is room. A brief turn close to a corner is normal. Look for a shorter stride and a lower stance when fire reaches the team. A soldier with a suitable wall can duck, check a firing angle, rise or lean out, and pull back. One wall can protect a soldier from multiple attackers in the same direction. Fire from the flank can make that position unsafe.

An available wall does not guarantee a shot. The team still needs a recent sighting, a useful weapon and a clear muzzle. If the enemy moves behind a building or a teammate crosses the line of fire, the soldier can wait or move again. A soldier on exposed ground may be hit before reaching shelter.

If a launcher operator falls, a nearby friendly soldier can recover the weapon and its remaining ammunition. The search covers up to 11 m and limits backtracking during an advance. Soldiers who are reloading, boarding or already serving a heavy weapon leave it to someone else. A new movement order interrupts the pickup.

When a vehicle opens fire, a launcher operator can engage while a support crew gets into position. Forward troops can keep covering the advance while the crew closes up. Ground and air warnings are shared across the local group so that several people spotting the same contact can give a single call. A call reports a sighting. It does not guarantee a clear shot.

## Ground transport

Choose **INF** on the map, select a deployed team, press **RIDE** and click a friendly stopped vehicle. Review the name and available spaces before you press **CONFIRM**. For overlapping icons, cycle the candidates first.

Close **INF** to use normal aircraft targeting. While a team rides in a ground vehicle, its passengers yield the map click to the vehicle. The game’s normal target filters still apply. Once passengers get out, their individual markers can be selected again.

Within 420 m the team walks to the vehicle. If a member is farther away, look for **CALL** in the confirmation. The vehicle will try to drive to a stop near the team. Keep the team together on reachable ground. **HOLD** cancels a pickup in progress. A new vehicle destination takes priority over a pending call.

Wait until everyone is aboard. Select all teams if they share the carrier. Choose **MOVE** for a ground destination or **ATTACK** for a capturable base. Click the base marker and check its name before pressing **CONFIRM**. The carrier should stop and let the troops out. They still need to secure the objective. For a local stop, choose **UNLOAD**.

| Vehicle | Passenger places | Boarding |
| --- | ---: | --- |
| AFV6, AFV8 and Linebreaker APC | 8 | Rear opening and ramp |
| Three IFV variants, MRAP and LCV45 | 4 | Rear opening and ramp |
| AFV6 AA or AT, AFV8 SAM and Linebreaker SAM | 2 | Rear opening and ramp |
| Both main battle tanks | 4 | Exterior rear seats |
| Both self-propelled AA vehicles | 2 | Exterior rear seats |
| MSV and HLT bare flatbeds | 8 | Side rails |
| Supported specialist trucks and light trucks | 2 | Cab door |

These are passenger limits in the mod. Vehicle crew stay in their normal places. A four-person team using a two-place vehicle splits into a riding pair and a pair on foot. The roster uses the same number for both, with **A** and **B** suffixes. The support crew stays together. To reunite, bring the pairs within 10 metres of each other and give both **HOLD** when they are clear of combat.

Park on level ground with clear space beside the cab, behind the ramp or along the bed. A blocked exit, a vehicle in motion or an occupied bed can prevent boarding. Check the number of accepted orders before moving away.

## After a capture

For a mounted capture order, a quiet approach lets the driver get closer. Recent friendly reports of enemy troops and armed vehicles near the objective increase the planned stopping distance. Reports can also prompt an earlier stop on suitable ground during the last part of the drive. The team still advances into the interior of the capture area. Incoming fire, blocked routes and surviving defenders can interrupt the move. An armed escort can follow the troops after unloading. Leave it room to steer around friendlies. Trucks, tanks and APCs have different passenger limits and handling.

Once the team secures a hostile site and reaches the interior, it pauses to regroup. An active threat can delay departure. If there’s a reachable enemy objective, the team first tries to reboard a compatible landed player transport with enough room. Look for the pickup cue and next destination. **You fly the aircraft.** Otherwise, the team tries a suitable stopped friendly vehicle within 320 m, preferring its previous ride. Squads on automatic assaults can wait at the captured site, call back a carrier or request onward transport from a staffed FOB. Use **HOLD**, **DEFEND** or a new order to change the plan.

If the whole group leaves, enemy units can retake a site. To keep a garrison, select a team and use **DEFEND** before the others leave.

For an objective across water, select land on the far side. A road bridge can provide the crossing. The driver may stop short of a steep or obstructed objective and send the team the rest of the way on foot. If an order is refused, try an accessible road junction or a flatter approach. A bridge on the map alone does not guarantee a drivable route from either bank.

## Troubleshooting

| What you see | What to check |
| --- | --- |
| No **K Loadout** prompt | Check ownership, remaining munitions and distance from the aircraft to the truck or bunker. Approach the stopped aircraft and face the fuselage or a pylon. |
| No **Copilot** prompt | Check for a free second seat on a supported parked aircraft. Face the cockpit and press **J** when offered. |
| Engineers never launch | Check transport access, crew, supplies, landing space and the [automatic limit](#automatic-fob-units). A new engineer flight needs nine free slots. |
| No **MY HELI** on the Little Owl | Check **Cabin**. Choose **Empty troop benches** or the eight-person Ground Zero load. Plain **Empty** and **Rescue basket** have no troop benches. |
| **BOARD SELECTED** is unavailable | Select only friendly infantry on foot. Check the free seat count, let the aircraft settle and release any existing ride orders. A two-person weapons crew needs two open seats. |
| **Fire** gets no response | Select the troop station, check safety, close the map and stop on level ground. Check for remaining freight or an active deployment. For a specific team use **BOARD SELECTED**. |
| **Combat helicopter** on the AI page | Check the loadout. The aircraft may have no compatible troop bay or benches. Choose a transport with a free cabin. An armed helicopter can still be an escort. |
| **Too little deck space** or **0.0 m clear** | The bay can run out of floor length before it reaches the weight limit. A load already marked **Loaded** remains aboard. Choose a smaller group or remove freight to make space. |
| Old infantry or duplicate entries | Check for a second Little Owl installation. In older missions clear stock infantry slots, add the squad in the main bay and save a copy. |
| An older roof order sends a pilot to the street | Set the aircraft position on the roof again, then set the passengers’ position on the same roof. Review both before saving. |

For other problems, [report the map, aircraft, loadout and steps](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues/new?template=bug-report.yml).
