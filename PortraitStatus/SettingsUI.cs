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
    public partial class Plugin
    {
        private enum SettingsTab { Status, Todos, Features, Rulers }
        private SettingsTab settingsTab;
        private GUIStyle selectedTabStyle, featureTitleStyle, featureDescriptionStyle;
        private Vector2 featureScroll;

        private static readonly (GUIContent Title, GUIContent Description)[] Features =
        {
            (new GUIContent("角色状态"), new GUIContent("查看头像、等级、生命、法力、当前和目标信念及正在做的事。可切换排序，点击头像可选中角色。")),
            (new GUIContent("共同活动"), new GUIContent("从角色状态面板切换到「共同活动」，查看谁想共用卧室、一起用餐或一起娱乐，以及偏好是否相互。")),
            (new GUIContent("待办清单"), new GUIContent("在设置中添加、编辑、删除和勾选待办。拖动 ≡ 调整顺序，每所学校分别保存。")),
            (new GUIContent("日程"), new GUIContent("用「<」和「>」将整行提前或推迟一小时，点「复制」生成自定义日程。右键移除自定义日程中的角色，群组会展开为其余成员的个人名单。可将角色拖到自定义日程的筛选框。")),
            (new GUIContent("建造标尺"), new GUIContent("在 F9 设置的「建造标尺」中设定长度、起点间距和数量。可批量放置，再单独拖动标尺。")),
            (new GUIContent("批量拆除"), new GUIContent("在拆除工具选择筛选后，可级联选中相连建筑，或拖出矩形框选。确认后提交拆除任务。")),
            (new GUIContent("角色详情"), new GUIContent("在日程、群组或禁用餐食列表左键点击角色名，打开该角色的详情。")),
            (new GUIContent("库存布局"), new GUIContent("用库存搜索栏旁的「列表 / 紧凑」切换布局。紧凑模式将分类排成四列，按住 Shift 可同时展开多个分类。搜索时使用列表。")),
            (new GUIContent("制作库存"), new GUIContent("制作队列和配方列表会在名称旁显示成品的当前库存。"))
        };

        private bool PointerInsidePanel()
        {
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.75f, 2f);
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
            float scale = Mathf.Clamp(Screen.height / 1080f, 0.75f, 2f);
            if (!centered) { window.x = (Screen.width / scale - window.width) / 2f; window.y = (Screen.height / scale - window.height) / 2f; centered = true; }
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
            if (Event.current.type == EventType.Repaint)
            {
                DrawWorldRulers(scale);
                DemolitionTools.DrawOverlay(scale, labelStyle, panelTexture);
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
            titleStyle = new GUIStyle(labelStyle) { fontSize = 27, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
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
            featureTitleStyle = new GUIStyle(headingStyle) { fontSize = 19, alignment = TextAnchor.UpperLeft, clipping = TextClipping.Overflow };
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

        private void DrawSettings(int id)
        {
            GUI.DrawTexture(new Rect(0, 0, window.width, 2), borderTexture);
            GUI.DrawTexture(new Rect(0, window.height - 2, window.width, 2), borderTexture);
            GUI.DrawTexture(new Rect(0, 0, 2, window.height), borderTexture);
            GUI.DrawTexture(new Rect(window.width - 2, 0, 2, window.height), borderTexture);
            GUI.DrawTexture(new Rect(3, 3, window.width - 6, 55), headerTexture);
            GUI.Label(new Rect(16, 4, window.width - 32, 50), "模组设置", titleStyle);
            DrawSettingsTab(SettingsTab.Status, "角色状态", 30);
            DrawSettingsTab(SettingsTab.Todos, "待办清单", 172);
            DrawSettingsTab(SettingsTab.Features, "功能一览", 314);
            DrawSettingsTab(SettingsTab.Rulers, "建造标尺", 456);
            switch (settingsTab)
            {
                case SettingsTab.Todos: DrawTodos(); break;
                case SettingsTab.Features: DrawFeatures(); break;
                case SettingsTab.Rulers: DrawRulerSettings(); break;
                default: DrawStatusSettings(); break;
            }
            GUI.DragWindow(new Rect(0, 0, window.width, 58));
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
            var area = new Rect(35, 119, 550, 197);
            const float titleWidth = 110f;
            const float descriptionX = 117f;
            const float descriptionWidth = 401f;
            const float topPadding = 8f;
            const float bottomPadding = 12f;
            float RowHeight(GUIContent title, GUIContent description) => Mathf.Ceil(Mathf.Max(
                featureTitleStyle.CalcHeight(title, titleWidth),
                featureDescriptionStyle.CalcHeight(description, descriptionWidth))) + topPadding + bottomPadding;

            float contentHeight = 0f;
            foreach (var feature in Features)
                contentHeight += RowHeight(feature.Title, feature.Description);

            featureScroll = GUI.BeginScrollView(area, featureScroll, new Rect(0, 0, 525, contentHeight));
            float y = 0f;
            foreach (var feature in Features)
            {
                float height = RowHeight(feature.Title, feature.Description);
                GUI.Label(new Rect(3, y + topPadding, titleWidth, height - topPadding), feature.Title, featureTitleStyle);
                GUI.Label(new Rect(descriptionX, y + topPadding, descriptionWidth, height - topPadding), feature.Description, featureDescriptionStyle);
                y += height;
                if (y < contentHeight) GUI.DrawTexture(new Rect(3, y - 1, 517, 1), borderTexture);
            }
            GUI.EndScrollView();

            GUI.Label(new Rect(38, 329, 355, 42), "角色状态快捷键 " + ToggleKey.Value, mutedStyle);
            if (GUI.Button(new Rect(405, 325, 170, 42), "关闭", buttonStyle)) panelOpen = false;
        }

        private void DrawStatusSettings()
        {
            GUI.DrawTexture(new Rect(30, 111, 560, 1), borderTexture);
            GUI.Label(new Rect(38, 129, 300, 40), "显示 / 隐藏快捷键", labelStyle);
            if (GUI.Button(new Rect(375, 129, 200, 42), capturingKey ? "请按下新按键" : ToggleKey.Value + "   更改", buttonStyle)) capturingKey = true;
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
            GUI.Label(new Rect(38, 190, 300, 35), "状态数字大小", labelStyle);
            GUI.Label(new Rect(528, 190, 50, 35), FontSize.Value.ToString("0"), headingStyle);
            GUI.DrawTexture(new Rect(40, 254, 535, 2), trackTexture);
            float size = Mathf.Round(GUI.HorizontalSlider(new Rect(40, 243, 535, 24), FontSize.Value, 10f, 28f, trackStyle, thumbStyle));
            if (size != FontSize.Value) FontSize.Value = size;
            GUI.Label(new Rect(38, 281, 530, 28), "F9 打开设置 · Esc 取消按键选择", mutedStyle);
            if (GUI.Button(new Rect(405, 325, 170, 42), "关闭", buttonStyle)) { panelOpen = false; capturingKey = false; }
        }

    }
}
