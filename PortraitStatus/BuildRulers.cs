using System.Collections.Generic;
using BepInEx.Configuration;
using KleiWidgets;
using Model;
using UnityEngine;
using View;

namespace PortraitStatus
{
    public partial class Plugin
    {
        private enum RulerMode { None, Place, Edit }
        private enum RulerError { None, InvalidDimensions, LimitReached }

        private struct BuildRuler
        {
            internal Vector2Int Start;
            internal readonly int Length;

            internal BuildRuler(Vector2Int start, int length)
            {
                Start = start;
                Length = length;
            }
        }

        private const int MaxRulers = 128;
        private const int MaxBatch = 32;
        private const int MaxSpan = 128;
        // The native floor placement tool projects onto z = 0.
        private static readonly Plane RulerPlane = new Plane(Vector3.back, 0f);
        private readonly List<BuildRuler> rulers = new List<BuildRuler>();
        private Simulation rulerSimulation;
        private RulerMode rulerMode;
        private ConfigEntry<int> rulerLength, rulerSpacing, rulerCount;
        private string rulerLengthText, rulerSpacingText, rulerCountText;
        private RulerError rulerError;
        private bool rulerInputFocused;
        private int rulerModeEndFrame = -1;
        private int draggedRuler = -1;
        private Vector2Int rulerDragOffset;

        private void BindRulerSettings()
        {
            rulerLength = BindRulerNumber("Length", 7, MaxSpan, "Length of each ruler in grid cells.");
            rulerSpacing = BindRulerNumber("Spacing", 7, MaxSpan, "Distance between ruler starting points in grid cells.");
            rulerCount = BindRulerNumber("Count", 3, MaxBatch, "Number of rulers placed in a batch.");
            rulerLengthText = rulerLength.Value.ToString();
            rulerSpacingText = rulerSpacing.Value.ToString();
            rulerCountText = rulerCount.Value.ToString();
        }

        private ConfigEntry<int> BindRulerNumber(string key, int value, int maximum, string description)
        {
            return Config.Bind("Build rulers", key, value,
                new ConfigDescription(description, new AcceptableValueRange<int>(1, maximum)));
        }

        internal static bool BlockRulerButton(int button)
        {
            return (button == 0 || button == 1) && instance != null &&
                (instance.rulerMode != RulerMode.None || instance.rulerModeEndFrame == Time.frameCount);
        }

        internal static bool BlockRulerEscape(KeyCode key)
        {
            return key == KeyCode.Escape && instance != null &&
                (instance.rulerMode != RulerMode.None || instance.rulerModeEndFrame == Time.frameCount);
        }

        private void DrawRulerSettings()
        {
            GUI.DrawTexture(new Rect(30, 111, 560, 1), borderTexture);
            rulerLengthText = DrawRulerNumber(38, UiText.RulerLength, "RulerLength", rulerLengthText);
            rulerSpacingText = DrawRulerNumber(222, UiText.RulerSpacing, "RulerSpacing", rulerSpacingText);
            rulerCountText = DrawRulerNumber(406, UiText.RulerCount, "RulerCount", rulerCountText);
            rulerInputFocused = GUI.GetNameOfFocusedControl()?.StartsWith("Ruler", System.StringComparison.Ordinal) == true;

            GUI.Label(new Rect(38, 189, 550, 29), UiText.RulerSpacingHint, mutedStyle);
            GUI.Label(new Rect(38, 215, 550, 29), UiText.RulerEditHint, mutedStyle);
            string status = rulerError switch
            {
                RulerError.InvalidDimensions => string.Format(UiText.RulerInvalidInput, MaxSpan, MaxBatch),
                RulerError.LimitReached => string.Format(UiText.RulerLimit, MaxRulers),
                _ => Simulation.Instance == null ? UiText.RulerLoadSchool : string.Format(UiText.RulerCountStatus, rulers.Count)
            };
            GUI.Label(new Rect(38, 241, 550, 27), status, mutedStyle);

            bool enabled = GUI.enabled;
            GUI.enabled = enabled && Simulation.Instance != null;
            if (GUI.Button(new Rect(38, 277, 166, 37), UiText.PlaceRulers, buttonStyle)) BeginRulerPlacement();
            GUI.enabled = enabled && Simulation.Instance != null && rulers.Count > 0;
            if (GUI.Button(new Rect(222, 277, 166, 37), UiText.EditRulers, buttonStyle)) BeginRulerMode(RulerMode.Edit);
            if (GUI.Button(new Rect(406, 277, 169, 37), UiText.ClearRulers, buttonStyle))
            {
                rulers.Clear();
                rulerError = RulerError.None;
            }
            GUI.enabled = enabled;

            if (GUI.Button(new Rect(405, 325, 170, 42), UiText.Close, buttonStyle))
            {
                panelOpen = false;
                rulerInputFocused = false;
                GUI.FocusControl(null);
            }
        }

