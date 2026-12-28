using UnityEngine;

namespace PortraitStatus
{
    public partial class Plugin
    {
        private enum SettingsTab { Status, Todos, Features, Rulers }
        private SettingsTab settingsTab;
        private GUIStyle selectedTabStyle, featureTitleStyle, featureDescriptionStyle, statusSortStyle;
        private GUIStyle overlayHintStyle;
        private Vector2 featureScroll;
        private ModLanguage featureLanguage;
        private (GUIContent Title, GUIContent Description, float Height)[] featureRows;
        private float featureHeight;

        private const float FeatureTitleWidth = 113f;
        private const float FeatureDescriptionX = 123f;
        private const float FeatureDescriptionWidth = 395f;
        private const float FeatureTopPadding = 8f;
        private static float PanelScale => Mathf.Clamp(Screen.height / 1080f, 0.75f, 2f);

        private bool PointerInsidePanel()
        {
            float scale = PanelScale;
            Vector3 mouse = Input.mousePosition;
            Vector2 position = new Vector2(mouse.x / scale, (Screen.height - mouse.y) / scale);
            return (panelOpen && centered && window.Contains(position)) || (Visible && statusCentered && statusWindow.Contains(position));
        }

        private void UpdateMouseCapture()
        {
            bool down = Input.GetMouseButtonDown(0) || Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2);
            if (PointerInsidePanel() && down) { mouseCaptured = true; releaseFrame = -1; }
            if (mouseCaptured && !Input.GetMouseButton(0) && !Input.GetMouseButton(1) && !Input.GetMouseButton(2))
            {
                if (releaseFrame < 0) releaseFrame = Time.frameCount;
                else if (Time.frameCount > releaseFrame) { mouseCaptured = false; releaseFrame = -1; }
            }
        }
        internal static bool BlockGameMouse
        {
            get
            {
                if (instance == null) return false;
                instance.UpdateMouseCapture();
                return instance.PointerInsidePanel() || instance.mouseCaptured;
            }
        }

        private void OnGUI()
        {
            if (!panelOpen && !Visible && rulers.Count == 0 && rulerMode == RulerMode.None && !DemolitionTools.HasOverlay) return;
            EnsureStyles();
            float scale = PanelScale;
            if (!centered) { window.x = (Screen.width / scale - window.width) / 2f; window.y = (Screen.height / scale - window.height) / 2f; centered = true; }
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            if (Event.current.type == EventType.Repaint)
            {
                DrawWorldRulers(scale);
                DemolitionTools.DrawOverlay(scale, overlayHintStyle, panelTexture);
            }
            if (panelOpen) window = GUI.Window(1847291, window, DrawSettings, GUIContent.none, panelStyle);
            if (Visible)
            {
                statusWindow.width = Screen.width / scale * 0.48f;
                statusWindow.height = Screen.height / scale * 0.9f;
                if (!statusCentered) { statusWindow.x = Screen.width / scale - statusWindow.width - 10f; statusWindow.y = (Screen.height / scale - statusWindow.height) / 2; statusCentered = true; }
                statusWindow = GUI.Window(1847292, statusWindow, DrawStatus, GUIContent.none, panelStyle);
            }
            GUI.matrix = previous;
        }

