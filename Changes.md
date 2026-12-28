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
