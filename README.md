# RimWorld-Muelsyse-Mod · 0.7.2

[简体中文](README.zh-CN.md) · [Build and verify](BUILD.md) · [Security and privacy](SECURITY.md) · [Source license](LICENSE.md)

This independent snapshot lets players inspect and rebuild the single C# assembly shipped in [Workshop item 3863575528](https://steamcommunity.com/sharedfiles/filedetails/?id=3863575528&l=english). This unofficial, noncommercial fan mod brings Muelsyse, an ecologist from Arknights, and her water helpers to RimWorld 1.7. Install the playable mod through Steam. This repository is for review and verification.

When Muelsyse swims toward the camera, her back hair is hidden. The side and rear views are unchanged, and her full hairstyle returns as soon as she stops swimming. Both permanent Flowing Shapes and swarm members are now immune to human and animal diseases. Loading an existing save clears their illnesses while preserving injuries, missing body parts and ability effects.

## Check your copy

The 0.7.2 file `1.7/Assemblies/Muelsyse.dll` is 208,384 bytes. Its SHA-256 is

```text
57e97e08e8d89252bf1836dc8607cbb9cf7198c3acfef5457cb416d4a5bf2b75
```

You can check a file without executing it. In PowerShell, run `Get-FileHash -Algorithm SHA256 -LiteralPath 'path/to/Muelsyse.dll'`. For a stronger check, [build from this tag and compare the bytes](BUILD.md). A match identifies the file. It cannot establish that every behavior or dependency is safe.

## Where to look

| Question | Starting point |
| --- | --- |
| Which patches run? | [Bootstrap](Source/MuelsyseBootstrap.cs) and the Harmony attributes in [Source](Source/) |
| What is saved? | [Game state](Source/MuelsyseGameComponent.cs) and [reminders](Source/MuelsyseReminders.cs) |
| How are story images loaded? | [Local image loader](Source/MuelsyseStory.cs) |
| When is back hair hidden? | [Swimming and hair rendering](Source/MuelsyseSwimming.cs) |
| How is disease immunity applied? | [Race definition](Review/1.7/Defs/Muelsyse_WaterClone_Race.xml), [disease filters](Source/MuelsyseWaterCloneHealth.cs) and [save migration](Source/MuelsyseWaterCloneLifetime.cs) |
| Where are the ability icons, captions and effects defined? | [Ability definitions](Review/1.7/Defs/), [button captions](Source/MuelsyseAbilityCommand.cs) and [Eco-Coupling rendering](Source/MuelsyseEcoCouplingVfx.cs) |
| What data accompanies the code? | [Selected XML](Review/) and [hashes for all 509 shipped files](Checksums/0.7.2/SHA256SUMS.txt) |

**Scope.** All 45 C# inputs to the release are represented. Private development comments and inactive developer branches are omitted. The [project](Source/Muelsyse.csproj) takes local reference paths and writes to a separate output folder. The XML files are edited review copies. They omit narrative material, descriptions, game text, most texture locations, the scenario, backstories and the main behavior tree. They are never compiled into the assembly. The manifest describes the unmodified Steam download, so it cannot be used to check those excerpts.

**Rights.** Source available for review under [limited terms](LICENSE.md). The original characters, names and setting belong to their respective rights holders. Commercial use is prohibited. This project is independent of Hypergryph, Yostar and Ludeon Studios and has no official endorsement. Character and game names, identifiers and API references identify the release and its dependencies. The repository does not grant rights in those properties or include game libraries, character artwork, sound, narrative scripts or playable assets.

Portions of the materials used to create this content/mod are trademarks and/or copyrighted works of Ludeon Studios Inc. All rights reserved by Ludeon. This content/mod is not official and is not endorsed by Ludeon.
