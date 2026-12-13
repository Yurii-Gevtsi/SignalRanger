using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    public static class SpritePoseAtlas
    {
        private static readonly Dictionary<string, Sprite[]> PoseStrips = new();

        public static Sprite[] Load(string atlasPath, string name, int count, int columns)
        {
            if (PoseStrips.TryGetValue(atlasPath, out var poses) && poses[0]) return poses;
            var atlas = Resources.Load<Texture2D>(atlasPath);
            if (columns == 0) columns = count;
            int rows = count / columns;
            float width = (float)atlas.width / columns, height = (float)atlas.height / rows;
            poses = new Sprite[count];
            for (int i = 0; i < count; i++)
            {
                poses[i] = Sprite.Create(atlas, new Rect(i % columns * width, (rows - 1 - i / columns) * height, width, height),
                    new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
                poses[i].name = name + "_" + i;
            }
            PoseStrips[atlasPath] = poses;
            return poses;
        }
    }
}
