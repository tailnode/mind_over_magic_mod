using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

string game = Environment.GetEnvironmentVariable("MOM_GAME_DIR") ?? @"D:\Program Files (x86)\Steam\steamapps\common\MindOverMagic";
string[] paths = { Path.Combine(game, "mindovermagic_Data", "Managed"), Path.Combine(game, "BepInEx", "core") };
AssemblyLoadContext.Default.Resolving += (_, name) => {
    foreach (string path in paths) { string file = Path.Combine(path, name.Name + ".dll"); if (File.Exists(file)) return AssemblyLoadContext.Default.LoadFromAssemblyPath(file); }
    return null;
};
string pluginFile = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../PortraitStatus/PortraitStatus.dll"));
Assembly plugin = AssemblyLoadContext.Default.LoadFromAssemblyPath(pluginFile);
Type pluginType = plugin.GetType("PortraitStatus.Plugin", true)!;
Type rowType = pluginType.GetNestedType("StatusRow", BindingFlags.NonPublic)!;
Type sortType = pluginType.GetNestedType("SortField", BindingFlags.NonPublic)!;
object subject = RuntimeHelpers.GetUninitializedObject(pluginType);
Type configType = Type.GetType("BepInEx.Configuration.ConfigFile, BepInEx", true)!;
string configPath = Path.Combine(Path.GetTempPath(), "portraitstatus-test-" + Guid.NewGuid() + ".cfg");
object config = Activator.CreateInstance(configType, configPath, false)!;
MethodInfo bind = configType.GetMethods().Single(m => m.Name == "Bind" && m.IsGenericMethodDefinition && m.GetParameters().Length == 4 && m.GetParameters()[0].ParameterType == typeof(string) && m.GetParameters()[3].ParameterType == typeof(string));
object mode = bind.MakeGenericMethod(sortType).Invoke(config, new object?[] { "test", "sort", Enum.Parse(sortType, "Conviction"), "" })!;
object reverse = bind.MakeGenericMethod(typeof(bool)).Invoke(config, new object?[] { "test", "reverse", false, "" })!;
pluginType.GetField("sortField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(subject, mode);
pluginType.GetField("sortDescending", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(subject, reverse);
MethodInfo compare = pluginType.GetMethod("CompareStatus", BindingFlags.Instance | BindingFlags.NonPublic)!;
object Row(int order, float mood, float target, float hp, float hpMax) {
    object row = Activator.CreateInstance(rowType, true)!;
    foreach (var pair in new (string, object)[] { ("Order", order), ("Mood", mood), ("MoodTarget", target), ("Health", hp), ("HealthMax", hpMax) }) rowType.GetField(pair.Item1)!.SetValue(row, pair.Item2);
    return row;
}
int Compare(object a, object b) => (int)compare.Invoke(subject, new[] { a, b })!;
int passed = 0;
void Check(string name, bool ok)
{
    if (!ok) throw new Exception("FAIL: " + name);
    passed++;
    Console.WriteLine("PASS: " + name);
}
void SetMode(string value) => mode.GetType().GetProperty("Value")!.SetValue(mode, Enum.Parse(sortType, value));
void SetDescending(bool value) => reverse.GetType().GetProperty("Value")!.SetValue(reverse, value);
object low = Row(0, .2f, .8f, 30, 100), high = Row(1, .7f, .3f, 50, 100), missing = Row(2, float.NaN, float.NaN, 0, 0);
Check("信念升序", Compare(low, high) < 0);
SetDescending(true); Check("信念降序", Compare(low, high) > 0);
Check("缺失值降序仍在末尾", Compare(missing, high) > 0);
SetDescending(false); SetMode("TargetConviction"); Check("目标信念排序", Compare(high, low) < 0);
SetMode("Health"); Check("按生命比例排序", Compare(low, high) < 0);
Check("零最大生命排末尾", Compare(missing, high) > 0);
object same = Row(3, .2f, .8f, 30, 100); Check("相同数值保持原顺序", Compare(low, same) < 0);
rowType.GetField("Mana")!.SetValue(low, 20f); rowType.GetField("ManaMax")!.SetValue(low, 40f);
rowType.GetField("Mana")!.SetValue(high, 60f); rowType.GetField("ManaMax")!.SetValue(high, 200f);
SetMode("Mana"); Check("按法力比例而非绝对值排序", Compare(high, low) < 0);
rowType.GetField("Level")!.SetValue(low, 3); rowType.GetField("Level")!.SetValue(high, 9);
SetMode("Level"); Check("等级排序", Compare(low, high) < 0); Check("缺少等级排末尾", Compare(missing, low) > 0);
SetMode("Original"); SetDescending(true);
Check("原顺序模式不受降序开关影响", Compare(low, high) < 0 && Compare(high, missing) < 0);
Type todoType = pluginType.GetNestedType("TodoItem", BindingFlags.NonPublic)!;
Type listType = typeof(List<>).MakeGenericType(todoType);
var todosField = pluginType.GetField("todos", BindingFlags.Instance | BindingFlags.NonPublic)!;
var dataField = pluginType.GetField("todoData", BindingFlags.Instance | BindingFlags.NonPublic)!;
var validField = pluginType.GetField("todoDataValid", BindingFlags.Instance | BindingFlags.NonPublic)!;
object data = bind.MakeGenericMethod(typeof(string)).Invoke(config, new object?[] { "test", "todos", "", "" })!;
object MakeTodo(string text, bool done) { object item = Activator.CreateInstance(todoType, true)!; todoType.GetField("Text")!.SetValue(item, text); todoType.GetField("Done")!.SetValue(item, done); return item; }
var list = (System.Collections.IList)Activator.CreateInstance(listType)!;
list.Add(MakeTodo("准备药水 | 中文 😀", false)); list.Add(MakeTodo("完成任务", true));
todosField.SetValue(subject, list); dataField.SetValue(subject, data); validField.SetValue(subject, true);
pluginType.GetMethod("SaveTodos", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(subject, null);
list.Clear(); pluginType.GetMethod("LoadTodos", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(subject, null);
Check("待办中文与分隔符往返", list.Count == 2 && (string)todoType.GetField("Text")!.GetValue(list[0])! == "准备药水 | 中文 😀");
Check("待办完成状态往返", !(bool)todoType.GetField("Done")!.GetValue(list[0])! && (bool)todoType.GetField("Done")!.GetValue(list[1])!);
var configValue = data.GetType().GetProperty("Value")!;
Check("待办写入保留旧版记录格式", (string)configValue.GetValue(data)! ==
    "0:" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("准备药水 | 中文 😀")) +
    "|1:" + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("完成任务")));
configValue.SetValue(data, "1:Q2xlYW4=|0:UmVzdA==");
list.Clear(); pluginType.GetMethod("LoadTodos", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(subject, null);
Check("旧版待办按记录顺序读入", list.Count == 2 &&
    (string)todoType.GetField("Text")!.GetValue(list[0])! == "Clean" && (bool)todoType.GetField("Done")!.GetValue(list[0])! &&
    (string)todoType.GetField("Text")!.GetValue(list[1])! == "Rest" && !(bool)todoType.GetField("Done")!.GetValue(list[1])!);
string before = (string)data.GetType().GetProperty("Value")!.GetValue(data)!;
validField.SetValue(subject, false); list.Clear(); pluginType.GetMethod("SaveTodos", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(subject, null);
Check("无效数据时不覆盖原待办", (string)data.GetType().GetProperty("Value")!.GetValue(data)! == before);
if (File.Exists(configPath)) File.Delete(configPath);

Type scheduleRemoval = plugin.GetType("PortraitStatus.ScheduleMemberRemovalPatch", true)!;
var scheduleInput = (MethodInfo?)scheduleRemoval.GetMethod("FindTarget", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null);
Check("日程右键补丁能定位当前游戏的输入处理方法",
    scheduleInput?.ReturnType == typeof(bool) && !scheduleInput.IsStatic &&
    scheduleInput.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual(new[] { typeof(bool) }));

const BindingFlags AllMembers = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
Type GameType(string name, string assembly) => Type.GetType(name + ", " + assembly, throwOnError: true)!;
var metadata = pluginType.GetCustomAttributesData().Single(attribute => attribute.AttributeType.FullName == "BepInEx.BepInPlugin");
Check("模组显示新名称并沿用旧插件 ID", Equals(metadata.ConstructorArguments[0].Value, "local.portraitstatus") &&
    Equals(metadata.ConstructorArguments[1].Value, "School Toolkit"));
var readTodoRecord = pluginType.GetMethod("ReadTodoRecord", AllMembers)!;
foreach (string malformed in new[] { "2:Q2xlYW4=", "1:***", "1:" })
{
    bool rejected = false;
    try { readTodoRecord.Invoke(null, new object[] { malformed }); }
    catch (TargetInvocationException exception) when (exception.InnerException is FormatException) { rejected = true; }
    Check("损坏的旧版待办记录会被拒绝 " + malformed, rejected);
}

var batch = plugin.GetType("PortraitStatus.BatchErrands", true)!;
var actionType = batch.GetMethod("GetErrandType", AllMembers)!;
foreach (var (provider, expected) in new[]
{
    ("CleanErrandButtonProvider", "CleanErrand"), ("TendPlanterButtonProvider", "TendPlanterErrand"),
    ("SimpleChopErrandButtonProvider", "SimpleChopErrand"), ("MoveButtonProvider", (string?)null)
})
{
    var button = Activator.CreateInstance(GameType("View." + provider, "View"));
    Check("批量指派匹配 " + provider, ((Type?)actionType.Invoke(null, new[] { button }))?.Name == expected);
}

var vector = GameType("UnityEngine.Vector2", "UnityEngine.CoreModule");
var between = plugin.GetType("PortraitStatus.DemolitionTools", true)!.GetMethod("Between", AllMembers)!;
object Point(float x, float y) => Activator.CreateInstance(vector, x, y)!;
float RectAttribute(object rect, string name) => (float)rect.GetType().GetProperty(name)!.GetValue(rect)!;
foreach (var points in new[] { new[] { Point(18, 27), Point(5, 7) }, new[] { Point(5, 27), Point(18, 7) } })
{
    var rect = between.Invoke(null, points)!;
    Check("拆除框选规范化拖动方向", RectAttribute(rect, "x") == 5 && RectAttribute(rect, "y") == 7 &&
        RectAttribute(rect, "width") == 13 && RectAttribute(rect, "height") == 20);
}

foreach (var patch in plugin.GetTypes().Where(type => type.Namespace == "PortraitStatus"))
{
    foreach (var attribute in patch.GetCustomAttributesData().Where(attribute => attribute.AttributeType.FullName == "HarmonyLib.HarmonyPatch"))
    {
        var arguments = attribute.ConstructorArguments;
        if (arguments.Count != 2 || arguments[0].Value is not Type target || arguments[1].Value is not string member) continue;
        Check("游戏补丁目标存在 " + target.Name + "." + member, target.GetMethods(AllMembers).Any(method => method.Name == member));
        foreach (var parameter in patch.GetMethods(AllMembers).Where(method => method.Name is "Prefix" or "Postfix").SelectMany(method => method.GetParameters()))
        {
            if (parameter.Name is not string name || !name.StartsWith("___", StringComparison.Ordinal)) continue;
            var field = target.GetField(name[3..], AllMembers);
            var parameterType = parameter.ParameterType.IsByRef ? parameter.ParameterType.GetElementType()! : parameter.ParameterType;
            Check("游戏补丁字段匹配 " + target.Name + "." + name[3..], field != null && parameterType.IsAssignableFrom(field.FieldType));
        }
    }
}

var uiText = plugin.GetType("PortraitStatus.UiText", true)!;
var language = uiText.GetProperty("Language", AllMembers)!;
var bindLanguage = uiText.GetMethod("Bind", AllMembers)!;
var strings = uiText.GetProperties(AllMembers).Where(property => property.PropertyType == typeof(string)).ToArray();
var chinese = Enum.Parse(language.PropertyType, "Chinese");
var english = Enum.Parse(language.PropertyType, "English");
string languagePath = Path.Combine(Path.GetTempPath(), "portraitstatus-language-" + Guid.NewGuid() + ".cfg");
try
{
    object languageConfig = Activator.CreateInstance(configType, languagePath, false)!;
    bindLanguage.Invoke(null, new[] { languageConfig });
    Check("既有用户缺少设置时默认中文", Equals(language.GetValue(null), chinese));
    string SettingsTitle() => (string)uiText.GetProperty("SettingsTitle", AllMembers)!.GetValue(null)!;
    Check("中文设置标题使用学校工具箱", SettingsTitle() == "学校工具箱设置");
    string[] ReadStrings() => strings.Select(property => (string)property.GetValue(null)!).ToArray();
    var chineseStrings = ReadStrings();
    language.SetValue(null, english);
    Check("英文设置标题使用 School Toolkit", SettingsTitle() == "School Toolkit Settings");
    var englishStrings = ReadStrings();
    Check("所有界面文字均有中英文版本", strings.Length >= 85 && chineseStrings.Zip(englishStrings).All(pair =>
        !string.IsNullOrWhiteSpace(pair.First) && !string.IsNullOrWhiteSpace(pair.Second) && pair.First != pair.Second &&
        !System.Text.RegularExpressions.Regex.IsMatch(pair.Second, "[\u3400-\u9fff]")));
    foreach (var pair in chineseStrings.Zip(englishStrings))
    {
        string[] Placeholders(string text) => System.Text.RegularExpressions.Regex.Matches(text, @"\{\d+\}")
            .Select(match => match.Value).Order().ToArray();
        if (Placeholders(pair.First).Length == 0 && Placeholders(pair.Second).Length == 0) continue;
        Check("翻译保留格式参数 " + pair.Second, Placeholders(pair.First).SequenceEqual(Placeholders(pair.Second)) &&
            string.Format(pair.Second, 3, 4).Length > 0);
    }
    bindLanguage.Invoke(null, new[] { Activator.CreateInstance(configType, languagePath, false)! });
    Check("重读 BepInEx 配置后保留英语", Equals(language.GetValue(null), english));

    var managerType = GameType("Model.LocalizationManager", "Simulation");
    var catalogType = GameType("Model.LocalizationDefinitionCatalog", "Simulation");
    var localizedTextType = GameType("Model.LocalizedText", "Simulation");
    var catalogConstructor = catalogType.GetConstructors().Single();
    var parserType = Enum.Parse(catalogConstructor.GetParameters()[1].ParameterType, "YamlDotNet");
    var catalogs = (System.Collections.IDictionary)Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(typeof(string), catalogType))!;
    foreach (string code in new[] { "EN", "zh-hans" })
    {
        string path = Path.Combine(game, "mindovermagic_Data", "StreamingAssets", "LocalizedText", code);
        catalogs.Add(code, catalogConstructor.Invoke(new[] { path, parserType }));
    }
    var manager = RuntimeHelpers.GetUninitializedObject(managerType);
    managerType.GetField("Catalogs", AllMembers)!.SetValue(manager, catalogs);
    var currentCatalog = managerType.GetField("_activeCatalog", AllMembers)!;
    var currentLanguage = managerType.GetField("ActiveLanguage", AllMembers)!;
    var localizationInstance = managerType.GetField("Instance", AllMembers)!;
    var taskName = uiText.GetMethod("BatchTaskName", AllMembers)!;
    localizationInstance.SetValue(null, manager);
    try
    {
        foreach (var (job, englishName, chineseName) in new[]
        {
            ("Harvest", "Harvest", "收获"), ("Tend", "Tend", "照料"), ("Clean", "Clean", "清洁"),
            ("Hunting", "Hunt", "猎捕"), ("Dining", "Dining", "用餐"), ("Eat", "Eat", "用餐"),
            ("Chop", "Chop", "砍伐"), ("Haul", "Haul", "运送"), ("Repair", "Repair", "维修")
        })
        {
            object sourceName = Activator.CreateInstance(localizedTextType)!;
            localizedTextType.GetField("Key")!.SetValue(sourceName, $"JobTypeDefinition.JobType_{job}.DisplayName");
            localizedTextType.GetField("Text")!.SetValue(sourceName, englishName);
            language.SetValue(null, english);
            currentCatalog.SetValue(manager, catalogs["zh-hans"]);
            currentLanguage.SetValue(manager, "zh-hans");
            Check($"游戏中文、模组英文时批量任务 {job} 显示 {englishName}", sourceName.ToString() == chineseName &&
                Equals(taskName.Invoke(null, new[] { sourceName, "Fallback" }), englishName) &&
                Equals(currentLanguage.GetValue(manager), "zh-hans"));
            language.SetValue(null, chinese);
            currentCatalog.SetValue(manager, catalogs["EN"]);
            currentLanguage.SetValue(manager, "EN");
            Check($"游戏英文、模组中文时批量任务 {job} 显示 {chineseName}", sourceName.ToString() == englishName &&
                Equals(taskName.Invoke(null, new[] { sourceName, "Fallback" }), chineseName) &&
                Equals(currentLanguage.GetValue(manager), "EN"));
        }
    }
    finally
    {
        localizationInstance.SetValue(null, null);
    }

    language.SetValue(null, chinese);
    Check("切回中文时界面文本立即恢复", ReadStrings().SequenceEqual(chineseStrings));
}
finally
{
    File.Delete(languagePath);
}

var getSortedStatus = pluginType.GetMethod("GetSortedStatusRows", AllMembers)!;
var statusRows = (System.Collections.IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(rowType))!;
var sortedStatusRows = Activator.CreateInstance(typeof(List<>).MakeGenericType(rowType))!;
statusRows.Add(low);
statusRows.Add(high);
statusRows.Add(missing);
pluginType.GetField("statusRows", AllMembers)!.SetValue(subject, statusRows);
pluginType.GetField("sortedStatusRows", AllMembers)!.SetValue(subject, sortedStatusRows);
pluginType.GetField("statusSortDirty", AllMembers)!.SetValue(subject, true);
System.Collections.IList SortedRows() => (System.Collections.IList)getSortedStatus.Invoke(subject, null)!;
Check("原顺序读取原始快照", ReferenceEquals(SortedRows(), statusRows));
SetMode("Health");
Check("切换到降序重新排序", ReferenceEquals(SortedRows()[0], high));
SetDescending(false);
Check("升降序切换刷新排序缓存", ReferenceEquals(SortedRows()[0], low));
rowType.GetField("Health")!.SetValue(high, 15f);
pluginType.GetField("statusSortDirty", AllMembers)!.SetValue(subject, true);
Check("新状态快照使排序缓存失效", ReferenceEquals(SortedRows()[0], high));

Console.WriteLine($"{passed} checks passed.");
