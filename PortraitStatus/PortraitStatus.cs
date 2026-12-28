using System.Collections.Generic;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using Model;
using UnityEngine;
using View;

namespace PortraitStatus
{
    [BepInPlugin(Plugin.PluginGuid, Plugin.ModName, "0.5.0")]
    public partial class Plugin : BaseUnityPlugin
    {
        private const string PluginGuid = "local.portraitstatus";
        internal const string ModName = "School Toolkit";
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
        private bool editing;
        private bool socialPage;
        private Vector2 socialScroll;
        private Model.Entity pendingStatusEntity;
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
            public CharacterComponent Character;
            public string Name, Activity; public int Order; public int? Level; public Sprite Portrait, SkillIcon; public Color SkillColor;
            public float Health = float.NaN, HealthMax, Mana = float.NaN, ManaMax, Mood = float.NaN, MoodMax, MoodTarget = float.NaN;
        }
        private List<StatusRow> statusRows = new List<StatusRow>();
        private string statusSchoolGuid;

        private void Awake()
        {
            instance = this;
            UiText.Bind(Config);
            ToggleKey = Config.Bind("Portrait status", "Toggle key", KeyCode.F10, "Key used to show or hide portrait status bars.");
            FontSize = Config.Bind("Portrait status", "Font size", 20f, new ConfigDescription("Status number font size.", new AcceptableValueRange<float>(10f, 28f)));
            CompactInventory = Config.Bind("Inventory", "Compact categories", false, "Show inventory categories in a compact grid.");
            sortField = Config.Bind("Portrait status", "Sort field", SortField.Conviction, "Status overview sort field.");
            sortDescending = Config.Bind("Portrait status", "Sort descending", false, "Sort from high to low when enabled.");
            BindRulerSettings();
            var migrated = Config.Bind("General", "Updated defaults", false, "Tracks the one-time migration from the original defaults.");
            if (!migrated.Value)
            {
                if (ToggleKey.Value == KeyCode.F8) ToggleKey.Value = KeyCode.F10;
                if (Mathf.Approximately(FontSize.Value, 16f)) FontSize.Value = 20f;
                migrated.Value = true;
            }
            Visible = false;
            var harmony = new Harmony(PluginGuid);
            harmony.PatchAll();
            ScheduleMemberRemovalPatch.Install(harmony, Logger);
            Logger.LogInfo(ModName + " loaded. Press F9 for settings.");
        }

        private void Update()
        {
            string schoolGuid = Simulation.Instance == null ? null : Simulation.Instance.SchoolGuid;
            if (statusSchoolGuid != schoolGuid)
            {
                statusSchoolGuid = schoolGuid;
                statusRows.Clear();
                nextStatusRows.Clear();
                sortedStatusRows.Clear();
                statusSortDirty = true;
                portraits.Clear();
                portraitRequests.Clear();
                pendingStatusEntity = null;
            }
            UpdateMouseCapture();
            UpdateRulers();
            if (capturingKey) return;
            if (Input.GetKeyDown(PanelKey))
            {
                EndRulerMode();
                panelOpen = !panelOpen;
                return;
            }
            if (panelOpen && editing) return;
            if (Input.GetKeyDown(ToggleKey.Value)) Visible = !Visible;
        }

        internal static void OpenPendingNativeStatus(HUDPanel_SelectedEntity panel)
        {
            if (instance == null || instance.pendingStatusEntity == null || DefaultMousePickerHandler.Instance == null) return;
            if (DefaultMousePickerHandler.Instance.TopSelected == instance.pendingStatusEntity)
                panel.SetPendingSelectedTabPanel<SelectedEntity_Sanity>();
            instance.pendingStatusEntity = null;
        }

        private void OnDestroy()
        {
            if (instance == this) instance = null;
        }

        internal static bool BlockGameKeyboard => instance != null && instance.panelOpen &&
            (instance.editing || instance.capturingKey || instance.rulerInputFocused);

    }
}
