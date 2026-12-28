using System.Runtime.CompilerServices;
using HarmonyLib;
using KleiWidgets;
using Model;
using View;
using View.GroupsUINew;

namespace PortraitStatus
{
    internal static class CharacterListClicks
    {
        private static readonly ConditionalWeakTable<GroupMemberWidget, object> ClickableMembers =
            new ConditionalWeakTable<GroupMemberWidget, object>();

        internal static void Attach(WidgetCache<GroupMemberWidget> members)
        {
            foreach (var member in members.Widgets)
            {
                if (!member.ActiveSelf) continue;
                ClickableMembers.GetValue(member, widget =>
                {
                    widget.SetRaycastTarget(true);
                    widget.AddOnClick(_ => OpenDetails(widget, widget.Entity));
                    return new object();
                });
            }
        }

        internal static void OpenDetails(Widget source, Entity entity)
        {
            if (entity == null || entity.IsDestroyed || !entity.TryGetComponent<CharacterComponent>(out var character)) return;

            for (var parent = source.Parent; parent != null; parent = parent.Parent)
            {
                if (parent is HUDWindow_Schedules schedules)
                {
                    if (!ScheduleMemberDrag.SuppressClick && schedules.ActiveSelf &&
                        Plugin.SelectCharacter(character) != null) schedules.Hide();
                    return;
                }
                if (parent is HUDWindow_DisallowedMeals meals)
                {
                    if (meals.ActiveSelf && Plugin.SelectCharacter(character) != null) meals.Hide();
                    return;
                }
                if (parent is HUDWindow_Groups groups)
                {
                    if (groups.ActiveSelf && Plugin.SelectCharacter(character) != null) groups.Hide();
                    return;
                }
            }
        }
    }

    [HarmonyPatch(typeof(HUDWindow_Groups_Entry), nameof(HUDWindow_Groups_Entry.Update))]
    internal static class GroupMemberListPatch
    {
        private static void Postfix(WidgetCache<GroupMemberWidget> ____groupMembersCache)
        {
            CharacterListClicks.Attach(____groupMembersCache);
        }
    }

    [HarmonyPatch(typeof(DisallowedMealsEntry), nameof(DisallowedMealsEntry.Update))]
    internal static class MealCharacterListPatch
    {
        private sealed class NameClick
        {
            internal Entity Character;
            internal readonly bool OriginalRaycastTarget;

            internal NameClick(LabelWidget label)
            {
                OriginalRaycastTarget = label.IsRaycastTarget();
                label.AddOnClick(_ => CharacterListClicks.OpenDetails(label, Character));
            }
        }

        private static readonly ConditionalWeakTable<LabelWidget, NameClick> ClickableNames =
            new ConditionalWeakTable<LabelWidget, NameClick>();

        private static void Postfix(WidgetCache<GroupMemberWidget> ____groupMembersCache, LabelWidget ____name, Entity ____worker)
        {
            CharacterListClicks.Attach(____groupMembersCache);
            if (____worker != null && ____worker.HasComponent<CharacterComponent>())
            {
                var click = ClickableNames.GetValue(____name, label => new NameClick(label));
                click.Character = ____worker;
                ____name.SetRaycastTarget(true);
            }
            else if (ClickableNames.TryGetValue(____name, out var click))
            {
                // A cached row may be reused for a group instead of an individual.
                click.Character = null;
                ____name.SetRaycastTarget(click.OriginalRaycastTarget);
            }
        }
    }
}
