using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using BepInEx;
using BepInEx.Configuration;
using InputManager = CommonSpark.InputManager;
using HarmonyLib;
using KleiWidgets;
using Model;
using UnityEngine;
using View;

namespace PortraitStatus
{
    [BepInPlugin("local.portraitstatus", "Portrait Status", "0.4.1")]
    public class Plugin : BaseUnityPlugin
    {
        internal static bool Visible;
        internal static ConfigEntry<KeyCode> ToggleKey;
        internal static ConfigEntry<float> FontSize;
        internal static ConfigEntry<bool> CompactInventory;
        private enum SortField { Conviction, Health, Mana, Level, Original, TargetConviction }
        private ConfigEntry<SortField> sortField;
        private ConfigEntry<bool> sortDescending;
        private const KeyCode PanelKey = KeyCode.F9;
        private bool panelOpen;
        private bool capturingKey;
        private Rect window = new Rect(80, 80, 620, 390);
        private bool centered;
        private GUIStyle panelStyle, titleStyle, headingStyle, labelStyle, mutedStyle, buttonStyle, trackStyle, thumbStyle, textStyle, itemStyle, checkStyle;
        private Texture2D panelTexture, borderTexture, headerTexture, buttonTexture, buttonHoverTexture, trackTexture, thumbTexture;
        private Font panelFont;
        private static Plugin instance;
        private bool mouseCaptured;
        private int releaseFrame = -1;
        private sealed class TodoItem { public string Text; public bool Done; }
        private readonly List<TodoItem> todos = new List<TodoItem>();
        private ConfigEntry<string> todoData;
        private string todoSchoolGuid;
        private bool todoDataValid = true;
        private bool todoPage, editing;
        private int editingIndex = -1;
        private string editText = "";
        private Vector2 todoScroll;
        private int draggingIndex = -1, dropIndex = -1;
        private Rect statusWindow = new Rect(100, 80, 1000, 760);
        private bool statusCentered;
        private readonly Dictionary<CharacterComponent, Sprite> portraits = new Dictionary<CharacterComponent, Sprite>();
        private readonly HashSet<CharacterComponent> portraitRequests = new HashSet<CharacterComponent>();
        private sealed class StatusRow
        {
            public string Name, Activity; public int Order; public int? Level; public Sprite Portrait, SkillIcon; public Color SkillColor;
            public float Health = float.NaN, HealthMax, Mana = float.NaN, ManaMax, Mood = float.NaN, MoodMax, MoodTarget = float.NaN;
        }
        private List<StatusRow> statusRows = new List<StatusRow>();

        internal static void CaptureStatus()
        {
            if (instance == null || !Visible || Simulation.Instance == null) return;
            try { instance.RefreshStatus(); }
            catch (Exception e) { instance.Logger.LogError("Status snapshot failed: " + e); }
        }

        private void RefreshStatus()
        {
            var next = new List<StatusRow>();
            foreach (var entry in ViewCharacterUtils.EnumerateInStandardOrder(true))
            {
                CharacterComponent character = entry.Item1;
                if (character == null || character.Entity == null || character.Entity.HasComponent<GhostComponent>()) continue;
                var entity = character.Entity;
                var row = new StatusRow { Name = EntityUtils.GetDisplayName(entity), Order = next.Count };
                CharacterLevelComponent level; RoleComponent role; HitPointComponent hp; ManaComponent mana; NeedsComponent mood;
                if (entity.TryGetComponent<CharacterLevelComponent>(out level)) row.Level = level.Level;
                if (entity.TryGetComponent<RoleComponent>(out role) && UIResources.Instance != null) { row.SkillIcon = UIResources.Instance.GetSkillIcons(role.AttackSkill); row.SkillColor = UIGameColors.GetSkillColor(role.AttackSkill); }
                if (entity.TryGetComponent<HitPointComponent>(out hp)) { row.Health = hp.Amount; row.HealthMax = hp.GetMax(); }
                if (entity.TryGetComponent<ManaComponent>(out mana)) { row.Mana = mana.Amount; row.ManaMax = mana.GetMax(); }
                if (entity.TryGetComponent((NeedsComponent n) => n.Config.Category == NeedCategory.Mood, out mood)) { row.Mood = mood.Value; row.MoodMax = mood.MaxValue; row.MoodTarget = SanityBar.ComputeTargetValue(mood); }
                BehaviorStackComponent behavior;
                if (entity.TryGetComponent<BehaviorStackComponent>(out behavior))
                {
                    string description = behavior.BehaviorStack.Count > 0 ? behavior.BehaviorStack[0].Description() : behavior.Config.NoBehaviorsText;
                    row.Activity = System.Text.RegularExpressions.Regex.Replace(description ?? "", "<[^>]*>", "").Replace('\n', ' ').Trim();
                }
                if (!portraits.ContainsKey(character) && !portraitRequests.Contains(character) && CharacterSpriteCacheManager.Instance != null)
                {
                    portraitRequests.Add(character);
                    CharacterSpriteCacheManager.Instance.GetSpriteForCharacter(character, CharacterSpriteCacheManager.RenderType.Selected, (c, s) => { if (c != null && s != null) portraits[c] = s; }, false);
                }
                Sprite portrait; if (portraits.TryGetValue(character, out portrait)) row.Portrait = portrait;
                next.Add(row);
            }
            statusRows = next;
        }

