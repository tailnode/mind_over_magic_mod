using BepInEx.Configuration;
using Model;

namespace PortraitStatus
{
    internal enum ModLanguage { Chinese, English }

    internal static class UiText
    {
        private static ConfigEntry<ModLanguage> setting;

        internal static void Bind(ConfigFile config) =>
            setting = config.Bind("General", "Language", ModLanguage.Chinese, "Language for the " + Plugin.ModName + " interface.");

        internal static ModLanguage Language
        {
            get => setting?.Value == ModLanguage.English ? ModLanguage.English : ModLanguage.Chinese;
            set
            {
                if (setting != null && setting.Value != value) setting.Value = value;
            }
        }

        private static string Translate(string chinese, string english) => Language == ModLanguage.English ? english : chinese;

        internal static string BatchTaskName(LocalizedText name, string fallback)
        {
            if (name == null) return fallback;
            // Read the desired game catalog without changing the game's active language.
            var catalogs = LocalizationManager.Instance?.Catalogs;
            string languageCode = Language == ModLanguage.English ? "EN" : "zh-hans";
            if (!string.IsNullOrEmpty(name.Key) && catalogs != null &&
                catalogs.TryGetValue(languageCode, out var catalog) &&
                catalog.TryGetDefinition(name.Key, out var translation) && !string.IsNullOrEmpty(translation?.Text))
                return translation.Text;

            return string.IsNullOrEmpty(name.Text) ? fallback : name.Text;
        }