        private string DrawRulerNumber(float x, string label, string control, string value)
        {
            GUI.Label(new Rect(x, 119, 166, 28), label, labelStyle);
            GUI.DrawTexture(new Rect(x, 149, 166, 39), borderTexture);
            GUI.SetNextControlName(control);
            return GUI.TextField(new Rect(x + 1, 150, 164, 37), value, 3, textStyle);
        }

        private void BeginRulerPlacement()
        {
            if (!int.TryParse(rulerLengthText, out int length) || length < 1 || length > MaxSpan ||
                !int.TryParse(rulerSpacingText, out int spacing) || spacing < 1 || spacing > MaxSpan ||
                !int.TryParse(rulerCountText, out int count) || count < 1 || count > MaxBatch)
            {
                rulerError = RulerError.InvalidDimensions;
                return;
            }
            if (rulers.Count + count > MaxRulers)
            {
                rulerError = RulerError.LimitReached;
                return;
            }

            rulerLength.Value = length;
            rulerSpacing.Value = spacing;
            rulerCount.Value = count;
            BeginRulerMode(RulerMode.Place);
        }

        private void BeginRulerMode(RulerMode mode)
        {
            rulerError = RulerError.None;
            rulerMode = mode;
            panelOpen = false;
            rulerInputFocused = false;
            GUI.FocusControl(null);
        }

        private void EndRulerMode()
        {
            if (rulerMode == RulerMode.None) return;
            rulerMode = RulerMode.None;
            draggedRuler = -1;
            rulerModeEndFrame = Time.frameCount;
            // Keep the exit click away from the game until it is released.
            if (Input.GetMouseButton(0) || Input.GetMouseButton(1))
            {
                mouseCaptured = true;
                releaseFrame = -1;
            }
        }

        private void UpdateRulers()
        {
            if (rulerSimulation != Simulation.Instance)
            {
                EndRulerMode();
                rulers.Clear();
                rulerError = RulerError.None;
                rulerSimulation = Simulation.Instance;
            }
            if (rulerMode == RulerMode.None) return;
            if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(PanelKey))
            {
                EndRulerMode();
                return;
            }
            if (rulerMode == RulerMode.Place && Input.GetMouseButtonDown(1))
            {
                EndRulerMode();
                return;
            }
            var camera = RulerCamera();
            if (camera == null)
            {
                EndRulerMode();
                return;
            }
            bool canTarget = TryTargetRulerCell(camera, out var cell);

            if (rulerMode == RulerMode.Place)
            {
                if (!canTarget || !Input.GetMouseButtonDown(0)) return;
                for (int i = 0; i < rulerCount.Value; i++) rulers.Add(BatchRuler(cell, i));
                EndRulerMode();
                return;
            }

            if (draggedRuler >= 0)
            {
                if (Input.GetMouseButton(0)) return;
                if (canTarget && Input.GetMouseButtonUp(0))
                    rulers[draggedRuler] = new BuildRuler(cell + rulerDragOffset, rulers[draggedRuler].Length);
                draggedRuler = -1;
                return;
            }
            if (!canTarget || (!Input.GetMouseButtonDown(0) && !Input.GetMouseButtonDown(1))) return;
            int index = RulerUnderMouse(camera);
            if (index < 0) return;
            if (Input.GetMouseButtonDown(1))
            {
                rulers.RemoveAt(index);
                return;
            }
            draggedRuler = index;
            rulerDragOffset = rulers[index].Start - cell;
        }

        private BuildRuler BatchRuler(Vector2Int origin, int index)
        {
            return new BuildRuler(new Vector2Int(origin.x + index * rulerSpacing.Value, origin.y), rulerLength.Value);
        }

        private static Camera RulerCamera()
        {
            var controller = CameraController.Instance;
            return Simulation.Instance != null && controller != null && !controller.IsOverrideCameraActive()
                ? controller.Camera : null;
        }

        private bool TryTargetRulerCell(Camera camera, out Vector2Int cell)
        {
            cell = default;
            var pointer = Input.mousePosition;
            if (!Application.isFocused || PointerInsidePanel() || !camera.pixelRect.Contains(pointer) ||
                UIManager.Instance == null || UIManager.Instance.IsPointerOverUI()) return false;
            var ray = camera.ScreenPointToRay(pointer);
            if (!RulerPlane.Raycast(ray, out var distance)) return false;
            var point = ray.GetPoint(distance);
            cell = new Vector2Int(Mathf.FloorToInt(point.x), Mathf.RoundToInt(point.y));
            return true;
        }

        private static Vector3 ProjectRulerPoint(Camera camera, BuildRuler ruler, int offset)
        {
            // Integer X coordinates mark the left edges of the floor cells.
            return camera.WorldToScreenPoint(new Vector3(ruler.Start.x + offset, ruler.Start.y, 0f));
        }