        private void Awake()
        {
            instance = this;
            ToggleKey = Config.Bind("Portrait status", "Toggle key", KeyCode.F10, "Key used to show or hide portrait status bars.");
            FontSize = Config.Bind("Portrait status", "Font size", 20f, new ConfigDescription("Status number font size.", new AcceptableValueRange<float>(10f, 28f)));
            CompactInventory = Config.Bind("Inventory", "Compact categories", false, "Show inventory categories in a compact grid.");
            sortField = Config.Bind("Portrait status", "Sort field", SortField.Conviction, "Status overview sort field.");
            sortDescending = Config.Bind("Portrait status", "Sort descending", false, "Sort from high to low when enabled.");
            var migrated = Config.Bind("General", "Updated defaults", false, "Tracks the one-time migration from the original defaults.");
            if (!migrated.Value)
            {
                if (ToggleKey.Value == KeyCode.F8) ToggleKey.Value = KeyCode.F10;
                if (Mathf.Approximately(FontSize.Value, 16f)) FontSize.Value = 20f;
                migrated.Value = true;
            }
            Visible = false;
            new Harmony("local.portraitstatus").PatchAll();
            Logger.LogInfo("Portrait Status loaded; F9 opens settings");
        }

        private void Update()
        {
            UpdateMouseCapture();
            if (capturingKey) return;
            if (Input.GetKeyDown(PanelKey)) { panelOpen = !panelOpen; return; }
            if (panelOpen && editing) return;
            if (Input.GetKeyDown(ToggleKey.Value)) Visible = !Visible;
        }

        internal static bool BlockGameKeyboard { get { return instance != null && instance.panelOpen && (instance.editing || instance.capturingKey); } }

        private void LoadTodos()
        {
            if (string.IsNullOrEmpty(todoData.Value)) return;
            try
            {
                foreach (string record in todoData.Value.Split('|'))
                {
                    if (record.Length < 3 || (record[0] != '0' && record[0] != '1') || record[1] != ':') throw new FormatException("Invalid todo record");
                    string text = Encoding.UTF8.GetString(Convert.FromBase64String(record.Substring(2)));
                    todos.Add(new TodoItem { Text = text, Done = record[0] == '1' });
                }
            }
            catch (Exception e) { todos.Clear(); todoDataValid = false; Logger.LogError("Could not read todo list; saved data was preserved: " + e.Message); }
        }

        private bool SelectCurrentTodoList()
        {
            Simulation simulation = Simulation.Instance;
            string schoolGuid = simulation == null ? null : simulation.SchoolGuid;
            if (string.IsNullOrEmpty(schoolGuid))
            {
                todoSchoolGuid = null; todoData = null; todos.Clear(); editing = false;
                return false;
            }
            if (todoSchoolGuid == schoolGuid && todoData != null) return true;
            todoSchoolGuid = schoolGuid;
            todos.Clear(); todoDataValid = true; editing = false; todoScroll = Vector2.zero; draggingIndex = dropIndex = -1;
            string key = "School_" + BitConverter.ToString(Encoding.UTF8.GetBytes(schoolGuid)).Replace("-", "");
            todoData = Config.Bind("Todo by school", key, "", "Todo items for this school (encoded UTF-8).");
            LoadTodos();
            return true;
        }

        private void SaveTodos()
        {
            if (!todoDataValid) return;
            var records = new List<string>();
            foreach (TodoItem item in todos) records.Add((item.Done ? "1:" : "0:") + Convert.ToBase64String(Encoding.UTF8.GetBytes(item.Text)));
            todoData.Value = string.Join("|", records.ToArray());
        }

        private bool PointerInsidePanel()
        {
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.75f, 2f);
            Vector3 mouse = Input.mousePosition;
            Vector2 position = new Vector2(mouse.x / scale, (Screen.height - mouse.y) / scale);
            return (panelOpen && centered && window.Contains(position)) || (Visible && statusCentered && statusWindow.Contains(position));
        }

