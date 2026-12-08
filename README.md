# LARP Trainer

给 Windows 上 LARP 故事模式用的中文键盘修改器。先在面板底部选账户、填好余额，再切回游戏按 **小键盘 2**。面板记住设置，游戏保持焦点。开关开启、关闭和单次操作各有一种短音。

## 下载和首次使用

**只下载一个文件**，适用于 Windows 10/11 x64 和 .NET Framework 4.8。[下载 larp-trainer.exe（0.1.1）](https://github.com/Yoshi-233/larp-trainer/releases/download/0.1.1/larp-trainer.exe) · [发布说明](https://github.com/Yoshi-233/larp-trainer/releases/tag/0.1.1)

1. 双击 `larp-trainer.exe`，点 **准备运行组件**。EXE 内置配套的 Kerosene 0.9.2-alpha 和 ViceHook，可离线安装。面板会显示安装位置。
2. 正常启动 LARP 并读档。如果首次安装时游戏已经打开，请先保存并退出游戏，再正常启动一次。以后可以先玩游戏，再打开修改器。已手动装好相同版本且当前游戏已加载的玩家可以直接使用。
3. 面板显示「本次游戏已加载 ViceHook」后，打开 Num Lock，把焦点切回游戏窗口。例如在面板选择「银行（BuckMe）」，记下原余额，填入 12,345，切回游戏按 **小键盘 2**，再打开银行界面核对。要恢复原余额，填回原数后再按一次。

组件装在当前 Windows 用户的 `%LOCALAPPDATA%\larp\mods`，同一用户下使用该目录的 LARP 安装会共享这些组件。游戏目录和存档均无需改动。程序会自动识别正在运行的 LARP；如果有多个实例，请选定正在使用的目录。有手动安装时，可在准备前选定 LARP 目录，面板会校验并复用匹配的组件。遇到冲突时，面板会提示具体文件。

面板可识别 LARP 官方 Windows 版 **1.2.4、1.2.5 和 1.2.6-rc.1**。游戏操作需要 Kerosene 支持的游戏构建 **1.0.2.1**（`1794606036`）。**0.1.1 提供的是组件准备功能**。Num 4–7 的每日无氧、有氧、饥饿和疲劳仍待实现。

## 测试者怎样反馈

请附上修改器版本、LARP 完整版本号、当前角色、按下的快捷键、面板提示，以及游戏里操作前后的实际数值。例如测试改钱时，记录原余额，将随身现金预设为 12,345，按小键盘 2，然后买一件价格已知的商品，记录扣款后的余额。版本识别成功、听到提示音和游戏内数值变化请分别记录。[提交测试结果](https://github.com/Yoshi-233/larp-trainer/issues)

## 快捷键

| 数字小键盘 | 功能 | 行为 |
|---|---|---|
| Num 0 | 无敌 | 开关，读回角色「可受伤」状态 |
| Num 1 | 无限弹匣 | 开关，作用于开启时的角色。接口回执确认指令执行，剩余弹药需在游戏里试射核对 |
| Num 2 | 设置余额 | 应用面板预填的目标值，回执要与目标相符 |
| Num 3 | 自动补足余额 | 开启时记住账户和目标，仅在余额跌破时补足，保留新增收入。切换角色后需重新开启 |
| Num 8 / Num 9 | 清除 / 加满警星 | 读取游戏当下允许的最高警星，操作后核对实际警星 |
| Alt + Num 1 | 杰森与露西娅好感度 | 应用预选档位，保留章节对感情进度的限制 |
| Alt + Num 2 | 犯罪侧写 | 预先选择角色和档位，可选专业、老练、暴力、疯狂。角色已处于特殊剧情状态时保留原值 |
| Alt + Num 3 / 4 | 回满专注 / 自动补充专注 | 前者执行一次，后者定期补充，再按关闭 |
| Ctrl + Alt + Home | 暂停 / 恢复 | 暂停面板快捷键和定期补充。已作用于角色的无敌、无限弹匣可用原键关闭 |

随身现金可填 **1–20,000**，银行和藏钱处可填 **1–999,999,999**。例如要设为 100 万，请选银行。游戏还需已创建相应货币物品。成功时面板显示回执，失败时显示原因。自动补足按几秒一次的周期检查，大额消费前仍需有足够余额。设置保存在 `%LOCALAPPDATA%\LarpTrainer\panel.cfg`。

LARP 的 Classic PC 飞行配置也使用小键盘，驾驶飞机时可暂停本面板，或在 LARP 里调整飞行键位。关闭面板时，它会尝试还原自己开启的无敌和无限弹匣。

## 编译和验证

Windows PowerShell，仓库根目录运行以下命令。使用 Windows 的 64 位 .NET Framework C# 编译器。首次构建从 Kerosene 官方发行页下载固定版本并校验 SHA-256，之后可复用 `build` 里的缓存。仅打包两个插件文件、配套数据和许可证。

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
- 如果重启游戏后面板仍提示尚未加载，请确认实际使用的是上述版本的 LARP，并检查启动环境是否设置了 `LARP_NO_MODS=1`。该设置会禁用插件。多个安装目录里的同名插件会按 LARP 自身的查找顺序生效。[LARP 插件目录说明](https://github.com/larpcity/larp/blob/v1.2.5/apps/larp/src/mods.rs)
- 要停用 0.1.1 准备的组件，请退出游戏，在面板显示的用户插件目录中将 `ViceHook.dll` 和 `Kerosene.asi` 移到备份目录。若其他模组也在使用 ViceHook，请保留该 DLL。`Kerosene` 子目录可能含有个人设置，可以保留或备份。

## 致谢与许可

运行时依赖 [Kerosene](https://github.com/ACDevkit/Kerosene/blob/v0.9.2-alpha/src/lab.cpp) 和 [ViceHook](https://github.com/0x000NULL/vicehook)。余额回执遵循 Kerosene 的钱包接口。角色感情、侧写和专注的接口参考 **worldsmith by worldsmithh**。[角色机制来源](https://github.com/worldsmithh/WorldSmithTrainerVI/blob/210e726ee3e6961096435ba6f22766d56292466b/core/src/character.rs) · [原作者署名](notices/worldsmith.md)

本项目源码采用 GPL-3.0-or-later。内置组件取自 Kerosene 的 `v0.9.2-alpha` LARP 发行包，保留上游二进制和数据文件。安装后可在 `Kerosene\licenses` 查看组件许可证和第三方署名。[本项目许可证](LICENSE) · [运行组件原始发行页](https://github.com/ACDevkit/Kerosene/releases/tag/v0.9.2-alpha)
