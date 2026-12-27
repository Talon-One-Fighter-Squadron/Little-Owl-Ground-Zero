# Ground Zero Infantry + Little Owl

**First public release · v1.1.0.5 · Nuclear Option 0.35.4 · Windows x64 · Single-player only**

[**Download the install ZIP**](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/download/v1.1.0.5/Little-Owl-Ground-Zero-v1.1.0.5.zip) · [Install or upgrade](#install) · [Player guide](Guide.md) · [Patch notes since the first beta](Changes.md) · [Report a bug](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues/new?template=bug-report.yml)

Ground Zero brings infantry to Nuclear Option and includes the **AH-16N Little Owl**. Fly a squad in, direct the assault from the map, then land to pick up the survivors. You can also build both sides of a mission in the editor and let AI pilots handle the transport.

![Ground Zero infantry and the AH-16N Little Owl](Docs/Ground-Zero.jpg)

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
3. **Upgrading from the beta or standalone Little Owl?** Move the old `Little Owl` folder outside `BepInEx`. Check all plugin subfolders for older copies of `LittleOwl.dll`, `Ground_Zero_Infantry_Little_Owl.dll` and the AH-16N blueprint. Disable the separate Little Owl package in your mod manager if you use one.
4. Extract **[Little-Owl-Ground-Zero-v1.1.0.5.zip](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/download/v1.1.0.5/Little-Owl-Ground-Zero-v1.1.0.5.zip)** into the game folder. Merge the `BepInEx` folders. The two files should sit together as shown below.
5. Start a single-player mission. Check for **AH-16N Little Owl** in the aircraft list and **Empty troop benches** under **Cabin**. The BepInEx log should show one copy of **AH-16N Little Owl • Flight deck 1.1.0.5**.

```text
BepInEx/
└── plugins/
    └── Little Owl/
        ├── AH-16N Little Owl_1.0.6.nobp
        └── Ground_Zero_Infantry_Little_Owl.dll
```

The aircraft blueprint keeps its existing filename. The plugin carries the release version. [Verify the ZIP with SHA-256](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/download/v1.1.0.5/SHA256SUMS.txt).

## First flight

| I want to… | Start here |
| --- | --- |
| Fly out with a squad | Little Owl → **Cabin → 8 INF · Ground Zero**. Select **SQUAD** and press **Fire** when the dismount or rope cue is ready. |
| Start with eight free seats | Choose **Empty troop benches**. The plain **Empty** option removes the benches. |
| Pick up nearby friendlies | Land, stop and level the aircraft. With empty benches, select **SQUAD** and tap **Fire** to call eligible teams within 100 m. |
| Choose riders myself | Select infantry on the map, open **INF → HELI → MY HELI** and press **BOARD SELECTED**. Use **MINE** if you are viewing AI orders. Wait for boarding to finish before lifting off. |
| Send an AI pilot | Open **INF → HELI**, switch to **AI** if needed, then click a friendly helicopter. Use **AUTO** for pickup, **LAND** for manual boarding, **DROP** for delivery or **ESCORT** for armed support. |
| Use a larger aircraft | In the Ibis, Tarantula or Mercator, open the main **Cargo Bay → Manage Cargo → Ground Zero Infantry**. Select a headcount and equipment. |
| Bind a shortcut | In **Controls → Edit Bindings**, assign **Toggle Infantry Menu**. It starts unbound. |

[Player helicopter controls](Guide.md#pick-up-troops-in-your-helicopter) · [AI airlift and escort](Guide.md#call-an-ai-helicopter) · [Mission Editor](Guide.md#set-up-infantry-in-the-mission-editor) · [Little Owl pilot notes](Pilot-notes.txt)

## Existing missions and known limits

Open a copy of an older mission before saving. Reassign troops from old stock infantry slots in the main cargo bay. For older rooftop missions, reselect both the aircraft landing point and the troops’ destination on the roof.

Crowded cover, blocked exits, steep ground and long routes can delay troops or prevent an AI delivery. Large battles can reduce frame rates, particularly at close range. Multiplayer is unsupported in this release.

To roll back, close the game, move the new plugin folder outside `BepInEx` and restore your previous folder and mission copies.

## Source and support

[Release and checksums](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.1.0.5) · [Build from source](BUILD.md) · [Credits](CREDITS.md) · [Issue tracker](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues)

When reporting a problem, include the map, vehicle, loadout, orders and steps to reproduce it. A short clip or a saved mission can help.

**AI disclosure.** AI tools assisted with code, art, voice lines, builds and testing.

