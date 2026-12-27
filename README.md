> [!WARNING]
> **HIGHLY EXPERIMENTAL BETA — TESTERS NEEDED**
>
> Please try it in single-player and [report any issues you find](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues/new?template=bug-report.yml). Tell us which vehicle, map and order you used, what happened and how to reproduce it. Back up your missions and your existing Little Owl installation first.

# Ground Zero Infantry + Little Owl

Fly the **AH-16N Little Owl** and command infantry in **Nuclear Option**. Ground Zero extends Little Owl in a single mod. Build a squad, drop alongside a vehicle, take an objective and call for extraction.

**[Download Beta 7 for Windows x64](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/download/v1.1.0.5/Little-Owl-Ground-Zero-v1.1.0.5-beta.7.zip)** · [Release notes and checksums](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.1.0.5) · [Install or upgrade](#install)

![Ground Zero Infantry with the AH-16N Little Owl](Docs/Ground-Zero.jpg)

## What’s new in Beta 7

- **Build a mission.** Place individual BDF or PALA troops, weapon crews, or groups of 4, 8, 16 or 32. Pick their roles and click a destination, target or capture point. Use a named unit or group for a Destroy objective.
- **Plan an insertion.** Set a landing, rappel or airdrop in the editor. Assign the troops a separate order for after the drop. A rooftop landing needs a clear, flat area on the selected roof.
- **Call for extraction.** Open **INF → HELI** on the map and select a friendly AI helicopter. **AUTO** calls nearby teams and waits 30 seconds after boarding for your next order. With no override, it looks for a safe drop about 600 m from a reachable enemy objective. For manual pickup, select teams, choose **LAND**, mark the site and press **BOARD** once the aircraft settles.
- **Keep the squad together.** Survivors can share a ride, split when seats are limited and regroup later. A friendly AMMO truck can resupply troops aboard a parked vehicle or landed aircraft.

[Player guide](Guide.md) · [Mission editor](Guide.md#set-up-infantry-in-the-mission-editor) · [Helicopter controls](Guide.md#call-an-ai-helicopter) · [All changes](Changes.md) · [Build from source](BUILD.md)

## Install

Tested with **Nuclear Option 0.35.4** on Windows x64. This beta is for **single-player only**. The combined package includes Little Owl. Keep just one copy of the helicopter and its plugin installed.

1. In Steam, open **Nuclear Option → Manage → Browse local files**. Keep this folder open. It contains `NuclearOption.exe`.
2. Install [BepInEx 5.4.23.5 for Windows x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5) if needed. Launch the game once, then close it. Put [Blueprinter 2.2.1](https://github.com/nikkorap/NOBlueprinter-Releases/releases/tag/2.2.1) in `BepInEx/plugins`.
3. **Upgrading from standalone Little Owl or an earlier Ground Zero beta?** Close the game and move the old `Little Owl` folder outside `BepInEx`. Check for duplicate copies of `LittleOwl.dll`, `Ground_Zero_Infantry_Little_Owl.dll` and the AH-16N blueprint. If you used a mod manager, disable the separate Little Owl package there too.
4. Extract **Little-Owl-Ground-Zero-v1.1.0.5-beta.7.zip** into the game folder. Merge the `BepInEx` folders. Keep both files together.

```text
BepInEx/
└── plugins/
    └── Little Owl/
        ├── AH-16N Little Owl_1.0.6.nobp
        └── Ground_Zero_Infantry_Little_Owl.dll
```

5. Start a single-player mission. Look for the **AH-16N Little Owl** and check **Custom Cargo → Manage Cargo → Ground Zero Infantry** in the UH-90 Ibis. The BepInEx log should show **AH-16N Little Owl • Flight deck 1.1.0.5**. The aircraft blueprint keeps its existing filename.

The game should load a single copy of the plugin. If the Owl still deploys the old squad, close the game and check for older copies of Little Owl in every subfolder of `BepInEx/plugins`. Keep your backups outside the plugin directory.

## Try a mission

- **Build your own squad.** Place a soldier or a whole platoon, choose the faction, assign roles and give the troops orders. Test a friendly pickup against a PALA defensive position.
- **Send a transport.** Assign an AI landing, rappel or airdrop. Choose a separate destination for the troops after delivery.
- **First drop.** Take a four-person team in the Ibis. Land on level ground, deploy, then use **INF** on the map to give the squad a destination.
- **Combined assault.** Pack troops with compatible cargo in a C-75 Mercator or add teams to a landing craft in the Mission Editor. Watch the ramp, team spacing and vehicle support after unloading.
- **Recovery.** Send a suitable friendly vehicle to pick up a team. Try a second order en route. For a helicopter extraction, make sure the survivors fit.

See the [player guide](Guide.md) for cargo limits, fast ropes, parachutes, target selection, pickup orders and Mission Editor controls.

## Known limits

Crowded cover, obstructed exits, steep ground and long vehicle routes can still delay a team. AI pilots may miss a delivery. A captured site can change hands if every team leaves. Large battles can reduce frame rates, particularly at close range.

To roll back, close the game, move the new folder out of `BepInEx` and restore your previous Little Owl folder. Load a mission saved before you added beta squad assignments.

**AI disclosure.** AI tools assisted with code, art, voice lines, build preparation and testing. See the [credits](CREDITS.md) for tools and references.

[Report a problem](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues/new?template=bug-report.yml)

