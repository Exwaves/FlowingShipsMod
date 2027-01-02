# RimWorld-Muelsyse-Mod · 0.8

[简体中文](README.zh-CN.md) · [Build and verify](BUILD.md) · [Security and privacy](SECURITY.md) · [Source license](LICENSE.md)

This independent snapshot lets players inspect and rebuild the single C# assembly shipped in [Workshop item 3863575528](https://steamcommunity.com/sharedfiles/filedetails/?id=3863575528&l=english). This unofficial, noncommercial fan mod brings Muelsyse, an ecologist from Arknights, and her water helpers to RimWorld 1.7. Install the playable mod through Steam. This repository is for review and verification.

Water stops evaporating at 70. On dry maps, use **Condense** to gather 5 water per in-game hour. Drag the gold marker on the water bar to enable automatic refills. Each swarm member that expires naturally on her map returns 5 water, up to 20 in all. Existing saves are supported. Automatic refills are off by default.

## Check your copy

The 0.8 file `1.7/Assemblies/Muelsyse.dll` is 218,112 bytes. Its SHA-256 is

```text
25742ef246e529b5bff721e995f89f79ca76f025fddc168db77c4c0413589877
```

You can check a file without executing it. In PowerShell, run `Get-FileHash -Algorithm SHA256 -LiteralPath 'path/to/Muelsyse.dll'`. For a stronger check, [build from this tag and compare the bytes](BUILD.md). A match identifies the file. It cannot establish that every behavior or dependency is safe.

## Where to look

| Question | Starting point |
| --- | --- |
| Which patches run? | [Bootstrap](Source/MuelsyseBootstrap.cs) and the Harmony attributes in [Source](Source/) |
| What is saved? | [Game state](Source/MuelsyseGameComponent.cs) and [reminders](Source/MuelsyseReminders.cs) |
| How are story images loaded? | [Local image loader](Source/MuelsyseStory.cs) |
| How is water tracked and saved? | [Water and save data](Source/MuelsyseGene_Hydro.cs) and [water bar](Source/MuelsyseGizmo_Hydro.cs) |
| When does she swim or condense? | [Job selection and Condense](Source/MuelsyseCondense.cs), [water search](Source/MuelsyseSwimAbility.cs) and [mist rendering](Source/MuelsyseMoonDew.cs) |
| When is water returned? | [Swarm expiry and refunds](Source/MuelsyseWaterCloneLifetime.cs) |
| When is back hair hidden? | [Swimming and hair rendering](Source/MuelsyseSwimming.cs) |
| How is disease immunity applied? | [Race definition](Review/1.7/Defs/Muelsyse_WaterClone_Race.xml), [disease filters](Source/MuelsyseWaterCloneHealth.cs) and [save migration](Source/MuelsyseWaterCloneLifetime.cs) |
| Where are the ability icons, captions and effects defined? | [Ability definitions](Review/1.7/Defs/), [button captions](Source/MuelsyseAbilityCommand.cs) and [Eco-Coupling rendering](Source/MuelsyseEcoCouplingVfx.cs) |
| What data accompanies the code? | [Selected XML](Review/) and [hashes for all 524 shipped files](Checksums/0.8/SHA256SUMS.txt) |

**Scope.** All 47 C# inputs to the release are represented. Private development comments and inactive developer branches are omitted. The [project](Source/Muelsyse.csproj) takes local reference paths and writes to a separate output folder. The XML files are edited review copies. They omit narrative material, descriptions, game text, most texture locations, the scenario, backstories and the main behavior tree. They are never compiled into the assembly. The manifest describes the unmodified Steam download, so it cannot be used to check those excerpts.

**Rights.** Source available for review under [limited terms](LICENSE.md). The original characters, names and setting belong to their respective rights holders. Commercial use is prohibited. This project is independent of Hypergryph, Yostar and Ludeon Studios and has no official endorsement. Character and game names, identifiers and API references identify the release and its dependencies. The repository does not grant rights in those properties or include game libraries, character artwork, sound, narrative scripts or playable assets.

Portions of the materials used to create this content/mod are trademarks and/or copyrighted works of Ludeon Studios Inc. All rights reserved by Ludeon. This content/mod is not official and is not endorsed by Ludeon.