        private void UpdateMouseCapture()
        {
            bool down = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2);
            if (PointerInsidePanel() && down) { mouseCaptured = true; releaseFrame = -1; }
            if (mouseCaptured && !Input.GetMouseButton(0) && !Input.GetMouseButton(1) && !Input.GetMouseButton(2))
            {
                if (releaseFrame < 0) releaseFrame = Time.frameCount;
                else if (Time.frameCount > releaseFrame) { mouseCaptured = false; releaseFrame = -1; }
            }
        }
        internal static bool BlockGameMouse
        {
            get
            {
                if (instance == null) return false;
                instance.UpdateMouseCapture();
                return instance.PointerInsidePanel() || instance.mouseCaptured;
            }
        }

        private void OnGUI()
        {
            if (!panelOpen && !Visible) return;
            EnsureStyles();
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.75f, 2f);
            if (!centered) { window.x = (Screen.width / scale - window.width) / 2f; window.y = (Screen.height / scale - window.height) / 2f; centered = true; }
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            if (panelOpen) window = GUI.Window(1847291, window, DrawSettings, GUIContent.none, panelStyle);
            if (Visible)
            {
                statusWindow.width = Screen.width / scale * 0.94f;
                statusWindow.height = Screen.height / scale * 0.9f;
                if (!statusCentered) { statusWindow.x = (Screen.width / scale - statusWindow.width) / 2; statusWindow.y = (Screen.height / scale - statusWindow.height) / 2; statusCentered = true; }
                statusWindow = GUI.Window(1847292, statusWindow, DrawStatus, GUIContent.none, panelStyle);
            }
            GUI.matrix = previous;
        }

        private void DrawStatus(int id)
        {
            GUI.DrawTexture(new Rect(0, 0, statusWindow.width, 2), borderTexture);
            GUI.DrawTexture(new Rect(3, 3, statusWindow.width - 6, 55), headerTexture);
            GUI.Label(new Rect(10, 4, statusWindow.width - 20, 50), "角色状态", titleStyle);
            if (GUI.Button(new Rect(statusWindow.width - 90, 10, 70, 40), "关闭", buttonStyle)) Visible = false;
            SortField[] fields = { SortField.Conviction, SortField.TargetConviction, SortField.Health, SortField.Mana, SortField.Level, SortField.Original };
            string[] names = { "信念", "目标信念", "生命", "法力", "等级", "原顺序" };
            GUI.Label(new Rect(18, 60, 55, 32), "排序", mutedStyle);
            for (int f = 0; f < fields.Length; f++)
                if (GUI.Button(new Rect(75 + f * 95, 60, 90, 32), (sortField.Value == fields[f] ? "◆ " : "") + names[f], buttonStyle)) sortField.Value = fields[f];
            if (GUI.Button(new Rect(650, 60, 145, 32), sortDescending.Value ? "从高到低" : "从低到高", buttonStyle)) sortDescending.Value = !sortDescending.Value;
            var characters = new List<StatusRow>(statusRows);
            if (sortField.Value != SortField.Original) characters.Sort(CompareStatus);
            float unit = 1f, rowHeight = 0f, nameHeight = 0f, activityOffset = 0f;
            int rows = 1, columns = 1;
            for (int pass = 0; pass < 8; pass++)
            {
                itemStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(13 * unit));
                float textHeight = itemStyle.CalcSize(new GUIContent("正在睡觉 Ag")).y + 4f * unit;
                mutedStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(13 * unit));
                nameHeight = mutedStyle.CalcSize(new GUIContent("角色名字 Ag")).y + 4f * unit;
                activityOffset = 65f * unit + nameHeight + 2f * unit;
                rowHeight = Mathf.Max(100 * unit, activityOffset + textHeight + 4 * unit);
                rows = Mathf.Max(1, Mathf.FloorToInt((statusWindow.height - 120) / rowHeight));
                columns = Mathf.Max(1, (characters.Count + rows - 1) / rows);
                float nextUnit = Mathf.Min(1f, (statusWindow.width - 30) / (columns * 275f));
                if (Mathf.Abs(nextUnit - unit) < 0.001f) break;
                unit = Mathf.Min(unit, nextUnit);
            }
            for (int i = 0; i < characters.Count; i++)
            {
                StatusRow character = characters[i];
                float x = 15 + (i / rows) * 275 * unit, y = 105 + (i % rows) * rowHeight;
                if (UIResources.Instance != null) DrawSprite(new Rect(x, y, 65 * unit, 65 * unit), UIResources.Instance.Mageportraits_BackStaff);
                DrawSprite(new Rect(x + 4 * unit, y, 57 * unit, 57 * unit), character.Portrait);
                if (character.SkillIcon != null) { Color old = GUI.color; GUI.color = character.SkillColor; DrawSprite(new Rect(x + 36 * unit, y + 39 * unit, 19 * unit, 19 * unit), character.SkillIcon); GUI.color = old; }
                mutedStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(14 * unit));
                if (character.Level.HasValue) GUI.Label(new Rect(x + 3 * unit, y + 40 * unit, 30 * unit, 20 * unit), character.Level.Value.ToString(), mutedStyle);
                mutedStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(13 * unit));
                GUI.Label(new Rect(x, y + 65 * unit, 100 * unit, nameHeight), character.Name, mutedStyle);
                labelStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(FontSize.Value * 0.7f * unit));
                float sx = x + 105 * unit;
                if (!float.IsNaN(character.Health)) { GUI.Label(new Rect(sx, y, 155 * unit, 19 * unit), "生命 " + (int)character.Health + "/" + (int)character.HealthMax, labelStyle); DrawStatusBar(sx, y + 19 * unit, 135 * unit, character.Health, character.HealthMax, Color.green); }
                if (!float.IsNaN(character.Mana)) { GUI.Label(new Rect(sx, y + 25 * unit, 155 * unit, 19 * unit), "法力 " + (int)character.Mana + "/" + (int)character.ManaMax, labelStyle); DrawStatusBar(sx, y + 44 * unit, 135 * unit, character.Mana, character.ManaMax, Color.cyan); }
                if (!float.IsNaN(character.Mood)) { GUI.Label(new Rect(sx, y + 50 * unit, 155 * unit, 19 * unit), "信念 " + Mathf.RoundToInt(character.Mood * 100) + "%", labelStyle); DrawStatusBar(sx, y + 69 * unit, 135 * unit, character.Mood, character.MoodMax, new Color(0.8f, 0.7f, 0.35f)); if (!float.IsNaN(character.MoodTarget) && character.MoodMax > 0 && UIResources.Instance != null) { float tx = sx + 135 * unit * Mathf.Clamp01(character.MoodTarget / character.MoodMax); DrawSprite(new Rect(tx - 5 * unit, y + 69 * unit, 10 * unit, 10 * unit), UIResources.Instance.Selectedentity_Sanity_TargetArrow); } }
                if (!string.IsNullOrEmpty(character.Activity))
                {
                    itemStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(13 * unit));
                    var activityContent = new GUIContent(character.Activity, character.Activity);
                    float availableWidth = 265 * unit;
                    while (itemStyle.fontSize > 6 && itemStyle.CalcSize(activityContent).x > availableWidth) itemStyle.fontSize--;
                    float activityHeight = Mathf.Min(rowHeight - activityOffset, itemStyle.CalcSize(activityContent).y + 4 * unit);
                    GUI.Label(new Rect(x, y + activityOffset, availableWidth, activityHeight), activityContent, itemStyle);
                }
            }
            labelStyle.fontSize = 20; mutedStyle.fontSize = 16;
            GUI.DragWindow(new Rect(0, 0, statusWindow.width - 100, 58));
        }

        private int CompareStatus(StatusRow a, StatusRow b)
        {
            float av = StatusSortValue(a), bv = StatusSortValue(b);
            bool missingA = float.IsNaN(av), missingB = float.IsNaN(bv);
            if (missingA != missingB) return missingA ? 1 : -1;
            int result = missingA ? 0 : av.CompareTo(bv);
            if (sortDescending.Value) result = -result;
            return result != 0 ? result : a.Order.CompareTo(b.Order);
        }
        private float StatusSortValue(StatusRow row)
        {
            switch (sortField.Value)
            {
                case SortField.Health: return row.HealthMax > 0 ? row.Health / row.HealthMax : float.NaN;
                case SortField.Mana: return row.ManaMax > 0 ? row.Mana / row.ManaMax : float.NaN;
                case SortField.Level: return row.Level.HasValue ? row.Level.Value : float.NaN;
                case SortField.Conviction: return row.Mood;
                case SortField.TargetConviction: return row.MoodTarget;
                default: return float.NaN;
            }
        }

        private static void DrawSprite(Rect destination, Sprite sprite)
        {
            if (sprite == null || sprite.texture == null) return;
            Rect r = sprite.textureRect; Texture t = sprite.texture;
            GUI.DrawTextureWithTexCoords(destination, t, new Rect(r.x / t.width, r.y / t.height, r.width / t.width, r.height / t.height));
        }

        private void DrawStatusBar(float x, float y, float width, float value, float maximum, Color color)
        {
            GUI.DrawTexture(new Rect(x, y, width, 3), trackTexture);
            Color previous = GUI.color; GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, width * (maximum > 0 ? Mathf.Clamp01(value / maximum) : 0), 3), Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static Texture2D Solid(Color color)
        {
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
        private void EnsureStyles()
        {
            if (panelStyle != null) return;
            panelFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 24);
            panelTexture = Solid(new Color32(37, 38, 34, 250));
            borderTexture = Solid(new Color32(109, 113, 70, 255));
            headerTexture = Solid(new Color32(75, 35, 40, 255));
            buttonTexture = Solid(new Color32(83, 38, 44, 255));
            buttonHoverTexture = Solid(new Color32(119, 62, 63, 255));
            trackTexture = Solid(new Color32(100, 103, 64, 255));
            thumbTexture = Solid(new Color32(203, 197, 130, 255));
            panelStyle = new GUIStyle(GUI.skin.window); panelStyle.normal.background = panelTexture; panelStyle.onNormal.background = panelTexture;
            panelStyle.active.background = panelTexture; panelStyle.onActive.background = panelTexture; panelStyle.focused.background = panelTexture; panelStyle.onFocused.background = panelTexture;
            panelStyle.hover.background = panelTexture; panelStyle.onHover.background = panelTexture; panelStyle.padding = new RectOffset(0, 0, 0, 0);
            labelStyle = new GUIStyle(GUI.skin.label) { font = panelFont, fontSize = 20, alignment = TextAnchor.MiddleLeft };
            labelStyle.normal.textColor = new Color32(223, 218, 183, 255);
            titleStyle = new GUIStyle(labelStyle) { fontSize = 27, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            titleStyle.normal.textColor = new Color32(229, 222, 154, 255);
            headingStyle = new GUIStyle(labelStyle) { fontSize = 21, fontStyle = FontStyle.Bold };
            headingStyle.normal.textColor = new Color32(199, 194, 128, 255);
            mutedStyle = new GUIStyle(labelStyle) { fontSize = 16 };
            mutedStyle.normal.textColor = new Color32(165, 165, 132, 255);
            buttonStyle = new GUIStyle(GUI.skin.button) { font = panelFont, fontSize = 19, alignment = TextAnchor.MiddleCenter };
            buttonStyle.normal.background = buttonTexture; buttonStyle.hover.background = buttonHoverTexture; buttonStyle.active.background = buttonHoverTexture;
            buttonStyle.normal.textColor = buttonStyle.hover.textColor = buttonStyle.active.textColor = new Color32(235, 227, 170, 255);
            trackStyle = new GUIStyle(GUI.skin.horizontalSlider); trackStyle.normal.background = null; trackStyle.fixedHeight = 24;
            thumbStyle = new GUIStyle(GUI.skin.horizontalSliderThumb);
            thumbStyle.normal.background = thumbTexture; thumbStyle.hover.background = thumbTexture; thumbStyle.active.background = thumbTexture; thumbStyle.focused.background = thumbTexture;
            thumbStyle.onNormal.background = thumbTexture; thumbStyle.onHover.background = thumbTexture; thumbStyle.onActive.background = thumbTexture; thumbStyle.onFocused.background = thumbTexture;
            thumbStyle.fixedWidth = 16; thumbStyle.fixedHeight = 24;
            textStyle = new GUIStyle(GUI.skin.textField) { font = panelFont, fontSize = 19, padding = new RectOffset(8, 8, 7, 7) };
            textStyle.normal.textColor = textStyle.focused.textColor = new Color32(235, 227, 190, 255);
            textStyle.normal.background = textStyle.focused.background = panelTexture;
            itemStyle = new GUIStyle(labelStyle) { clipping = TextClipping.Clip };
            checkStyle = new GUIStyle(labelStyle) { fontSize = 23, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            checkStyle.normal.textColor = new Color32(232, 224, 157, 255);
        }

        private void DrawSettings(int id)
        {
            GUI.DrawTexture(new Rect(0, 0, window.width, 2), borderTexture);
            GUI.DrawTexture(new Rect(0, window.height - 2, window.width, 2), borderTexture);
            GUI.DrawTexture(new Rect(0, 0, 2, window.height), borderTexture);
            GUI.DrawTexture(new Rect(window.width - 2, 0, 2, window.height), borderTexture);
            GUI.DrawTexture(new Rect(3, 3, window.width - 6, 55), headerTexture);
            GUI.Label(new Rect(16, 4, window.width - 32, 50), "模组设置", titleStyle);
            if (GUI.Button(new Rect(30, 65, 160, 37), "角色状态", buttonStyle)) { todoPage = false; editing = false; capturingKey = false; GUI.FocusControl(null); }
            if (GUI.Button(new Rect(200, 65, 160, 37), "待办清单", buttonStyle)) { todoPage = true; capturingKey = false; GUI.FocusControl(null); }
            if (todoPage) { DrawTodos(); GUI.DragWindow(new Rect(0, 0, window.width, 58)); return; }
            GUI.DrawTexture(new Rect(30, 111, 560, 1), borderTexture);
            GUI.Label(new Rect(38, 129, 300, 40), "显示 / 隐藏快捷键", labelStyle);
            if (GUI.Button(new Rect(375, 129, 200, 42), capturingKey ? "请按下新按键" : ToggleKey.Value + "   更改", buttonStyle)) capturingKey = true;
            if (capturingKey && Event.current.type == EventType.KeyDown)
            {
                KeyCode key = Event.current.keyCode;
                if (key == KeyCode.Escape) capturingKey = false;
                else if (key != KeyCode.None && key != PanelKey)
                {
                    ToggleKey.Value = key;
                    capturingKey = false;
                }
                Event.current.Use();
            }
            GUI.Label(new Rect(38, 190, 300, 35), "状态数字大小", labelStyle);
            GUI.Label(new Rect(528, 190, 50, 35), FontSize.Value.ToString("0"), headingStyle);
            GUI.DrawTexture(new Rect(40, 254, 535, 2), trackTexture);
            float size = Mathf.Round(GUI.HorizontalSlider(new Rect(40, 243, 535, 24), FontSize.Value, 10f, 28f, trackStyle, thumbStyle));
            if (size != FontSize.Value) FontSize.Value = size;
            GUI.Label(new Rect(38, 281, 530, 28), "F9 打开设置 · Esc 取消按键选择", mutedStyle);
            if (GUI.Button(new Rect(405, 325, 170, 42), "关闭", buttonStyle)) { panelOpen = false; capturingKey = false; }
            GUI.DragWindow(new Rect(0, 0, window.width, 58));
        }

        private void DrawTodos()
        {
            GUI.DrawTexture(new Rect(30, 110, 560, 1), borderTexture);
            if (!SelectCurrentTodoList())
            {
                GUI.Label(new Rect(35, 135, 550, 70), "请先进入一个存档，再使用待办清单。", labelStyle);
                if (GUI.Button(new Rect(405, 329, 170, 42), "关闭", buttonStyle)) panelOpen = false;
                return;
            }
            if (!todoDataValid) { GUI.Label(new Rect(35, 135, 550, 70), "待办数据读取失败，原数据已保留。", labelStyle); return; }
            if (!editing && GUI.Button(new Rect(405, 118, 170, 38), "添加待办", buttonStyle)) { editing = true; editingIndex = -1; editText = ""; }
            if (editing)
            {
                GUI.DrawTexture(new Rect(34, 119, 345, 40), borderTexture);
                GUI.SetNextControlName("TodoText");
                editText = GUI.TextField(new Rect(36, 121, 341, 36), editText, 120, textStyle);
                if (GUI.Button(new Rect(389, 119, 85, 40), "保存", buttonStyle))
                {
                    string text = editText.Trim();
                    if (text.Length > 0)
                    {
                        if (editingIndex < 0) todos.Add(new TodoItem { Text = text });
                        else if (editingIndex < todos.Count) todos[editingIndex].Text = text;
                        SaveTodos(); editing = false; GUI.FocusControl(null);
                    }
                }
                if (GUI.Button(new Rect(483, 119, 92, 40), "取消", buttonStyle)) { editing = false; GUI.FocusControl(null); }
            }
            Rect area = new Rect(35, 170, 550, 155);
            float contentHeight = Mathf.Max(area.height, todos.Count * 44f);
            todoScroll = GUI.BeginScrollView(area, todoScroll, new Rect(0, 0, 525, contentHeight));
            int deleteIndex = -1, moveFrom = -1, moveTo = -1;
            for (int i = 0; i < todos.Count; i++)
            {
                TodoItem item = todos[i]; float y = i * 44f;
                Rect handle = new Rect(0, y + 2, 30, 36);
                GUI.Label(handle, "≡", checkStyle);
                int dragControl = GUIUtility.GetControlID(FocusType.Passive);
                Event ev = Event.current;
                EventType dragEvent = ev.GetTypeForControl(dragControl);
                if (dragEvent == EventType.MouseDown && ev.button == 0 && handle.Contains(ev.mousePosition))
                {
                    draggingIndex = dropIndex = i; GUIUtility.hotControl = dragControl; ev.Use();
                }
                else if (GUIUtility.hotControl == dragControl && draggingIndex == i && dragEvent == EventType.MouseDrag)
                {
                    dropIndex = Mathf.Clamp(Mathf.FloorToInt(ev.mousePosition.y / 44f), 0, todos.Count - 1); ev.Use();
                }
                else if (GUIUtility.hotControl == dragControl && draggingIndex == i && dragEvent == EventType.MouseUp && ev.button == 0)
                {
                    moveFrom = draggingIndex; moveTo = dropIndex; draggingIndex = dropIndex = -1; GUIUtility.hotControl = 0; ev.Use();
                }
                if (dropIndex == i && draggingIndex >= 0) GUI.DrawTexture(new Rect(0, y, 515, 2), thumbTexture);
                Rect checkHit = new Rect(31, y + 2, 38, 36);
                Rect checkBox = new Rect(38, y + 8, 24, 24);
                GUI.DrawTexture(checkBox, borderTexture);
                GUI.DrawTexture(new Rect(checkBox.x + 2, checkBox.y + 2, 20, 20), item.Done ? buttonTexture : panelTexture);
                if (item.Done) GUI.Label(new Rect(checkBox.x - 1, checkBox.y - 2, 26, 27), "✓", checkStyle);
                if (GUI.Button(checkHit, GUIContent.none, GUIStyle.none)) { item.Done = !item.Done; SaveTodos(); }
                GUI.Label(new Rect(75, y + 2, 260, 36), item.Text, item.Done ? mutedStyle : itemStyle);
                if (GUI.Button(new Rect(345, y + 2, 80, 36), "编辑", buttonStyle)) { editing = true; editingIndex = i; editText = item.Text; }
                if (GUI.Button(new Rect(433, y + 2, 80, 36), "删除", buttonStyle)) deleteIndex = i;
            }
            GUI.EndScrollView();
            if (deleteIndex >= 0)
            {
                todos.RemoveAt(deleteIndex);
                if (editing && editingIndex == deleteIndex) { editing = false; editingIndex = -1; GUI.FocusControl(null); }
                else if (editingIndex > deleteIndex) editingIndex--;
                SaveTodos();
            }
            else if (moveFrom >= 0 && moveTo >= 0 && moveFrom != moveTo)
            {
                TodoItem moving = todos[moveFrom];
                TodoItem editingItem = editingIndex >= 0 && editingIndex < todos.Count ? todos[editingIndex] : null;
                todos.RemoveAt(moveFrom); todos.Insert(moveTo, moving);
                if (editingItem != null) editingIndex = todos.IndexOf(editingItem);
                SaveTodos();
            }
            if (todos.Count == 0 && !editing) GUI.Label(new Rect(48, 195, 450, 35), "还没有待办事项。", mutedStyle);
            GUI.Label(new Rect(38, 337, 350, 25), "拖动 ≡ 排序 · 点击方框完成", mutedStyle);
            if (GUI.Button(new Rect(405, 329, 170, 42), "关闭", buttonStyle)) { panelOpen = false; editing = false; GUI.FocusControl(null); }
        }
    }

    [HarmonyPatch]
    internal static class KeyboardInputPatch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(InputManager), "GetKey");
            yield return AccessTools.Method(typeof(InputManager), "GetKeyDown");
            yield return AccessTools.Method(typeof(InputManager), "GetKeyUp");
        }
        private static bool Prefix(ref bool __result)
        {
            if (!Plugin.BlockGameKeyboard) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch]
    internal static class MouseInputPatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(InputManager), "GetMouseButton");
            yield return AccessTools.Method(typeof(InputManager), "GetMouseButtonDown");
            yield return AccessTools.Method(typeof(InputManager), "GetMouseButtonUp");
        }
        private static bool Prefix(ref bool __result)
        {
            if (!Plugin.BlockGameMouse) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(InputManager), "get_mouseScrollDelta")]
    internal static class MouseScrollPatch
    {
        private static bool Prefix(ref Vector2 __result)
        {
            if (!Plugin.BlockGameMouse) return true;
            __result = Vector2.zero;
            return false;
        }
    }

    [HarmonyPatch(typeof(UIManager), "IsPointerOverUI")]
    internal static class PointerOverPanelPatch
    {
        private static void Postfix(ref bool __result) { if (Plugin.BlockGameMouse) __result = true; }
    }

    internal static class PortraitPatch
    {
        private sealed class Bars
        {
            public GameHPWidget Hp;
            public GameManaWidget Mana;
            public SanityBar Sanity;
            private LabelWidget hpLabel;
            private LabelWidget manaLabel;
            private float lastFontSize = -1;
            public Bars(MageSelectWidget portrait)
            {
                Widget.PushGlobalInitScale(0.42f);
                try
                {
                    Hp = portrait.AddChild(new GameHPWidget());
                    Hp.SetName("PortraitStatus_HP").SetSize(360f, 64f).CenterX().Bottom(-62f).SetExceedParentBoundsVertical(true);
                    Mana = portrait.AddChild(new GameManaWidget());
                    Mana.SetName("PortraitStatus_Mana").SetSize(360f, 64f).CenterX().Bottom(-126f).SetExceedParentBoundsVertical(true);
                    Sanity = portrait.AddChild(new SanityBar());
                    Sanity.SetName("PortraitStatus_Sanity").SetSize(360f, 64f).CenterX().Bottom(-190f).SetExceedParentBoundsVertical(true);
                    hpLabel = (LabelWidget)AccessTools.Field(typeof(GameStandardStatWidget), "_valueLabel").GetValue(Hp);
                    manaLabel = (LabelWidget)AccessTools.Field(typeof(GameStandardStatWidget), "_valueLabel").GetValue(Mana);
                }
                finally { Widget.PopGlobalInitScale(); }
            }
            public void RefreshFont()
            {
                float size = Plugin.FontSize.Value;
                if (lastFontSize == size) return;
                hpLabel.SetFontSize(size).SetHeight(size + 5f).Top(-2f);
                manaLabel.SetFontSize(size).SetHeight(size + 5f).Top(-2f);
                lastFontSize = size;
            }
            public void Hide() { Hp.SetActive(false); Mana.SetActive(false); Sanity.SetActive(false); }
        }
        private static readonly ConditionalWeakTable<MageSelectWidget, Bars> AllBars = new ConditionalWeakTable<MageSelectWidget, Bars>();
        private static void Postfix(MageSelectWidget __instance, CharacterComponent character)
        {
            if (character == null || character.Entity == null) return;
            Bars bars;
            if (!Plugin.Visible)
            {
                if (AllBars.TryGetValue(__instance, out bars)) bars.Hide();
                return;
            }
            bars = AllBars.GetValue(__instance, p => new Bars(p));
            bars.RefreshFont();
            bars.Hp.Update(character.Entity);
            bars.Mana.Update(character.Entity);
            NeedsComponent need;
            bool hasNeed = character.Entity.TryGetComponent((NeedsComponent n) => n.Config.Category == NeedCategory.Mood, out need);
            bars.Sanity.SetActive(hasNeed);
            if (hasNeed) bars.Sanity.Update(need);
        }
    }
}

