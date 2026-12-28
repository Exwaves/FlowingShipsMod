# Build and verify · 0.6.5

[简体中文](#简体中文)

Use a clean checkout of tag `v0.6.5`. These instructions target Windows with the .NET SDK pinned by [global.json](global.json) to 10.0.402 and PowerShell 7. The original inputs were RimWorld 1.7.5041 rev1065 and Harmony 3.0.0.0-rc.11. The four reference hashes in [REFERENCES.txt](Checksums/0.6.5/REFERENCES.txt) identify the exact assemblies. No download of external packages is needed. Obtain the references from your own installation. Biotech and Humanoid Alien Races are runtime requirements for playing the mod.

Open PowerShell at the repository root. Run the following blocks in order. Set the three paths using the prompts. The first folder contains the three game DLLs. The second input is the file `0Harmony.dll`. The third folder is the downloaded item root containing `About` and `1.7`, usually under `steamapps/workshop/content/294100/3863575528`.

### 1 · Inputs

```powershell
$game = Read-Host 'Game directory'
$harmony = Read-Host 'Full path to 0Harmony.dll'
$package = Read-Host 'Workshop item directory'
dotnet --version
pwsh -NoProfile -File ./Verify.ps1 -Game $game -HarmonyDll $harmony
if ($LASTEXITCODE) { throw 'Check reference versions' }
```

### 2 · Build

```powershell
dotnet build ./Source/Muelsyse.csproj -c Release "-p:RimWorldDir=$game" "-p:HarmonyDll=$harmony"
if ($LASTEXITCODE) { throw 'Build failed' }
pwsh -NoProfile -File ./Verify.ps1
if ($LASTEXITCODE) { throw 'Unexpected DLL' }
```

### 3 · Download and byte comparison

```powershell
pwsh -NoProfile -File ./Verify.ps1 -Package $package
if ($LASTEXITCODE) { throw 'Inspect package differences' }
$local = [IO.File]::ReadAllBytes((Resolve-Path ./artifacts/Muelsyse.dll).Path)
$download = [IO.File]::ReadAllBytes((Join-Path $package '1.7/Assemblies/Muelsyse.dll'))
if (![Linq.Enumerable]::SequenceEqual[byte]($local, $download)) { throw 'Bytes differ' }
'Identical DLLs'
```

The release target always includes `MUELSYSE_WORKSHOP`. Only the C# project is built. No mod installation is modified. Success reports 4 references, 1 output, 396 package files and identical DLL bytes. To verify only your download, run the package check alone. A different SDK, updated game, local changes, an added file or a newer Workshop version may produce a mismatch. Investigate before drawing security conclusions. A different platform has not been validated.

## 简体中文

使用 `v0.6.5` 标签的干净副本。验证环境为 Windows、PowerShell 7、.NET SDK 10.0.402、RimWorld 1.7.5041 rev1065、Harmony 3.0.0.0-rc.11。依赖的精确版本以[四个引用程序集的校验值](Checksums/0.6.5/REFERENCES.txt)为准。使用自己合法安装的依赖，无需下载额外的包。实际游玩还需要 Biotech 和 Humanoid Alien Races。

在仓库根目录打开 PowerShell，依次执行上方三段命令。

1. 依提示输入含三个游戏 DLL 的目录、`0Harmony.dll` 的完整路径，以及包含 `About` 和 `1.7` 的工坊条目目录。工坊条目通常位于 `steamapps/workshop/content/294100/3863575528`。检查 SDK 版本和四个引用文件。
2. 使用 Release 配置构建并核对输出。工程固定启用工坊编译条件，仅编译 C#，将结果写入仓库内的 `artifacts` 目录，不修改游戏安装。
3. 核对工坊下载目录的 396 个文件，并逐字节比较两个 DLL。成功时输出 `Identical DLLs`。仅验证下载包时，可单独运行第三段中的 `-Package` 命令。

SDK、游戏更新、本地修改、额外文件或工坊新版本都可能造成差异。出现不一致时请先核对输入条件。尚未验证其他平台。
