using UnityEngine;

namespace Game.App.Dungeon
{
    internal sealed class DungeonPreviewRangedRig : DungeonPreviewArmedRig
    {
        public const float Release = 0.29f;
        public const float Duration = 0.58f;
        private readonly Transform _muzzle;

        public Vector3 Muzzle => _muzzle.position;

        public DungeonPreviewRangedRig(Transform artwork, string resourceStem, float pixelsPerUnit,
            Sprite gun, Vector2[] outline, Vector2 muzzle) : base(artwork, resourceStem, pixelsPerUnit, gun, outline)
        {
            _muzzle = new GameObject("Muzzle").transform;
            _muzzle.SetParent(Weapon.transform, false);
            _muzzle.localPosition = (Vector2.Scale(muzzle, gun.rect.size) - gun.pivot) / pixelsPerUnit;
            Sample(0f);
        }

        public override void Sample(float time)
        {
            var aim = DungeonPreviewEnemy.Ease(Mathf.InverseLerp(0f, Release, time)) *
                (1f - DungeonPreviewEnemy.Ease(Mathf.InverseLerp(Release + 0.10f, Duration, time)));
            var recoil = DungeonPreviewEnemy.Ease(Mathf.InverseLerp(Release, Release + 0.045f, time)) *
                (1f - DungeonPreviewEnemy.Ease(Mathf.InverseLerp(Release + 0.045f, Release + 0.19f, time)));
            var upper = -113f - 29f * aim + 16f * recoil;
            var forearm = -166f - 14f * aim - 7f * recoil;
            var grip = Grip(upper, forearm, 0f, true);
            Place(Weapon.transform, grip, forearm + 180f, PixelsPerUnit);
        }
    }
}
