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
        internal static void CaptureStatus()
        {
            if (instance == null || !Visible || Simulation.Instance == null) return;
            try { instance.RefreshStatus(); }
            catch (Exception e) { instance.Logger.LogError("Status snapshot failed: " + e); }
        }

        private void RefreshStatus()
        {
            var next = new List<StatusRow>();
            foreach (var entry in ViewCharacterUtils.EnumerateInStandardOrder(true))
            {
                CharacterComponent character = entry.Item1;
                if (character == null || character.Entity == null || character.Entity.HasComponent<GhostComponent>()) continue;
                var entity = character.Entity;
                var row = new StatusRow { Character = character, Name = EntityUtils.GetDisplayName(entity), Order = next.Count };
                CharacterLevelComponent level; RoleComponent role; HitPointComponent hp; ManaComponent mana; NeedsComponent mood;
                if (entity.TryGetComponent<CharacterLevelComponent>(out level)) row.Level = level.Level;
                if (entity.TryGetComponent<RoleComponent>(out role) && UIResources.Instance != null) { row.SkillIcon = UIResources.Instance.GetSkillIcons(role.AttackSkill); row.SkillColor = UIGameColors.GetSkillColor(role.AttackSkill); }
                if (entity.TryGetComponent<HitPointComponent>(out hp)) { row.Health = hp.Amount; row.HealthMax = hp.GetMax(); }
                if (entity.TryGetComponent<ManaComponent>(out mana)) { row.Mana = mana.Amount; row.ManaMax = mana.GetMax(); }
                if (entity.TryGetComponent((NeedsComponent n) => n.Config.Category == NeedCategory.Mood, out mood)) { row.Mood = mood.Value; row.MoodMax = mood.MaxValue; row.MoodTarget = SanityBar.ComputeTargetValue(mood); }
                BehaviorStackComponent behavior;
                if (entity.TryGetComponent<BehaviorStackComponent>(out behavior))
                {
                    string description = behavior.BehaviorStack.Count > 0 ? behavior.BehaviorStack[0].Description() : behavior.Config.NoBehaviorsText;
                    row.Activity = System.Text.RegularExpressions.Regex.Replace(description ?? "", "<[^>]*>", "").Replace('\n', ' ').Trim();
                }
                if (!portraits.ContainsKey(character) && !portraitRequests.Contains(character) && CharacterSpriteCacheManager.Instance != null)
                {
                    portraitRequests.Add(character);
                    string requestedSchool = statusSchoolGuid;
                    CharacterSpriteCacheManager.Instance.GetSpriteForCharacter(character, CharacterSpriteCacheManager.RenderType.Selected, (c, s) => { if (requestedSchool == statusSchoolGuid && c != null && s != null) portraits[c] = s; }, false);
                }
                Sprite portrait; if (portraits.TryGetValue(character, out portrait)) row.Portrait = portrait;
                next.Add(row);
            }
            statusRows = next;
        }

        private void DrawStatus(int id)
        {
            GUI.DrawTexture(new Rect(0, 0, statusWindow.width, 2), borderTexture);
            GUI.DrawTexture(new Rect(3, 3, statusWindow.width - 6, 55), headerTexture);
            if (GUI.Button(new Rect(statusWindow.width - 90, 10, 70, 40), "关闭", buttonStyle)) Visible = false;
            if (GUI.Button(new Rect(18, 10, 140, 40), (socialPage ? "" : "◆ ") + "角色状态", buttonStyle)) socialPage = false;
            if (GUI.Button(new Rect(168, 10, 140, 40), (socialPage ? "◆ " : "") + "共同活动", buttonStyle)) socialPage = true;
            if (socialPage) { DrawSocialPreferences(); GUI.DragWindow(new Rect(320, 0, Mathf.Max(0, statusWindow.width - 420), 58)); return; }
            SortField[] fields = { SortField.Conviction, SortField.TargetConviction, SortField.Health, SortField.Mana, SortField.Level, SortField.Original };
            string[] names = { "信念", "目标信念", "生命", "法力", "等级", "原顺序" };
            GUI.Label(new Rect(18, 60, 55, 32), "排序", mutedStyle);
            for (int f = 0; f < fields.Length; f++)
                if (GUI.Button(new Rect(75 + f * 95, 60, 90, 32), (sortField.Value == fields[f] ? "◆ " : "") + names[f], buttonStyle)) sortField.Value = fields[f];
            if (GUI.Button(new Rect(650, 60, 145, 32), sortDescending.Value ? "从高到低" : "从低到高", buttonStyle)) sortDescending.Value = !sortDescending.Value;
            var characters = new List<StatusRow>(statusRows);
            if (sortField.Value != SortField.Original) characters.Sort(CompareStatus);
            float unit = 1f, rowHeight = 0f, nameHeight = 0f, activityOffset = 0f;
            int rows = 1, columns = 1;
            for (int pass = 0; pass < 8; pass++)
            {
                itemStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(13 * unit));
                float textHeight = itemStyle.CalcSize(new GUIContent("正在睡觉 Ag")).y + 4f * unit;
                mutedStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(13 * unit));
                nameHeight = mutedStyle.CalcSize(new GUIContent("角色名字 Ag")).y + 4f * unit;
                activityOffset = 65f * unit + nameHeight + 2f * unit;
                rowHeight = Mathf.Max(100 * unit, activityOffset + textHeight + 4 * unit);
                rows = Mathf.Max(1, Mathf.FloorToInt((statusWindow.height - 120) / rowHeight));
                columns = Mathf.Max(1, (characters.Count + rows - 1) / rows);
                float nextUnit = Mathf.Min(1f, (statusWindow.width - 30) / (columns * 275f));
                if (Mathf.Abs(nextUnit - unit) < 0.001f) break;
                unit = Mathf.Min(unit, nextUnit);
            }
            for (int i = 0; i < characters.Count; i++)
            {
                StatusRow character = characters[i];
                float x = 15 + (i / rows) * 275 * unit, y = 105 + (i % rows) * rowHeight;
                if (GUI.Button(new Rect(x, y, 65 * unit, 65 * unit), GUIContent.none, GUIStyle.none))
                    SelectNativeCharacter(character.Character);
                if (UIResources.Instance != null) DrawSprite(new Rect(x, y, 65 * unit, 65 * unit), UIResources.Instance.Mageportraits_BackStaff);
                DrawSprite(new Rect(x + 4 * unit, y, 57 * unit, 57 * unit), character.Portrait);
                if (character.SkillIcon != null) { Color old = GUI.color; GUI.color = character.SkillColor; DrawSprite(new Rect(x + 36 * unit, y + 39 * unit, 19 * unit, 19 * unit), character.SkillIcon); GUI.color = old; }
                mutedStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(14 * unit));
                if (character.Level.HasValue) GUI.Label(new Rect(x + 3 * unit, y + 40 * unit, 30 * unit, 20 * unit), character.Level.Value.ToString(), mutedStyle);
                mutedStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(13 * unit));
                GUI.Label(new Rect(x, y + 65 * unit, 100 * unit, nameHeight), character.Name, mutedStyle);
                labelStyle.fontSize = Mathf.Max(9, Mathf.RoundToInt(FontSize.Value * 0.7f * unit));
                float sx = x + 105 * unit;
                if (!float.IsNaN(character.Health)) { GUI.Label(new Rect(sx, y, 155 * unit, 19 * unit), "生命 " + (int)character.Health + "/" + (int)character.HealthMax, labelStyle); DrawStatusBar(sx, y + 19 * unit, 135 * unit, character.Health, character.HealthMax, Color.green); }
                if (!float.IsNaN(character.Mana)) { GUI.Label(new Rect(sx, y + 25 * unit, 155 * unit, 19 * unit), "法力 " + (int)character.Mana + "/" + (int)character.ManaMax, labelStyle); DrawStatusBar(sx, y + 44 * unit, 135 * unit, character.Mana, character.ManaMax, Color.cyan); }
                if (!float.IsNaN(character.Mood)) { GUI.Label(new Rect(sx, y + 50 * unit, 155 * unit, 19 * unit), "信念 " + Mathf.RoundToInt(character.Mood * 100) + "%", labelStyle); DrawStatusBar(sx, y + 69 * unit, 135 * unit, character.Mood, character.MoodMax, new Color(0.8f, 0.7f, 0.35f)); if (!float.IsNaN(character.MoodTarget) && character.MoodMax > 0 && UIResources.Instance != null) { float tx = sx + 135 * unit * Mathf.Clamp01(character.MoodTarget / character.MoodMax); DrawSprite(new Rect(tx - 5 * unit, y + 69 * unit, 10 * unit, 10 * unit), UIResources.Instance.Selectedentity_Sanity_TargetArrow); } }
                if (!string.IsNullOrEmpty(character.Activity))
                {
                    itemStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(13 * unit));
                    var activityContent = new GUIContent(character.Activity, character.Activity);
                    float availableWidth = 265 * unit;
                    while (itemStyle.fontSize > 6 && itemStyle.CalcSize(activityContent).x > availableWidth) itemStyle.fontSize--;
                    float activityHeight = Mathf.Min(rowHeight - activityOffset, itemStyle.CalcSize(activityContent).y + 4 * unit);
                    GUI.Label(new Rect(x, y + activityOffset, availableWidth, activityHeight), activityContent, itemStyle);
                }
            }
            labelStyle.fontSize = 20; mutedStyle.fontSize = 16;
            GUI.DragWindow(new Rect(320, 0, Mathf.Max(0, statusWindow.width - 420), 58));
        }

        private void SelectNativeCharacter(CharacterComponent character)
        {
            pendingStatusEntity = SelectCharacter(character);
        }

        internal static Entity SelectCharacter(CharacterComponent character)
        {
            if (character == null || character.Entity == null || character.Entity.IsDestroyed || DefaultMousePickerHandler.Instance == null) return null;
            Entity entity = character.Entity;
            CorpsableComponent corpsable;
            if (entity.HasComponent<DeadComponent>() && entity.TryGetComponent<CorpsableComponent>(out corpsable) && corpsable.Corpse != null)
                entity = corpsable.Corpse.Entity;
            if (!entity.HasComponent<TransformComponent>() && Simulation.Instance != null)
                foreach (TrappedEntityComponent trapped in Simulation.Instance.ComponentManager.InSchoolNotStoredEnumerator<TrappedEntityComponent>())
                    if (trapped.GetTrappedEntity() == entity) { entity = trapped.Entity; break; }
            if (entity == null || entity.IsDestroyed) return null;
            if (DefaultMousePickerHandler.Instance.TopSelected == entity)
            {
                EntityGO entityGO;
                if (EntityGOManager.Instance != null && EntityGOManager.Instance.TryGetEntityGO(entity.EntityId, out entityGO) && entityGO != null && CameraController.Instance != null)
                {
                    AudioSystem.Instance?.UI_Play(AudioEvent.PLAY_UI_PORTRAIT_ZOOM_TO_MEEPLE_SELECT);
                    CameraController.Instance.CenterOnTarget(entityGO, false);
                }
            }
            else DefaultMousePickerHandler.Instance.SetSelectedManually(entity, centerOnTarget: false);
            return entity;
        }

        private int CompareStatus(StatusRow a, StatusRow b)
        {
            float av = StatusSortValue(a), bv = StatusSortValue(b);
            bool missingA = float.IsNaN(av), missingB = float.IsNaN(bv);
            if (missingA != missingB) return missingA ? 1 : -1;
            int result = missingA ? 0 : av.CompareTo(bv);
            if (sortDescending.Value) result = -result;
            return result != 0 ? result : a.Order.CompareTo(b.Order);
        }
        private float StatusSortValue(StatusRow row)
        {
            switch (sortField.Value)
            {
                case SortField.Health: return row.HealthMax > 0 ? row.Health / row.HealthMax : float.NaN;
                case SortField.Mana: return row.ManaMax > 0 ? row.Mana / row.ManaMax : float.NaN;
                case SortField.Level: return row.Level.HasValue ? row.Level.Value : float.NaN;
                case SortField.Conviction: return row.Mood;
                case SortField.TargetConviction: return row.MoodTarget;
                default: return float.NaN;
            }
        }

        private static void DrawSprite(Rect destination, Sprite sprite)
        {
            if (sprite == null || sprite.texture == null) return;
            Rect r = sprite.textureRect; Texture t = sprite.texture;
            GUI.DrawTextureWithTexCoords(destination, t, new Rect(r.x / t.width, r.y / t.height, r.width / t.width, r.height / t.height));
        }

        private void DrawStatusBar(float x, float y, float width, float value, float maximum, Color color)
        {
            GUI.DrawTexture(new Rect(x, y, width, 3), trackTexture);
            Color previous = GUI.color; GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, width * (maximum > 0 ? Mathf.Clamp01(value / maximum) : 0), 3), Texture2D.whiteTexture);
            GUI.color = previous;
        }

    }
}