        internal static string SettingsTitle => Translate("学校工具箱设置", Plugin.ModName + " Settings");
        internal static string Status => Translate("角色状态", "Status");
        internal static string Social => Translate("共同活动", "Social");
        internal static string Todos => Translate("待办清单", "To-Do");
        internal static string Features => Translate("功能一览", "Features");
        internal static string Rulers => Translate("建造标尺", "Rulers");
        internal static string Close => Translate("关闭", "Close");
        internal static string Save => Translate("保存", "Save");
        internal static string Cancel => Translate("取消", "Cancel");
        internal static string Edit => Translate("编辑", "Edit");
        internal static string Delete => Translate("删除", "Delete");
        internal static string FeatureStatus => Translate("查看头像、等级、生命、法力、当前和目标信念及正在做的事。可切换排序，点击头像可选中角色。", "View portraits, levels, health, mana, current and target conviction, and activities. Sort the list or click a portrait to select a character.");
        internal static string FeatureSocial => Translate("从角色状态面板切换到「共同活动」，查看谁想共用卧室、一起用餐或一起娱乐，以及偏好是否相互。", "Open Social in the status panel to see who likes sharing a bedroom, eating together, or having fun together, and whether those preferences are mutual.");
        internal static string FeatureTodos => Translate("在设置中添加、编辑、删除和勾选待办。拖动 ≡ 调整顺序，每所学校分别保存。", "Add, edit, delete, and check off to-dos in Settings. Drag ≡ to reorder. Each school has its own list.");
        internal static string Schedules => Translate("日程", "Schedules");
        internal static string FeatureSchedules => Translate("用「<」和「>」将整行提前或推迟一小时，点「复制」生成自定义日程。右键移除自定义日程中的角色，群组会展开为其余成员的个人名单。可将角色拖到自定义日程的筛选框。", "Use < and > to shift a schedule by one hour, or Copy to make a custom schedule. Drag a character to a custom schedule's group selector. Right-click a member to remove them. If needed, their group is replaced by the remaining members.");
        internal static string FeatureRulers => Translate("在 F9 设置的「建造标尺」中设定长度、起点间距和数量。可批量放置，再单独拖动标尺。", "In F9 Settings, open Rulers and set length, spacing, and count. Place a batch and then move individual rulers.");
        internal static string BatchDemolition => Translate("批量拆除", "Batch Demolition");
        internal static string FeatureDemolition => Translate("在拆除工具选择筛选后，可级联选中相连建筑，或拖出矩形框选。确认后提交拆除任务。", "In the deconstruction tool, choose a filter and use Connected or Box Select. Confirm the selection to issue orders.");
        internal static string CharacterDetails => Translate("角色详情", "Character Details");
        internal static string FeatureDetails => Translate("在日程、群组或禁用餐食列表左键点击角色名，打开该角色的详情。", "Click a character in the schedule, group, or disallowed meals list to open their details.");
        internal static string InventoryLayout => Translate("库存布局", "Inventory Layout");
        internal static string FeatureInventory => Translate("用库存搜索栏旁的「列表 / 紧凑」切换布局。紧凑模式将分类排成四列，按住 Shift 可同时展开多个分类。搜索时使用列表。", "Toggle List / Compact next to the inventory search box. Compact mode uses four columns. Hold Shift to expand multiple categories. Search uses the list layout.");
        internal static string CraftStock => Translate("制作库存", "Crafting Stock");
        internal static string FeatureCrafting => Translate("制作队列和配方列表会在名称旁显示成品的当前库存。", "Crafting queues and recipe lists show the current stock of finished items.");
        internal static string FeatureBatch => Translate("多选物件后，右键任务按钮并选择角色。也可通过「批量指派」按钮选择任务。", "Select multiple objects, right-click an action, and choose a character. You can also choose an action from the Batch Assign button.");
        internal static string StatusShortcut => Translate("角色状态快捷键 {0}", "Status shortcut: {0}");
        internal static string ToggleShortcut => Translate("显示 / 隐藏快捷键", "Show / hide shortcut");
        internal static string PressNewKey => Translate("请按下新按键", "Press a new key");
        internal static string ChangeKey => Translate("{0}   更改", "{0}   Change");
        internal static string FontSize => Translate("状态数字大小", "Status number size");
        internal static string SettingsHint => Translate("F9 打开设置 · Esc 取消按键选择", "F9 opens settings · Esc cancels key selection");
        internal static string Conviction => Translate("信念", "Conviction");
        internal static string TargetConviction => Translate("目标信念", "Target");
        internal static string Health => Translate("生命", "Health");
        internal static string Mana => Translate("法力", "Mana");
        internal static string Level => Translate("等级", "Level");
        internal static string OriginalOrder => Translate("原顺序", "Default");
        internal static string Sort => Translate("排序", "Sort");
        internal static string Descending => Translate("从高到低", "High to low");
        internal static string Ascending => Translate("从低到高", "Low to high");
        internal static string Bedroom => Translate("共用卧室", "Share a Bedroom");
        internal static string Dining => Translate("一起用餐", "Eat Together");
        internal static string Recreation => Translate("一起娱乐", "Recreate Together");
        internal static string SocialLegend => Translate("→ 单向偏好   <-> 双方都有偏好", "→ One-way preference   <-> Mutual preference");
        internal static string NoPreferences => Translate("暂无偏好", "No preferences");
        internal static string LoadSchool => Translate("请先载入存档", "Load a school first");
        internal static string Staff => Translate("教员", "Staff");
        internal static string Apprentice => Translate("学徒", "Apprentice");
        internal static string Initiate => Translate("新生", "Initiate");
        internal static string SocialRole => Translate("{0}（{1}）", "{0} ({1})");
        internal static string TodoLoadSchool => Translate("请先进入一个存档，再使用待办清单。", "Load a school to use the to-do list.");
        internal static string TodoReadError => Translate("待办数据读取失败，原数据已保留。", "Could not read the to-do list. The original data was kept.");
        internal static string AddTodo => Translate("添加待办", "Add To-Do");
        internal static string NoTodos => Translate("还没有待办事项。", "No to-dos yet.");
        internal static string TodoHint => Translate("拖动 ≡ 排序 · 点击方框完成", "Drag ≡ to reorder · Click the box to complete");
        internal static string RulerLength => Translate("单把长度（格）", "Length (tiles)");
        internal static string RulerSpacing => Translate("起点间距（格）", "Spacing (tiles)");
        internal static string RulerCount => Translate("批量数量", "Batch count");
        internal static string RulerSpacingHint => Translate("标尺从左向右排列，间距按相邻两把的起点计算。", "Rulers run left to right. Spacing is measured start to start.");
        internal static string RulerEditHint => Translate("编辑时左键拖动、右键移除，Esc 退出。", "Drag to move, right-click to remove, or press Esc to exit.");
        internal static string RulerLoadSchool => Translate("载入存档后即可放置标尺。", "Load a school to place rulers.");
        internal static string RulerCountStatus => Translate("场景标尺 {0} 把 · 本次载入有效", "Rulers on map: {0} · Current session only");
        internal static string PlaceRulers => Translate("放置一批", "Place Batch");
        internal static string EditRulers => Translate("移动或移除", "Move / Remove");
        internal static string ClearRulers => Translate("清除标尺", "Clear Rulers");
        internal static string RulerInvalidInput => Translate("长度和间距可填 1–{0}，数量可填 1–{1}。", "Length and spacing: 1–{0}. Count: 1–{1}.");
        internal static string RulerLimit => Translate("最多保留 {0} 把标尺，请先移除一些。", "Limit: {0} rulers. Remove some first.");
        internal static string RulerPlaceOverlay => Translate("建造标尺 · 左键放置一批 · Esc 取消", "Rulers · Click to place a batch · Esc to cancel");
        internal static string RulerEditOverlay => Translate("建造标尺 · 左键拖动 · 右键移除 · Esc 退出", "Rulers · Drag to move · Right-click to remove · Esc to exit");
        internal static string RulerTileCount => Translate("{0}格", "{0} tiles");
        internal static string Connected => Translate("级联", "Connected");
        internal static string ConnectedTooltip => Translate("点击建筑，选中与它相连且符合筛选的建筑，再确认拆除。", "Select connected construction matching the filter, then confirm deconstruction.");
        internal static string BoxSelect => Translate("框选", "Box Select");
        internal static string BoxTooltip => Translate("拖出矩形选中物件，再确认拆除。使用当前拆除筛选。", "Drag a box to select objects matching the current filter, then confirm deconstruction.");
        internal static string NoDemolitionTargets => Translate("没有符合筛选且可提交的拆除目标。", "No eligible objects match the filter.");
        internal static string ConfirmDemolition => Translate("确认批量拆除", "Confirm Batch Deconstruction");
        internal static string DemolitionCount => Translate("已选中 {0} 个物件。确定提交拆除？", "Selected objects: {0}. Issue deconstruction orders?");
        internal static string ConnectedOverlay => Translate("级联拆除 · 点击建筑选择相连目标", "Connected deconstruction · Click a structure to select connected objects");
        internal static string BoxOverlay => Translate("框选拆除 · 按住左键拖出矩形", "Box deconstruction · Drag to select objects");
        internal static string Layout => Translate("布局", "Layout");
        internal static string Compact => Translate("紧凑", "Compact");
        internal static string List => Translate("列表", "List");
        internal static string StockCount => Translate(" ({0}个)", " ({0} in stock)");
        internal static string EarlierSchedule => Translate("整行日程提前一小时", "Shift the schedule one hour earlier");
        internal static string LaterSchedule => Translate("整行日程推迟一小时", "Shift the schedule one hour later");
        internal static string Copy => Translate("复制", "Copy");
        internal static string CopySchedule => Translate("复制群组和全天安排，创建新的自定义日程", "Copy the groups and hours to a new custom schedule");
        internal static string BatchAssign => Translate("批量指派", "Batch Assign");
        internal static string BatchRightClick => Translate("右键：批量指派给指定角色", "Right-click to assign these tasks to a character");
        internal static string BatchTooltip => Translate("从选中物件的任务中选择一项，批量加入指定角色的立即执行列表。", "Choose a task and add it to a character's immediate task list for the selected objects.");
        internal static string BatchNoTasks => Translate("选中物件没有可指派的任务", "The selected objects have no assignable tasks");
        internal static string BatchChooseTask => Translate("选择要批量指派的任务", "Choose a task to assign in bulk");
        internal static string BatchTaskCount => Translate("{0}（{1}）", "{0} ({1})");
        internal static string BatchTaskUnavailable => Translate("选中物件没有可直接指派的这项任务", "This task cannot be assigned for the selected objects");
        internal static string BatchWorkerUnavailable => Translate("该角色当前无法执行这项任务。", "This character cannot perform the task right now.");
        internal static string BatchNoWorkers => Translate("没有能接收指令的角色", "No characters can receive orders");
        internal static string BatchChooseWorker => Translate("{0} · 选择执行角色", "{0} · Choose a character");
        internal static string BatchTasksChanged => Translate("这些任务现在已无法指派", "These tasks are no longer available");
        internal static string ConfirmBatch => Translate("确认批量指派", "Confirm Batch Assignment");
    }
}
