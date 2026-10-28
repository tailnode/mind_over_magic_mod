using System;
using System.Runtime.CompilerServices;
using BepInEx;
using BepInEx.Configuration;
using HarmonyLib;
using KleiWidgets;
using Model;
using UnityEngine;
using View;

namespace PortraitStatus
{
    [BepInPlugin("local.portraitstatus", "Portrait Status", "0.2.0")]
    public class Plugin : BaseUnityPlugin
    {
        internal static bool Visible;
        internal static ConfigEntry<KeyCode> ToggleKey;
        internal static ConfigEntry<float> FontSize;
        private const KeyCode PanelKey = KeyCode.F9;
        private bool panelOpen;
        private bool capturingKey;
        private Rect window = new Rect(100, 100, 420, 235);

        private void Awake()
        {
            ToggleKey = Config.Bind("Portrait status", "Toggle key", KeyCode.F8, "Key used to show or hide portrait status bars.");
            FontSize = Config.Bind("Portrait status", "Font size", 16f, new ConfigDescription("Status number font size.", new AcceptableValueRange<float>(10f, 28f)));
            Visible = false;
            new Harmony("local.portraitstatus").PatchAll();
            Logger.LogInfo("Portrait Status loaded; F9 opens settings");
        }

        private void Update()
        {
            if (capturingKey) return;
            if (Input.GetKeyDown(PanelKey)) { panelOpen = !panelOpen; return; }
            if (Input.GetKeyDown(ToggleKey.Value)) Visible = !Visible;
        }

        private void OnGUI()
        {
            if (!panelOpen) return;
            window = GUI.Window(1847291, window, DrawSettings, "Mod Settings");
        }

        private void DrawSettings(int id)
        {
            GUILayout.Label("Portrait status");
            GUILayout.BeginHorizontal();
            GUILayout.Label("Show / hide key: " + ToggleKey.Value, GUILayout.Width(235));
            if (GUILayout.Button(capturingKey ? "Press a key..." : "Change key")) capturingKey = true;
            GUILayout.EndHorizontal();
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
            GUILayout.Label("Font size: " + FontSize.Value.ToString("0"));
            float size = Mathf.Round(GUILayout.HorizontalSlider(FontSize.Value, 10f, 28f));
            if (size != FontSize.Value) FontSize.Value = size;
            GUILayout.Label("F9: open / close settings. Esc: cancel key selection.");
            if (GUILayout.Button("Close")) { panelOpen = false; capturingKey = false; }
            GUI.DragWindow(new Rect(0, 0, 10000, 20));
        }
    }

    [HarmonyPatch(typeof(MageSelectWidget), "UpdateWithSelected")]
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
