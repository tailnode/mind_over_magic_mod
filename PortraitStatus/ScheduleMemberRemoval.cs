using System;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using CommonSpark;
using HarmonyLib;
using KleiWidgets;
using Model;
using View;

namespace PortraitStatus
{
    internal static class ScheduleMemberRemovalPatch
    {
        internal static MethodInfo FindTarget()
        {
            return typeof(HUDWindow_Schedules).GetMethod("HandleEscapeKey",
                BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.NonPublic,
                null, new[] { typeof(bool) }, null);
        }

        internal static void Install(Harmony harmony, ManualLogSource logger)
        {
            try
            {
                var target = FindTarget();
                if (target == null || target.ReturnType != typeof(bool))
                {
                    logger.LogWarning("Schedule right-click removal is disabled: the schedule input handler was not found.");
                    return;
                }

                harmony.Patch(target, prefix: new HarmonyMethod(typeof(ScheduleMemberRemovalPatch), nameof(Prefix)));
            }
            catch (Exception exception)
            {
                logger.LogWarning($"Schedule right-click removal could not be enabled: {exception}");
            }
        }

        private static bool Prefix(HUDWindow_Schedules __instance, bool __0, ref bool __result)
        {
            // The game routes right clicks through the same handler as Escape.
            if (!__0 || !__instance.ActiveSelf || Plugin.BlockGameMouse || Simulation.Instance == null ||
                DragAndDropScreen.Instance?.ActiveDragWidget != null || UIManager.Instance == null) return true;

            var position = InputManager.mousePosition;
            var hit = UIManager.Instance.CurrentMouseoversList.FirstOrDefault(widget =>
                widget.GameObject != null && widget.GameObject.activeInHierarchy &&
                widget.IsRaycastTarget() && widget.GetWorldBounds().Contains(position));
            GroupMemberWidget member = null;
            for (var widget = hit; widget != null && widget != __instance; widget = widget.Parent)
            {
                if (widget is GroupMemberWidget name) member = name;
                if (!(widget is HUDWindow_Schedules_Entry row)) continue;

                var excluded = member?.Entity;
                var schedule = row.Schedule;
                if (excluded == null || excluded.IsDestroyed || row.Index < 0 ||
                    schedule == null || schedule.IsDestroyed || schedule.IsDefault ||
                    ScheduledUtils.GetCurrentSchedule(excluded) != schedule) return true;

                RemoveMember(schedule, excluded);
                __result = true;
                return false;
            }
            return true;
        }

        private static void RemoveMember(ScheduleComponent schedule, Entity excluded)
        {
            var filters = schedule.Groups.Where(group => group != null && !group.IsDestroyed &&
                group.GroupType != GroupType.Empty).ToArray();
            var individuals = filters.Where(group => group.GroupType == GroupType.Individual ||
                group.GroupType == GroupType.DeadIndividual).ToArray();
            var remaining = individuals.Where(group => !GroupUtils.IsInGroup(excluded, group)).Distinct().ToList();

            if (filters.Length != individuals.Length)
            {
                // A higher-priority schedule can hide a matching character from this row.
                foreach (var character in ComponentManager.Instance.AllEnumerator<CharacterComponent>())
                {
                    var entity = character.Entity;
                    if (entity == excluded || entity.IsDestroyed || entity.HasComponent<GhostComponent>() ||
                        entity.HasConfig<ConjuredCreatureConfig>() ||
                        !filters.Any(group => GroupUtils.IsInGroup(entity, group))) continue;

                    var individual = GroupUtils.GetIndividualGroup(entity, deadIndividuals: false);
                    if (individual != null && !individual.IsDestroyed && !remaining.Contains(individual))
                        remaining.Add(individual);
                }
            }

            // Publish the new selection in one step, including an empty selection.
            schedule.Groups = remaining;
        }
    }
}
