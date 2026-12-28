using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using HarmonyLib;
using KleiWidgets;
using Model;
using UnityEngine;
using View;

namespace PortraitStatus
{
    internal static class DemolitionTools
    {
        private enum Mode { Native, Connected, Box }

        private sealed class Controls
        {
            internal readonly HUDToolPanel_Orders_Deconstruct Panel;
            internal readonly ContainerWidget Buttons;
            internal readonly ImageTextButtonWidget Connected, Box;
            internal Mode Mode;
            internal Vector2? DragStart;
            internal ConstructionBlockType DragFilter;
            internal List<Entity> Pending;
            internal bool NoTargets;

            internal Controls(HUDToolPanel_Orders_Deconstruct panel)
            {
                Panel = panel;
                Buttons = panel.AddChild(new ContainerWidget());
                Buttons.SetSize(148f, 160f);
                Connected = AddButton(() => UiText.Connected, () => UiText.ConnectedTooltip, Mode.Connected, 14f);
                Box = AddButton(() => UiText.BoxSelect, () => UiText.BoxTooltip, Mode.Box, 84f);
            }

            private ImageTextButtonWidget AddButton(System.Func<string> title, System.Func<string> tooltip, Mode mode, float top)
            {
                var button = Buttons.AddChild(new ImageTextButtonWidget(title(), UIGameStyles.MediumTextButton));
                button.SetSize(148f, 62f).SetPivot(Widget.Alignment.TopLeft).SetAnchor(Widget.Alignment.TopLeft)
                    .Left().Top(top);
                button.LabelWidget.SetMargins(0f, 0f, 0f, 0f);
                button.SetTooltip(_ => tooltip());
                button.AddOnUpdate(_ => button.SetText(title()));
                button.AddOnClick(_ =>
                {
                    DragStart = null;
                    NoTargets = false;
                    Mode = Mode == mode ? Mode.Native : mode;
                    active = Mode == Mode.Native ? null : this;
                });
                return button;
            }
        }

        private static readonly ConditionalWeakTable<HUDToolPanel_Orders_Deconstruct, Controls> Panels =
            new ConditionalWeakTable<HUDToolPanel_Orders_Deconstruct, Controls>();
        private static Controls active;
        private static bool runningNativeUpdate;
        private static readonly IntVec3[] Neighbors =
        {
            new IntVec3(-1, 0, 0), new IntVec3(1, 0, 0),
            new IntVec3(0, -1, 0), new IntVec3(0, 1, 0),
            new IntVec3(0, 0, -1), new IntVec3(0, 0, 1)
        };

        internal static bool HasOverlay => active != null && active.Panel.ActiveSelf;

        internal static bool SuppressNativeClick(int button) => runningNativeUpdate && (button == 0 || button == 1);

        [HarmonyPatch(typeof(HUDToolPanel_Orders_Deconstruct), nameof(HUDToolPanel_Orders_Deconstruct.Update))]
        private static class UpdatePatch
        {
            private static void Prefix(HUDToolPanel_Orders_Deconstruct __instance)
            {
                if (active?.Panel != __instance || !__instance.ActiveSelf) return;
                UpdateSelection(active);
                // Keep native filter updates and hover feedback, but submit only the confirmed selection.
                runningNativeUpdate = true;
            }

            private static void Postfix(HUDToolPanel_Orders_Deconstruct __instance)
            {
                runningNativeUpdate = false;
                if (!__instance.ActiveSelf) return;
                if (Panels.TryGetValue(__instance, out var previous) && !__instance.Children.Contains(previous.Buttons))
                {
                    if (active == previous) active = null;
                    Panels.Remove(__instance);
                }
                var controls = Panels.GetValue(__instance, panel => new Controls(panel));
                controls.Connected.SetToggle(controls.Mode == Mode.Connected);
                controls.Box.SetToggle(controls.Mode == Mode.Box);
            }

            private static void Finalizer() => runningNativeUpdate = false;
        }

