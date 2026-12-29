# 学校工具箱（School Toolkit）

[English](README.md)

学校工具箱是适用于 Windows Steam 版《Mind Over Magic》的 BepInEx 5 便利模组。按 **F9** 打开设置，按 **F10** 显示或隐藏角色状态。状态面板初始隐藏，快捷键可在设置中修改。

## 安装与更新

1. 安装 **Windows x64 版 BepInEx 5**，启动游戏一次以完成初始化。 [BepInEx 安装指南](https://docs.bepinex.dev/articles/user_guide/installation/index.html)
2. 退出游戏，将 `SchoolToolkit` 发布 ZIP 解压到 `mindovermagic.exe` 所在的游戏目录。模组沿用 `BepInEx/plugins/PortraitStatus/PortraitStatus.dll` 路径，更新时替换旧 DLL 即可保留设置。
3. 启动游戏，按 **F9**，在顶部选择 **中文** 或 **English**。模组会保存选择。首次安装和还没有语言设置的旧配置默认使用中文。

模组界面和「批量指派」菜单中的任务名称使用模组设置的语言。游戏原生界面、角色名和游戏警告仍跟随游戏语言。

## 功能与操作

| 功能 | 操作 |
| --- | --- |
| 角色状态与共同活动 | 按 **F10** 打开。可按信念、目标信念、生命、法力或等级排序，点击头像选中角色。「共同活动」显示共用卧室、用餐和娱乐偏好。 |
| 学校待办 | 在 **F9 → 待办清单** 添加、编辑、完成或拖动排序。各学校分别存储。 |
| 批量指派 | 多选物件，右键任务按钮，再选执行角色。已标记的任务也可从「批量指派」入口选择。菜单会显示每个角色能接几项，符合条件的任务加入原生立即执行列表，保留已有指令。 |
| 日程与角色列表 | 用 **<**、**>** 将日程提前或推迟一小时，用「复制」创建自定义日程。可把角色拖到自定义日程的群组筛选器，或右键移除成员。在日程、群组和禁用餐食面板点击角色可打开详情。 |
| 建造标尺 | 在 **F9 → 建造标尺** 设置长度、间距和数量。编辑模式下左键拖动、右键移除。标尺在本次载入期间有效。 |
| 批量拆除 | 在原生拆除工具里选「级联」或「框选」，沿用当前筛选条件，确认后提交任务。 |
| 库存与制作 | 在库存搜索栏旁切换「列表 / 紧凑」。紧凑模式下按住 **Shift** 可展开多个分类。制作队列和配方列表会显示成品库存。 |

## 排查与卸载

- 如果按 **F9** 没反应，在 `BepInEx/LogOutput.log` 里搜索 `School Toolkit`，查看加载或补丁错误。报告问题时可附上游戏构建、模组版本、BepInEx 版本和相关日志。
- 卸载时先退出游戏，再移除 `BepInEx/plugins/PortraitStatus/PortraitStatus.dll`。保留 `BepInEx/config/local.portraitstatus.cfg` 可留存设置与各学校的待办清单。

## 从源码构建

需要本机游戏、BepInEx 5 和 .NET 10 SDK。在仓库根目录运行以下命令，将路径换成你的游戏目录。

```powershell
$env:MOM_GAME_DIR = 'D:\SteamLibrary\steamapps\common\MindOverMagic'
.\PortraitStatus\build.ps1 -GameDir $env:MOM_GAME_DIR
dotnet run --project tests
```

构建引用本机游戏程序集，输出 `PortraitStatus/PortraitStatus.dll`。测试覆盖与游戏内验收步骤见[测试说明](tests/README.md)。

[发布说明与 Nexus Mods 页面文案](docs/NEXUSMODS.md)
