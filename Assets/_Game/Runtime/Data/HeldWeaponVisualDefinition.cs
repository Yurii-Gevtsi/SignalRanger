using UnityEngine;

namespace Game.Data
{
    [CreateAssetMenu(menuName = "Game/Visuals/Held Weapon", fileName = "HeldWeaponVisual")]
    public sealed class HeldWeaponVisualDefinition : ScriptableObject
    {
        [SerializeField] private string weaponId;
        [SerializeField] private Texture2D texture;
        [SerializeField] private Vector2 gripPivot = new(0.5f, 0.5f);
        [SerializeField, Min(0.01f)] private float width = 1f;
        [SerializeField] private Vector2 handOffset;
        [SerializeField] private float handAngle;

        public string WeaponId => weaponId;
        public Texture2D Texture => texture;
        public Vector2 GripPivot => gripPivot;
        public float Width => width;
        public Vector2 HandOffset => handOffset;
        public float HandAngle => handAngle;
        public bool IsValid => !string.IsNullOrWhiteSpace(weaponId) && texture != null && width > 0f
            && gripPivot.x >= 0f && gripPivot.x <= 1f && gripPivot.y >= 0f && gripPivot.y <= 1f;
    }
}
