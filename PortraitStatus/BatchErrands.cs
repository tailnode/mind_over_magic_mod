using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using KleiWidgets;
using Model;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using View;

namespace PortraitStatus
{
    internal static class BatchErrands
    {
        [HarmonyPatch(typeof(ActionButtonWidget), "Init")]
        private static class ActionClickPatch
        {
            private static void Postfix(ActionButtonWidget __instance) =>
                __instance.AddOnRightClick(_ => OpenAction(__instance));
        }

        [HarmonyPatch(typeof(ActionButtonWidget), "HandleTooltip")]
        private static class ActionTooltipPatch
        {
            private static void Postfix(ActionButtonWidget __instance, ref string __result)
            {
                if (GetErrandType(__instance.Provider) != null && SelectedTargets().Take(2).Count() == 2)
                    __result += "\n" + UiText.BatchRightClick;
            }
        }

        [HarmonyPatch(typeof(HUDPanel_SelectedEntity_CaptionArea_Multi), "Init")]
        private static class MultiCaptionPatch
        {
            private static void Postfix(HUDPanel_SelectedEntity_CaptionArea_Multi __instance)
            {
                var button = __instance.AddChild(new ImageTextButtonWidget(UiText.BatchAssign, UIGameStyles.MediumTextButton));
                button.StretchX(180f, 12f).SetHeight(48f);
                button.SetTooltip(_ => UiText.BatchTooltip);
                button.AddOnUpdate(_ => button.SetText(UiText.BatchAssign));
                button.AddOnClick(_ => OpenTasks());
                button.AddOnRightClick(_ => OpenTasks());
            }
        }

        private static IEnumerable<Entity> SelectedTargets() =>
            (DefaultMousePickerHandler.Instance?.Selected ?? Enumerable.Empty<GameMouseManager.RaycastEntityEntry>())
                .Select(entry => entry.Entity).Where(IsLiveTarget).Distinct();

        private static bool IsLiveTarget(Entity entity) =>
            entity != null && !entity.IsDestroyed && !entity.HasComponent<NotInSchoolComponent>();

        private static Type GetErrandType(ISelectedEntityButtonProvider provider)
        {
            if (!(provider is IMultiSelectedEntityButtonProvider)) return null;
            for (Type type = provider.GetType(); type != null; type = type.BaseType)
            {
                if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(BaseErrandPlayerDisabledButtonProvider<>))
                    return type.GetGenericArguments()[0];
            }
            return null;
        }

        private static Entity ParentBlock(Entity entity) =>
            entity.TryGetComponent<ParentBlockComponent>(out var parent) ? parent.ParentBlock?.Entity : null;

        private static bool CanOrder(BaseErrandComponent errand) =>
            errand != null && !errand.IsDestroyed && IsLiveTarget(errand.Entity) &&
            !errand.IsSelfErrand() && !errand.CannotBePlayerOrder() && !(errand is GivePotionErrand) &&
            (!errand.PlayerDisabled || errand.AllowPlayerOrderWhenDisabled);

        private static void OpenAction(ActionButtonWidget button)
        {
            var simulation = Simulation.Instance;
            var provider = button.Provider;
            var type = GetErrandType(provider);
            if (simulation == null || type == null) return;
            var selected = new HashSet<Entity>(SelectedTargets());
            if (selected.Count < 2) return;

            // Use the button's subset. A mixed selection can show an action for only some targets.
            var targets = button.Entities.Where(selected.Contains).Where(provider.IsValidForEntity).ToList();
            if (targets.Count == 0) return;
            var errands = targets.Select(target => (target.GetComponent(type) ?? ParentBlock(target)?.GetComponent(type))
                as BaseErrandComponent).Where(CanOrder).Distinct().ToList();
            string task = string.Join(" / ", errands.Select(errand => errand.GetJobType()).Distinct().Select(GetTaskName));
            OpenWorkers(simulation, task, errands);
        }

