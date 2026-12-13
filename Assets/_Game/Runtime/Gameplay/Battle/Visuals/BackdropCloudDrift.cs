using UnityEngine;

namespace Game.Gameplay.Battle.Visuals
{
    public sealed class BackdropCloudDrift : MonoBehaviour
    {
        private struct Cloud
        {
            public Transform Transform;
            public float Speed;
            public float HalfTravel;
        }

        private Cloud[] _clouds;
        private int _count;

        public void Initialize(SpriteRenderer backdrop, float intensity, float[] heights)
        {
            const string resourceFolder = "Visuals/Arenas/Backgrounds/Laguna/Clouds";
            var wide = Resources.Load<Sprite>(resourceFolder + "/wide");
            var bank = Resources.Load<Sprite>(resourceFolder + "/bank");
            heights ??= new[] { .81f, .90f, .73f, .84f };
            _clouds = new Cloud[heights.Length];
            float[] starts = { .16f, .42f, .72f, .92f, .29f, .60f, .04f, .82f };
            float[] widths = { .18f, .11f, .12f, .16f, .10f, .21f, .15f, .09f };
            float[] speeds = { .017f, .009f, .012f, .020f, .014f, .007f, .011f, .016f };
            for (int i = 0; i < heights.Length; ++i)
                Add(i % 2 == 0 ? wide : bank, starts[i], heights[i], widths[i], speeds[i],
                    heights[i] < .5f ? .48f : i % 2 == 0 ? .8f : .65f);

            void Add(Sprite sprite, float x, float y, float width, float speed, float opacity)
            {
                if (sprite == null) return;
                var sky = backdrop.sprite.bounds;
                var cloud = new GameObject("Drifting Cloud " + (_count + 1)).AddComponent<SpriteRenderer>();
                cloud.transform.SetParent(transform, false);
                cloud.sprite = sprite;
                cloud.sortingOrder = backdrop.sortingOrder + 3;
                cloud.color = backdrop.color * new Color(1f, 1f, 1f, intensity * opacity);
                var cloudWidth = sky.size.x * width;
                var scale = cloudWidth / sprite.bounds.size.x;
                cloud.transform.localScale = new Vector3(scale, scale * 0.75f, 1f);
                cloud.transform.localPosition = new Vector3(sky.min.x + x * sky.size.x, sky.min.y + y * sky.size.y);
                _clouds[_count++] = new Cloud
                {
                    Transform = cloud.transform,
                    Speed = speed * sky.size.x,
                    HalfTravel = (sky.size.x + cloudWidth) * 0.5f
                };
            }
        }

        private void Update()
        {
            for (int i = 0; i < _count; i++)
            {
                var cloud = _clouds[i];
                var position = cloud.Transform.localPosition;
                position.x += cloud.Speed * Time.deltaTime;
                if (position.x > cloud.HalfTravel)
                    position.x -= 2f * cloud.HalfTravel;
                cloud.Transform.localPosition = position;
            }
        }
    }
}
