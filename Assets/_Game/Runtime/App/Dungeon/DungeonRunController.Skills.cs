using System.Linq;
using Game.Core;
using Game.Core.Localization;
using Game.Data.Progression;
using Game.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App.Dungeon
{
    public sealed partial class DungeonRunController
    {
        private sealed class SkillTile
        {
            public Button Button;
            public SkillCardView Card;
            public PortalSkill Skill;
        }
        private readonly SkillTile[] _skillTiles = new SkillTile[3];
        private RectTransform _gift;
        private SkillCardView _giftCard;
        private TMP_Text _giftTitle, _giftContinue;
        private Button _redraw;
        private TMP_Text _redrawLabel;
        private int _shownHP, _shownPlate, _shownMax;

        private void StartSkills()
        {
            var opponents = _route.Where(s => s.Enemy != null).Select(s => s.Enemy.State).ToArray();
            _skills = new DungeonSkillRun(_stats, 0, opponents, () => Random.value);
            _skills.Tokens += GrantTokens;
            _skills.Damaged += OnSkillDamage;
            _skills.Defeated += state =>
            {
                var enemy = _opponents[state];
                enemy.Fall();
                GrantTokens(enemy.Bounty + (_skills.Kills == _opponents.Count ? 40 : 0));
                _hud.SetCleared(_skills.Kills);
            };
        }

        private void TickSkills(float delta)
        {
            foreach (var pair in _opponents)
                pair.Key.Visible = pair.Value.Alive && pair.Value.InForwardView(routeCamera, hero.position);
            _skills.Tick(delta, _phase == Phase.Travel);
            if (_shownHP != _skills.HP || _shownMax != _skills.MaxHP || _shownPlate != _skills.Plate)
                RefreshVitals();
        }

        private void GrantTokens(int amount)
        {
            _earned += amount;
            var save = AppServices.SaveService;
            if (save?.Current == null) return;
            save.Current.inventory.portalGear.tokens += amount;
            save.Save(save.Current);
        }

        private void OnSkillDamage(SkillOpponent state, int damage, SkillHit hit)
        {
            var enemy = _opponents[state];
            enemy.Flash(hit == SkillHit.Critical);
            if (hit != SkillHit.Strike && hit != SkillHit.Critical)
            {
                Color color = hit == SkillHit.Drone ? Color.cyan : new Color(.92f, .7f, 1f);
                var point = enemy.View.transform.position + Vector3.up * enemy.Height * .48f;
                MakeFlash("SkillImpact", point, color);
                if (hit == SkillHit.Drone || hit == SkillHit.Reflection)
                {
                    var origin = hit == SkillHit.Drone ? HeroChest + new Vector3(-.36f, .88f) : HeroChest;
                    var ray = point - origin;
                    var view = CreatePlasmaView("SupportTracer", (origin + point) * .5f, color);
                    view.transform.right = ray.normalized;
                    var size = new Vector3(ray.magnitude, .07f, 1);
                    view.transform.localScale = size;
                    _flashes.Add(new ShotFlash { View = view, Color = color, RayScale = size });
                }
            }
            ShowFeedback(GameText.Localized("portalGear.hits", string.Empty, new LocalizationArgument("damage", damage)));
        }

        // Camp choice: three expanded skill cards (illustration with the description under it).
        private static readonly Vector2 CampCardSize = new(256, 360);
        private void CreateSkillCards(RectTransform root)
        {
            var center = Vector2.one * .5f;
            _cards = Rect(root, "CampCards", new Vector2(.5f, .61f), new Vector2(-37, -47), new Vector2(820, 400));
            _campPrompt = Label(_cards, "CampPrompt", center, new Vector2(0, 182), new Vector2(700, 36), GameTextRole.Button, 28);
            for (int i = 0; i < _skillTiles.Length; i++)
            {
                var tile = new SkillTile();
                _skillTiles[i] = tile;
                var rect = Rect(_cards, "Camp Skill " + (i + 1), center, new Vector2((i - 1) * 276, -18), CampCardSize);
                var hit = rect.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                tile.Button = rect.gameObject.AddComponent<Button>();
                tile.Button.targetGraphic = hit;
                tile.Button.transition = Selectable.Transition.None;
                tile.Button.onClick.AddListener(() =>
                {
                    if (_skills.Choose(tile.Skill)) RefreshUi();
                });
            }
            _redraw = ButtonAt(_cards, "Redraw Skills", center, new Vector2(0, -224), new Vector2(184, 42),
                Color.white, () => { if (_skills.Redraw()) RefreshUi(); }, out _redrawLabel);
            _redraw.image.sprite = _hud.ModifierFrame;
            Fit(_redrawLabel, 14, 20);
            CreateSkillGift(root);
        }

        // A card granted automatically (not picked) is announced with the same expanded card.
        private void CreateSkillGift(RectTransform root)
        {
            var center = Vector2.one * .5f;
            _gift = Rect(root, "SkillGift", Vector2.zero, Vector2.zero, Vector2.zero);
            _gift.anchorMin = Vector2.zero;
            _gift.anchorMax = Vector2.one;
            var shade = _gift.gameObject.AddComponent<Image>();
            shade.color = GlassUiStyle.Scrim;
            _giftTitle = Label(_gift, "SkillGiftTitle", center, new Vector2(0, 222), new Vector2(700, 40), GameTextRole.Button, 30);
            _giftTitle.color = SciFiTextStyle.GoldText;
            var slot = Rect(_gift, "SkillGiftCard", center, new Vector2(0, 34), new Vector2(240, 336));
            _giftCard = SkillCardView.Create(slot, "Card", PortalSkill.FieldLibrary, true, string.Empty);
            Stretch(_giftCard.GetComponent<RectTransform>());
            var button = ButtonAt(_gift, "SkillGiftContinue", center, new Vector2(0, -196), new Vector2(220, 54),
                Color.white, CloseSkillGift, out _giftContinue);
            button.image.sprite = _hud.GreenButton;
            _gift.gameObject.SetActive(false);
        }

        private bool GiftOpen => _gift != null && _gift.gameObject.activeSelf;

        private bool ShowSkillGift()
        {
            if (_skills.LastGift == PortalSkill.None) return false;
            _gift.SetAsLastSibling();
            _gift.gameObject.SetActive(true);
            RefreshSkillGift();
            return true;
        }

        private void RefreshSkillGift()
        {
            if (!GiftOpen) return;
            var skill = _skills.LastGift;
            _giftTitle.text = _localization.Translate("portalSkill.gift");
            _giftContinue.text = _localization.Translate("dungeon.test.continue");
            _giftCard.Show(skill, true, _localization.Translate(skill.DescriptionKey()));
        }

        private void CloseSkillGift()
        {
            if (!GiftOpen) return;
            _gift.gameObject.SetActive(false);
            SetMotionArtwork(true);
            RefreshUi();
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void Fit(TMP_Text label, float min, float max)
        {
            label.enableAutoSizing = true;
            label.fontSizeMin = min;
            label.fontSizeMax = max;
            label.textWrappingMode = TextWrappingModes.Normal;
        }

        private void RefreshSkillCards()
        {
            _campPrompt.text = _localization.Translate(_skills.CanLeaveCamp ? "portalSkill.selected" : "portalSkill.choose");
            for (int i = 0; i < _skillTiles.Length; i++)
            {
                var tile = _skillTiles[i];
                tile.Button.gameObject.SetActive(i < _skills.Offers.Count);
                if (i >= _skills.Offers.Count) continue;
                tile.Skill = _skills.Offers[i];
                string description = _localization.Translate(tile.Skill.DescriptionKey());
                if (tile.Card == null)
                {
                    tile.Card = SkillCardView.Create(tile.Button.transform, "Card", tile.Skill, true, description);
                    Stretch(tile.Card.GetComponent<RectTransform>());
                }
                else if (tile.Card.Skill != tile.Skill) tile.Card.Show(tile.Skill, true, description);
                else tile.Card.Description.text = description;
                bool owned = _skills.Has(tile.Skill);
                tile.Button.interactable = !owned && !_skills.CanLeaveCamp;
                tile.Card.SetHighlight(owned);
                tile.Card.SetDimmed(_skills.CanLeaveCamp && !owned);
            }
            _redrawLabel.text = _localization.Translate("portalSkill.reroll");
            _redraw.gameObject.SetActive(_skills.CanReroll);
        }
    }
}
