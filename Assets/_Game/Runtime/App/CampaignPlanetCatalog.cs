using System;
using System.Linq;
using Game.Core.Localization;
using UnityEngine;

namespace Game.App
{
    /// <summary>
    /// The planets of the campaign map and the mission chapter each one owns. Shared so
    /// the map, the loading screen and anything else naming a planet agree - a planet is
    /// identified by its chapter, never by a position in the mission list.
    /// </summary>
    public static class CampaignPlanetCatalog
    {
        /// <summary>
        /// Colour identifies the planet rather than its state; an empty chapter id marks
        /// a planet held for future content.
        /// </summary>
        public readonly struct Planet
        {
            public Planet(string mapResource, Vector2 position, string chapterId, string localizationKey, string arenaId)
            {
                MapResource = mapResource;
                Position = position;
                ChapterId = chapterId;
                LocalizationKey = localizationKey;
                ArenaId = string.IsNullOrWhiteSpace(arenaId) ? throw new ArgumentException("Planet requires an arena.", nameof(arenaId)) : arenaId;
            }

            public string MapResource { get; }

            /// <summary>Local position inside the open cluster's node.</summary>
            public Vector2 Position { get; }
            public string ChapterId { get; }
            public string LocalizationKey { get; }
            public string ArenaId { get; }
        }

        public readonly struct Sector
        {
            public Sector(string backgroundResource, string localizationKey, Planet[] planets, params Vector2[] constellation)
            {
                if (constellation.Length != 0 && constellation.Length != planets.Length)
                    throw new ArgumentException("A constellation needs one position per planet.", nameof(constellation));
                BackgroundResource = backgroundResource;
                LocalizationKey = localizationKey;
                Planets = planets;
                Constellation = constellation;
            }

            public string BackgroundResource { get; }
            public string LocalizationKey { get; }
            public Planet[] Planets { get; }
            public Vector2[] Constellation { get; }
        }

        public static readonly Sector[] Sectors =
        {
            new("campaign_sector_01_background", "campaign.sector.1", new[]
            {
                new Planet("atlas_planet_kerion", new Vector2(-390f, 60f), "chapter.basics", "campaign.planet.kerion", "arena.training-meadow"),
                new Planet("atlas_planet_valtara", new Vector2(-130f, -70f), "chapter.tactical-tools", "campaign.planet.valtara", "arena.bones"),
                new Planet("atlas_planet_reliktis", new Vector2(150f, 50f), "chapter.city", "campaign.planet.reliktis", "arena.monument"),
                new Planet("atlas_planet_zhyvolis", new Vector2(410f, -70f), "chapter.grib", "campaign.planet.zhyvolis", "arena.forest"),
                new Planet("atlas_planet_skelomist", new Vector2(-130f, -70f), string.Empty, "campaign.planet.skelomist", "arena.desert-sci-fi")
            }, new Vector2(-478, 150), new Vector2(-252, -145), new Vector2(-6, 207),
               new Vector2(237, -148), new Vector2(460, 129)),
            new("SectorView/storm_frontier_sky", "campaign.sector.2", new[]
            {
                new Planet("atlas_planet_atolia", new Vector2(-390f, 60f), "chapter.laguna", "campaign.planet.atolia", "arena.laguna"),
                new Planet("atlas_planet_reliktis", new Vector2(-130f, -70f), "chapter.monument", "campaign.planet.reliktis", "arena.monument"),
                new Planet("atlas_planet_abyssa", new Vector2(150f, 50f), "chapter.kraken", "campaign.planet.abyssa", "arena.kraken"),
                new Planet("atlas_planet_lianora", new Vector2(410f, -70f), "chapter.vines", "campaign.planet.lianora", "arena.vines"),
                new Planet("atlas_planet_mechanis", new Vector2(-390f, 60f), "chapter.robots", "campaign.planet.mechanis", "arena.robots"),
                new Planet("atlas_planet_viaduka", new Vector2(150f, 50f), string.Empty, "campaign.planet.viaduka", "arena.city"),
                new Planet("atlas_planet_mycelia", new Vector2(410f, -70f), string.Empty, "campaign.planet.mycelia", "arena.grib")
            }, new Vector2(-490, -102), new Vector2(-406, 208), new Vector2(-97, 219),
               new Vector2(110, 24), new Vector2(-130, -170), new Vector2(462, -145), new Vector2(370, 217))
        };

        public static readonly Planet[] Planets = Sectors.SelectMany(sector => sector.Planets)
            .Where(planet => !string.IsNullOrEmpty(planet.ChapterId)).ToArray();

        // Previews extend the atlas without advertising planets or missions that have not shipped.
        public static readonly Sector[] AtlasSectors = Sectors.Concat(new[] {
            new Sector(null, "campaign.sector.3", Array.Empty<Planet>()),
            new Sector(null, "campaign.sector.4", Array.Empty<Planet>()),
            new Sector(null, "campaign.sector.5", Array.Empty<Planet>()),
            new Sector(null, "campaign.sector.6", Array.Empty<Planet>()),
            new Sector(null, "campaign.sector.7", Array.Empty<Planet>()),
            new Sector(null, "campaign.sector.8", Array.Empty<Planet>())
        }).ToArray();

        /// <summary>Planet owning a chapter, or an empty string when nothing claims it.</summary>
        public static string GetPlanetName(string chapterId)
        {
            if (string.IsNullOrWhiteSpace(chapterId))
            {
                return string.Empty;
            }

            for (var i = 0; i < Planets.Length; i++)
            {
                if (string.Equals(Planets[i].ChapterId, chapterId, StringComparison.Ordinal))
                {
                    return GameText.Localized(Planets[i].LocalizationKey, string.Empty);
                }
            }

            return string.Empty;
        }
    }
}
