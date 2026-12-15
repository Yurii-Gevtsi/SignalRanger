using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay.Battle.Runtime
{
    internal static class BattleMemorialArt
    {
        private const float GlassBottom = .145f;
        private static Mesh _structure;
        private static Mesh _lighting;
        internal static Mesh Structure => _structure ? _structure : _structure = BuildStructure();
        internal static Mesh Lighting => _lighting ? _lighting : _lighting = BuildLighting();

        private static Mesh BuildStructure()
        {
            var art = new Shape();
            var plate = Arch(.345f, GlassBottom, .565f);
            var bevel = Arch(.322f, .164f, .563f);
            var glass = Arch(.301f, .193f, .552f);
            art.Fill(plate, new Color32(35, 92, 107, 184));
            art.Edge(plate, bevel, new Color32(148, 201, 209, 245));
            art.Fill(bevel, new Color32(17, 55, 71, 173));
            art.Edge(bevel, glass, new Color32(104, 152, 164, 172));
            art.Fill(glass, new Color32(18, 55, 73, 118));
            art.Fill(new Color32(188, 232, 241, 30),
                new(-.29f, .465f), new(-.075f, .766f), new(.008f, .822f), new(-.29f, .393f));
            art.Fill(new Color32(175, 228, 240, 19),
                new(-.29f, .301f), new(.096f, .831f), new(.149f, .810f), new(-.245f, .278f));
            art.Fill(new Color32(164, 219, 227, 94),
                new(-.28f, .22f), new(-.262f, .224f), new(-.227f, .199f), new(-.244f, .188f));

            art.Fill(new Color32(20, 24, 30, 255),
                new(-.45f, .015f), new(-.397f, .137f), new(-.285f, .194f), new(.285f, .194f),
                new(.397f, .137f), new(.45f, .015f), new(.346f, -.015f), new(-.346f, -.015f));
            art.Fill(new Color32(100, 112, 126, 255),
                new(-.402f, .115f), new(-.282f, .178f), new(.282f, .178f), new(.402f, .115f),
                new(.307f, .088f), new(-.307f, .088f));
            art.Fill(new Color32(61, 74, 87, 255),
                new(-.417f, .080f), new(-.302f, .100f), new(.302f, .100f),
                new(.417f, .080f), new(.374f, .021f), new(-.374f, .021f));
            art.Fill(new Color32(125, 137, 149, 255),
                new(-.365f, .100f), new(-.300f, .125f), new(.300f, .125f), new(.365f, .100f));
            art.Fill(new Color32(16, 27, 37, 255),
                new(-.134f, .026f), new(-.164f, .058f), new(-.116f, .089f), new(.116f, .089f),
                new(.164f, .058f), new(.134f, .026f));
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * .30f;
                art.Fill(new Color32(38, 48, 62, 255),
                    new(x - .049f, .126f), new(x - .042f, .241f), new(x + .027f, .255f),
                    new(x + .064f, .202f), new(x + .051f, .130f));
                art.Fill(new Color32(138, 150, 163, 255),
                    new(x - .037f, .212f), new(x - .034f, .233f), new(x + .021f, .245f), new(x + .039f, .222f));
                art.Rectangle(x - .017f, .040f, .023f, .020f, new Color32(172, 179, 182, 255));
            }
            return art.ToMesh("Defeat memorial glass and alloy");
        }

        private static Mesh BuildLighting()
        {
            var art = new Shape();
            art.Edge(Arch(.331f, .175f, .562f), Arch(.315f, .187f, .555f), new Color32(113, 241, 249, 183));
            art.Fill(new Color32(53, 211, 234, 54), new(-.146f, .155f), new(.137f, .155f),
                new(.218f, .331f), new(-.211f, .331f));
            art.Fill(new Color32(109, 237, 250, 181), new(-.11f, .157f), new(.111f, .157f),
                new(.075f, .185f), new(-.075f, .185f));
            art.Rectangle(-.093f, .052f, .186f, .016f, new Color32(136, 247, 255, 245));
            art.Rectangle(-.298f, .157f, .014f, .059f, new Color32(111, 239, 252, 214));
            art.Rectangle(.278f, .157f, .014f, .059f, new Color32(111, 239, 252, 214));
            return art.ToMesh("Defeat memorial holographic lighting");
        }

        private static Vector2[] Arch(float halfWidth, float bottom, float shoulder)
        {
            const int steps = 14;
            var outline = new Vector2[steps + 3];
            outline[0] = new Vector2(-halfWidth, bottom);
            outline[1] = new Vector2(halfWidth, bottom);
            for (int i = 0; i <= steps; i++)
            {
                float a = i * Mathf.PI / steps;
                outline[i + 2] = new Vector2(Mathf.Cos(a) * halfWidth, shoulder + Mathf.Sin(a) * halfWidth);
            }
            return outline;
        }

        private sealed class Shape
        {
            private readonly List<Vector3> _vertices = new();
            private readonly List<Color32> _colors = new();
            private readonly List<int> _triangles = new();

            public void Fill(Color32 color, params Vector2[] points) => Fill(points, color);

            public void Fill(Vector2[] points, Color32 color)
            {
                int first = _vertices.Count;
                foreach (var point in points)
                {
                    _vertices.Add(point);
                    _colors.Add(color);
                }
                for (int i = 1; i < points.Length - 1; i++)
                {
                    _triangles.Add(first);
                    _triangles.Add(first + i);
                    _triangles.Add(first + i + 1);
                }
            }

            public void Edge(Vector2[] outer, Vector2[] inner, Color32 color)
            {
                for (int i = 0; i < outer.Length; i++)
                {
                    int next = (i + 1) % outer.Length;
                    Fill(color, outer[i], outer[next], inner[next], inner[i]);
                }
            }

            public void Rectangle(float x, float y, float width, float height, Color32 color)
            {
                Fill(color, new(x, y), new(x + width, y), new(x + width, y + height), new(x, y + height));
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_vertices);
                mesh.SetColors(_colors);
                mesh.SetTriangles(_triangles, 0);
                return mesh;
            }
        }
    }
}
