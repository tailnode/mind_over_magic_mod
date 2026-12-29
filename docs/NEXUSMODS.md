# School Toolkit 0.5.0

## Short description

A bilingual school-management toolkit for Mind Over Magic. Bulk-assign tasks to a chosen mage, view character status, manage schedules and to-dos, place rulers, deconstruct in batches, and browse stock.

## Mod page description

School Toolkit adds shortcuts and panels for managing your school in the Windows Steam version of **Mind Over Magic**.

### Features

- **Batch task assignment** — Select several objects, right-click an action such as Clean, Tend, or Harvest, and choose a mage. The picker shows how many tasks each mage can accept. Eligible tasks are added to that mage's immediate task list, and existing orders are kept. Use **Batch Assign** on the selection panel to choose from tasks that are already marked.
- **Character status panel** — Press **F10** to see portraits, level, health, mana, current and target conviction, and current activity. Sort the list or click a portrait to select a character.
- **Social preferences** — Open **Social** in the status panel to see who likes sharing a bedroom, eating together, or recreating together. The panel distinguishes one-way and mutual preferences.
- **School to-do list** — Open **F9 → To-Do** to add, edit, complete, delete, and reorder entries. Drag the ≡ handle to reorder. Each school has its own list.
- **Schedule tools** — Use **<** and **>** to move a schedule one hour earlier or later. Use **Copy** to create a custom schedule with the same hours and groups. Drag a character to a custom schedule's group selector to add them, or right-click a member to remove them.
- **Character details shortcuts** — Click a character in the schedule, group, or disallowed-meals panel to open their details.
- **Building rulers** — Open **F9 → Rulers** to set length, start-to-start spacing, and number of rulers, then place a batch on the map. In edit mode, drag a ruler to move it, right-click to remove it, or press **Esc** to exit. Rulers last for the current school session.
- **Batch deconstruction** — In the deconstruction tool, choose **Connected** to select adjoining construction or **Box Select** to drag out an area. The active filter applies and a confirmation appears before orders are issued.
- **Compact inventory** — Toggle **List / Compact** next to inventory search. Compact mode lays categories out in four columns. Hold **Shift** to expand more than one category. Searching uses the list layout.
- **Crafting stock counts** — The crafting queue and recipe picker display how many finished items are currently in stock.
- **Bilingual settings** — Press **F9** and choose **English** or **中文** at the top. Your choice is saved and applies to task names inside the Batch Assign menu. You can also change the status shortcut and number size or review the in-game feature guide. The native game interface, character names, and game warnings follow the game's language.

### Requirements and installation

1. Install **BepInEx 5 for Windows x64** and start the game once so it can initialize. [BepInEx installation guide](https://docs.bepinex.dev/articles/user_guide/installation/index.html)
2. Close the game and extract `SchoolToolkit-0.5.0.zip` into the folder containing `mindovermagic.exe`. The DLL goes to `BepInEx/plugins/PortraitStatus/PortraitStatus.dll`. This path also replaces earlier builds and keeps existing settings.
3. Start the game. Press **F9** for settings, or **F10** for the status panel. The status panel starts hidden. New configurations start in Chinese.

To uninstall, close the game and remove the DLL. Keep `BepInEx/config/local.portraitstatus.cfg` to retain your settings and per-school to-do lists.

### 0.5.0

The mod is now called School Toolkit. This version adds saved English and Simplified Chinese settings, refactors parts of the UI, and extends automated regression coverage.

[Source code and issue tracker](https://github.com/tailnode/mind_over_magic_mod)

AI disclosure: Generative AI was used extensively to write and refactor the code, prepare the translations, and draft this mod page.

## 简体中文

**学校工具箱**适用于 Windows Steam 版《Mind Over Magic》。

- **批量指派**：多选物件，右键「清洁」「照料」「收获」等任务按钮，再选执行角色。菜单会显示每个角色能接几项，符合条件的任务加入原生立即执行列表，保留已有指令。已标记的任务也可从「批量指派」入口选择。
- **角色状态**：按 **F10** 查看头像、等级、生命、法力、当前和目标信念，以及正在做的事。支持排序，点击头像可选中角色。
- **共同活动**：查看共用卧室、一起用餐和一起娱乐的偏好，并区分单向偏好和双方都有偏好。
- **学校待办**：在 **F9 → 待办清单** 添加、编辑、勾选和删除事项。拖动 ≡ 排序。各学校分别存储。
- **日程工具**：按 **<** 或 **>** 将日程提前或推迟一小时，用「复制」生成自定义日程。可把角色拖到自定义日程的群组筛选器来添加，或右键移除成员。
- **角色详情**：在日程、群组或禁用餐食面板点击角色，打开该角色的详情。
- **建造标尺**：在 **F9 → 建造标尺** 设置长度、起点间距和数量，批量放置。编辑时左键拖动，右键移除，**Esc** 退出。标尺在本次载入期间有效。
- **批量拆除**：在拆除工具中用「级联」选中相连的建筑，或用「框选」选中区域。按当前筛选条件选中目标，确认后提交任务。
- **紧凑库存**：库存搜索栏旁可切换「列表 / 紧凑」。紧凑模式使用四列分类，按住 **Shift** 可展开多个分类。搜索时使用列表。
- **制作库存**：制作队列和配方列表显示成品的当前库存。
- **双语设置**：按 **F9**，在顶部选择 **中文** 或 **English**。语言会保存，也会用于「批量指派」菜单里的任务名。设置里还可修改状态快捷键和数字大小、查看功能一览。游戏原生界面、角色名和游戏警告仍跟随游戏语言。

先安装 **Windows x64 版 BepInEx 5** 并运行游戏一次。退出游戏后，将 ZIP 解压到 `mindovermagic.exe` 所在目录。更新时直接替换旧 DLL。卸载时退出游戏，再移除 DLL。保留 `BepInEx/config/local.portraitstatus.cfg` 可留存设置和待办。

AI 使用说明：代码编写和重构、翻译及本页面文案大量使用了生成式 AI。
