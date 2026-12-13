using UnityEngine;

namespace Game.Core
{
    public readonly struct FighterWristSway
    {
        public readonly Vector2 NearOffset, FarOffset;
        public readonly float Angle;

        private FighterWristSway(Vector2 nearOffset, Vector2 farOffset, float angle)
        {
            NearOffset = nearOffset;
            FarOffset = farOffset;
            Angle = angle;
        }

        public static FighterWristSway Sample(float phase, float weight, float bodyHeight)
        {
            if (weight <= 0f) return default;
            float swing = Mathf.Sin(phase) * weight;
            float lift = (.5f - .5f * Mathf.Cos(phase)) * weight;
            float x = .023f * bodyHeight * swing;
            float y = .018f * bodyHeight * lift;
            float stagger = .004f * bodyHeight * swing;
            return new FighterWristSway(new Vector2(-x, y + stagger), new Vector2(x, y - stagger), 4.5f * swing);
        }
    }
}
