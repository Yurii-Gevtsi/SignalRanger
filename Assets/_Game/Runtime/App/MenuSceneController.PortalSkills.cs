using System;
using System.Collections.Generic;
using System.Linq;
using Game.Data.Progression;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    public sealed partial class MenuSceneController
    {
        private const int SkillColumns = 6;
        private const int SkillVisibleRows = 3;
        private const float SkillGridRight = .735f;
        private const float SkillDetailLeft = .755f;
        private PortalSkill _viewSkill = PortalSkill.DischargeFloor;

        // Catalogue: rarity tabs over a scrolling grid of compact cards, the selected card expanded on the right.
        private void BuildPortalSkills(RectTransform panel, Action render)
        {
            int tier = _viewSkill.Rarity();
            var skills = Enumerable.Range(1, PortalSkillCatalog.Count).Select(i => (PortalSkill)i)
                .Where(s => s.Rarity() == tier).ToList();

            for (int t = 0; t < PortalSkillCatalog.Tiers; t++)
            {
                int target = t;
                float width = .96f / PortalSkillCatalog.Tiers;
                float left = .02f + t * width;
                var tab = CreateRect("Skill Rarity Tab " + t, panel, new Vector2(left, 1f),
                    new Vector2(left + width - .01f, 1.085f), CenterAnchor, Vector2.zero, Vector2.zero);
                var tabBackground = tab.gameObject.AddComponent<Image>();
                tabBackground.sprite = GlassUiStyle.Sprite(t == tier ? GlassUiStyle.Button : GlassUiStyle.Section);
                var tabButton = tab.gameObject.AddComponent<Button>();
                tabButton.targetGraphic = tabBackground;
                tabButton.onClick.AddListener(() =>
                {
                    if (target == _viewSkill.Rarity()) return;
                    _viewSkill = (PortalSkill)Enumerable.Range(1, PortalSkillCatalog.Count)
                        .First(i => ((PortalSkill)i).Rarity() == target);
                    render();
                });
                var indicator = CreateRect("Rarity Indicator", tab, new Vector2(.04f, .01f), new Vector2(.96f, .09f),
                    CenterAnchor, Vector2.zero, Vector2.zero).gameObject.AddComponent<Image>();
                indicator.color = t == tier ? SkillCardView.RarityColors[t] : new Color(.12f, .28f, .35f, 1f);
                indicator.raycastTarget = false;
                var label = PortalLabel("Label", tab, .02f, .12f, .98f, .98f, 24, PortalText("portalSkill.rarity." + t),
                    GameTextRole.Button);
                label.color = t == tier ? SciFiTextStyle.MainText : SkillCardView.RarityColors[t];
            }

            var detailArea = CreateRect("Skill Detail", panel, new Vector2(SkillDetailLeft, .035f), new Vector2(.985f, .968f),
                CenterAnchor, Vector2.zero, Vector2.zero);
            var detail = SkillCardView.Create(detailArea, "Skill Detail Card", _viewSkill, true, PortalText(_viewSkill.DescriptionKey()), glassFrame: true);
            Stretch(detail.GetComponent<RectTransform>());

            var viewport = CreateRect("Skill Grid Viewport", panel, new Vector2(.02f, .025f), new Vector2(SkillGridRight, .99f),
                CenterAnchor, Vector2.zero, Vector2.zero);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            var content = CreateRect("Skill Grid", viewport, new Vector2(0f, 1f), Vector2.one, new Vector2(.5f, 1f),
                Vector2.zero, Vector2.zero);
            float columnWidth = viewport.rect.width / SkillColumns;
            float cell = Mathf.Min(columnWidth, viewport.rect.height / SkillVisibleRows);
            viewport.offsetMin += Vector2.up * (viewport.rect.height - cell * SkillVisibleRows);
            int rows = Mathf.CeilToInt(skills.Count / (float)SkillColumns);
            content.sizeDelta = new Vector2(0f, rows * cell);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 40f;

            var cards = new Dictionary<PortalSkill, SkillCardView>();
            void Select(PortalSkill skill)
            {
                if (_viewSkill == skill) return;
                _viewSkill = skill;
                detail.Show(skill, true, PortalText(skill.DescriptionKey()));
                foreach (var pair in cards) pair.Value.SetHighlight(pair.Key == skill);
            }

            for (int i = 0; i < skills.Count; i++)
            {
                var skill = skills[i];
                var slot = CreateRect("Skill " + skill.Code(), content, new Vector2(0f, 1f), new Vector2(0f, 1f), CenterAnchor,
                    Vector2.one * cell, new Vector2((i % SkillColumns + .5f) * columnWidth, -(i / SkillColumns + .5f) * cell));
                var hit = slot.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                var button = slot.gameObject.AddComponent<Button>();
                button.targetGraphic = hit;
                button.onClick.AddListener(() => Select(skill));
                var card = SkillCardView.Create(slot, "Skill Card", skill, false, null, glassFrame: true);
                card.SetHighlight(skill == _viewSkill);
                cards[skill] = card;
                var rect = card.GetComponent<RectTransform>();
                Stretch(rect);
                rect.offsetMin = Vector2.one * cell * .03f;
                rect.offsetMax = -Vector2.one * cell * .03f;
            }

            int selectedRow = Mathf.Max(0, skills.IndexOf(_viewSkill)) / SkillColumns;
            float overflow = Mathf.Max(0f, content.sizeDelta.y - viewport.rect.height);
            content.anchoredPosition = new Vector2(0f, Mathf.Min(overflow, selectedRow * cell));
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = CenterAnchor;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
