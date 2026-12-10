# LARP Trainer

[English](README.md) · 简体中文

Windows 上的 LARP 故事模式中英文修改器。每项功能都有按钮和游戏内快捷键。打开面板可用鼠标直接点，游戏在前台时可用数字小键盘。面板用绿色和文字标明开启状态，执行一次的按钮只短暂亮起。

## 已验证的 LARP 启动器（Windows NVIDIA 版）

新版 LARP 发布后可以直接试用。面板用已知启动器的文件哈希显示版本名称。执行游戏内操作时，修改器 0.4.0-alpha 会核对 Kerosene 0.9.2-alpha 和游戏构建 1.0.2.1。

下表记录目前验证过的官方启动器，它们均已成功加载修改器 0.3.0 自带的 ViceHook 0.3.2 插件。后续标签测过后可继续补入。

| LARP 版本 | 已验证的标签 |
| --- | --- |
| 1.3.0 | `v1.3.0`（正式版）、`v1.3.0-rc.1` |
| 1.3.1 候选版 | `v1.3.1-rc.1`、`v1.3.1-rc.2`、`v1.3.1-rc.3`、`v1.3.1-rc.3-test1` |

这些版本在面板上会显示「未收录的构建」，这条提示不会拦截操作。测试跑到了插件加载；改钱、无敌等功能在这些版本里的实际效果，还需要进入故事模式读档验证。[六个标签的 Windows 测试记录](https://github.com/Yoshi-233/larp-trainer/actions/runs/48447710925)

## 安装与启动

已经能用 LARP 进入故事模式的玩家，只需下载一个 `larp-trainer.exe`，用自己的游戏和存档即可。修改器 0.2.0 实测搭配官方 Windows 版 LARP 1.2.6-rc.1 和游戏 1.0.2.1（1794606036）。[下载 0.4.0-alpha 修改器 EXE](https://github.com/Yoshi-233/larp-trainer/releases/download/0.4.0-alpha/larp-trainer.exe) · [Alpha 发布说明](https://github.com/Yoshi-233/larp-trainer/releases/tag/0.4.0-alpha) · [稳定版 0.3.0](https://github.com/Yoshi-233/larp-trainer/releases/tag/0.3.0) · [实测的 LARP 版本](https://github.com/larpcity/larp/releases/tag/v1.2.6-rc.1)

1. 在 64 位 Windows 10/11 上双击 `larp-trainer.exe` 打开面板。首次启动时跟随 Windows 界面语言，中文系统使用简体中文，其他系统使用英语。随时可在顶部 **Language / 语言** 选择 English 或简体中文；下次打开会沿用选择。EXE 可以放在桌面或 LARP 目录。面板需要 .NET Framework 4.8 或 4.8.1，如果系统提示缺少运行库，安装微软提供的 **4.8 运行时**。[微软运行时下载](https://dotnet.microsoft.com/zh-cn/download/dotnet-framework/net48)
2. 首次点 **准备运行组件**。ViceHook 和 Kerosene 0.9.2-alpha 已打包在 EXE 中，面板会离线校验并安装。如果有多套 LARP，先点 **选择 LARP 目录**，选中含 `bin\larp.exe` 或 `larp.exe` 的那一套根目录。
3. 保持面板打开，用平时的 LARP 启动器进入故事模式。如果准备组件时游戏已经开着，先保存，再重启游戏一次。面板显示「本次游戏已加载 ViceHook」且角色能自由活动后，就能用鼠标点面板按钮，或打开 **Num Lock** 在游戏里按数字小键盘快捷键。

日常功能用内置组件即可。**力量和有氧一键满级** 首次使用会额外联网下载约 34 MiB 的 StorySave，之后复用本机缓存。保存和重进游戏的步骤见下方该功能的说明。

组件默认安装到 `%LOCALAPPDATA%\larp\mods`，面板也会复用已手动安装且版本匹配的组件。当前目录和预设记在 `%LOCALAPPDATA%\LarpTrainer\panel.cfg`。角色开关在新的游戏进程中默认关闭。

## 快捷键和按钮

| 快捷键 | 面板功能 | 使用方式 |
|---|---|---|
| Num 0 | 无敌 | 开关。核对当前角色能否受伤，再按还原。 |
| Num 1 | 无限弹匣 | 开关。作用于开启时的角色，使用已有武器。 |
| Num 2 | 应用目标余额 | 先选随身现金、银行或藏钱处，再填目标金额。成功后显示实际余额。 |
| Num 3 | 自动补足余额 | 开关。记住开启时的角色、账户和目标，余额低于目标时补足，超过目标的收入会保留。 |
| Num 4 | 登记一组无氧 | 登记一组 12 次卧推，面板显示游戏记录的训练完成总次数变化。 |
| Num 5 | 登记一组有氧 | 登记一组 60 秒跑步机，同样核对训练完成次数。 |
| Num 6 / Num 7 | 设置饥饿 / 疲劳 | 先在面板填 0–100，0 为最低。只改当前角色对应的生活属性。 |
| Num 8 / Num 9 | 清警星 / 加满警星 | 操作后显示游戏接受的星数，章节可能限制可用上限。 |
| Alt + Num 1 | 应用好感度 | 先选两位主角的关系档位。遇到章节限制，面板显示游戏结果。 |
| Alt + Num 2 | 应用犯罪侧写 | 先选杰森或露西娅，再选专业、老练、暴力或疯狂。特殊剧情侧写由游戏保留。 |
| Alt + Num 3 | 回满专注 | 补满一次，显示游戏专注槽的读数。 |
| Alt + Num 4 | 无限专注 | 开关。在面板运行、快捷键启用期间持续补满当前角色的专注槽。技能能否发动仍由游戏决定。 |
| Alt + Num 5 | 隐身 | 开关。人物模型保持可见，对当前人物启用路人忽略、警察侦测及目击报告抑制，开启时清理已有警星和警方关注。 |
| Alt + Num 6 | 力量和有氧一键满级 | 为当前主角排队处理最近的自动存档。绿色按钮显示等待、写入或处理结果。具体步骤见下节。 |
| Alt + Num 7 | 消除警方关注 | 单独清除角色的警方关注记录。已经 0 星但仍在被关注时也能使用，会核对当地记录、警方法律状态和关注区域。 |
| Alt + Num 8 | 无限体力 | 开关。补满当前角色的体力，将运动体力消耗倍率设为零。关闭时恢复开启前的倍率。 |
| Ctrl + Alt + Home | 暂停或恢复快捷键和自动补充 | 可在驾驶、聊天或键位冲突时使用。无敌、弹匣、体力等已写到角色上的开关应分别关闭。 |

随身现金可设为 **1–20,000**，银行及藏钱处可设为 **1–999,999,999**。例如先选藏钱处、填 3,600、点 **Num 2** 即可。自动补钱按周期检查，目标账户须已在游戏内建立。关闭面板时会尝试还原本面板为该角色开启的无敌、弹匣、体力及隐身。

隐身的街头对照中，角色保持可见，警员停止交战，警星保持为零。近处 NPC 仍可能察觉角色在场。任务强制识别尚待验证。[0.2.0 实机结果](docs/0.2.0.md)

## 力量和有氧满级

1. 在游戏里切换到要练的主角，点击 **力量和有氧满级**，或在游戏内按 **Alt + Num 6**。面板会显示角色名。再点一次可取消。
2. 正常保存并退出游戏，保持修改器打开。面板读取这个数据目录内最新的故事自动存档。第一次使用此功能还会下载约 34 MiB 的 StorySave 1.0.0 并校验 SHA-256，以后复用下载缓存。
3. 等面板显示具体等级，再启动游戏并选 **继续**。杰森的力量上限为 4，露西娅为 5，两人的有氧上限均为 4。手动存档、另一主角和体重保持原值。

如果启动器使用自定义 `LARP_DATA_DIR`，请让修改器继承同一个环境变量。工具要求能唯一确定故事自动存档，写入前后都会检查文件，重新打开验证成功后才提交下一版。已满级时会直接显示结果。卧推和跑步机均已验证单次训练完成数，手机健身页的每日进度尚待核对。

## 瞬移和批量收集（0.4.0-alpha）

| 快捷键 | 用法 |
| --- | --- |
| Ctrl + 小键盘 1 | 在游戏地图设导航点，关闭地图后按键，角色或当前车辆会传送到该处地面。 |
| Ctrl + 小键盘 2 | 在面板输入 `X Y` 自动找地面，输入 `X Y Z` 则按指定高度传送。小数用点，坐标用空格隔开。 |
| Ctrl + 小键盘 3 | 记录当前位置，本次游戏期间有效。 |
| Ctrl + 小键盘 4 | 返回刚才记录的位置。 |
| Ctrl + 小键盘 5 | 排队登记选中的收集品，再按一次可取消。 |

使用收集功能时，先在游戏里切换到要接收卡片的主角。在面板选择一类或「全部支持的收集类别」，按 **Ctrl + 小键盘 5**，正常保存并退出游戏，保持面板打开。等面板显示新增数量后，重新启动 LARP 并选「继续」。收集组件和 Python 已内置，首次写档会下载并核验与训练功能共用的 StorySave。

- **收藏卡**最多登记 480 张。缺少的卡片物品会进所选主角的背包，另一主角已有的卡片会保留，已标记售出的卡片也会保留出售状态。套卡交付和奖杯仍取决于游戏内事件。
- **刊物**支持 11 本已识别的杂志和 1 条书籍或漫画记录。游戏的整个刊物分类还包括其他条目。
- **名表**最多登记 34 款已发现样式。其中 8 款取决于对应据点的奖励领取进度。衣柜里的可穿戴物品另算。

写档前会重开新存档校验，并把原始自动存档备份到 `<LARP 数据目录>\LarpTrainer-backups`，面板会显示具体路径。还原时先退出游戏和修改器，把当前对应的自动存档槽目录移到安全位置，按原名建回该槽，再将备份里整个 `vN` 子目录复制进去。手动存档在其他槽位。新增功能已覆盖模拟游戏回执和合成存档，真实游戏里的落点、背包和图鉴仍需实测。

收集模块是基于 Save Garage 的非官方改编，使用 v1.56.0 版的登记规则。[上游收集逻辑](https://github.com/NotHGM/save-garage/blob/v1.56.0/engine/collectibles2.py)

## 反馈

请附修改器与 LARP 版本、当前主角、按钮或快捷键、面板原文、操作前后的游戏数值。画面或提示涉及剧情时也请附上章节。[反馈问题](https://github.com/Yoshi-233/larp-trainer/issues)

## 编译和验证

Windows PowerShell，仓库根目录运行以下命令。需要 Git for Windows 和 64 位 .NET Framework C# 编译器。首次构建拉取固定提交的 Save Garage 源码，并下载校验 Kerosene 和 Python 嵌入包，之后可复用 `build` 里的缓存。编译器把运行组件、训练处理脚本和许可证打包进一个 EXE。

```powershell
git clone https://github.com/Yoshi-233/larp-trainer.git
cd larp-trainer
.\build.ps1 -Test
.\build\larp-trainer.exe
```

输出文件为 `build\larp-trainer.exe`。`-Test` 会检查组件的首次安装、重复安装、修复、冲突保护、模拟游戏回执、进程识别和 Windows 窗口启动。GitHub Actions 手动运行时还会检查三个指定发行包里启动器的插件发现行为。只编译可执行 `.\build.ps1`。测试中的游戏回执来自本地模拟，真机联调需运行上述 LARP 和 Kerosene 组合。

## 兼容性和排查

- 修改器通过实际组件目录下的 `Kerosene\lab.run` 发送游戏操作，在同一目录下的 `ViceHook.log` 读取带本次标记的结果。首次操作会检查 Kerosene 版本、游戏构建以及当前角色。快捷键仅在对应的游戏窗口处于前台时触发。
- 提示未收到回执时，先确认游戏已取消暂停，日志中能看到 `[Kerosene] v0.9.2-alpha ready (game 1794606036,`，并检查选中的游戏目录。已有的其他工具命令会保留。异常退出若遗留 `lab.run`，请先退出游戏和写入它的工具，再将文件重命名备查。
- 如果重启游戏后面板仍提示尚未加载，请核对当前启动器实际使用的插件目录，并检查启动环境是否设置了 `LARP_NO_MODS=1`。该设置会禁用插件。多个安装目录里的同名插件会按 LARP 自身的查找顺序生效。[LARP 插件目录说明](https://github.com/larpcity/larp/blob/v1.2.5/apps/larp/src/mods.rs)
- 要停用面板准备的组件，请退出游戏，在面板显示的用户插件目录中将 `ViceHook.dll` 和 `Kerosene.asi` 移到备份目录。若其他模组也在使用 ViceHook，请保留该 DLL。`Kerosene` 子目录可能含有个人设置，可以保留或备份。

## 致谢与许可

运行时依赖 [Kerosene](https://github.com/ACDevkit/Kerosene/blob/v0.9.2-alpha/src/lab.cpp) 和 [ViceHook](https://github.com/0x000NULL/vicehook)。余额回执遵循 Kerosene 的钱包接口。角色感情、侧写、专注和警方关注的接口参考 **worldsmith by worldsmithh**。[角色机制来源](https://github.com/worldsmithh/WorldSmithTrainerVI/blob/210e726ee3e6961096435ba6f22766d56292466b/core/src/character.rs) · [原作者署名](notices/worldsmith.md)

Based on Save Garage by NotHGM (https://github.com/NotHGM/save-garage)

训练功能参考 Save Garage 整理的角色体质字段，通过 Cuebert 的 StorySave 读写并重新打开自动存档。[字段研究署名](notices/save-garage.txt) · [StorySave 1.0.0](https://github.com/Cuebert/gta6-save-editor/releases/tag/v1.0.0)

本项目源码采用 GPL-3.0-or-later。内置组件取自 Kerosene 的 `v0.9.2-alpha` LARP 发行包，保留上游二进制和数据文件。安装后可在 `Kerosene\licenses` 查看组件许可证和第三方署名。[本项目许可证](LICENSE) · [运行组件原始发行页](https://github.com/ACDevkit/Kerosene/releases/tag/v0.9.2-alpha)
