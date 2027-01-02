# Build Ground Zero Infantry + Little Owl

> [!IMPORTANT]
> The public source here builds **v1.2.0.18**. To play **v1.2.0.26**, use the [install ZIP on the release page](https://github.com/Talon-One-Fighter-Squadron/Little-Owl-Ground-Zero/releases/tag/v1.2.0.26) and follow the [installation steps](README.md#install).

This tree builds one BepInEx plugin. The AH-16N airframe loads through Blueprinter. All infantry gameplay runs in the same plugin as the aircraft.

## Build the plugin on Windows

Close Nuclear Option. Use a short checkout path, a .NET 8 SDK and your own installation of Nuclear Option 0.35.4 with BepInEx 5.4.23.5 and Blueprinter 2.2.1. From the repository root, point the script at the directory containing `NuclearOption.exe`.

```powershell
.\Build-FlightDeck.ps1 -GamePath 'D:\SteamLibrary\steamapps\common\Nuclear Option'
Get-FileHash -Algorithm SHA256 -LiteralPath '.\Candidate\Ground_Zero_Infantry_Little_Owl.dll'
```

The local tripod display uses the prebuilt `Baked/LinkPanel.png`. To regenerate its labels and dial after artwork changes on Windows, run `.\Art\LinkPanel.ps1` with PowerShell 7 and the standard Consolas font for the fallback labels before compiling.

Use the game's own HUD lettering and the existing instrument palette for new in-game displays. Resolve the loaded font through `FieldInstruments.Font` and reuse the result. The rangefinder and phone share Brass Mono Regular HUD when available. The phone samples the native atlas once locally and uses the baked fallback if the GPU cannot supply it. Keep the flight and field fonts in the game. Do not package the game's font files.

The build reads the local managed libraries and embeds the mod resources from `Baked`. No game binaries are included. The compiler uses the original assembly name and writes the finished plugin as `Ground_Zero_Infantry_Little_Owl.dll`. The BepInEx ID remains `local.littleowl.flightdeck` to retain existing settings.

For local testing, pair that file with `AH-16N Little Owl_1.0.6.nobp` from the same release. See the [install steps](README.md#install). Keep a separate backup before changing a working installation. Avoid installing two copies of the plugin.

The multiplayer build references `Mirage.SocketLayer.dll` and `com.rlabrecque.steamworks.net.dll` from the game's managed directory. Give each tester the same compiled DLL and blueprint. Compare the SHA-256 and `Ground Zero session build` on both PCs before testing. Separate builds can have the same display version but different module IDs. Keep test helpers and local profile data out of distributed packages.

## Edit the AH-16N

The aircraft mesh, materials, rig and cockpit are built from `Model` and `Paint`. The existing geometry in `Baked/Aircraft.bin` can be used directly when packaging the aircraft. To regenerate the Blender scene and geometry, work in a copy. This rewrites generated assets.

```powershell
.\Build-Airframe.ps1 -BlenderPath 'C:\Program Files\Blender Foundation\Blender 5.3\blender.exe' -PythonPath 'python'
```

Use Blender 5.3 with its meshoptimizer library, Python 3, NumPy and SciPy. The script builds the lighter hardware and full model, maps the livery, then runs the geometry pass. Open `LittleOwl.blend` for the editable aircraft. For the supplied liveries, leave the maps in `Model/Maps` in place. To regenerate liveries with `Paint/patterns.py`, install Pillow and OpenCV and make sure Bahnschrift is available.

For the blueprint, prepare a dedicated [Blueprinter Editor](https://github.com/nikkorap/NOBlueprinter-Editor) project using your own game files and compatible Unity editor. Do this separately from the game folder. The script copies the aircraft editor scripts into that project, runs the blueprint build and writes to `Mods`.

```powershell
.\Build-Blueprint.ps1 -ProjectPath 'D:\Modding\Blueprinter' -EditorPath 'D:\Unity\Editor\Unity.exe'
```

The rescue model and rocket pod have separate sources in `Model/rescue_art.py` and `Model/APKWS`. Rebuild the plugin after changing the corresponding resources in `Baked`.

## Edit Ground Zero equipment

Open `Evidence/AirborneKit/AirborneKit.blend`. The equipment meshes include their detail levels. Preserve object names, origins, socket positions, attributes and UVs. Edit the mesh in Edit Mode. The plugin computes character poses at runtime on the installed game rig.

Export to a separate file. First try the unchanged scene to verify your tools.

```powershell
blender --background .\Evidence\AirborneKit\AirborneKit.blend --python-exit-code 5 --python .\Art\export_blender.py -- .\Evidence\AirborneKit\checked.bin
python .\Tools\scene_audit.py .\Evidence\AirborneKit\checked.bin
```

The audit compares triangle corners, UVs and normals with `Baked/AirObjects.bin`. Intentional edits will register as differences. Keep the original file before substituting an edited export. Recheck grip, shoulder and sight alignment in game.

Run `python Art/build.py` only when you want to regenerate equipment, textures and canopy from the procedural art source. That replaces custom exports. The extension's shader sources and Unity editor tool are in `Art`. The aircraft formation shader is in `Src`. The Windows bundles are included so normal plugin builds require no Unity editor.

## Audio and testing

`Art/Audio` holds seven sound reels and two voice sessions. Run `python Art/sound.py` with NumPy, SciPy and SoundFile to regenerate the infantry PCM files. The plugin embeds the supplied resources. After a change, test a deployment, an INF order, boarding, extraction and a second deployment in single-player. Check the BepInEx log for duplicate loads before reporting a bug.

## First-person optics

The release includes the finished sight housings, reticles and moving parts under `Baked`. Keep those files for a normal plugin build. To regenerate the sight models, `Art/field.py` and the full `Art/build.py` also need the original `Art/CG_Monstrum2x.obj` modeling input, which is excluded from the public source archive. If you have that input, run `python -B Art/field.py` in a working copy with NumPy, SciPy and Pillow installed.
