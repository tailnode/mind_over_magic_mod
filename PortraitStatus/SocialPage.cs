using System.Collections.Generic;
using Model;
using UnityEngine;
using View;

namespace PortraitStatus
{
    public partial class Plugin
    {
        private void DrawSocialPreferences()
        {
            GUI.Label(new Rect(30, 60, statusWindow.width - 60, 30), "箭头表示偏好方向：角色 → 对方", mutedStyle);
            var sleep = new List<string>();
            var eat = new List<string>();
            if (Simulation.Instance != null)
            {
                foreach (var entry in ViewCharacterUtils.EnumerateInStandardOrder(true))
                {
                    var character = entry.Item1;
                    if (character == null || character.Entity == null || character.Entity.HasComponent<GhostComponent>()) continue;
                    LikeOwnerComponent owner;
                    if (!character.Entity.TryGetComponent<LikeOwnerComponent>(out owner)) continue;
                    foreach (LikeData like in owner.Likes)
                    {
                        if (like.IsDisabled(character.Entity) || like.Target == null || like.Target.IsDestroyed) continue;
                        var definition = like.LikeId.GetDefinition();
                        if (definition == null || definition.LikeType != LikeType.SharedActivityLike) continue;
                        string activity = definition.SocialActivityType == ActivityType.Sleep ? "共用卧室" : definition.SocialActivityType == ActivityType.Eat ? "一起用餐" : null;
                        if (activity != null) (definition.SocialActivityType == ActivityType.Sleep ? sleep : eat).Add(EntityUtils.GetDisplayName(character.Entity) + " → " + EntityUtils.GetDisplayName(like.Target));
                    }
                }
            }
            var lines = new List<string>();
            if (Simulation.Instance == null) lines.Add("请先载入存档");
            else { lines.Add("共用卧室"); lines.AddRange(sleep); if (sleep.Count == 0) lines.Add("暂无偏好"); lines.Add("一起用餐"); lines.AddRange(eat); if (eat.Count == 0) lines.Add("暂无偏好"); }
            float viewHeight = Mathf.Max(1f, statusWindow.height - 110f);
            float viewWidth = Mathf.Max(1f, statusWindow.width - 60f);
            float height = Mathf.Max(viewHeight, lines.Count * 34f);
            socialScroll = GUI.BeginScrollView(new Rect(30, 100, viewWidth, viewHeight), socialScroll, new Rect(0, 0, viewWidth - 25, height));
            for (int i = 0; i < lines.Count; i++) GUI.Label(new Rect(4, i * 34f, viewWidth - 35, 32), lines[i], lines[i] == "共用卧室" || lines[i] == "一起用餐" ? headingStyle : labelStyle);
            GUI.EndScrollView();
        }
    }
}