        private int RulerUnderMouse(Camera camera)
        {
            Vector2 pointer = Input.mousePosition;
            int closest = -1;
            float bestDistance = 12f * 12f;
            for (int i = rulers.Count - 1; i >= 0; i--)
            {
                var first = ProjectRulerPoint(camera, rulers[i], 0);
                var last = ProjectRulerPoint(camera, rulers[i], rulers[i].Length);
                if (first.z <= 0f || last.z <= 0f) continue;
                Vector2 segment = last - first;
                if (segment.sqrMagnitude < 0.01f) continue;
                Vector2 delta = pointer - (Vector2)first;
                float fraction = Mathf.Clamp01(Vector2.Dot(delta, segment) / segment.sqrMagnitude);
                float distance = (delta - segment * fraction).sqrMagnitude;
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                closest = i;
            }
            return closest;
        }

        private void DrawWorldRulers(float scale)
        {
            if (rulers.Count == 0 && rulerMode == RulerMode.None) return;
            var camera = RulerCamera();
            if (camera == null || rulerSimulation != Simulation.Instance) return;

            Vector2Int cell = default;
            bool preview = rulerMode != RulerMode.None && TryTargetRulerCell(camera, out cell);
            int hovered = preview && rulerMode == RulerMode.Edit && draggedRuler < 0 ? RulerUnderMouse(camera) : -1;
            for (int i = 0; i < rulers.Count; i++)
            {
                var ruler = rulers[i];
                if (i == draggedRuler && preview) ruler.Start = cell + rulerDragOffset;
                DrawWorldRuler(camera, ruler, scale, i == hovered || i == draggedRuler);
            }
            if (rulerMode == RulerMode.Place && preview)
                for (int i = 0; i < rulerCount.Value; i++) DrawWorldRuler(camera, BatchRuler(cell, i), scale, true);

            if (rulerMode == RulerMode.None) return;
            DrawOverlayHint(scale, rulerMode == RulerMode.Place ? UiText.RulerPlaceOverlay : UiText.RulerEditOverlay,
                overlayHintStyle, panelTexture, 480f);
        }

        private void DrawWorldRuler(Camera camera, BuildRuler ruler, float scale, bool highlighted)
        {
            var first = ProjectRulerPoint(camera, ruler, 0);
            var last = ProjectRulerPoint(camera, ruler, ruler.Length);
            if (first.z <= 0f || last.z <= 0f ||
                Mathf.Max(first.x, last.x) < -30f || Mathf.Min(first.x, last.x) > Screen.width + 30f ||
                Mathf.Max(first.y, last.y) < -30f || Mathf.Min(first.y, last.y) > Screen.height + 30f) return;
            Vector2 start = new Vector2(first.x, Screen.height - first.y) / scale;
            Vector2 finish = new Vector2(last.x, Screen.height - last.y) / scale;
            Vector2 line = finish - start;
            float width = line.magnitude;
            if (width < 1f) return;

            var matrix = GUI.matrix;
            var color = GUI.color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(line.y, line.x) * Mathf.Rad2Deg, start);
            GUI.color = highlighted ? new Color32(141, 239, 232, 255) : new Color32(250, 220, 126, 255);
            GUI.DrawTexture(new Rect(start.x, start.y - 1f, width, 2f), Texture2D.whiteTexture);
            float step = width / ruler.Length;
            int tickStep = Mathf.Max(1, Mathf.CeilToInt(7f / step));
            for (int i = tickStep; i < ruler.Length; i += tickStep)
                GUI.DrawTexture(new Rect(start.x + i * step - 0.5f, start.y - 4f, 1f, 8f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(start.x - 1f, start.y - 9f, 2f, 18f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(start.x + width - 1f, start.y - 9f, 2f, 18f), Texture2D.whiteTexture);
            GUI.matrix = matrix;
            GUI.color = color;

            if (width < 30f) return;
            if (step >= 30f)
            {
                for (int i = 0; i < ruler.Length; i++)
                {
                    var tick = Vector2.Lerp(start, finish, (float)i / ruler.Length);
                    if (tick.x >= 0f && tick.x <= Screen.width / scale)
                        GUI.Label(new Rect(tick.x - 5f, tick.y + 8f, 36f, 20f), i.ToString(), mutedStyle);
                }
            }
            var center = (start + finish) * 0.5f;
            var content = new GUIContent(string.Format(UiText.RulerTileCount, ruler.Length));
            float labelWidth = Mathf.Max(46f, mutedStyle.CalcSize(content).x + 10f);
            var label = new Rect(center.x - labelWidth * 0.5f, center.y - 32f, labelWidth, 22f);
            GUI.DrawTexture(label, panelTexture);
            GUI.Label(new Rect(label.x + 5f, label.y, labelWidth - 10f, label.height), content, mutedStyle);
        }
    }
}