        private static void OpenTasks()
        {
            var simulation = Simulation.Instance;
            var selected = SelectedTargets().ToList();
            if (simulation == null || selected.Count < 2) return;
            var targets = new HashSet<Entity>(selected.Concat(selected.Select(ParentBlock).Where(IsLiveTarget)));
            var tasks = simulation.ComponentManager.EnumerateComponentsWithBase<BaseErrandComponent>(null, EntityFilters.InSchool)
                .Where(CanOrder)
                .Where(errand => targets.Contains(errand.Entity) || targets.Contains(errand.GetSecondaryEntityForPlayerOrder()))
                .GroupBy(errand => errand.GetJobType())
                .Select(group => new { Name = GetTaskName(group.Key), Errands = group.ToList() })
                .OrderBy(task => task.Name).ToList();
            Picker.Show(tasks.Count == 0 ? UiText.BatchNoTasks : UiText.BatchChooseTask, tasks.Select(task =>
                new Choice(string.Format(UiText.BatchTaskCount, task.Name, task.Errands.Count),
                    () => OpenWorkers(simulation, task.Name, task.Errands))));
        }

        private static string GetTaskName(JobType jobType) =>
            UiText.BatchTaskName(EnumNames.JobType.Definition((int)jobType)?.DisplayName, jobType.ToString());

        private static bool CanReceiveOrders(Entity worker) =>
            IsLiveTarget(worker) && (worker.HasComponent<StaffComponent>() || worker.HasComponent<StudentComponent>()) &&
            worker.HasComponent<JobPriorityComponent>() && worker.HasComponent<BehaviorStackComponent>() &&
            !worker.HasComponent<LeaveSchoolErrand>() && !BattleUtils.IsInBattle(worker) &&
            !CharacterStatusUtils.HasStatusEffect(StatusEffect.Downed, worker) && !MoodUtils.IsHavingBreak(worker);

        private static List<BaseErrandComponent> Available(Entity worker, List<BaseErrandComponent> requested,
            out string failure)
        {
            failure = null;
            if (!CanReceiveOrders(worker)) return new List<BaseErrandComponent>();

            var candidates = requested.Where(CanOrder).ToList();
            if (candidates.Count == 0) return candidates;
            var targets = candidates.Select(errand => errand.Entity).Distinct().ToList();
            var wanted = new HashSet<BaseErrandComponent>(candidates);
            var available = new HashSet<BaseErrandComponent>();
            foreach (var result in ErrandUtils.BuildPlayerOrderErrandListWithFailureReasons(worker, targets, earlyOut: false))
            {
                if (!wanted.Contains(result.Errand)) continue;
                if (string.IsNullOrEmpty(result.FailureReason)) available.Add(result.Errand);
                else if (failure == null) failure = result.FailureReason;
            }
            return candidates.Where(available.Contains).ToList();
        }

        private static void OpenWorkers(Simulation simulation, string task, List<BaseErrandComponent> requested)
        {
            if (Simulation.Instance != simulation) return;
            if (requested.Count == 0)
            {
                Picker.Show(UiText.BatchTaskUnavailable, Enumerable.Empty<Choice>());
                return;
            }
            var workers = simulation.ComponentManager.InSchoolNotStoredEnumerator<CharacterComponent>()
                .Select(character => character.Entity).Where(CanReceiveOrders)
                .OrderBy(worker => EntityUtils.GetDisplayName(worker)).ToList();
            var choices = new List<Choice>();
            foreach (var worker in workers)
            {
                int count = Available(worker, requested, out var failure).Count;
                choices.Add(new Choice($"{EntityUtils.GetDisplayName(worker)}  {count}/{requested.Count}",
                    count == 0 ? (Action)null : () => Confirm(simulation, worker, requested),
                    failure ?? (count == 0 ? UiText.BatchWorkerUnavailable : null)));
            }
            Picker.Show(choices.Count == 0 ? UiText.BatchNoWorkers : string.Format(UiText.BatchChooseWorker, task), choices);
        }

        private static void Confirm(Simulation simulation, Entity worker, List<BaseErrandComponent> requested)
        {
            if (Simulation.Instance != simulation) return;
            var errands = Available(worker, requested, out _);
            if (errands.Count == 0)
            {
                Picker.Show(UiText.BatchTasksChanged, Enumerable.Empty<Choice>());
                return;
            }
            var warnings = errands.Select(errand => errand.GetPlayerOrderWarning(null))
                .Where(warning => !string.IsNullOrEmpty(warning)).Distinct().ToList();
            if (warnings.Count == 0)
            {
                Queue(simulation, worker, errands);
                return;
            }
            PopupScreen.Show(UiText.ConfirmBatch, string.Join("\n", warnings), () =>
            {
                if (Simulation.Instance == simulation) Queue(simulation, worker, Available(worker, errands, out _));
            }, () => { });
        }