namespace PortraitStatus
{
    internal static class CraftInventoryCount
    {
        internal static bool TryGet(Model.DefId<Model.Archetype> output, out int count)
        {
            count = 0;
            if (output.IsInvalid() || View.ViewState.Instance == null || View.ViewState.Instance.InventoryCountsByResourceCategoryThenEntityKey == null) return false;
            var inventory = View.ViewState.Instance.InventoryCountsByResourceCategoryThenEntityKey;
            foreach (var category in inventory.Values)
            {
                if (category == null) continue;
                foreach (var item in category)
                    if (item.Item1.Equals(output)) count = Math.Max(count, item.Item2);
            }
            return true;
        }
        internal static void Append(KleiWidgets.LabelWidget label, Model.DefId<Model.Archetype> output)
        {
            int count;
            if (label == null || !TryGet(output, out count)) return;
            label.SetText(label.GetText() + " (" + count + "个)");
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(View.SelectedEntity_Crafting_Entry), "Update")]
    internal static class CraftQueueCountPatch
    {
        private static readonly System.Reflection.FieldInfo NameField = HarmonyLib.AccessTools.Field(typeof(View.SelectedEntity_Crafting_Entry), "_recipeName");
        private static void Postfix(View.SelectedEntity_Crafting_Entry __instance, Model.CraftErrand craftErrand)
        {
            if (craftErrand == null || craftErrand is Model.TradeErrand) return;
            CraftInventoryCount.Append((KleiWidgets.LabelWidget)NameField.GetValue(__instance), craftErrand.Output);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(View.SelectedEntity_Crafting_SelectRecipe_Entry), "Update")]
    internal static class CraftRecipeCountPatch
    {
        private static readonly System.Reflection.FieldInfo NameField = HarmonyLib.AccessTools.Field(typeof(View.SelectedEntity_Crafting_SelectRecipe_Entry), "_name");
        private static void Postfix(View.SelectedEntity_Crafting_SelectRecipe_Entry __instance, Model.RecipeDefinition recipe)
        {
            if (recipe != null) CraftInventoryCount.Append((KleiWidgets.LabelWidget)NameField.GetValue(__instance), recipe.Output);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(View.HUDPanel_Resources), "Update")]
    internal static class InventoryTogglePatch
    {
        private static readonly ConditionalWeakTable<View.HUDPanel_Resources, KleiWidgets.ImageTextButtonWidget> Buttons = new ConditionalWeakTable<View.HUDPanel_Resources, KleiWidgets.ImageTextButtonWidget>();
        private static void Postfix(View.HUDPanel_Resources __instance)
        {
            if (Plugin.CompactInventory == null) return;
            var button = Buttons.GetValue(__instance, panel =>
            {
                var clear = (KleiWidgets.ImageTextButtonWidget)HarmonyLib.AccessTools.Field(typeof(View.HUDPanel_Resources), "_searchClearButton").GetValue(panel);
                var created = clear.Parent.AddChild(new KleiWidgets.ImageTextButtonWidget("布局"));
                created.SetWidth(88f).StretchY();
                created.AddOnClick(_ =>
                {
                    Plugin.CompactInventory.Value = !Plugin.CompactInventory.Value;
                    if (Plugin.CompactInventory.Value) InventoryGridPatch.CollapseAll();
                });
                return created;
            });
            button.LabelWidget.SetText(Plugin.CompactInventory.Value ? "紧凑" : "列表");
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(View.HUDPanel_Resources_Category), "Update")]
    internal static class InventoryGridPatch
    {
        private static readonly System.Reflection.FieldInfo LayoutField = HarmonyLib.AccessTools.Field(typeof(View.HUDPanel_Resources_Category), "_layout");
        private static readonly System.Reflection.FieldInfo CategoryField = HarmonyLib.AccessTools.Field(typeof(View.HUDPanel_Resources_Entry), "_category");
        private static readonly System.Reflection.FieldInfo LabelField = HarmonyLib.AccessTools.Field(typeof(View.HUDPanel_Resources_Entry), "_label");
        private static readonly System.Reflection.FieldInfo AmountField = HarmonyLib.AccessTools.Field(typeof(View.HUDPanel_Resources_Entry), "_amountLabel");
        private static readonly ConditionalWeakTable<View.HUDPanel_Resources_Entry, object> ClickHandlers = new ConditionalWeakTable<View.HUDPanel_Resources_Entry, object>();
        internal static void CollapseAll()
        {
            if (View.ViewState.Instance == null || View.ViewState.Instance.SimUISettings == null) return;
            var lookup = View.ViewState.Instance.SimUISettings.ResourceExpandedLookup;
            foreach (var key in new List<Model.ResourceCategory>(lookup.Keys)) lookup[key] = false;
        }
        private static void AttachExclusiveClick(View.HUDPanel_Resources_Entry entry)
        {
            ClickHandlers.GetValue(entry, widget =>
            {
                widget.AddOnClick(_ =>
                {
                    if (Plugin.CompactInventory == null || !Plugin.CompactInventory.Value || InputManager.GetKey(KeyCode.LeftShift) || InputManager.GetKey(KeyCode.RightShift)) return;
                    var category = (Model.DefId<Model.ResourceCategoryDefinition>)CategoryField.GetValue(widget);
                    if (category.IsInvalid() || View.ViewState.Instance == null || View.ViewState.Instance.SimUISettings == null) return;
                    var selected = category.GetDefinition().Category;
                    var lookup = View.ViewState.Instance.SimUISettings.ResourceExpandedLookup;
                    bool expanded;
                    if (!lookup.TryGetValue(selected, out expanded) || !expanded) return;
                    foreach (var key in new List<Model.ResourceCategory>(lookup.Keys)) if (!key.Equals(selected)) lookup[key] = false;
                });
                return new object();
            });
        }
        private sealed class Group { public View.HUDPanel_Resources_Entry Header; public readonly List<View.HUDPanel_Resources_Entry> Items = new List<View.HUDPanel_Resources_Entry>(); }
        private static bool IsCategory(View.HUDPanel_Resources_Entry entry)
        {
            return !((Model.DefId<Model.ResourceCategoryDefinition>)CategoryField.GetValue(entry)).IsInvalid();
        }
        private static void Place(KleiWidgets.Widget widget, float x, float y, float width, float height)
        {
            widget.SetIgnoreInLayout(true);
            var rect = widget.RectTransform;
            rect.anchorMin = rect.anchorMax = new UnityEngine.Vector2(0f, 1f);
            rect.pivot = new UnityEngine.Vector2(0f, 1f);
            rect.anchoredPosition = new UnityEngine.Vector2(x, -y);
            rect.sizeDelta = new UnityEngine.Vector2(width, height);
        }
        private static void Postfix(View.HUDPanel_Resources_Category __instance, string filter)
        {
            var layout = (KleiWidgets.VerticalLayoutContainer)LayoutField.GetValue(__instance);
            if (layout == null) return;
            bool compact = Plugin.CompactInventory != null && Plugin.CompactInventory.Value && string.IsNullOrWhiteSpace(filter);
            if (!compact)
            {
                layout.SetAutofit(KleiWidgets.Widget.Axis.Vertical);
                foreach (var child in layout.Children)
                {
                    var entry = child as View.HUDPanel_Resources_Entry;
                    if (entry == null) continue;
                    entry.SetIgnoreInLayout(false); entry.StretchX();
                    ((KleiWidgets.LabelWidget)LabelField.GetValue(entry)).SetFontSize(32f);
                    ((KleiWidgets.LabelWidget)AmountField.GetValue(entry)).SetWidth(120f).SetFontSize(32f);
                }
                return;
            }
            float width = layout.Width;
            if (width < 100f) return;
            var groups = new List<Group>(); Group current = null;
            foreach (var child in layout.Children)
            {
                var entry = child as View.HUDPanel_Resources_Entry;
                if (entry == null || !entry.ActiveSelf) continue;
                if (IsCategory(entry)) { current = new Group { Header = entry }; groups.Add(current); }
                else if (current != null) current.Items.Add(entry);
            }
            layout.SetAutofit(KleiWidgets.Widget.Axis.None);
            const int columns = 4;
            float cellWidth = width / columns, y = 0f;
            for (int first = 0; first < groups.Count; first += columns)
            {
                int count = Math.Min(columns, groups.Count - first);
                float headerHeight = 0f;
                for (int i = 0; i < count; i++) headerHeight = Math.Max(headerHeight, groups[first + i].Header.Height);
                if (headerHeight <= 0f) headerHeight = 48f;
                for (int i = 0; i < count; i++)
                {
                    var header = groups[first + i].Header;
                    AttachExclusiveClick(header);
                    Place(header, i * cellWidth, y, cellWidth, headerHeight);
                    ((KleiWidgets.LabelWidget)AmountField.GetValue(header)).SetActive(false);
                    var label = (KleiWidgets.LabelWidget)LabelField.GetValue(header);
                    label.StretchX(28f, 2f).SetFontSize(21f);
                }
                y += headerHeight;
                for (int i = 0; i < count; i++)
                {
                    var items = groups[first + i].Items;
                    for (int j = 0; j < items.Count; j += 2)
                    {
                        float height = items[j].Height > 0 ? items[j].Height : headerHeight;
                        for (int k = 0; k < 2 && j + k < items.Count; k++)
                        {
                            var item = items[j + k];
                            Place(item, k * width / 2f, y, width / 2f, height);
                            var itemLabel = (KleiWidgets.LabelWidget)LabelField.GetValue(item);
                            itemLabel.StretchX(35f, 65f).SetFontSize(24f);
                            ((KleiWidgets.LabelWidget)AmountField.GetValue(item)).SetWidth(60f).SetFontSize(24f);
                        }
                        y += height;
                    }
                }
            }
            layout.SetHeight(y);
        }
    }

    [HarmonyLib.HarmonyPatch(typeof(View.HUDPanel_MageSelection), "Update")]
    internal static class StatusSnapshotPatch
    {
        private static void Postfix() { Plugin.CaptureStatus(); }
    }
}
