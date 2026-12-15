using System;
using System.Linq;
using Game.Core;
using Game.Data;
using Game.Gameplay.Battle.Visuals;
using UnityEngine;
using UnityEngine.UI;

namespace Game.App
{
    internal sealed class PortalFighterPreview : MonoBehaviour
    {
        private RectTransform _page;
        private RoundFighterRig _rig;
        private (SpriteRenderer Source, Image View)[] _parts;
        private Vector2 _feet;
        private float _height;
        private float _topAboveFeet;
        private float _idleTime;
        private CanvasGroup _fade;
        // Relative size; inventory screens use a smaller raccoon so it fits between the worn-gear columns.
        public string Species { get; set; } = Game.Data.Save.SaveCrewRoster.Starter;
        public float SizeScale { get; set; } = 1f;
        public bool ShowDungeonLoadout { get; set; }
        public RectTransform HeadwearSlot { get; set; }
        public void Build(RectTransform page, string[] worn) =>
            BuildRig(page, () => ShowDungeonLoadout && !PortalEquipmentVisuals.HasAccessories(worn)
                ? Dungeon.PortalGearArt.Build(transform, worn, 1f, Species)
                : Dungeon.PortalGearArt.BuildFittingModel(transform, Species, worn));

        internal void BuildRig(RectTransform page, Func<RoundFighterRig> createRig)
        {
            if (_parts != null)
            {
                foreach (var part in _parts) { part.View.gameObject.SetActive(false); Destroy(part.View.gameObject); }
                _rig.gameObject.SetActive(false);
                Destroy(_rig.gameObject);
            }
            _page = page;
            var rig = createRig();
            _rig = rig;
            var nearSole = rig.transform.Find("foot_near").GetComponent<SpriteRenderer>();
            var farSole = rig.transform.Find("foot_far").GetComponent<SpriteRenderer>();
            Vector3 soleCenter = (nearSole.bounds.center + farSole.bounds.center) * .5f;
            soleCenter.y = Mathf.Min(nearSole.bounds.min.y, farSole.bounds.min.y);
            _feet = rig.transform.InverseTransformPoint(soleCenter);
            _height=385f;
            var renderers=rig.GetComponentsInChildren<SpriteRenderer>().Where(p=>p.enabled).OrderBy(p=>p.sortingOrder).ToArray();
            _topAboveFeet = renderers.Max(part => rig.transform.InverseTransformPoint(part.bounds.max).y) - _feet.y;
            _parts = new (SpriteRenderer, Image)[renderers.Length];
            for (var i = 0; i < renderers.Length; i++)
            {
                var part = renderers[i];
                part.enabled = false;
                var view = new GameObject(part.name + " Preview", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                view.transform.SetParent(transform, false);
                view.raycastTarget = false;
                _parts[i] = (part, view);
                UpdateSprite(part, view);
            }
        }

        public void FadeIn()
        {
            if (!_fade) _fade = gameObject.AddComponent<CanvasGroup>();
            _fade.alpha = 0f;
        }

        private void LateUpdate()
        {
            if (_parts == null || _height <= Mathf.Epsilon)
            {
                return;
            }

            if (_fade && _fade.alpha < 1f)
                _fade.alpha = Mathf.MoveTowards(_fade.alpha, 1f, Time.unscaledDeltaTime / .18f);

            var scale = Mathf.Min(_page.rect.height * 0.43f, _page.rect.width * 0.23f) * SizeScale / _height;
            if (HeadwearSlot && HeadwearSlot.gameObject.activeInHierarchy && _topAboveFeet > Mathf.Epsilon)
            {
                var slotBottom = HeadwearSlot.TransformPoint(new Vector3(0f, HeadwearSlot.rect.yMin));
                float clearance = transform.InverseTransformPoint(slotBottom).y - 8f;
                if (clearance > 0f) scale = Mathf.Min(scale, clearance / _topAboveFeet);
            }
            _idleTime += Time.unscaledDeltaTime;
            float phase = _idleTime * 1.8f;
            var idleOffset = new Vector2(Mathf.Sin(phase) * 1.2f, (.5f - .5f * Mathf.Cos(phase)) * 1.1f);
            _rig.SamplePreviewWrists(phase);
            var intoRig = _rig.transform.worldToLocalMatrix;
            foreach (var (source, view) in _parts)
            {
                if (view.sprite != source.sprite)
                {
                    UpdateSprite(source, view);
                }

                if (source.sprite == null)
                {
                    continue;
                }

                var pose = intoRig * source.transform.localToWorldMatrix;
                Vector2 x = pose.GetColumn(0);
                Vector2 y = pose.GetColumn(1);
                Vector2 position = pose.GetColumn(3);
                var flipY = x.x * y.y - x.y * y.x < 0f ? -1f : 1f;
                var rect = view.rectTransform;
                rect.anchoredPosition = (position - _feet) * scale + idleOffset;
                float angle = Mathf.Atan2(x.y, x.x) * Mathf.Rad2Deg;
                rect.localRotation = Quaternion.Euler(0f, 0f, angle);
                rect.localScale = new Vector3(
                    x.magnitude * scale * (source.flipX ? -1f : 1f),
                    y.magnitude * scale * flipY * (source.flipY ? -1f : 1f), 1f);
                view.color = source.color;
            }
        }

        private static void UpdateSprite(SpriteRenderer source, Image view)
        {
            var sprite = source.sprite;
            view.sprite = sprite;
            view.enabled = sprite != null;
            if (sprite != null)
            {
                var rect = view.rectTransform;
                rect.pivot = sprite.pivot / sprite.rect.size;
                rect.sizeDelta = sprite.rect.size / sprite.pixelsPerUnit;
            }
        }
    }
}