        private static void Queue(Simulation simulation, Entity worker, List<BaseErrandComponent> errands)
        {
            worker.TryGetComponent<PlayerErrandComponent>(out var current);
            // The native immediate order replaces the queue. Only use it to start an empty queue.
            bool queued = current != null && current.Count() > 0;
            foreach (var errand in errands)
            {
                if (current != null && current.Contains(errand)) continue;
                simulation.ViewToSimEventHandler.OnPlayerAssignErrandCommand(worker, errand, queued);
                queued = true;
            }
        }

        internal static void ClosePicker() =>
            UIManager.Instance?.DynamicScreen?.Children.OfType<Picker>().FirstOrDefault()?.Close();

        private sealed class Choice
        {
            internal readonly string Label, Tooltip;
            internal readonly Action Select;

            internal Choice(string label, Action select, string tooltip = null)
            {
                Label = label;
                Select = select;
                Tooltip = tooltip;
            }
        }

        private sealed class Picker : ContainerWidget
        {
            private const string ChoiceKey = "PortraitStatus.BatchErrandChoice";
            private readonly ContainerWidget panel;
            private readonly ScrollWidget scroll;
            private readonly LabelWidget title;
            private readonly WidgetCache<ImageTextButtonWidget> rows;
            private int openedFrame;

            private Picker(DynamicScreen screen)
            {
                screen.AddChild(this).Stretch().SetRaycastTarget(true);
                AddOnClick(_ => Close());
                AddOnRightClick(_ => Close());
                SetOnEscapeHandler(rightClick =>
                {
                    // The game's keymap also dispatches the right-click release as Escape.
                    if (!rightClick || openedFrame != Time.frameCount) Close();
                    return true;
                });

                panel = AddChild(new ContainerWidget()).SetWidth(430f);
                panel.AddChild(new ImageWidget(UIGameStyles.FrameStandard)).Stretch()
                    .SetImageType(Image.Type.Sliced).SetRaycastTarget(true);
                title = panel.AddChild(new LabelWidget(UIGameStyles.SelectedTitleLabel)).StretchX(16f).Top(10f)
                    .SetHeight(56f).SetFontSize(25f).SetWordWrap(true).SetTextAlignment(TextAlignmentOptions.Center);
                scroll = panel.AddChild(new ScrollWidget()).StretchX(12f).StretchY(68f, 12f);
                var list = scroll.SetContentChildWidget(new VerticalLayoutContainer(Widget.Alignment.Top, 4f, 0f))
                    .Top().StretchX().SetAutofit(Widget.Axis.Vertical);
                rows = new WidgetCache<ImageTextButtonWidget>(list, _ =>
                {
                    var row = new ImageTextButtonWidget("", UIGameStyles.MediumTextButton);
                    row.StretchX().SetHeight(46f);
                    row.AddOnClick(widget =>
                    {
                        var choice = widget.GetContextData<Choice>(ChoiceKey);
                        if (choice?.Select == null) return;
                        Close();
                        choice.Select();
                    });
                    row.SetTooltip(widget => widget.GetContextData<Choice>(ChoiceKey)?.Tooltip);
                    return row;
                });
            }

            internal void Close()
            {
                SetActive(false);
                foreach (var row in rows.Widgets) row.SetContextData(ChoiceKey, null);
            }

            internal static void Show(string heading, IEnumerable<Choice> choices)
            {
                var screen = UIManager.Instance?.DynamicScreen;
                if (screen == null) return;
                var picker = screen.Children.OfType<Picker>().FirstOrDefault() ?? new Picker(screen);
                picker.title.SetText(heading);
                picker.rows.Begin();
                int count = 0;
                foreach (var choice in choices)
                {
                    picker.rows.GetWidget().SetText(choice.Label).SetButtonEnabled(choice.Select != null)
                        .SetContextData(ChoiceKey, choice);
                    count++;
                }
                picker.rows.End();
                picker.panel.SetHeight(80f + Mathf.Min(8, count) * 50f);
                picker.scroll.SetActive(count > 0);
                picker.openedFrame = Time.frameCount;
                picker.BringToFront();
                picker.SetActive(true);
                picker.scroll.SetVerticalNormalizedPosition(1f);
                Vector2 mouse = Input.mousePosition;
                picker.panel.FindBestRelativePositionStayingOnScreen(mouse, 12f, true, out var position, out var offset,
                    new[] { RelativePosition.RightOnBottomEdge, RelativePosition.LeftOnBottomEdge });
                picker.panel.RelativeExplicitPosition(mouse, position, offset, 0f, onPivot: false);
            }
        }
    }
}
