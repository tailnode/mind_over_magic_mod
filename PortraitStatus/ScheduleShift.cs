using System;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KleiWidgets;
using Model;
using UnityEngine;
using View;

namespace PortraitStatus
{
    [HarmonyPatch(typeof(HUDWindow_Schedules_Entry), nameof(HUDWindow_Schedules_Entry.Update))]
    internal static class ScheduleShiftPatch
    {
        private const int HoursPerDay = 24;
        private const float ButtonWidth = 45f;
        private static readonly ConditionalWeakTable<HUDWindow_Schedules_Entry, ShiftButtons> Buttons =
            new ConditionalWeakTable<HUDWindow_Schedules_Entry, ShiftButtons>();
        private static readonly ConditionalWeakTable<GroupMemberWidget, object> ClickableMembers =
            new ConditionalWeakTable<GroupMemberWidget, object>();

        private sealed class ShiftButtons
        {
            internal readonly ImageTextButtonWidget Earlier;
            internal readonly ImageTextButtonWidget Later;
            internal readonly ImageTextButtonWidget Copy;

            internal ShiftButtons(HUDWindow_Schedules_Entry row)
            {
                Earlier = CreateButton(row, "<", "整行日程提前一小时", ButtonWidth, () => Shift(row.Schedule, -1));
                Later = CreateButton(row, ">", "整行日程推迟一小时", ButtonWidth, () => Shift(row.Schedule, 1));
                Copy = CreateButton(row, "复制", "复制群组和全天安排，创建新的自定义日程", 76f, () => CopySchedule(row.Schedule));
            }
        }

        private static ImageTextButtonWidget CreateButton(HUDWindow_Schedules_Entry row, string text, string tooltip, float width, Action onClick)
        {
            var button = row.AddChild(new ImageTextButtonWidget(text, UIGameStyles.MediumTextButton));
            button.SetSize(width, 42f).Top(16f).SetIgnoreInFitContent(Widget.Axis.All);
            // The stock text button uses 50-unit side margins, wider than these buttons.
            button.LabelWidget.SetMargins(0f, 0f, 0f, 0f)
                .SetTextAlignment(TMPro.TextAlignmentOptions.Center)
                .SetFontSize(24f);
            button.SetTooltip(_ => tooltip);
            button.AddOnClick(_ => onClick());
            return button;
        }

        private static void Postfix(HUDWindow_Schedules_Entry __instance, LabelWidget ____defaultLabel,
            WidgetCache<GroupMemberWidget> ____groupMembersCache)
        {
            var schedule = __instance.Schedule;
            // The native drag preview is also an entry, but is not an editable row.
            if (__instance.Index < 0 || schedule?.Hours?.Length != HoursPerDay)
            {
                if (Buttons.TryGetValue(__instance, out var hidden))
                {
                    hidden.Earlier.SetActive(false);
                    hidden.Later.SetActive(false);
                    hidden.Copy.SetActive(false);
                }
                return;
            }

            var buttons = Buttons.GetValue(__instance, row => new ShiftButtons(row));
            // Custom rows keep their dropdown and delete button to the left of the arrows.
            float left = 690f;
            if (schedule.IsDefault)
            {
                float nameWidth = ____defaultLabel.TMProComponent.GetPreferredValues(____defaultLabel.Text).x;
                left = 137f + Mathf.Min(nameWidth, ____defaultLabel.Width) + 12f;
            }
            buttons.Earlier.Left(left).SetActive(true);
            buttons.Later.Left(left + ButtonWidth + 6f).SetActive(true);
            buttons.Copy.Left(left + 2f * (ButtonWidth + 6f)).SetActive(true);
            foreach (var member in ____groupMembersCache.Widgets)
                if (member.ActiveSelf) ClickableMembers.GetValue(member, MakeMemberClickable);
        }

        private static object MakeMemberClickable(GroupMemberWidget member)
        {
            member.SetRaycastTarget(true);
            member.AddOnClick(_ =>
            {
                var window = HUDWindow_Schedules.Instance;
                if (window == null || !window.ActiveSelf || member.Entity == null ||
                    !member.Entity.TryGetComponent<CharacterComponent>(out var character)) return;
                if (Plugin.SelectCharacter(character) != null) window.Hide();
            });
            return new object();
        }

        private static void CopySchedule(ScheduleComponent source)
        {
            if (Simulation.Instance == null || source?.Hours?.Length != HoursPerDay || source.IsDestroyed) return;

            var hours = (ScheduleType[])source.Hours.Clone();
            var groups = source.Groups?.Where(group => group != null && !group.IsDestroyed).ToArray()
                ?? Array.Empty<GroupComponent>();
            // Keep the copy below existing custom schedules so it cannot supersede them.
            var lowestCustomOrder = ScheduledUtils.EnumerateSchedulesInOrder()
                .Where(schedule => !schedule.IsDefault)
                .Select(schedule => schedule.OrderMetric)
                .DefaultIfEmpty(1)
                .Min();

            var copy = ScheduledUtils.AddSchedule(isDefault: false, group: null);
            copy.Hours = hours;
            copy.Groups.Clear();
            copy.Groups.AddRange(groups);
            copy.TeachingSpot = source.TeachingSpot;
            copy.IsPlayerDisabled = source.IsPlayerDisabled;
            copy.OrderMetric = lowestCustomOrder - 1;
        }

        private static void Shift(ScheduleComponent schedule, int offset)
        {
            var handler = Simulation.Instance?.ViewToSimEventHandler;
            if (handler == null || schedule?.Hours?.Length != HoursPerDay) return;

            // Read every source slot before sending changes through the game's command queue.
            var previous = (ScheduleType[])schedule.Hours.Clone();
            for (int hour = 0; hour < HoursPerDay; hour++)
            {
                int source = (hour - offset + HoursPerDay) % HoursPerDay;
                handler.OnScheduleSetHours(schedule, hour, previous[source]);
            }
        }
    }
}
