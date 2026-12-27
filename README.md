> [!WARNING]
> **HIGHLY EXPERIMENTAL BETA — TESTERS NEEDED**
>
> Please try it in single-player and [report any issues you find](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues/new?template=bug-report.yml). Tell us which vehicle, map and order you used, what happened and how to reproduce it. Back up your missions and your existing Little Owl installation first.

# Ground Zero Infantry + Little Owl

Fly the **AH-16N Little Owl** and command infantry in **Nuclear Option**. Ground Zero extends Little Owl in a single mod. Build a squad, drop alongside a vehicle, take an objective and call for extraction.

**[Download the Windows x64 beta ZIP](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/download/v1.1.0.4-beta.1/Little-Owl-Ground-Zero-v1.1.0.4-beta.1.zip)** · [Player guide](Guide.md) · [Release notes](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.1.0.4-beta.1) · [Build from source](BUILD.md)

## Install

Tested with **Nuclear Option 0.35.4** on Windows x64. The infantry features are for single-player. Other versions and multiplayer are unverified.

1. In Steam, open **Nuclear Option → Manage → Browse local files**. Keep this folder open. It contains `NuclearOption.exe`.
2. Install [BepInEx 5.4.23.5 for Windows x64](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5) if needed. Launch the game once, then close it. Put [Blueprinter 2.2.1](https://github.com/nikkorap/NOBlueprinter-Releases/releases/tag/2.2.1) in `BepInEx/plugins`.
3. **Upgrading from Little Owl?** With the game closed, move your old `Little Owl` folder outside `BepInEx`. Check the rest of `plugins` for a second copy of `LittleOwl.dll` or the AH-16N blueprint. Keep backups outside the plugin folder.
4. Extract **[Little-Owl-Ground-Zero-v1.1.0.4-beta.1.zip](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/download/v1.1.0.4-beta.1/Little-Owl-Ground-Zero-v1.1.0.4-beta.1.zip)** into the game folder. Merge the `BepInEx` folders. The two files below belong together.

```text
BepInEx/
└── plugins/
    └── Little Owl/
        ├── AH-16N Little Owl_1.0.6.nobp
        └── Ground_Zero_Infantry_Little_Owl.dll
```

5. Start a single-player mission. Look for the **AH-16N Little Owl** and check **Custom Cargo → Manage Cargo → Infantry Squad** in the UH-90 Ibis. The plugin still identifies itself as **AH-16N Little Owl • Flight deck 1.1.0.4** in the BepInEx log. The aircraft blueprint keeps its existing filename.

The named release ZIP contains both parts. GitHub’s automatic source archives contain the editable project. You can [check the installer’s SHA-256](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/download/v1.1.0.4-beta.1/SHA256SUMS.txt) before extracting it.

## Try a mission

- **First drop.** Take a four-person team in the Ibis. Land on level ground, deploy, then use **INF** on the map to give the squad a destination.
- **Combined assault.** Pack troops with compatible cargo in a C-75 Mercator or add teams to a landing craft in the Mission Editor. Watch the ramp, team spacing and vehicle support after unloading.
- **Recovery.** Send a suitable friendly vehicle to pick up a team. Try a second order en route. For a helicopter extraction, make sure the survivors fit.

See the [player guide](Guide.md) for cargo limits, fast ropes, parachutes, target selection, pickup orders and Mission Editor controls.

## Known limits

Crowded cover, obstructed exits, steep ground and long vehicle routes can still delay a team. AI pilots may miss a delivery. A captured site can change hands if every team leaves. Large battles can reduce frame rates, particularly at close range.

To roll back, close the game, move the new folder out of `BepInEx` and restore your previous Little Owl folder. Load a mission saved before you added beta squad assignments.

[Credits](CREDITS.md) · [Report a problem](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/issues/new?template=bug-report.yml)