        [HarmonyPatch(typeof(GameMouseManager), nameof(GameMouseManager.GetMouseClick))]
        private static class NativeMouseClickPatch
        {
            private static bool Prefix(int __0, ref bool __result)
            {
                if (!SuppressNativeClick(__0)) return true;
                __result = false;
                return false;
            }
        }

        [HarmonyPatch(typeof(HUDToolPanel_Orders_Deconstruct), nameof(HUDToolPanel_Orders_Deconstruct.Hide))]
        private static class HidePatch
        {
            private static void Postfix(HUDToolPanel_Orders_Deconstruct __instance)
            {
                if (active?.Panel != __instance) return;
                active.Mode = Mode.Native;
                active.DragStart = null;
                active.Pending = null;
                active = null;
            }
        }

        private static void UpdateSelection(Controls controls)
        {
            if (controls.Pending != null || Simulation.Instance == null || ViewState.Instance == null ||
                MousePickerManager.Instance?.IsTopOfHandlerStack(controls.Panel) != true) return;
            if (!Application.isFocused || Plugin.BlockRulerButton(0) || Input.GetMouseButtonDown(1))
            {
                controls.DragStart = null;
                return;
            }
            var filter = ViewState.Instance.SimUISettings.DeconstructionFilter;
            Vector2 mouse = Input.mousePosition;
            bool overUi = Plugin.BlockGameMouse || UIManager.Instance == null || UIManager.Instance.IsPointerOverUI();
            if (controls.DragStart.HasValue)
            {
                if (Input.GetMouseButton(0)) return;
                Vector2 start = controls.DragStart.Value;
                controls.DragStart = null;
                if (overUi || !Input.GetMouseButtonUp(0) || filter != controls.DragFilter) return;
                var camera = GameCamera();
                if (camera == null || (mouse - start).sqrMagnitude < 16f) return;
                Confirm(controls, InBox(camera, Between(start, mouse), filter));
                return;
            }

            var targetCamera = GameCamera();
            if (overUi || targetCamera == null || !targetCamera.pixelRect.Contains(mouse) ||
                Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift)) return;
            if (controls.Mode == Mode.Box)
            {
                if (!Input.GetMouseButtonDown(0)) return;
                controls.NoTargets = false;
                controls.DragStart = mouse;
                controls.DragFilter = filter;
                return;
            }

            if (GameMouseManager.Instance?.GetMouseClick(0) != true || VoxelGrid.Instance == null) return;
            controls.NoTargets = false;
            var entity = controls.Panel.Hovered?.FirstOrDefault()?.Entity;
            var block = GetBlock(entity);
            if (!Matches(block, filter)) return;
            // The native All filter locks to the first construction type in a stroke.
            if (filter == ConstructionBlockType.All) filter = block.Config.ConstructionBlockType;
            Confirm(controls, ConnectedBlocks(block, filter));
        }

        private static Camera GameCamera()
        {
            var controller = CameraController.Instance;
            return controller != null && !controller.IsOverrideCameraActive() ? controller.Camera : null;
        }

        private static ConstructionBlockComponent GetBlock(Entity entity)
        {
            if (entity == null || entity.IsDestroyed) return null;
            if (entity.TryGetComponent<ConstructionBlockComponent>(out var block)) return block;
            return entity.TryGetComponent<ParentBlockComponent>(out var child) ? child.ParentBlock : null;
        }

        private static bool Matches(ConstructionBlockComponent block, ConstructionBlockType filter) =>
            block != null && !block.IsDestroyed && block.IsPlaced() && block.CanBeDeconstructed() &&
            !block.Entity.HasComponent<InRoomBattleComponent>() && (block.Config.ConstructionBlockType & filter) != 0;

