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
void Check(string name, bool ok) { if (!ok) throw new Exception("FAIL: " + name); Console.WriteLine("PASS: " + name); }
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
string before = (string)data.GetType().GetProperty("Value")!.GetValue(data)!;
validField.SetValue(subject, false); list.Clear(); pluginType.GetMethod("SaveTodos", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(subject, null);
Check("无效数据时不覆盖原待办", (string)data.GetType().GetProperty("Value")!.GetValue(data)! == before);
if (File.Exists(configPath)) File.Delete(configPath);

Type scheduleRemoval = plugin.GetType("PortraitStatus.ScheduleMemberRemovalPatch", true)!;
var scheduleInput = (MethodInfo?)scheduleRemoval.GetMethod("FindTarget", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, null);
Check("日程右键补丁能定位当前游戏的输入处理方法",
    scheduleInput?.ReturnType == typeof(bool) && !scheduleInput.IsStatic &&
    scheduleInput.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual(new[] { typeof(bool) }));
