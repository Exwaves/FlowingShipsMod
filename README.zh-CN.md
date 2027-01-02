# RimWorld-Muelsyse-Mod · 0.8

[English](README.md) · [构建与核验](BUILD.md#简体中文) · [安全与隐私](SECURITY.md#简体中文) · [源码可见许可](LICENSE.md#简体中文)

这里提供[工坊条目 3863575528](https://steamcommunity.com/sharedfiles/filedetails/?id=3863575528&l=schinese) 的独立源码快照，供玩家审阅并复编随模组发行的唯一 C# 程序集。这是基于《明日方舟》角色缪尔赛思创作的非官方同人模组，为 RimWorld 1.7 添加了这位生态学家和她的流形助手。游玩请使用 Steam 工坊版。

水分降至 70 点时停止自然蒸发。没有河湖也能使用**凝露**，每游戏小时补充 5 点水分。拖动水分条的金色标记可以开启自动补水。与缪尔赛思同图自然到期的集群成员每名返还 5 点水分，四名共 20 点。兼容已有存档，自动补水默认关闭。

## 如何核对下载文件

0.8 版的 `1.7/Assemblies/Muelsyse.dll` 长度为 218,112 字节，SHA-256 如下。

```text
25742ef246e529b5bff721e995f89f79ca76f025fddc168db77c4c0413589877
```

无需运行 DLL。用实际文件路径替换示例中的路径，在 PowerShell 中运行 `Get-FileHash -Algorithm SHA256 -LiteralPath 'path/to/Muelsyse.dll'`。也可以[从对应标签编译后逐字节比较](BUILD.md#简体中文)。结果一致可以确认文件身份，不能保证所有行为和外部依赖都安全。

## 从哪里开始看

| 想了解的内容 | 建议入口 |
| --- | --- |
| Harmony 补丁加载 | [初始化](Source/MuelsyseBootstrap.cs)及[源码](Source/)中的 Harmony 标记 |
| 读写的游戏数据 | [游戏状态](Source/MuelsyseGameComponent.cs)和[提醒功能](Source/MuelsyseReminders.cs) |
| 剧情图片的本地读取 | [剧情窗口](Source/MuelsyseStory.cs) |
| 水分怎样变化，自动目标存在哪里？ | [水分与存档](Source/MuelsyseGene_Hydro.cs)和[水分条](Source/MuelsyseGizmo_Hydro.cs) |
| 如何选择游泳或凝露？ | [工作选择与凝露](Source/MuelsyseCondense.cs)、[水域查找](Source/MuelsyseSwimAbility.cs)和[雾气绘制](Source/MuelsyseMoonDew.cs) |
| 集群到期怎样返还水分？ | [集群寿命与结算](Source/MuelsyseWaterCloneLifetime.cs) |
| 游泳时怎样显示后发？ | [游泳与后发绘制](Source/MuelsyseSwimming.cs) |
| 流形如何免疫疾病？ | [种族定义](Review/1.7/Defs/Muelsyse_WaterClone_Race.xml)、[疾病筛选](Source/MuelsyseWaterCloneHealth.cs)和[读档清理](Source/MuelsyseWaterCloneLifetime.cs) |
| 图标、英文按钮与保护光环 | [技能定义](Review/1.7/Defs/)、[按钮显示](Source/MuelsyseAbilityCommand.cs)及[特效绘制](Source/MuelsyseEcoCouplingVfx.cs) |
| 游戏定义和翻译 | [XML 审阅摘录](Review/)及[发行包 524 个文件的校验清单](Checksums/0.8/SHA256SUMS.txt) |

**仓库范围**　保留构建发行版所需的 47 个 C# 源文件，清除了内部开发注释及未启用的开发分支。[工程文件](Source/Muelsyse.csproj)从命令行接收依赖路径，构建结果写入独立目录。XML 仅为审阅摘录，省略了剧情、描述、原版文字、大部分贴图路径、剧本、背景故事及主行为树，不参与 DLL 编译。清单对应 Steam 下载原件，不能用于校验这些摘录。

**权利说明**　原创部分依[源码可见许可](LICENSE.md#简体中文)供审阅。本作仅供非商业用途，禁止商用。原作角色、名称和设定的权利归各自权利人所有。项目与鹰角网络、悠星及 Ludeon Studios 无隶属或官方合作关系，未经官方背书。保留名称、程序标识和接口引用，用于识别发行文件及依赖。仓库不授予相关第三方权利，不附带游戏程序集、人物美术、音效、剧情脚本或可游玩素材。

Portions of the materials used to create this content/mod are trademarks and/or copyrighted works of Ludeon Studios Inc. All rights reserved by Ludeon. This content/mod is not official and is not endorsed by Ludeon.