        private static IEnumerable<Entity> ConnectedBlocks(ConstructionBlockComponent start, ConstructionBlockType filter)
        {
            var visited = new HashSet<ConstructionBlockComponent> { start };
            var pending = new Queue<ConstructionBlockComponent>();
            pending.Enqueue(start);
            while (pending.Count > 0)
            {
                var block = pending.Dequeue();
                yield return block.Entity;
                if (!block.Entity.TryGetComponent<TransformComponent>(out var transform)) continue;
                ConstructionBlockUtils.CalculateConstructionBlockCellBounds(block.Config.PlacementConfig.Size,
                    transform.Position, out var min, out _, out _, out _);
                foreach (var offset in block.Config.AllCellOffsets)
                {
                    foreach (var direction in Neighbors)
                    {
                        var cell = VoxelGrid.Instance.GetCell(min.X + offset.X + direction.X,
                            min.Y + offset.Y + direction.Y, min.Z + offset.Z + direction.Z);
                        if (cell?.Entities == null) continue;
                        foreach (var entity in cell.Entities)
                            Enqueue(GetBlock(entity));
                    }
                }
                // Some native supports connect across a visible gap, such as arches.
                foreach (var other in block.SupportData.PossibleSupport) Enqueue(other);
                foreach (var other in block.SupportData.PossibleSupportedBy.Keys) Enqueue(other);
            }

            void Enqueue(ConstructionBlockComponent block)
            {
                if (Matches(block, filter) && visited.Add(block)) pending.Enqueue(block);
            }
        }

        private static IEnumerable<Entity> InBox(Camera camera, Rect box, ConstructionBlockType filter)
        {
            foreach (var block in ComponentManager.Instance.InSchoolEnumerator<ConstructionBlockComponent>())
            {
                if (!Matches(block, filter) || !block.Entity.TryGetComponent<TransformComponent>(out var transform)) continue;
                ConstructionBlockUtils.CalculateConstructionBlockCellBounds(block.Config.PlacementConfig.Size,
                    transform.Position, out var min, out var max, out _, out _);
                if (OverlapsBox(camera, box, new Vector3(min.X, min.Y, min.Z),
                    new Vector3(max.X + 1, max.Y + 1, max.Z + 1))) yield return block.Entity;
            }

            if (filter != ConstructionBlockType.All) yield break;
            foreach (var marker in ComponentManager.Instance.InSchoolNotStoredEnumerator<PlacemarkerComponent>())
                if (GetBlock(marker.Entity) == null && CenterInBox(camera, box, marker.Entity)) yield return marker.Entity;
            foreach (var errand in ComponentManager.Instance.InSchoolNotStoredEnumerator<DisintegrateCraftedErrand>())
                if (errand.PlayerDisabled && GetBlock(errand.Entity) == null && CenterInBox(camera, box, errand.Entity)) yield return errand.Entity;
        }

        private static bool OverlapsBox(Camera camera, Rect box, Vector3 min, Vector3 max)
        {
            Vector2 low = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 high = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < 8; i++)
            {
                var point = camera.WorldToScreenPoint(new Vector3((i & 1) == 0 ? min.x : max.x,
                    (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z));
                if (point.z <= 0f) continue;
                low = Vector2.Min(low, point);
                high = Vector2.Max(high, point);
            }
            return low.x <= high.x && Rect.MinMaxRect(low.x, low.y, high.x, high.y).Overlaps(box);
        }

        private static bool ProjectCenter(Camera camera, Entity entity, out Vector3 point)
        {
            point = default;
            if (entity == null || entity.IsDestroyed || !entity.TryGetComponent<TransformComponent>(out var transform)) return false;
            var position = transform.Position;
            point = camera.WorldToScreenPoint(new Vector3(position.X, position.Y, position.Z));
            return point.z > 0f;
        }

        private static bool CenterInBox(Camera camera, Rect box, Entity entity) =>
            ProjectCenter(camera, entity, out var point) && box.Contains(point);

