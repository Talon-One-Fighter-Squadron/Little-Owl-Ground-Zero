# Field signals and laser designation

Deploy as **Infantry**, step out with a pilot kit or take over an existing soldier. To take over a soldier, park your aircraft if you have one. On the map, select one friendly team under **INF**, choose **FPS** and [take control of a soldier](First-person.md).

## Equipment

Hold the **right mouse button** to aim. The **left mouse button** controls **Fire / use**. Release Fire when changing tools. Let the new item come up before pressing again.

Use the numbers shown on your HUD. The designator normally takes **2** without a launcher and **3** with one. The remaining gear shifts as you use it up.

| Key | Equipment | How to use it |
| --- | --- | --- |
| HUD slot | Rangefinder and designator | Hold **Aim** to see distance. Hold **Fire** to illuminate the target. |
| **V** | Designator zoom | Switch between wide and narrow views. |
| **Semicolon** | Laser code | Cycle through 1–4 on the designator or in a compatible aircraft. |
| HUD slot | Smoke | Check the band and displayed color, then press **Fire** to throw. |
| **V** | Smoke color | Cycle through faction default, orange, violet, green and white. The default is orange for Boscali and violet for PALA. |
| HUD slot | IR strobe | Press **Fire** to throw. Use night vision to see the repeating double flash. |
| HUD slot | Chem light | Press **Fire** to throw a steady green light. |
| **N** | Night vision | Toggle night vision. |
| HUD slot | Medical kit | On a **+ MED** soldier, hold **Fire** to treat or **G** to drag. |
| **1** | Primary weapon | Put the tool away. |

Your loadout sets how many smoke grenades, IR strobes and chem lights you carry. Players and AI draw from the same supply. Each soldier keeps what’s left when switching players or boarding a vehicle.

Aim toward clear, dry ground. Release Fire between throws and allow about a second before trying again. If you see **NO CLEAR THROW**, step away from walls or vehicles and try another spot. An interrupted throw before release costs nothing.

## Use the phone and tripod

1. Equip the designator, stop on level ground and hold **F**. Look down slightly to see all three feet. White means the stand fits. Red means stop moving or find a clearer spot.
2. Release **F** to set up. Press **Aim** during the preview to cancel. The legs extend and the operator raises the phone.
3. Move up to **120 m** away. Select the designator again if you switched to your rifle. Hold **Aim** to view the tripod camera. Turn with the mouse and press **V** for a narrower view. At the default field of view, wide gives about 5× and narrow about 14×. The handheld sight uses the same settings.
4. Hold **Fire** and pass the reticle over up to three targets. The sight and all beams originate at the tripod. Releasing Fire clears all marks. Releasing Aim returns to the operator. Move closer if the link drops.
5. Return within **2.3 m** and tap **F** with the phone lowered to pack up. Leaving the soldier removes the stand.

The phone shows the laser code and your distance from the tripod. Follow the amber end of the needle to get back to it. Four bars cover the first 30 m. Each additional 30 m costs one bar. The remote picture stays clear through 30 m, then picks up grain. Near the limit, short bands of interference appear. The sight marks stay readable. Walk closer to clear the picture. Beyond 120 m the phone shows **LOST** and remote control stops. Move back into range to reconnect. The radio uses distance. The laser still needs an unobstructed view from the lens.

## Share a laser code

1. **On foot**, equip the designator. Press **Semicolon** to cycle through codes 1–4. Check the code at the top right of the optic or phone. AI observers use code 1.
2. **In the cockpit**, select a laser-guided weapon and tap **Semicolon** until the same code appears. The pilot starts at **OFF**. After code 4, the next press restores normal targeting. A pilot with a designator can also share their own marks on that code.
3. Keep the marks active until impact. Only friendly marks on the matching code are added to the pilot’s own designations. The pilot can still fire at onboard designations if the codes differ or the ground observer loses sight.

Use a separate code for each observer when possible. Close the order wheel or aircraft radial before changing codes.

In **Controls → Edit Bindings**, **INF · Laser code** sets the shared shortcut. To use a different button in the cockpit, assign **Flight · Laser code**. Clear it to share the infantry shortcut again. If another active game action uses the same input in flight, that action takes priority. [Choose an unused pilot shortcut](../Guide.md#choose-your-bindings).

**Little Owl with APKWS** — Match the infantry code to add up to three distinct targets per ground designator alongside the Owl’s two onboard channels. Keep contacts inside the launch ring and hold **Fire**. **LASED** counts ready shots. When no onboard target is ready, **L1 MARK** means a target is ready on code 1 and **L1 WAIT** means none is ready. Per-target limits and the delayed second shot against a tank still apply. For unguided fire, switch the code to **OFF**, clear your target list and release **Fire**. Press again when **MANUAL** appears.

## Guide a friendly aircraft

Aim at a visible enemy soldier on foot, vehicle, aircraft, ship or building within **4.5 km**. Your faction needs an accurate track. Hold **Aim** and **Fire** together. Pass the reticle over each target in turn, keeping both controls held. Handheld and tripod optics track up to three distinct targets. The sight numbers the brackets when several are active. A light correction follows a visible vehicle near the center. Moving the mouse takes priority.

If a vehicle goes behind cover, its mark drops and the others continue. Aim at it again when it comes back into view to fill the open slot. Night vision reveals friendly beams. **Release Fire or Aim to clear all your marks.**

| Readout | Meaning |
| --- | --- |
| **LASER ON** | At least one target is illuminated. The range in meters follows the center of the sight. |
| **2/3 TRK** | Two targets are marked. One slot remains open. |
| **1 AIR** | One friendly aircraft within 15 km of the target is airborne with laser-guided ammunition. The count does not confirm a launch. |
| **RANGE … NO TRACK** | The beam hit a surface without finding an eligible target. |
| **NO RETURN** | Nothing was in range along that sight line. |
| **LINE OF SIGHT LOST** or **LASER LOST** | Illumination stopped. Aim back at a visible target with Fire held to reacquire. |
| **LASER OFF** | Expect this after releasing Fire. Another soldier or pilot may still be illuminating the target. |

AI scouts, marksmen and grenadiers can designate detected ground or surface threats for nearby friendly aircraft with laser-guided ammunition. They favor assigned targets, skip existing designations and stop when moving or threatened.

## Read a pickup zone from the air

Open **INF → HELI**. If you see **MY HELI**, press **AI**. Choose a friendly AI transport, click **AUTO** or **LAND** and mark the pickup site. **AUTO** calls eligible teams within 100 m. For **LAND**, select teams to walk in and press **BOARD** once the helicopter is ready.

A free teammate with a view of the inbound aircraft can mark the edge of the landing area. A player on foot can also throw markers for a human pilot.

- **Smoke** drifts with wind and rotor wash. Look for the source to locate the team.
- **Night pickups** favor an IR strobe and up to two chem lights along the boundary. A concealed team may use IR alone, even by day. The casing stays visible without night vision.
- **One raised hand beckoning** guides the approach. **Two hands sweeping down** signal short final. Check the touchdown area for obstacles.

Teams can reuse nearby markers or skip a throw if supplies, sight lines or safe ground are lacking. During **AUTO** casualty pickup, a healthy teammate can signal while the patient and caregiver stay put.

Hand signals stop at touchdown. Markers can reveal your position to opponents and outlast the pickup. Smoke pours out for about 30 seconds, strobes flash for 95 seconds and chem lights last just over two minutes. Check the map for the current pickup point.
