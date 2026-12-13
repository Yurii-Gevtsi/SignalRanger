using System;
using System.Collections.Generic;

namespace Game.Data.Progression
{
    /// <summary>The four upgradeable parts every droid is assembled from.</summary>
    public enum DroidPartKind
    {
        Head = 0,
        Body = 1,
        Chassis = 2,
        Booster = 3
    }

    public enum DroidStatKind
    {
        Shield = 0,
        Armor = 1,
        Durability = 2,
        Speed = 3,
        FlightTime = 4
    }

    /// <summary>A stat that grows linearly with the level of the part that owns it.</summary>
    public readonly struct DroidStatCurve
    {
        public DroidStatCurve(DroidStatKind stat, float baseValue, float perLevel)
        {
            Stat = stat;
            BaseValue = baseValue;
            PerLevel = perLevel;
        }

        public DroidStatKind Stat { get; }
        public float BaseValue { get; }
        public float PerLevel { get; }

        public float Evaluate(int level)
        {
            return BaseValue + PerLevel * (Math.Max(1, level) - 1);
        }
    }

    public sealed class DroidPartDefinition
    {
        private static readonly DroidStatCurve[] NoStats = Array.Empty<DroidStatCurve>();

        private DroidPartDefinition(DroidPartKind kind, bool isAvailable, string iconResource,
            DroidStatCurve[] stats)
        {
            Kind = kind;
            IsAvailable = isAvailable;
            IconResource = iconResource ?? string.Empty;
            Stats = stats ?? NoStats;
        }

        public DroidPartKind Kind { get; }

        /// <summary>False when the droid has no such part (it cannot be upgraded or shown).</summary>
        public bool IsAvailable { get; }

        public string IconResource { get; }
        public IReadOnlyList<DroidStatCurve> Stats { get; }

        public static DroidPartDefinition Available(DroidPartKind kind, string iconResource,
            params DroidStatCurve[] stats)
        {
            return new DroidPartDefinition(kind, true, iconResource, stats);
        }

        public static DroidPartDefinition Missing(DroidPartKind kind)
        {
            return new DroidPartDefinition(kind, false, string.Empty, NoStats);
        }

        public bool TryGetCurve(DroidStatKind stat, out DroidStatCurve curve)
        {
            for (var i = 0; i < Stats.Count; i++)
            {
                if (Stats[i].Stat == stat)
                {
                    curve = Stats[i];
                    return true;
                }
            }

            curve = default;
            return false;
        }
    }

    public sealed class DroidDefinition
    {
        private readonly DroidPartDefinition[] _parts;

        public DroidDefinition(string id, string nameKey, string descriptionKey, string previewResource,
            DroidPartDefinition head, DroidPartDefinition body, DroidPartDefinition chassis,
            DroidPartDefinition booster)
        {
            Id = id;
            NameKey = nameKey;
            DescriptionKey = descriptionKey;
            PreviewResource = previewResource;
            _parts = new[] { head, body, chassis, booster };
        }

        public string Id { get; }
        public string NameKey { get; }
        public string DescriptionKey { get; }
        public string PreviewResource { get; }

        public DroidPartDefinition GetPart(DroidPartKind kind)
        {
            return _parts[(int)kind];
        }
    }

    /// <summary>
    /// Static droid catalog: at most five droids, each assembled from head, body, chassis and
    /// booster parts whose levels raise the droid's stats. Only the starter droid is owned at
    /// the beginning; the others are shown locked until an unlock path exists.
    /// </summary>
    public static class DroidCatalog
    {
        public const int MaxPartLevel = 10;
        public const string StarterDroidId = "droid.01";
        private const string ArtRoot = "UI/Generated/Droids/";

