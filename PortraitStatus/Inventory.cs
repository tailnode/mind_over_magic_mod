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
    [HarmonyLib.HarmonyPatch(typeof(View.HUDPanel_Resources), "Update")]
    internal static class InventoryTogglePatch
    {
        private static readonly ConditionalWeakTable<View.HUDPanel_Resources, KleiWidgets.ImageTextButtonWidget> Buttons = new ConditionalWeakTable<View.HUDPanel_Resources, KleiWidgets.ImageTextButtonWidget>();
        private static void Postfix(View.HUDPanel_Resources __instance)
        {
            if (Plugin.CompactInventory == null) return;
            var clearButton = (KleiWidgets.ImageTextButtonWidget)HarmonyLib.AccessTools.Field(typeof(View.HUDPanel_Resources), "_searchClearButton").GetValue(__instance);
            if (clearButton == null || clearButton.Parent == null) return;
            KleiWidgets.ImageTextButtonWidget previous;
            if (Buttons.TryGetValue(__instance, out previous) && !clearButton.Parent.Children.Contains(previous)) Buttons.Remove(__instance);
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
        private sealed class ClickState { public bool CompactHeader; }
        private static readonly ConditionalWeakTable<View.HUDPanel_Resources_Entry, ClickState> ClickHandlers = new ConditionalWeakTable<View.HUDPanel_Resources_Entry, ClickState>();
        private sealed class LayoutState { public bool WasCompact; }
        private static readonly ConditionalWeakTable<View.HUDPanel_Resources_Category, LayoutState> LayoutStates = new ConditionalWeakTable<View.HUDPanel_Resources_Category, LayoutState>();
        internal static void CollapseAll()
        {
            if (View.ViewState.Instance == null || View.ViewState.Instance.SimUISettings == null) return;
            var lookup = View.ViewState.Instance.SimUISettings.ResourceExpandedLookup;
            foreach (var key in new List<Model.ResourceCategory>(lookup.Keys)) lookup[key] = false;
        }
        private static void AttachExclusiveClick(View.HUDPanel_Resources_Entry entry)
        {
            var state = ClickHandlers.GetValue(entry, widget =>
            {
                var clickState = new ClickState();
                widget.AddOnClick(_ =>
                {
                    if (!clickState.CompactHeader || Plugin.CompactInventory == null || !Plugin.CompactInventory.Value || InputManager.GetKey(KeyCode.LeftShift) || InputManager.GetKey(KeyCode.RightShift)) return;
                    var category = (Model.DefId<Model.ResourceCategoryDefinition>)CategoryField.GetValue(widget);
                    if (category.IsInvalid() || View.ViewState.Instance == null || View.ViewState.Instance.SimUISettings == null) return;
                    var definition = category.GetDefinition();
                    if (definition == null) return;
                    var selected = definition.Category;
                    var lookup = View.ViewState.Instance.SimUISettings.ResourceExpandedLookup;
                    bool expanded;
                    if (!lookup.TryGetValue(selected, out expanded) || !expanded) return;
                    foreach (var key in new List<Model.ResourceCategory>(lookup.Keys)) if (!key.Equals(selected)) lookup[key] = false;
                });
                return clickState;
            });
            state.CompactHeader = true;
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
            var state = LayoutStates.GetValue(__instance, _ => new LayoutState());
            bool compact = Plugin.CompactInventory != null && Plugin.CompactInventory.Value && string.IsNullOrWhiteSpace(filter);
            foreach (var child in layout.Children)
            {
                var existing = child as View.HUDPanel_Resources_Entry;
                ClickState clickState;
                if (existing != null && ClickHandlers.TryGetValue(existing, out clickState)) clickState.CompactHeader = false;
            }
            if (!compact)
            {
                if (!state.WasCompact) return;
                layout.SetAutofit(KleiWidgets.Widget.Axis.Vertical);
                foreach (var child in layout.Children)
                {
                    var entry = child as View.HUDPanel_Resources_Entry;
                    if (entry == null) continue;
                    entry.SetIgnoreInLayout(false); entry.StretchX();
                    var label = (KleiWidgets.LabelWidget)LabelField.GetValue(entry);
                    var amount = (KleiWidgets.LabelWidget)AmountField.GetValue(entry);
                    label.SetIgnoreInLayout(false); label.StretchY().StretchX(44f, 120f); label.SetFontSize(32f);
                    amount.SetIgnoreInLayout(false); amount.StretchY().SetWidth(120f).Right(8f); amount.SetFontSize(32f).SetTextAlignment(TMPro.TextAlignmentOptions.Right);
                }
                layout.NeedsLayoutUpdate = true;
                layout.NeedsFitContentUpdate = true;
                __instance.NeedsFitContentUpdate = true;
                state.WasCompact = false;
                return;
            }
            float width = layout.Width;
            if (width < 100f) return;
            state.WasCompact = true;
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
                    label.SetIgnoreInLayout(false); label.StretchY().StretchX(28f, 2f); label.SetFontSize(21f);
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
                            var amount = (KleiWidgets.LabelWidget)AmountField.GetValue(item);
                            float available = width / 2f - 43f;
                            float fontSize = 24f;
                            float nameWidth, amountWidth;
                            do
                            {
                                itemLabel.SetFontSize(fontSize); amount.SetFontSize(fontSize);
                                nameWidth = itemLabel.TMProComponent.GetPreferredValues(itemLabel.Text).x;
                                amountWidth = amount.TMProComponent.GetPreferredValues(amount.Text).x;
                                if (nameWidth + amountWidth + 8f <= available || fontSize <= 10f) break;
                                fontSize -= 1f;
                            } while (true);
                            Place(itemLabel, 35f, 0f, nameWidth + 2f, height);
                            Place(amount, 35f + nameWidth + 6f, 0f, amountWidth + 4f, height);
                            amount.SetTextAlignment(TMPro.TextAlignmentOptions.Left);
                        }
                        y += height;
                    }
                }
            }
            layout.SetHeight(y);
        }
    }

}
