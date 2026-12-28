using System.Runtime.CompilerServices;
using KleiWidgets;
using Model;
using UnityEngine;
using View;

namespace PortraitStatus
{
    internal static class ScheduleMemberDrag
    {
        private sealed class DraggedMember : GroupMemberWidget { }

        private static readonly ConditionalWeakTable<GroupMemberWidget, object> Registered =
            new ConditionalWeakTable<GroupMemberWidget, object>();
        private static int lastDragEndFrame = -1;

        internal static bool SuppressClick => lastDragEndFrame == Time.frameCount ||
            (DragAndDropScreen.Instance?.ActiveDragWidget is DraggedMember preview && preview.ActiveSelf);

        internal static void Attach(WidgetCache<GroupMemberWidget> members)
        {
            if (DragAndDropScreen.Instance == null) return;
            foreach (var member in members.Widgets)
            {
                if (member.ActiveSelf) Registered.GetValue(member, Register);
            }
        }

        private static object Register(GroupMemberWidget member)
        {
            member.SetOnDrag(includeClickClick: false, () => new DraggedMember(), (drag, _) =>
            {
                var entity = member.Entity;
                if (entity == null || entity.IsDestroyed || !entity.HasComponent<CharacterComponent>()) return false;
                var preview = (DraggedMember)drag;
                preview.UpdateAsEntity(entity);
                preview.SetRaycastTarget(false);
                return true;
            }, drag => Finish((DraggedMember)drag));
            return new object();
        }

        private static void Finish(DraggedMember preview)
        {
            lastDragEndFrame = Time.frameCount;
            if (!UnityEngine.Input.GetMouseButtonUp(0) || Simulation.Instance == null ||
                UIManager.Instance == null || Plugin.BlockGameMouse) return;

            var entity = preview.Entity;
            if (entity == null || entity.IsDestroyed) return;
            var individual = GroupUtils.GetIndividualGroup(entity, deadIndividuals: false);
            if (individual == null || individual.IsDestroyed) return;

            foreach (var hit in UIManager.Instance.CurrentMouseoversList)
            {
                if (!hit.IsRaycastTarget()) continue;
                for (var widget = hit; widget != null; widget = widget.Parent)
                {
                    if (!(widget is GameGroupDropdown dropdown) || !(dropdown.Parent is HUDWindow_Schedules_Entry row)) continue;
                    var schedule = row.Schedule;
                    if (row.Index < 0 || !dropdown.ActiveSelf || schedule == null || schedule.IsDestroyed ||
                        schedule.IsDefault || schedule.Groups == null || schedule.Groups.Contains(individual)) return;

                    // The native group setter removes any group the individual currently belongs to.
                    // Keep those filters so that the individual remains eligible after leaving a dynamic group.
                    schedule.Groups.RemoveAll(group => group == null || group.GroupType == GroupType.Empty);
                    schedule.Groups.Add(individual);
                    return;
                }
                return;
            }
        }
    }
}