        private static readonly DroidDefinition[] Droids =
        {
            // The battle droid: a helmet on a hover platform. It only has a body and a chassis.
            new DroidDefinition("droid.01", "droid.01.name", "droid.01.description", ArtRoot + "droid_01_preview",
                DroidPartDefinition.Missing(DroidPartKind.Head),
                DroidPartDefinition.Available(DroidPartKind.Body, ArtRoot + "droid_01_body",
                    new DroidStatCurve(DroidStatKind.Durability, 100f, 10f)),
                DroidPartDefinition.Available(DroidPartKind.Chassis, ArtRoot + "droid_01_chassis",
                    new DroidStatCurve(DroidStatKind.Speed, 50f, 3f)),
                DroidPartDefinition.Missing(DroidPartKind.Booster)),
            new DroidDefinition("droid.02", "droid.02.name", "droid.02.description", ArtRoot + "droid_02_preview",
                DroidPartDefinition.Available(DroidPartKind.Head, ArtRoot + "droid_02_head",
                    new DroidStatCurve(DroidStatKind.Shield, 40f, 4f),
                    new DroidStatCurve(DroidStatKind.Armor, 20f, 1.5f)),
                DroidPartDefinition.Available(DroidPartKind.Body, ArtRoot + "droid_02_body",
                    new DroidStatCurve(DroidStatKind.Durability, 150f, 14f)),
                DroidPartDefinition.Available(DroidPartKind.Chassis, ArtRoot + "droid_02_chassis",
                    new DroidStatCurve(DroidStatKind.Speed, 40f, 2.5f)),
                DroidPartDefinition.Available(DroidPartKind.Booster, ArtRoot + "droid_02_booster",
                    new DroidStatCurve(DroidStatKind.FlightTime, 2f, 0.2f))),
            new DroidDefinition("droid.03", "droid.03.name", "droid.03.description", ArtRoot + "droid_03_preview",
                DroidPartDefinition.Available(DroidPartKind.Head, ArtRoot + "droid_03_head",
                    new DroidStatCurve(DroidStatKind.Shield, 30f, 3f),
                    new DroidStatCurve(DroidStatKind.Armor, 15f, 1f)),
                DroidPartDefinition.Available(DroidPartKind.Body, ArtRoot + "droid_03_body",
                    new DroidStatCurve(DroidStatKind.Durability, 110f, 10f)),
                DroidPartDefinition.Available(DroidPartKind.Chassis, ArtRoot + "droid_03_chassis",
                    new DroidStatCurve(DroidStatKind.Speed, 70f, 4f)),
                DroidPartDefinition.Available(DroidPartKind.Booster, ArtRoot + "droid_03_booster",
                    new DroidStatCurve(DroidStatKind.FlightTime, 2.5f, 0.25f))),
            new DroidDefinition("droid.04", "droid.04.name", "droid.04.description", ArtRoot + "droid_04_preview",
                DroidPartDefinition.Available(DroidPartKind.Head, ArtRoot + "droid_04_head",
                    new DroidStatCurve(DroidStatKind.Shield, 25f, 3f),
                    new DroidStatCurve(DroidStatKind.Armor, 30f, 2f)),
                DroidPartDefinition.Available(DroidPartKind.Body, ArtRoot + "droid_04_body",
                    new DroidStatCurve(DroidStatKind.Durability, 130f, 12f)),
                DroidPartDefinition.Available(DroidPartKind.Chassis, ArtRoot + "droid_04_chassis",
                    new DroidStatCurve(DroidStatKind.Speed, 55f, 3f)),
                DroidPartDefinition.Available(DroidPartKind.Booster, ArtRoot + "droid_04_booster",
                    new DroidStatCurve(DroidStatKind.FlightTime, 1.5f, 0.15f))),
            new DroidDefinition("droid.05", "droid.05.name", "droid.05.description", ArtRoot + "droid_05_preview",
                DroidPartDefinition.Available(DroidPartKind.Head, ArtRoot + "droid_05_head",
                    new DroidStatCurve(DroidStatKind.Shield, 50f, 5f),
                    new DroidStatCurve(DroidStatKind.Armor, 10f, 1f)),
                DroidPartDefinition.Available(DroidPartKind.Body, ArtRoot + "droid_05_body",
                    new DroidStatCurve(DroidStatKind.Durability, 90f, 8f)),
                DroidPartDefinition.Available(DroidPartKind.Chassis, ArtRoot + "droid_05_chassis",
                    new DroidStatCurve(DroidStatKind.Speed, 60f, 3.5f)),
                DroidPartDefinition.Available(DroidPartKind.Booster, ArtRoot + "droid_05_booster",
                    new DroidStatCurve(DroidStatKind.FlightTime, 4f, 0.4f)))
        };

        private static float[] _statCaps;

        public static IReadOnlyList<DroidDefinition> All => Droids;

        public static bool TryGet(string droidId, out DroidDefinition droid)
        {
            for (var i = 0; i < Droids.Length; i++)
            {
                if (string.Equals(Droids[i].Id, droidId, StringComparison.Ordinal))
                {
                    droid = Droids[i];
                    return true;
                }
            }

            droid = null;
            return false;
        }

        /// <summary>Value of one stat for a part at a level; 0 when the part does not carry the stat.</summary>
        public static float EvaluatePartStat(DroidDefinition droid, DroidPartKind kind, int level, DroidStatKind stat)
        {
            var part = droid?.GetPart(kind);
            return part != null && part.IsAvailable && part.TryGetCurve(stat, out var curve)
                ? curve.Evaluate(ClampLevel(level))
                : 0f;
        }

        /// <summary>Sum of one stat over every part of the droid, given each part's current level.</summary>
        public static float EvaluateDroidStat(DroidDefinition droid, Func<DroidPartKind, int> levelOf, DroidStatKind stat)
        {
            var total = 0f;
            for (var part = DroidPartKind.Head; part <= DroidPartKind.Booster; part++)
            {
                total += EvaluatePartStat(droid, part, levelOf(part), stat);
            }

            return total;
        }

        /// <summary>Highest value any droid can reach for the stat; the full length of its stat bar.</summary>
        public static float GetStatCap(DroidStatKind stat)
        {
            if (_statCaps == null)
            {
                var caps = new float[Enum.GetValues(typeof(DroidStatKind)).Length];
                for (var i = 0; i < Droids.Length; i++)
                {
                    foreach (DroidStatKind kind in Enum.GetValues(typeof(DroidStatKind)))
                    {
                        caps[(int)kind] = Math.Max(caps[(int)kind],
                            EvaluateDroidStat(Droids[i], _ => MaxPartLevel, kind));
                    }
                }

                _statCaps = caps;
            }

            return _statCaps[(int)stat];
        }

        public static int ClampLevel(int level)
        {
            return level < 1 ? 1 : level > MaxPartLevel ? MaxPartLevel : level;
        }
    }
}
