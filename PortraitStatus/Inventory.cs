using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using InputManager = CommonSpark.InputManager;
using HarmonyLib;
using KleiWidgets;
using Model;
using UnityEngine;
using View;

namespace PortraitStatus
{
    [HarmonyPatch(typeof(HUDPanel_Resources), nameof(HUDPanel_Resources.Update))]
    internal static class InventoryTogglePatch
    {
        private static readonly ConditionalWeakTable<HUDPanel_Resources, ImageTextButtonWidget> Buttons =
            new ConditionalWeakTable<HUDPanel_Resources, ImageTextButtonWidget>();

        private static void Postfix(HUDPanel_Resources __instance, ImageTextButtonWidget ____searchClearButton)
        {
            var parent = ____searchClearButton?.Parent;
            if (Plugin.CompactInventory == null || parent == null) return;
            if (!Buttons.TryGetValue(__instance, out var button) || !parent.Children.Contains(button))
            {
                Buttons.Remove(__instance);
                button = parent.AddChild(new ImageTextButtonWidget(UiText.Layout));
                button.SetWidth(104f).StretchY();
                button.LabelWidget.SetMargins(4f, 4f).SetFontSize(22f);
                button.AddOnClick(_ =>
                {
                    Plugin.CompactInventory.Value = !Plugin.CompactInventory.Value;
                    if (Plugin.CompactInventory.Value) InventoryGridPatch.CollapseAll();
                });
                Buttons.Add(__instance, button);
            }
            button.LabelWidget.SetText(Plugin.CompactInventory.Value ? UiText.Compact : UiText.List);
        }
    }

    [HarmonyPatch(typeof(HUDPanel_Resources_Category), nameof(HUDPanel_Resources_Category.Update))]
    internal static class InventoryGridPatch
    {
        private static readonly FieldInfo CategoryField = AccessTools.Field(typeof(HUDPanel_Resources_Entry), "_category");
        private static readonly FieldInfo LabelField = AccessTools.Field(typeof(HUDPanel_Resources_Entry), "_label");
        private static readonly FieldInfo AmountField = AccessTools.Field(typeof(HUDPanel_Resources_Entry), "_amountLabel");
        private sealed class ClickState { internal bool CompactHeader; }
        private sealed class LayoutState { internal bool WasCompact; }
        private static readonly ConditionalWeakTable<HUDPanel_Resources_Entry, ClickState> ClickHandlers =
            new ConditionalWeakTable<HUDPanel_Resources_Entry, ClickState>();
        private static readonly ConditionalWeakTable<HUDPanel_Resources_Category, LayoutState> LayoutStates =
            new ConditionalWeakTable<HUDPanel_Resources_Category, LayoutState>();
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
        private static void Postfix(HUDPanel_Resources_Category __instance, string filter, VerticalLayoutContainer ____layout)
        {
            var layout = ____layout;
            if (layout == null) return;
            var state = LayoutStates.GetValue(__instance, _ => new LayoutState());
            bool compact = Plugin.CompactInventory?.Value == true && string.IsNullOrWhiteSpace(filter);
            if (!compact && !state.WasCompact) return;
            foreach (var child in layout.Children)
            {
                if (child is HUDPanel_Resources_Entry entry && ClickHandlers.TryGetValue(entry, out var clickState))
                    clickState.CompactHeader = false;
            }
            if (!compact)
            {
                RestoreListLayout(layout);
                __instance.NeedsFitContentUpdate = true;
                state.WasCompact = false;
                return;
            }
            float width = layout.Width;
            if (width < 100f) return;
            state.WasCompact = true;
            DrawCompactLayout(layout, width, GetActiveGroups(layout));
        }

        private static void RestoreListLayout(VerticalLayoutContainer layout)
        {
            layout.SetAutofit(Widget.Axis.Vertical);
            foreach (var child in layout.Children)
            {
                if (!(child is HUDPanel_Resources_Entry entry)) continue;
                entry.SetIgnoreInLayout(false);
                entry.StretchX();
                var label = (LabelWidget)LabelField.GetValue(entry);
                var amount = (LabelWidget)AmountField.GetValue(entry);
                label.SetIgnoreInLayout(false).StretchY().StretchX(44f, 120f).SetFontSize(32f);
                amount.SetIgnoreInLayout(false).StretchY().SetWidth(120f).Right(8f)
                    .SetFontSize(32f).SetTextAlignment(TMPro.TextAlignmentOptions.Right);
            }
            layout.NeedsLayoutUpdate = true;
            layout.NeedsFitContentUpdate = true;
        }

        private static List<Group> GetActiveGroups(VerticalLayoutContainer layout)
        {
            var groups = new List<Group>();
            Group current = null;
            foreach (var child in layout.Children)
            {
                if (!(child is HUDPanel_Resources_Entry entry) || !entry.ActiveSelf) continue;
                if (IsCategory(entry))
                {
                    current = new Group { Header = entry };
                    groups.Add(current);
                }
                else current?.Items.Add(entry);
            }
            return groups;
        }

        private static void DrawCompactLayout(VerticalLayoutContainer layout, float width, List<Group> groups)
        {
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
                            PlaceCompactItem(items[j + k], k * width / 2f, y, width / 2f, height);
                        }
                        y += height;
                    }
                }
            }
            layout.SetHeight(y);
        }

        private static void PlaceCompactItem(HUDPanel_Resources_Entry item, float x, float y, float width, float height)
        {
            Place(item, x, y, width, height);
            var label = (LabelWidget)LabelField.GetValue(item);
            var amount = (LabelWidget)AmountField.GetValue(item);
            float available = width - 43f;
            float nameWidth, amountWidth;
            for (float fontSize = 24f; ; fontSize--)
            {
                label.SetFontSize(fontSize);
                amount.SetFontSize(fontSize);
                nameWidth = label.TMProComponent.GetPreferredValues(label.Text).x;
                amountWidth = amount.TMProComponent.GetPreferredValues(amount.Text).x;
                if (nameWidth + amountWidth + 8f <= available || fontSize <= 10f) break;
            }
            Place(label, 35f, 0f, nameWidth + 2f, height);
            Place(amount, 35f + nameWidth + 6f, 0f, amountWidth + 4f, height);
            amount.SetTextAlignment(TMPro.TextAlignmentOptions.Left);
        }
    }

}
