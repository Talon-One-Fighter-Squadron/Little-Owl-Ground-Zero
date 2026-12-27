# Ground Zero Infantry + Little Owl

**Experimental single-player beta 1.1.0.4** · [Installation and rollback](README.md#install) · [Little Owl pilot notes](Pilot-notes.txt)

**Infantry Squad** is part of Little Owl. The AH-16N keeps its own light squad. The new formations travel on three stock aircraft, landing craft and friendly ground vehicles and use your installed game's uniforms. No extra mission, console commands, separate infantry plugin or new key bindings are required.

## First flight

1. In a local single-player mission, select the **UH-90 Ibis**. Choose **Custom Cargo** in the main bay, open **Manage Cargo** and select **Infantry Squad**. Try **4** people, **Mixed**, **Standard**. Check the price, weight and remaining space, then add the troops and buy the aircraft. If an older preset had a squad in a separate Ibis slot, that slot opens empty. Select the squad in the main bay.
2. Pick a land objective. Select the cargo station, take the safety off and fly a steady pass above clear ground. For a first test, leave plenty of altitude and use a gentle bank.
3. Tap **Fire**. The ramp opens, the team gets up and the jump begins when the path clears. On the ground, stop on a flat surface before giving the same command. The team walks out.
4. Open the map's **INF** page. Select a team, press **MOVE**, then click dry ground. To recover the team, land a compatible transport with space, select **PICKUP** and click that aircraft. Wait for the last person to board. A second drop uses the survivors and their remaining equipment.

## Set up infantry in the Mission Editor

Select a supported vehicle. In the unit panel, find **Infantry** just below **Faction**. Choose the number of passengers, then select their equipment. **None** removes the squad. The Little Owl has its original eight-seat squad. The Ibis, Tarantula, and Mercator list counts that fit their cargo bays. If a loadout conflicts with the new selection, review the named stations before pressing **Replace**. **Cancel** leaves the old load intact.

Ground vehicles have two, four, or eight places depending on the chassis. Select several compatible vehicles to apply the same count to all of them. The menu offers only counts they can all carry. For a landing craft, the number here is the total headcount. **Edit Inventory** still lets you combine individual four-person teams and vehicles.

For a ground transport or landing craft to choose an objective on its own, leave **Hold Position** off and the waypoint list empty. A loaded vehicle uses the game’s driver or sea lanes. A ground squad can finish on foot. A safe route and an available hostile objective are required. Aircraft use their pilot and mission instructions. In a player aircraft, you still control the release.

Save a separate copy of a mission that uses these loads. Play it with this version of Little Owl installed. The assignments are stored in the mission and require the mod to interpret them.

## Build a manifest

| Aircraft | Available headcounts | Air cover configuration |
| --- | --- | --- |
| UH-90 Ibis | 4, 8, 12 | Heavy machine guns |
| VL-49 Tarantula | 8, 12, 16, 24 | Heavy machine gun and two-person mobile cannon crews |
| C-75 Mercator | 8, 16, 24, 32, 48, 64 | Heavy machine gun and two-person mobile cannon crews |

Each team has four people. **Mixed** balances rifles, a grenade launcher and support weapons. **Ground heavy** adds grenadiers. **Air cover** gives more places to heavy weapons and their assistants. **Standard** keeps those weapons alone. The launcher option uses the existing Owl weapons and seats. Each eight-person section has **two Javelin operators and one Stinger operator**. A team of four, including the final four of a larger manifest, has **one of each**. Each operator starts with two shots. Check the weight and price again after changing the selection.

Space depends on the entire manifest. Read the fit message before buying. Use **Change manifest** to adjust the count and **Remove** to return to ordinary cargo. When supplies share the bay, unload the rear freight first. Each press handles the next item. Land if the game cannot drop that item from the air. Check the cargo cue before giving the troop command.

## Deploy and recover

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

Open **INF** on the map. Click a team in the roster, its numbered badge, or a friendly vehicle square. Drag a box with the left button to select several teams and vehicles. Cyan squares are friendly, green outlines mark your selection and red diamonds mark enemy contacts. A badge such as **+3** represents three teams. Drag over it to select the whole stack, or click it repeatedly to cycle through the teams.

**Shift-click** adds or removes one selection. **Shift-drag** adds a group. **ALL** selects every infantry team across roster pages. **CLEAR** clears the selection and leaves existing orders in force. **Alt-drag** pans the map. Right-click cancels a pending order or a box in progress. Closing INF restores the regular aircraft map controls.

**Click a red diamond to focus fire from here.** If markers overlap, use **FIRE** first to filter out friendlies, then check the contact and range with the arrows before pressing **CONFIRM**. The closest selected unit determines the displayed range. An accepted order sets a priority. A unit may wait for sight, range or a safe shot, or use a different weapon against an immediate threat. Choose **HOLD** to clear that priority.

| Order | What to select |
| --- | --- |
| MOVE | Dry ground. Vehicles use separate stopping points and the game's pathfinding. |
| ATTACK | A capturable base or a spotted ground contact to approach. Airborne and sea contacts get fire priority from here. |
| FIRE | A hostile marker. Dismounted troops and armed vehicles hold position and prioritize the contact. |
| DEFEND | Ground for the group to hold after arrival |
| HOLD | No second click. The team stops where it is. |
| PICKUP | A friendly landed transport with a compatible troop deck and free places |
| RIDE | A friendly parked vehicle with passenger space. Confirm the correct vehicle. The button changes to UNLOAD when the selected teams have a carrier. |

For **PICKUP** or **RIDE**, select just the infantry first. Command an occupied vehicle through its passengers. Select both teams to move a shared carrier. A vehicle already collecting a team is reserved. Check the accepted count after a group order. A blocked route or a vehicle in the middle of a bridge can prevent a vehicle order. A passenger must dismount to engage.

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

Wait until everyone is aboard. Select both teams if they share the carrier. Choose **MOVE** for a ground destination or **ATTACK** for a capturable base. Click the base marker and check its name before pressing **CONFIRM**. The carrier should stop and let the troops out. They still need to secure the objective. For a local stop, choose **UNLOAD**.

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

An advancing team works toward the interior of the capture area. Incoming fire, blocked routes and surviving defenders can interrupt the move. An armed escort can follow the troops after unloading. Leave it room to steer around friendlies. Trucks, tanks and APCs have different passenger limits and handling.

Once the team secures a hostile site and reaches the interior, it pauses to regroup. An active threat can delay departure. If there’s a reachable enemy objective, the team first tries to reboard a compatible landed player transport with enough room. Look for the pickup cue and next destination. **You fly the aircraft.** Otherwise, the team tries a suitable stopped friendly vehicle within 320 m, preferring its previous ride. If none is available, it can continue on foot. Use **HOLD**, **DEFEND** or a new order to change the plan.

If the whole group leaves, enemy units can retake a site. To keep a garrison, select a team and use **DEFEND** before the others leave.

For an objective across water, select land on the far side. A road bridge can provide the crossing. The driver may stop short of a steep or obstructed objective and send the team the rest of the way on foot. If an order is refused, try an accessible road junction or a flatter approach. A bridge on the map alone does not guarantee a drivable route from either bank.
