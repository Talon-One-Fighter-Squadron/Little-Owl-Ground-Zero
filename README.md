# Ground Zero Infantry + Little Owl

**v1.2.0.18 · Nuclear Option 0.35.4 · Windows x64**

[**Download the install ZIP**](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/download/v1.2.0.18/Little-Owl-Ground-Zero-v1.2.0.18.zip) · [Install or upgrade](#install) · [Player guide](Guide.md) · [Patch notes](Changes.md) · [Release and checksums](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.2.0.18)

> [!WARNING]
> **Steam multiplayer is experimental.** Expect bugs and possible disconnects. Back up your missions and start with two players. Everyone needs the exact same release ZIP. Replace any preview copy, even if it already says 1.2.0.18. [Report a bug](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues/new?template=bug-report.yml) with the host, factions and what each player saw.

Fly a squad into the mission in the **AH-16N Little Owl**, take control of a soldier and lead the team on foot. You can fly the pickup yourself, ask an AI pilot to extract survivors or build missions for both factions in the editor.

![Ground Zero infantry and the AH-16N Little Owl](Docs/Ground-Zero.jpg)

## New in 1.2

| Try it | How to start with the default controls |
| --- | --- |
| [Fight in first person](Docs/First-person.md) | Before spawning or with your aircraft parked, select one friendly team on foot on the full map. Open **INF → FPS** and pick a soldier. **Tab** switches soldiers and **Backspace** returns control to AI. |
| [Lead your squad](Guide.md#quick-orders) | Look at a destination, hold **Backquote** and release over an order. Set separate cockpit shortcuts for **Quick orders** and **Laser code** in [Controls → Edit Bindings](Guide.md#choose-your-bindings). |
| [Launch an Owl from a C-75](Guide.md#launch-a-little-owl-from-a-c-75) | Enable **Little Owl** in the Mercator's infantry loadout. Open seats under **INF → CREW**. A teammate joins the stowed Owl and gets control after it clears the ramp. Drop the remaining troops by parachute. |
| [Board and crew vehicles](Docs/Door-guns.md) | Press **B** at a boarding prompt or to fast-rope when offered. Press **J** in an equipped Ibis to take a free door gun. Stingers on foot and on Owl gunner seats can lock out to **3 NM** in first person. AI stays at **2 NM**. |
| [Mark targets for a pilot](Docs/Signals.md) | Equip **3** and match the pilot's laser code with **Semicolon**. Hold **Aim** and **Fire** to mark up to three visible targets alongside the pilot's own selections. Hold **F** to place the tripod and use the phone remotely. |
| [Recover a casualty](Docs/Medical.md) | Choose a **+ MED** soldier. Equip **8**, hold **G** to drag the casualty behind cover, then release and hold **Fire** to stabilize. At night, throw an IR strobe with **6** and **Fire** to mark the pickup. |

The update also adds live magnified sights, new weapon models and reloads, a folding tripod for the twin 20 mm Condor, and sound that changes with distance and nearby cover. [See all changes](Changes.md).

> [!IMPORTANT]
> **Install the combined package once.** Disable standalone Little Owl before installing. Both packages use the same aircraft and plugin ID. Back up your missions and your old plugin folder first.

## What you can do

- **Build a mission.** Place a single soldier, a two-person weapon crew or a formation of 4, 8, 16 or 32. Set the faction and individual roles. Pick a point to defend, an enemy to attack or a base to capture. A named soldier or formation can be a Destroy objective.
- **Plan an insertion.** Land on clear ground or a suitable rooftop, rappel from a helicopter, parachute from a transport or bring troops ashore with a landing craft. Give the passengers their own orders for after the drop.
- **Fight alongside vehicles.** Load a C-75 Mercator with infantry and compatible vehicles. An armed vehicle can support the advance after unloading. Select teams and vehicles together on the INF map to direct movement and fire.
- **Recover survivors.** Fly the extraction yourself or call an AI helicopter. Teams can share seats, split when space is tight and regroup later. They keep their health, equipment and ammunition. Stop near a friendly AMMO truck to replenish passengers.

## Install

1. Close Nuclear Option. In Steam, choose **Nuclear Option → Manage → Browse local files**. This opens the folder containing `NuclearOption.exe`.
2. Install [BepInEx 5.4.23.5 for Windows x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5) if needed. Start the game once, then close it. Put [Blueprinter 2.2.1](https://github.com/nikkorap/NOBlueprinter-Releases/releases/tag/2.2.1) in `BepInEx/plugins`. These are the versions used for testing.
3. **Upgrading from an older version or standalone Little Owl?** Move the old `Little Owl` folder outside `BepInEx`. Check all plugin subfolders for older copies of `LittleOwl.dll`, `Ground_Zero_Infantry_Little_Owl.dll` and the AH-16N blueprint. Disable the separate Little Owl package in your mod manager if you use one.
4. Extract **Little-Owl-Ground-Zero-v1.2.0.18.zip** into the game folder. Merge the `BepInEx` folders. The two files should sit together as shown below.
5. Start a single-player mission. Check for **AH-16N Little Owl** in the aircraft list and **Empty troop benches** under **Cabin**. The BepInEx log should show one copy of **AH-16N Little Owl • Flight deck 1.2.0.18**.

```text
BepInEx/
└── plugins/
    └── Little Owl/
        ├── AH-16N Little Owl_1.0.6.nobp
        └── Ground_Zero_Infantry_Little_Owl.dll
```

The aircraft blueprint keeps its existing filename. The plugin carries the release version. Verify the download against the supplied `SHA256SUMS.txt`.

If security software flags a download, leave it blocked. [Report the warning](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues/new?template=bug-report.yml) with the exact filename, release link, security product and detection name. Redact personal information. Do not disable protection or add an exclusion.

## Play with a friend

Install the same release on both PCs. Open **Multiplayer → Create New Lobby** and choose a multiplayer mission. For a searchable game, use a public lobby and set a password if you want to control access. Search under **Hosted → Global** with **Hide Requires Password** off. Private lobbies stay out of search. The browser shows only listings that advertise a matching game and Blueprinter version, blueprint signature and Ground Zero build. Other plugins can differ. Servers without a Ground Zero build tag are hidden.

[Hosting and joining](Guide.md#steam-multiplayer) · [Shared orders and reconnects](Guide.md#shared-orders-and-reconnects)

## First flight

| I want to… | Start here |
| --- | --- |
| Fly out with a squad | Little Owl → **Cabin → 8 INF · Ground Zero**. Select **SQUAD** and press **Fire** when the dismount or rope cue is ready. |
| Start with eight free seats | Choose **Empty troop benches**. The plain **Empty** option removes the benches. |
| Pick up nearby friendlies | Land, stop and level the aircraft. With empty benches, select **SQUAD** and tap **Fire** to call eligible teams within 100 m. |
| Choose riders myself | Select infantry on the map, open **INF → HELI → MY HELI** and press **BOARD SELECTED**. Use **MINE** if you are viewing AI orders. Wait for boarding to finish before lifting off. |
| Send an AI pilot | Open **INF → HELI**, switch to **AI** if needed, then click a friendly helicopter. Use **AUTO** for pickup, **LAND** for manual boarding, **DROP** for delivery or **ESCORT** for armed support. |
| Use a larger aircraft | In the Ibis, Tarantula or Mercator, open the main **Cargo Bay → Manage Cargo → Ground Zero Infantry**. Select a headcount and equipment. |
| Bind a shortcut | In **Controls → Edit Bindings**, assign **Toggle Infantry Menu**. It starts unbound. [Set pilot shortcuts](Guide.md#choose-your-bindings) for quick orders and laser codes. |

[Player helicopter controls](Guide.md#pick-up-troops-in-your-helicopter) · [AI airlift and escort](Guide.md#call-an-ai-helicopter) · [Mission Editor](Guide.md#set-up-infantry-in-the-mission-editor) · [Little Owl pilot notes](Pilot-notes.txt)

## Existing missions and known limits

Open a copy of an older mission before saving. Reassign troops from old stock infantry slots in the main cargo bay. For older rooftop missions, reselect both the aircraft landing point and the troops’ destination on the roof.

Crowded cover, blocked exits, steep ground and long routes can delay troops or prevent an AI delivery. Large battles can reduce frame rates, particularly at close range. Multiplayer testing covered two players in Steam player-hosted games. Dedicated servers and direct IP are unverified.

To roll back, close the game, move the new plugin folder outside `BepInEx` and restore your previous folder and mission copies.

## Source and support

[Previous release for rollback](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.1.0.11) · [Build from source](BUILD.md) · [Credits](CREDITS.md) · [Issue tracker](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues)

When reporting a problem, include the map, vehicle, loadout, orders and steps to reproduce it. A short clip or a saved mission can help.

**AI disclosure.** AI tools assisted with code, art, voice lines, builds and testing.
