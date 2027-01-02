# Ground Zero Infantry + Little Owl

**[Download v1.2.0.28 for Windows x64](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/download/v1.2.0.28/Little-Owl-Ground-Zero-v1.2.0.28.zip)** · [Install or upgrade](#install) · [Player guide](Guide.md) · [Patch notes](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.2.0.28) · [SHA-256](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/download/v1.2.0.28/SHA256SUMS.txt)

**Nuclear Option 0.35.4** · **BepInEx 5.4.23.5** · **Blueprinter 2.2.2**

Fly a squad in, step out of the Little Owl with your kit and lead the assault on foot. Bring up a JLTV, call a Tarantula gunship or put engineers to work turning a captured objective into a forward base.

![Ground Zero infantry and the AH-16N Little Owl](Docs/Ground-Zero.jpg)

## Helicopter exits and map markers · v1.2.0.28

**Survived a rollover?** If you flew with an infantry kit, wait for the helicopter to settle. Press **F** at **DISEMBARK** to climb out on clear ground with your gear. If there’s no safe exit, you can still use the aircraft’s **Eject** control.

**Clearing a marker on foot** — Open the full map, close the **INF** orders panel and click the marked unit again. **Shift-click** adds or removes individual units. Use **Cancel** with the map open to clear all targets.

**Keep the Little Owl blueprint installed.** Infantry uses it too. The [install ZIP](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/download/v1.2.0.28/Little-Owl-Ground-Zero-v1.2.0.28.zip) includes both required files. [See the folder layout](#install).

## New in v1.2.0.26

- **Infantry overhaul.** The weapon models have been rebuilt from the ground up, with new first- and third-person animations for movement, aiming and reloads. The SCAR-L keeps a chambered round on a partial reload. A compass and map target cues help you get your bearings.
- **Copilot stations.** Crew a supported two-seat aircraft with a friend. Track and laser targets from the copilot display while the pilot flies. You can also step out of your own parked Little Owl and take its copilot seat.
- **Little Owl skids and weapons.** The skids now absorb up to **30%** of impact damage on upright touchdowns and **45%** in controlled slides. Hard impacts can still break them. Each GAU-19 now carries **600 rounds**, or **1,200** with both fitted.
- **JLTV and ground vehicles.** Drive, gun or observe where seats are available. The JLTV accelerates faster, turns more tightly at low speed and reaches **80 mph** on flat pavement or grass. Updated cabs have working gauges, clearer displays and steadier turret sights.
- **VL-49 gunship support.** Mark an area **one nautical mile across** for a Tarantula crew. Call it from the full Command map or from Quick Orders on foot.
- **Forward operating bases.** Engineers build at captured sites. Crews can produce supplies, repair facilities and send freight by truck or helicopter. Hosts and dedicated servers can [limit automatic dispatches](Guide.md#automatic-fob-units) while keeping manual orders and player drops available.

[All changes since v1.2.0.18](Changes.md) · [Aircraft loadouts](Guide.md#rearm-an-aircraft-on-foot) · [Vehicle controls](Guide.md#drive-and-crew-ground-vehicles) · [Forward bases](Guide.md#forward-bases-and-supply)

## Start playing

Select a friendly base and choose **Pilot**, **Infantry** or **Ground vehicles**. For a flight with an on-foot objective, enable **Infantry kit** above **Livery** and choose a primary weapon, launcher, signals and smoke color. A vehicle spawn needs a working, staffed depot and a clear bay.

| What you want to do | Default controls |
| --- | --- |
| [Enter a cockpit or cab](Guide.md#pilot-and-copilot-seats) | Walk up to the stopped vehicle and face the seat. Use **J** to choose a role when offered and **F** to enter or leave. Use **B** for a passenger seat or fast rope. |
| Use the copilot display | **H** raises or lowers the screen. **V** cycles zoom. Left click tracks a point or target and right click toggles the laser. |
| [Rearm an aircraft](Guide.md#rearm-an-aircraft-on-foot) | Park in range of a stocked friendly munitions truck or bunker. Approach the aircraft and press **K** to preview pylons, fuel, mass and cost. |
| Aim a turret while driving | Hold **right mouse** with the gunner seat free, steer with **WASD** and fire with **left mouse**. Release to return to the road. |
| [Lead a squad](Docs/First-person.md#give-squad-orders) | Open **Quick Orders** with **Backquote**. Scroll or press **1–5** to select a squad. Look for its green marker or edge arrow. |
| [Plan an operation](Guide.md#forward-bases-and-supply) | **F8** opens Command. Rebind it under **Controls → Edit Bindings → INF · Command map**. Use the roster, preview orders, place a base or [call a gunship](Guide.md#gunship-support). The compact **INF** panel is still available. |

> [!TIP]
> **F** gets you out at a safe stop with the same soldier and gear. **Eject on foot kills your soldier** and returns you to the spawn map. Choose a base again to see all three roles.

## Install

1. Back up your missions and close Nuclear Option. In Steam, choose **Nuclear Option → Manage → Browse local files**. This opens the folder containing `NuclearOption.exe`.
2. Install [BepInEx 5.4.23.5 for Windows x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5) if needed. Start the game once, then close it. Put [Blueprinter 2.2.2](https://github.com/nikkorap/NOBlueprinter-Releases/releases/tag/2.2.2) in `BepInEx/plugins`. These are the versions used for testing.
3. **Upgrading from an older version or standalone Little Owl?** Move the old `Little Owl` folder outside `BepInEx`. Check all plugin subfolders for older copies of `LittleOwl.dll`, `Ground_Zero_Infantry_Little_Owl.dll` and the AH-16N blueprint. Disable the separate Little Owl package in your mod manager if you use one.
4. Extract [**Little-Owl-Ground-Zero-v1.2.0.28.zip**](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/download/v1.2.0.28/Little-Owl-Ground-Zero-v1.2.0.28.zip) into the game folder. Merge the `BepInEx` folders. The two files should sit together as shown below.
5. Start a single-player mission. Check for **AH-16N Little Owl** in the aircraft list and **Empty troop benches** under **Cabin**. The BepInEx log should show one copy of **AH-16N Little Owl • Flight deck 1.2.0.28**.

```text
BepInEx/
└── plugins/
    └── Little Owl/
        ├── AH-16N Little Owl_1.0.6.nobp
        └── Ground_Zero_Infantry_Little_Owl.dll
```

If the picker reports a missing file, extract the complete ZIP again and restart. In `BepInEx/LogOutput.log`, look for Blueprinter loading `kestrellittleowl`, `AH16N_Squad` and `AH16N_Dismount`.

The aircraft blueprint keeps its existing filename. The plugin carries the release version. Check the install ZIP against [SHA256SUMS.txt](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/download/v1.2.0.28/SHA256SUMS.txt). GitHub’s automatic source archives contain the earlier public source snapshot. Use the install ZIP for v1.2.0.28.

If security software flags a download, leave it blocked. [Report the warning](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues/new?template=bug-report.yml) with the exact filename, release link, security product and detection name. Redact personal information. Do not disable protection or add an exclusion.

## Play with a friend

> [!WARNING]
> **Multiplayer is experimental.** Install the exact same ZIP on the host, dedicated server and every client. Replace preview copies even when their version numbers match. Back up your missions before testing.

For a player-hosted game, open **Multiplayer → Create New Lobby**. Choose a multiplayer mission and set a password if needed. Have your teammate search under **Hosted → Global** with **Hide Requires Password** off. Private lobbies stay out of search.

Earlier builds in this update were tested with two players in hosted and dedicated sessions. The v1.2.0.28 hotfix was checked in single-player under Direct3D 11 for rollover exits, ejection and infantry map controls. Full multiplayer testing was not repeated on this exact build. Direct IP, large groups and high latency remain unverified.

[Hosting and joining](Guide.md#steam-multiplayer) · [Dedicated server settings](Guide.md#automatic-fob-units) · [Shared orders and reconnects](Guide.md#shared-orders-and-reconnects)

## First flight

| I want to… | Start here |
| --- | --- |
| Fly out with a squad | Little Owl → **Cabin → 8 INF · Ground Zero**. Select **SQUAD** and press **Fire** when the dismount or rope cue is ready. |
| Start with eight free seats | Choose **Empty troop benches**. The plain **Empty** option removes the benches. |
| Pick up nearby friendlies | Land, stop and level the aircraft. With empty benches, select **SQUAD** and tap **Fire** to call eligible teams within 25 m. |
| Choose riders myself | Select infantry on the map, open **INF → HELI → MY HELI** and press **BOARD SELECTED**. Use **MINE** if you are viewing AI orders. Wait for boarding to finish before lifting off. |
| Send an AI pilot | Open **INF → HELI**, switch to **AI** if needed, then click a friendly helicopter. Use **AUTO** for pickup, **LAND** for manual boarding, **DROP** for delivery or **ESCORT** for armed support. |
| Use a larger aircraft | In the Ibis, Tarantula or Mercator, open the main **Cargo Bay → Manage Cargo → Ground Zero Infantry**. Select a headcount and equipment. The Ibis can also pick up four troops in the rear small cargo bay. |
| Bind a shortcut | In **Controls → Edit Bindings**, assign **Toggle Infantry Menu**. It starts unbound. [Set pilot shortcuts](Guide.md#choose-your-bindings) for quick orders and laser codes. |

[Player helicopter controls](Guide.md#pick-up-troops-in-your-helicopter) · [AI airlift and escort](Guide.md#call-an-ai-helicopter) · [Mission Editor](Guide.md#set-up-infantry-in-the-mission-editor) · [Little Owl pilot notes](Pilot-notes.txt)

## More field operations

- [Take over a friendly soldier](Docs/First-person.md), [mark targets for a pilot](Docs/Signals.md) or [treat and evacuate casualties](Docs/Medical.md).
- [Crew an Ibis door gun](Docs/Door-guns.md) or [launch a Little Owl from a C-75](Guide.md#launch-a-little-owl-from-a-c-75).
- [Build a mission](Guide.md#set-up-infantry-in-the-mission-editor), [airdrop troops and vehicles](Guide.md#mixed-vehicle-and-troop-drops) or [bring troops ashore](Guide.md#beach-landing).

## Existing missions and known limits

Open a copy of an older mission before saving. Reassign troops from old stock infantry slots in the main cargo bay. For older rooftop missions, reselect both the aircraft landing point and the troops’ destination on the roof.

Crowded cover, blocked exits, steep ground and long routes can delay troops or prevent an AI delivery. Large battles can reduce frame rates, particularly at close range.

To roll back, close the game, move the new plugin folder outside `BepInEx` and restore your previous folder and mission copies.

## Source and support

[Previous release for rollback · v1.2.0.26](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.2.0.26) · [Build the v1.2.0.18 source snapshot](BUILD.md) · [Credits](CREDITS.md) · [Issue tracker](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues)

[Report a bug](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues/new?template=bug-report.yml) and include the map, vehicle, loadout, orders and steps to reproduce it. Remove player names, IDs, private server details and personal paths from attachments.

**AI disclosure.** AI tools assisted with code, art, voice lines, builds and testing.