        private static Texture2D Solid(Color color)
        {
            var texture = new Texture2D(1, 1);
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
        private void EnsureStyles()
        {
            if (panelStyle != null) return;
            panelFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 24);
            panelTexture = Solid(new Color32(37, 38, 34, 250));
            borderTexture = Solid(new Color32(109, 113, 70, 255));
            headerTexture = Solid(new Color32(75, 35, 40, 255));
            buttonTexture = Solid(new Color32(83, 38, 44, 255));
            buttonHoverTexture = Solid(new Color32(119, 62, 63, 255));
            trackTexture = Solid(new Color32(100, 103, 64, 255));
            thumbTexture = Solid(new Color32(203, 197, 130, 255));
            panelStyle = new GUIStyle(GUI.skin.window); panelStyle.normal.background = panelTexture; panelStyle.onNormal.background = panelTexture;
            panelStyle.active.background = panelTexture; panelStyle.onActive.background = panelTexture; panelStyle.focused.background = panelTexture; panelStyle.onFocused.background = panelTexture;
            panelStyle.hover.background = panelTexture; panelStyle.onHover.background = panelTexture; panelStyle.padding = new RectOffset(0, 0, 0, 0);
            labelStyle = new GUIStyle(GUI.skin.label) { font = panelFont, fontSize = 20, alignment = TextAnchor.MiddleLeft };
            labelStyle.normal.textColor = new Color32(223, 218, 183, 255);
            overlayHintStyle = new GUIStyle(labelStyle) { fontSize = 17, wordWrap = true };
            titleStyle = new GUIStyle(labelStyle) { fontSize = 27, fontStyle = FontStyle.Bold };
            titleStyle.normal.textColor = new Color32(229, 222, 154, 255);
            headingStyle = new GUIStyle(labelStyle) { fontSize = 21, fontStyle = FontStyle.Bold };
            headingStyle.normal.textColor = new Color32(199, 194, 128, 255);
            mutedStyle = new GUIStyle(labelStyle) { fontSize = 16 };
            mutedStyle.normal.textColor = new Color32(165, 165, 132, 255);
            buttonStyle = new GUIStyle(GUI.skin.button) { font = panelFont, fontSize = 19, alignment = TextAnchor.MiddleCenter };
            buttonStyle.normal.background = buttonTexture; buttonStyle.hover.background = buttonHoverTexture; buttonStyle.active.background = buttonHoverTexture;
            buttonStyle.normal.textColor = buttonStyle.hover.textColor = buttonStyle.active.textColor = new Color32(235, 227, 170, 255);
            selectedTabStyle = new GUIStyle(buttonStyle) { fontStyle = FontStyle.Bold };
            selectedTabStyle.normal.background = buttonHoverTexture;
            statusSortStyle = new GUIStyle(buttonStyle) { fontSize = 16, padding = new RectOffset(2, 2, 0, 0) };
            featureTitleStyle = new GUIStyle(headingStyle)
            {
                fontSize = 19, alignment = TextAnchor.UpperLeft, wordWrap = true, clipping = TextClipping.Overflow
            };
            featureDescriptionStyle = new GUIStyle(labelStyle)
            {
                fontSize = 17,
                wordWrap = true,
                alignment = TextAnchor.UpperLeft,
                clipping = TextClipping.Overflow
            };
            trackStyle = new GUIStyle(GUI.skin.horizontalSlider); trackStyle.normal.background = null; trackStyle.fixedHeight = 24;
            thumbStyle = new GUIStyle(GUI.skin.horizontalSliderThumb);
            thumbStyle.normal.background = thumbTexture; thumbStyle.hover.background = thumbTexture; thumbStyle.active.background = thumbTexture; thumbStyle.focused.background = thumbTexture;
            thumbStyle.onNormal.background = thumbTexture; thumbStyle.onHover.background = thumbTexture; thumbStyle.onActive.background = thumbTexture; thumbStyle.onFocused.background = thumbTexture;
            thumbStyle.fixedWidth = 16; thumbStyle.fixedHeight = 24;
            textStyle = new GUIStyle(GUI.skin.textField) { font = panelFont, fontSize = 19, padding = new RectOffset(8, 8, 7, 7) };
            textStyle.normal.textColor = textStyle.focused.textColor = new Color32(235, 227, 190, 255);
            textStyle.normal.background = textStyle.focused.background = panelTexture;
            itemStyle = new GUIStyle(labelStyle) { clipping = TextClipping.Clip };
            checkStyle = new GUIStyle(labelStyle) { fontSize = 23, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            checkStyle.normal.textColor = new Color32(232, 224, 157, 255);
        }

        internal static void DrawOverlayHint(float scale, string text, GUIStyle style, Texture2D background, float minWidth)
        {
            var content = new GUIContent(text);
            float screenWidth = Screen.width / scale;
            float width = Mathf.Max(32f, Mathf.Min(screenWidth - 24f, Mathf.Max(minWidth, style.CalcSize(content).x + 24f)));
            float height = Mathf.Max(32f, style.CalcHeight(content, width - 24f) + 8f);
            var hint = new Rect((screenWidth - width) * 0.5f, 72f, width, height);
            GUI.DrawTexture(hint, background);
            GUI.Label(new Rect(hint.x + 12f, hint.y, width - 24f, height), content, style);
        }

        private void DrawSettings(int id)
        {
            GUI.DrawTexture(new Rect(0, 0, window.width, 2), borderTexture);
            GUI.DrawTexture(new Rect(0, window.height - 2, window.width, 2), borderTexture);
            GUI.DrawTexture(new Rect(0, 0, 2, window.height), borderTexture);
            GUI.DrawTexture(new Rect(window.width - 2, 0, 2, window.height), borderTexture);
            GUI.DrawTexture(new Rect(3, 3, window.width - 6, 55), headerTexture);
            GUI.Label(new Rect(24, 4, 360, 50), UiText.SettingsTitle, titleStyle);
            DrawLanguageButton(new Rect(412, 12, 82, 36), "中文", ModLanguage.Chinese);
            DrawLanguageButton(new Rect(503, 12, 92, 36), "English", ModLanguage.English);
            DrawSettingsTab(SettingsTab.Status, UiText.Status, 30);
            DrawSettingsTab(SettingsTab.Todos, UiText.Todos, 172);
            DrawSettingsTab(SettingsTab.Features, UiText.Features, 314);
            DrawSettingsTab(SettingsTab.Rulers, UiText.Rulers, 456);
            switch (settingsTab)
            {
                case SettingsTab.Todos: DrawTodos(); break;
                case SettingsTab.Features: DrawFeatures(); break;
                case SettingsTab.Rulers: DrawRulerSettings(); break;
                default: DrawStatusSettings(); break;
            }
            GUI.DragWindow(new Rect(0, 0, window.width, 58));
        }

        private void DrawLanguageButton(Rect bounds, string name, ModLanguage language)
        {
            bool selected = UiText.Language == language;
            if (GUI.Button(bounds, name, selected ? selectedTabStyle : buttonStyle) && !selected)
            {
                UiText.Language = language;
                BatchErrands.ClosePicker();
            }
        }

        private void DrawSettingsTab(SettingsTab tab, string title, float x)
        {
            if (!GUI.Button(new Rect(x, 65, 134, 37), title, settingsTab == tab ? selectedTabStyle : buttonStyle) ||
                settingsTab == tab) return;

            settingsTab = tab;
            editing = false;
            capturingKey = false;
            rulerInputFocused = false;
            GUI.FocusControl(null);
        }

        private void DrawFeatures()
        {
            GUI.DrawTexture(new Rect(30, 111, 560, 1), borderTexture);
            UpdateFeatureRows();
            var area = new Rect(35, 119, 550, 197);
            featureScroll = GUI.BeginScrollView(area, featureScroll, new Rect(0, 0, 525, featureHeight));
            float y = 0f;
            foreach (var feature in featureRows)
            {
                GUI.Label(new Rect(3, y + FeatureTopPadding, FeatureTitleWidth, feature.Height - FeatureTopPadding), feature.Title, featureTitleStyle);
                GUI.Label(new Rect(FeatureDescriptionX, y + FeatureTopPadding, FeatureDescriptionWidth, feature.Height - FeatureTopPadding),
                    feature.Description, featureDescriptionStyle);
                y += feature.Height;
                if (y < featureHeight) GUI.DrawTexture(new Rect(3, y - 1, 517, 1), borderTexture);
            }
            GUI.EndScrollView();

            GUI.Label(new Rect(38, 329, 355, 42), string.Format(UiText.StatusShortcut, ToggleKey.Value), mutedStyle);
            if (GUI.Button(new Rect(405, 325, 170, 42), UiText.Close, buttonStyle)) panelOpen = false;
        }

        private void UpdateFeatureRows()
        {
            if (featureRows != null && featureLanguage == UiText.Language) return;
            featureLanguage = UiText.Language;
            featureScroll = Vector2.zero;
            featureHeight = 0f;
            var features = new[]
            {
                (UiText.Status, UiText.FeatureStatus), (UiText.Social, UiText.FeatureSocial),
                (UiText.Todos, UiText.FeatureTodos), (UiText.BatchAssign, UiText.FeatureBatch),
                (UiText.Schedules, UiText.FeatureSchedules), (UiText.Rulers, UiText.FeatureRulers),
                (UiText.BatchDemolition, UiText.FeatureDemolition), (UiText.CharacterDetails, UiText.FeatureDetails),
                (UiText.InventoryLayout, UiText.FeatureInventory), (UiText.CraftStock, UiText.FeatureCrafting)
            };
            featureRows = new (GUIContent, GUIContent, float)[features.Length];
            for (int index = 0; index < features.Length; index++)
            {
                var title = new GUIContent(features[index].Item1);
                var description = new GUIContent(features[index].Item2);
                float height = Mathf.Ceil(Mathf.Max(featureTitleStyle.CalcHeight(title, FeatureTitleWidth),
                    featureDescriptionStyle.CalcHeight(description, FeatureDescriptionWidth))) + FeatureTopPadding + 12f;
                featureRows[index] = (title, description, height);
                featureHeight += height;
            }
        }

        private void DrawStatusSettings()
        {
            GUI.DrawTexture(new Rect(30, 111, 560, 1), borderTexture);
            GUI.Label(new Rect(38, 129, 300, 40), UiText.ToggleShortcut, labelStyle);
            string keyLabel = capturingKey ? UiText.PressNewKey : string.Format(UiText.ChangeKey, ToggleKey.Value);
            if (GUI.Button(new Rect(375, 129, 200, 42), keyLabel, buttonStyle)) capturingKey = true;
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
            GUI.Label(new Rect(38, 190, 300, 35), UiText.FontSize, labelStyle);
            GUI.Label(new Rect(528, 190, 50, 35), FontSize.Value.ToString("0"), headingStyle);
            GUI.DrawTexture(new Rect(40, 254, 535, 2), trackTexture);
            float size = Mathf.Round(GUI.HorizontalSlider(new Rect(40, 243, 535, 24), FontSize.Value, 10f, 28f, trackStyle, thumbStyle));
            if (size != FontSize.Value) FontSize.Value = size;
            GUI.Label(new Rect(38, 281, 530, 28), UiText.SettingsHint, mutedStyle);
            if (GUI.Button(new Rect(405, 325, 170, 42), UiText.Close, buttonStyle)) { panelOpen = false; capturingKey = false; }
        }

    }
}
