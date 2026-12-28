using System.Collections.Generic;
using Model;
using UnityEngine;
using View;

namespace PortraitStatus
{
    public partial class Plugin
    {
        private static readonly ActivityType[] SocialSections = { ActivityType.Sleep, ActivityType.Eat, ActivityType.Recreate };

        private void DrawSocialPreferences()
        {
            GUI.Label(new Rect(30, 60, statusWindow.width - 60, 30), UiText.SocialLegend, mutedStyle);
            var lines = new List<(string Text, bool Heading)>();
            if (Simulation.Instance != null)
            {
                var preferences = new Dictionary<ActivityType, List<(Entity From, Entity To)>>();
                foreach (var section in SocialSections)
                    preferences.Add(section, new List<(Entity From, Entity To)>());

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
                        if (preferences.TryGetValue(definition.SocialActivityType, out var pairs))
                            pairs.Add((character.Entity, like.Target));
                    }
                }

                foreach (var section in SocialSections)
                {
                    string title = section switch
                    {
                        ActivityType.Sleep => UiText.Bedroom,
                        ActivityType.Eat => UiText.Dining,
                        _ => UiText.Recreation
                    };
                    lines.Add((title, true));
                    var pairs = preferences[section];
                    if (pairs.Count == 0) lines.Add((UiText.NoPreferences, false));

                    var remaining = new HashSet<(Entity From, Entity To)>(pairs);
                    foreach (var pair in pairs)
                    {
                        if (!remaining.Remove(pair)) continue;
                        string arrow = remaining.Remove((pair.To, pair.From)) ? " <-> " : " → ";
                        lines.Add((SocialCharacterName(pair.From) + arrow + SocialCharacterName(pair.To), false));
                    }
                }
            }
            else lines.Add((UiText.LoadSchool, false));
            float viewHeight = Mathf.Max(1f, statusWindow.height - 110f);
            float viewWidth = Mathf.Max(1f, statusWindow.width - 60f);
            float height = Mathf.Max(viewHeight, lines.Count * 34f);
            socialScroll = GUI.BeginScrollView(new Rect(30, 100, viewWidth, viewHeight), socialScroll, new Rect(0, 0, viewWidth - 25, height));
            for (int i = 0; i < lines.Count; i++)
                GUI.Label(new Rect(4, i * 34f, viewWidth - 35, 32), lines[i].Text, lines[i].Heading ? headingStyle : labelStyle);
            GUI.EndScrollView();
        }

        private static string SocialCharacterName(Entity entity)
        {
            string role = entity.HasComponent<StaffComponent>() ? UiText.Staff :
                entity.HasComponent<ApprenticeComponent>() ? UiText.Apprentice :
                entity.HasComponent<StudentComponent>() ? UiText.Initiate : null;
            string name = EntityUtils.GetDisplayName(entity);
            return role == null ? name : string.Format(UiText.SocialRole, name, role);
        }
    }
}