        private static Rect Between(Vector2 a, Vector2 b) =>
            Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));

        private static bool CanQueue(Entity entity)
        {
            if (entity == null || entity.IsDestroyed || entity.HasComponent<InRoomBattleComponent>()) return false;
            if (entity.TryGetComponent<ConstructionBlockComponent>(out var block))
                return Matches(block, ConstructionBlockType.All) && !entity.HasComponent<DeconstructErrand>() &&
                    (block.IsConstructed() || (entity.TryGetComponent<ConstructErrand>(out var build) && !build.PlayerDisabled));
            return entity.HasComponent<PlacemarkerComponent>() ||
                (entity.TryGetComponent<DisintegrateCraftedErrand>(out var errand) && errand.PlayerDisabled);
        }

        private static void Confirm(Controls controls, IEnumerable<Entity> candidates)
        {
            var targets = ResolveTargets(candidates);
            if (targets.Count == 0)
            {
                controls.NoTargets = true;
                return;
            }
            var simulation = Simulation.Instance;
            controls.Pending = targets;
            PopupScreen.Show(UiText.ConfirmDemolition, string.Format(UiText.DemolitionCount, targets.Count),
                () =>
                {
                    if (controls.Pending != targets) return;
                    controls.Pending = null;
                    if (Simulation.Instance == simulation) QueueDemolition(simulation, targets);
                },
                () => controls.Pending = null);
        }

        private static void QueueDemolition(Simulation simulation, List<Entity> targets)
        {
            var handler = simulation.ViewToSimEventHandler;
            foreach (var entity in ResolveTargets(targets))
            {
                if (entity.TryGetComponent<ConstructionBlockComponent>(out var block))
                    handler.OnToggleDeconstructRequested(block, null);
                else if (entity.TryGetComponent<PlacemarkerComponent>(out var marker))
                    handler.OnPlacemarkerCanceled(marker);
                else if (entity.TryGetComponent<DisintegrateCraftedErrand>(out var errand))
                    handler.OnSetPlayerDisabled(errand, playerDisabled: false, null);
            }
        }

        private static List<Entity> ResolveTargets(IEnumerable<Entity> candidates)
        {
            // The native construction command resolves by position, so skip ambiguous overlaps.
            var blocksAtPosition = new Dictionary<System.Numerics.Vector3, int>();
            foreach (var block in ComponentManager.Instance.AllEnumerator<ConstructionBlockComponent>())
            {
                if (!block.CanBeDeconstructed() || !block.Entity.TryGetComponent<TransformComponent>(out var transform)) continue;
                blocksAtPosition.TryGetValue(transform.Position, out int count);
                blocksAtPosition[transform.Position] = count + 1;
            }
            return candidates.Distinct().Where(entity => CanQueue(entity) &&
                (!entity.HasComponent<ConstructionBlockComponent>() ||
                 (entity.TryGetComponent<TransformComponent>(out var transform) &&
                  blocksAtPosition.TryGetValue(transform.Position, out int count) && count == 1))).ToList();
        }

        internal static void DrawOverlay(float scale, GUIStyle label, Texture2D background)
        {
            if (!HasOverlay || Simulation.Instance == null) return;
            var oldColor = GUI.color;
            if (active.DragStart.HasValue)
            {
                var rect = Between(active.DragStart.Value, Input.mousePosition);
                var area = new Rect(rect.xMin / scale, (Screen.height - rect.yMax) / scale, rect.width / scale, rect.height / scale);
                GUI.color = new Color(0.85f, 0.27f, 0.15f, 0.18f);
                GUI.DrawTexture(area, Texture2D.whiteTexture);
                GUI.color = new Color(1f, 0.54f, 0.31f);
                GUI.DrawTexture(new Rect(area.x, area.y, area.width, 2f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(area.x, area.yMax - 2f, area.width, 2f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(area.x, area.y, 2f, area.height), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(area.xMax - 2f, area.y, 2f, area.height), Texture2D.whiteTexture);
            }
            var camera = GameCamera();
            if (camera != null && active.Pending != null)
            {
                GUI.color = new Color(1f, 0.54f, 0.31f);
                foreach (var entity in active.Pending)
                    if (ProjectCenter(camera, entity, out var point))
                        GUI.DrawTexture(new Rect(point.x / scale - 3f, (Screen.height - point.y) / scale - 3f,
                            6f, 6f), Texture2D.whiteTexture);
            }
            GUI.color = oldColor;
            if (active.Pending != null) return;
            string hint = active.NoTargets ? UiText.NoDemolitionTargets :
                active.Mode == Mode.Connected ? UiText.ConnectedOverlay : UiText.BoxOverlay;
            Plugin.DrawOverlayHint(scale, hint, label, background, 330f);
        }
    }
}
