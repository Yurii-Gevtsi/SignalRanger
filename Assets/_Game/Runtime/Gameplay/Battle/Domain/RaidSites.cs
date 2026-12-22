using System.Collections.Generic;
using Game.Core.Modes;
using Game.Gameplay.Battle.Terrain;
using UnityEngine;

namespace Game.Gameplay.Battle.Domain
{
    internal static class RaidSites
    {
        // Coordinates are measured on the actual collision mask, after the arena's
        // scale and offset. A point is the centre of a footprint, not a single pixel.
        private readonly struct Site
        {
            internal readonly Vector2 Point;
            internal readonly float Penalty;
            internal readonly Rect Deck;
            internal Site(Vector2 point, float penalty, Rect deck = default)
            {
                Point = point;
                Penalty = penalty;
                Deck = deck;
            }
        }

        internal static Vector2[] Find(TerrainGrid grid, RaidPlan plan, Vector2 player, Vector2 enemy, Rect? visible)
        {
            var view = visible ?? Rect.MinMaxRect(grid.WorldMinX, grid.WorldMinY, grid.WorldMaxX, grid.WorldMaxY);
            if (plan.Mission == RaidMission.Hunt)
                return Patrols(grid, plan.Drones, view, player, enemy);

            // Keep natural terrain where it fits. Only use anchored decks when
            // the entire formation cannot be placed on level ground.
            return Ground(grid, plan, player, enemy, view, false)
                ?? Ground(grid, plan, player, enemy, view, true);
        }

        private static Vector2[] Ground(TerrainGrid grid, RaidPlan plan, Vector2 player, Vector2 enemy, Rect view, bool adapt)
        {
            var sites = new List<Site>();
            var towers = new List<Site>();
            var exits = new List<Site>();
            bool sabotage = plan.Mission == RaidMission.Sabotage;
            bool cargo = plan.Mission == RaidMission.Cargo;
            bool drops = plan.Mission == RaidMission.Intercept;
            float xMin = Mathf.Max(grid.WorldMinX + .68f, view.xMin + view.width * .05f);
            float xMax = Mathf.Min(grid.WorldMaxX - .68f, view.xMax - view.width * .05f);
            float bottom = view.yMin + view.height * .035f;
            float top = grid.WorldMaxY;
            for (float x = xMin; x < xMax; x += Mathf.Max(.10f, grid.CellSize.x))
            {
                float scan = top;
                bool sky = true;
                while (scan > bottom && grid.TryFindSurfaceBelow(x, scan, scan - bottom, out var floor, true))
                {
                    bool upper = sky;
                    sky = false;
                    scan = Mathf.Min(scan - grid.CellSize.y, floor - grid.CellSize.y);
                    if (!upper && drops) break;
                    var p = new Vector2(x, floor + .54f);
                    var uv = Rect.PointToNormalized(view, p);
                    if (uv.y > .82f || uv.y < .08f || (uv.y < .43f && (uv.x < .14f || uv.x > .86f)) ||
                        (uv.y > .69f && uv.x > .82f)) continue;
                    float fromPlayer = Vector2.Distance(p, player);
                    float fromEnemy = Vector2.Distance(p, enemy);
                    if (cargo && fromEnemy >= 1.7f && Footing(grid, p, adapt, .88f, 1.26f, out var exit))
                        exits.Add(new Site(exit.Point, exit.Penalty + fromPlayer, exit.Deck));
                    if (fromPlayer < 1.4f || fromEnemy < 1.4f) continue;
                    if (Footing(grid, p, adapt, drops ? .43f : .57f, 1.22f, out var site) &&
                        (!drops || SkyClear(grid, site.Point, .43f))) sites.Add(site);
                    if (sabotage && upper && uv.x > .09f && uv.x < .91f && uv.y < .735f &&
                        Footing(grid, p, adapt, .90f, 2.25f, out var baseSite) &&
                        SkyClear(grid, baseSite.Point, .32f))
                    {
                        var center = baseSite.Point + Vector2.up * .50f;
                        if (Vector2.Distance(center, enemy) < 1.7f || Vector2.Distance(center, player) < 2f) continue;
                        float distance = Vector2.Distance(center, Vector2.Lerp(player, enemy, .72f));
                        towers.Add(new Site(center, baseSite.Penalty + distance, baseSite.Deck));
                    }
                }
            }

            var selected = new List<Site>();
            var anchors = cargo ? exits : towers;
            anchors.Sort((a,b) => a.Penalty.CompareTo(b.Penalty));
            int needed = drops ? plan.PodCount : 1 + (cargo ? plan.Containers : plan.Relays);
            int attempts = drops ? 1 : anchors.Count;
            for (int a = 0; a < attempts; a++)
            {
                selected.Clear();
                if (!drops) selected.Add(anchors[a]);
                while (selected.Count < needed)
                {
                    float best = float.NegativeInfinity;
                    Site choice = default;
                    foreach (var site in sites)
                    {
                        var p = site.Point;
                        float spacing = Mathf.Min(Vector2.Distance(p, player), Vector2.Distance(p, enemy));
                        float nearest = float.MaxValue;
                        foreach (var other in selected) nearest = Mathf.Min(nearest, Vector2.Distance(p, other.Point));
                        if (nearest < (sabotage ? 2.55f : cargo ? 2.15f : 1.65f)) continue;
                        if (selected.Count == 0 && Vector2.Distance(p, enemy) < 4.2f) continue;
                        float score = Mathf.Min(spacing, nearest) - site.Penalty;
                        if (selected.Count == 0) score += .25f * Vector2.Distance(p, enemy);
                        if (score <= best) continue;
                        choice = site;
                        best = score;
                    }
                    if (float.IsNegativeInfinity(best)) break;
                    selected.Add(choice);
                }
                if (selected.Count != needed) continue;
                // Commit only a complete layout. Never leave collision behind on failure.
                var points = new Vector2[needed];
                for (int i = 0; i < needed; i++)
                {
                    points[i] = selected[i].Point;
                    if (selected[i].Deck.width > 0) grid.AddFixedDeck(selected[i].Deck);
                }
                return points;
            }
            return null;
        }

