# Security and privacy · 0.8

[简体中文](#简体中文)

The Workshop package has one executable assembly. It runs inside the game and applies Harmony patches affecting characters, jobs, travel, combat, rendering and UI. It reads the mod's own story images and uses game APIs to persist mod settings and save data. Local game logs can contain pawn names, errors and installation details. The water gene saves the refill target, its enabled state, refill progress and evaporation timing with the pawn. The mod has no dedicated upload service.

Review of this release found no code initiating external network requests, collecting account details, accessing the clipboard, downloading programs, launching external processes or rewriting the active mod list. The assessment covers the supplied mod code. It does not certify the game, dependencies, other mods, future releases or unofficial copies. Harmony patches from several mods can interact.

The [verification script](Verify.ps1) reads local files and compares SHA-256 values. Review it and the project before running them. The DLL can also be checked with the operating system's hashing tools. Use an independently trusted copy of the manifest. Someone able to replace both a file and its manifest could make them agree.

For a security concern, [report it privately on GitHub](https://github.com/Exwaves/RimWorld-Muelsyse-Mod/security/advisories/new) or contact the repository owner through a trusted private channel. Include the release tag, observed behavior, file hashes and minimal reproduction steps. Redact names, paths, account identifiers and secrets. Do not upload personal saves, full logs, game assemblies or suspected malware.

## 简体中文

工坊包只有一个可执行程序集。代码在游戏进程内运行，通过 Harmony 修改人物、工作、旅行、战斗、渲染和界面行为。程序会读取模组自带的剧情图片，通过原版接口保存模组设置和存档状态。本地游戏日志可能包含人物名称、错误和安装信息。水分基因随角色保存自动补水目标、开关、达标状态和蒸发计时。模组没有专用上传服务。

本次代码检查未发现主动外部网络请求、收集账号资料、读取剪贴板、下载程序、启动外部进程或改写模组启用列表的逻辑。检查仅覆盖本次发行的模组代码，不为游戏本体、前置、其他模组、后续版本或非官方副本提供认证。多个模组的 Harmony 补丁可能相互影响。

[核验脚本](Verify.ps1)读取本地文件并比较 SHA-256。运行前请检查脚本与工程文件。也可使用系统自带工具单独检查 DLL。校验清单应来自独立可信的来源。若文件和清单同时被替换，两者仍可能一致。

发现安全问题时，请[通过 GitHub 私下报告](https://github.com/Exwaves/RimWorld-Muelsyse-Mod/security/advisories/new)或通过其他可信的私下渠道联系仓库所有者，并提供版本标签、观察到的行为、文件校验值和最少复现步骤。请隐去姓名、路径、账号标识和密钥，不要上传个人存档、完整日志、游戏程序集或可疑程序。