        private static bool Footing(TerrainGrid grid, Vector2 p, bool adapt, float halfWidth, float clearance, out Site site)
        {
            site = default;
            float floor = p.y - .54f;
            float low = floor, high = floor;
            int steps = Mathf.CeilToInt(halfWidth / .065f);
            // Sample both edges and the middle. A base may bridge uneven rock,
            // never a gap. The visible deck must actually touch the slope.
            for (int i = -steps; i <= steps; i++)
            {
                float x = p.x + i * halfWidth / steps;
                if (!grid.TryFindSurfaceBelow(x, floor + .96f, 2.16f, out float h, true)) return false;
                high = Mathf.Max(high, h);
                low = Mathf.Min(low, h);
                if (high - low > (adapt ? 1.45f : .30f)) return false;
            }
            bool deck = high - low > .30f || high - floor > .16f;
            if (deck && (!adapt || high - floor > .52f)) return false;
            float surface = high + (deck ? .12f : 0);
            var center = new Vector2(p.x, surface + clearance / 2 + .045f);
            if (!Clear(grid, center, halfWidth, clearance / 2)) return false;
            p.y = surface + .54f;
            Rect support = deck ? Rect.MinMaxRect(p.x - halfWidth - .05f, surface - .68f,
                p.x + halfWidth + .05f, surface) : default;
            site = new Site(p, 14 * (high - low) + (deck ? 25 : 0), support);
            return true;
        }

        private static bool SkyClear(TerrainGrid grid, Vector2 point, float halfWidth)
        {
            for (int i = -3; i <= 3; i++)
            {
                var p = point + Vector2.right * (i * halfWidth / 3);
                if (grid.Raycast(p, new Vector2(p.x, grid.WorldMaxY), out _)) return false;
            }
            return true;
        }

        // Prefer two converging routes. Search shorter, clear lanes on crowded maps.
        private static Vector2[] Patrols(TerrainGrid grid, int count, Rect view, Vector2 player, Vector2 enemy)
        {
            var ends = new List<Vector2>();
            float top = Mathf.Min(view.yMax - view.height * .18f, grid.WorldMaxY + 2.8f);
            float bottom = view.yMin + view.height * .32f;
            float left = Mathf.Max(grid.WorldMinX, view.xMin + view.width * .12f);
            float right = Mathf.Min(grid.WorldMaxX, view.xMax - view.width * .14f);
            float mid = (left + right) * .5f;

            bool Open(Vector2 p, int phase)
            {
                if (p.x < left || p.x > right || p.y < bottom || p.y > top ||
                    Vector2.Distance(p,player) < 1.55f || Vector2.Distance(p,enemy) < 1.55f) return false;
                for (int k=phase; k<ends.Count; k+=2)
                    if (Vector2.Distance(ends[k],p)<1.42f) return false;
                return Clear(grid,p,.74f,.39f);
            }

            bool Route(Vector2 p, Vector2 q)
            {
                if (!Open(p,0) || !Open(q,1) || grid.Raycast(p,q,out _)) return false;
                int samples = Mathf.CeilToInt(Vector2.Distance(p,q) / .4f);
                for (int j = 1; j < samples; j++)
                    if (!Clear(grid, Vector2.Lerp(p,q,(float)j / samples),.74f,.39f)) return false;
                ends.Add(p);
                ends.Add(q);
                return true;
            }

            float[] lanes = { .29f,.71f,.08f,.92f,.5f };
            for (int i=0;i<count;i++)
            {
                float preferred = Mathf.Lerp(left,right,lanes[i]);
                float start = top - (i < 2 ? 0 : i == 4 ? 1.95f : .95f);
                bool found = false;
                for (float y=start; y>=bottom && !found; y-=.65f)
                {
                    var p = new Vector2(preferred,y);
                    if (i<2) found = Route(p,new Vector2(mid+(i==0 ? -.76f : .76f),y));
                    else found = Route(p,p+new Vector2(i==4 ? .65f : 0,-1.45f));
                }
                for (float y=top; y>=bottom && !found; y-=.55f)
                for (float x=left; x<=right && !found; x+=.58f)
                {
                    var p = new Vector2(x,y);
                    found = Route(p,p+Vector2.down) || Route(p,p+Vector2.right);
                }
                if (!found) return null;
            }
            return ends.ToArray();
        }

        private static bool Clear(TerrainGrid grid, Vector2 p, float w, float h)
        {
            for (float dx = -w; dx <= w; dx += .16f)
                if (grid.Raycast(p + new Vector2(dx,-h),p + new Vector2(dx,h),out _)) return false;
            return true;
        }
    }
}
