using Game.Core;
using Game.Gameplay.Battle.Arenas;
using UnityEngine;

namespace Game.Gameplay.Battle.Visuals
{
    public static class BattleVisualThemeLibrary
    {
        private const string FirstArenaId = "arena.training-meadow";
        private const string DesertArenaId = "arena.desert-sci-fi";
        private const string ForestArenaId = "arena.forest";
        private const string LagunaArenaId = "arena.laguna";
        private const string AnimatedSkyBackgroundPrefab = "Visuals/Arenas/Backgrounds/Sky1/AnimatedSkyBackground";
        private const string BonesBackground = "Visuals/Arenas/Backgrounds/Bones/bones";
        private static readonly Color BonesArenaTint = new(0.84f, 0.84f, 0.84f, 1f);
        private static readonly Color ForestArenaTint = new(0.84f, 0.84f, 0.84f, 1f);
        private const string ForestBackground = "Visuals/Arenas/Backgrounds/Forest/forest";
        private const string CityBackground = "Visuals/Arenas/Backgrounds/City/city";
        private const string GribBackground = "Visuals/Arenas/Backgrounds/Grib/grib_new";
        private const string LagunaBackground = "Visuals/Arenas/Backgrounds/Laguna/laguna_new";
        private const string KrakenBackground = "Visuals/Arenas/Backgrounds/Kraken/kraken";
        private const string MonumentBackground = "Visuals/Arenas/Backgrounds/Monument/monument";
        private const string RobotsBackground = "Visuals/Arenas/Backgrounds/Robots/robots";
        private const string VinesBackground = "Visuals/Arenas/Backgrounds/Vines/vines";
        private const string PlayerCharacter = "";
        private const string OpponentCharacter = "";
        private const string PlayerRig = "Visuals/Characters/DroidRig";
        private const string OpponentRig = "Visuals/Characters/SigmaRig";
        // Frames are deliberately only about 30% larger than their terrain.
        // ResolveCameraFrame expands the short side for the actual device aspect.
        // Leave room for the enemy's health digits beside the fire button on 16:9 screens.
        private static readonly Rect DesertCameraFrame = Rect.MinMaxRect(-23.955f, -11.25f, 26.15f, 15.7f);
        // The authored canyon arena and animated sky share this offset. It places the
        // animated background root at Y = 2.0 on the current desert camera frame.
        private static readonly Vector2 DesertWorldOffset = new(0f, -1.225f);
        private static readonly Vector2 DesertContentOffset = DesertWorldOffset + Vector2.down * .68f;
        private static readonly Vector2 DesertArenaScale = new(1.37f, 1.37f);
        private static readonly Vector2 DesertArenaScalePivot = new(0f, DesertCameraFrame.yMin);
        private static readonly Rect ForestCameraFrame = Rect.MinMaxRect(-15.925f, -7.61f, 15.925f, 10.31f);
        private static readonly Rect SceneCameraFrame = Rect.MinMaxRect(-17.25f, -8.1f, 17.25f, 11.31f);
        // The imported training arena is intentionally left at its authored world scale.
        // This frame exposes the whole terrain at about 80% of a standard battle viewport.
        // The training PNG has transparent padding below its platform. Frame the
        // painted rock base while keeping the original overview size.
        private static readonly Rect TrainingCameraFrame = Rect.MinMaxRect(-26.2f, -7f, 26.2f, 17.43f);
        private static readonly Vector2 LagunaArenaContentOffset = new(0f, -150f / 256f);
        private static readonly Vector2 MonumentArenaContentOffset = new(0f, -200f / 256f);
        private static readonly Vector2 RobotsArenaContentOffset = new(0f, -50f / 256f);

        public static BattleVisualTheme ForArena(ArenaDefinition arena)
        {
            if (arena == null)
            {
                return null;
            }

            if (arena.ArenaId == DesertArenaId)
            {
                return new BattleVisualTheme(
                    default,
                    default,
                    PlayerCharacter,
                    OpponentCharacter,
                    new Vector2(0.18f, 0.18f),
                    new Vector2(0f, -0.08f),
                    true,
                    false,
                    playerSkinFacingDirectionX: 1,
                    opponentSkinFacingDirectionX: 1,
                    playerRigResourcePath: PlayerRig,
                    opponentRigResourcePath: OpponentRig,
                    backgroundPrefabResourcePath: AnimatedSkyBackgroundPrefab,
                    cameraFrame: DesertCameraFrame,
                    worldOffset: DesertWorldOffset,
                    arenaContentOffset: DesertContentOffset,
                    arenaScale: DesertArenaScale,
                    arenaScalePivot: DesertArenaScalePivot,
                    cameraTopPanAllowancePercent: 0.2f,
                    killZoneOffsetY: -DesertContentOffset.y,
                    killZoneAnimation: KillZoneAnimation.HazardPulse);
            }

            if (arena.ArenaId == ForestArenaId)
            {
                return new BattleVisualTheme(
                    StaticBackground(ForestBackground, ForestCameraFrame),
                    default,
                    PlayerCharacter,
                    OpponentCharacter,
                    new Vector2(0.18f, 0.18f),
                    new Vector2(0f, -0.08f),
                    true,
                    false,
                    playerSkinFacingDirectionX: 1,
                    opponentSkinFacingDirectionX: 1,
                    playerRigResourcePath: PlayerRig,
                    opponentRigResourcePath: OpponentRig,
                    cameraFrame: ForestCameraFrame,
                    arenaContentOffset: new Vector2(0f, -3.16f),
                    // The rebuilt Forest terrain extends lower than its authored
                    // camera frame. Keep its current artwork untouched, but let
                    // intermediate zoom levels pan down to the lower roots.
                    cameraBottomPanAllowance: 3.2f,
                    arenaTint: ForestArenaTint,
                    killZoneAnimation: KillZoneAnimation.HazardPulse);
            }

            if (arena.ArenaId == "arena.bones")
            {
                return StaticSceneTheme(BonesBackground, Vector2.down * .58f, arenaTint: BonesArenaTint,
                    killZoneAnimation: KillZoneAnimation.Water(new Color32(172, 246, 196, 255)));
            }

            if (arena.ArenaId == "arena.hunter")
            {
                return StaticSceneTheme("Visuals/Arenas/Backgrounds/Hunter/cloud_fleet", hasKillZone: false,
                    frame: Rect.MinMaxRect(-17.6f, -9.2f, 17.6f, 10.6f));
            }

            if (arena.ArenaId == "arena.salvage")
            {
                // The bottom row of the viewport cuts through the lower deck at master row 952.
                return StaticSceneTheme("Visuals/Arenas/Backgrounds/Salvage/ship_graveyard", hasKillZone: false,
                    frame: Rect.MinMaxRect(-16.55f, -5.875f, 16.55f, 7.625f), startAtFullFrame: true);
            }

            if (arena.ArenaId == GameSessionContext.QuarryMinerArenaId)
            {
                return StaticSceneTheme("Visuals/Arenas/Backgrounds/QuarryMiner/malachite_mine",
                    killZoneAnimation: KillZoneAnimation.HazardPulse,
                    frame: Rect.MinMaxRect(-16.6f, -8.2705078125f, 16.6f, 8.2705078125f), startAtFullFrame: true,
                    overlayLayers: new[] {
                        new BattleVisualLayer("Visuals/Arenas/Backgrounds/QuarryMiner/eastern_gallery_depth",
                            new Vector2(13.67578f, -.16699f), Vector2.one * 4.5f, -20)
                    });
            }

            var background = arena.ArenaId switch { "arena.city" => CityBackground, "arena.grib" => GribBackground, "arena.laguna" => LagunaBackground, _ => string.Empty };
            if (!string.IsNullOrEmpty(background))
            {
                var arenaContentOffset = arena.ArenaId == LagunaArenaId
                    ? LagunaArenaContentOffset
                    : Vector2.zero;
                return new BattleVisualTheme(
                    StaticBackground(background, SceneCameraFrame),
                    default,
                    PlayerCharacter,
                    OpponentCharacter,
                    new Vector2(0.18f, 0.18f),
                    new Vector2(0f, -0.08f),
                    true,
                    false,
                    playerRigResourcePath: PlayerRig,
                    opponentRigResourcePath: OpponentRig,
                    cameraFrame: SceneCameraFrame,
                    arenaContentOffset: arenaContentOffset,
                    hasKillZone: arena.ArenaId != "arena.grib",
                    killZoneAnimation: arena.ArenaId == LagunaArenaId
                        ? KillZoneAnimation.Water(new Color32(148, 253, 221, 255))
                        : arena.ArenaId == "arena.city" ? KillZoneAnimation.HazardPulse : null);
            }

            if (arena.ArenaId == "arena.vines")
            {
                return StaticSceneTheme(VinesBackground, hasKillZone: false);
            }

            if (arena.ArenaId == "arena.monument")
            {
                return StaticSceneTheme(MonumentBackground, MonumentArenaContentOffset,
                    killZoneAnimation: KillZoneAnimation.HazardPulse);
            }

            if (arena.ArenaId == "arena.robots")
            {
                return StaticSceneTheme(RobotsBackground, RobotsArenaContentOffset,
                    killZoneAnimation: KillZoneAnimation.HazardPulse);
            }

            if (arena.ArenaId == "arena.kraken")
            {
                return StaticSceneTheme(KrakenBackground,
                    killZoneAnimation: KillZoneAnimation.Water(new Color32(157, 218, 255, 255)));
            }

            if (arena.ArenaId != FirstArenaId)
            {
                return null;
            }

            return new BattleVisualTheme(
                default,
                default,
                PlayerCharacter,
                OpponentCharacter,
                new Vector2(0.18f, 0.18f),
                new Vector2(0f, -0.08f),
                true,
                false,
                playerSkinFacingDirectionX: 1,
                opponentSkinFacingDirectionX: 1,
                    playerRigResourcePath: PlayerRig,
                    opponentRigResourcePath: OpponentRig,
                    backgroundPrefabResourcePath: AnimatedSkyBackgroundPrefab,
                    cameraFrame: TrainingCameraFrame,
                    killZoneOffsetY: -0.55f,
                    killZoneAnimation: KillZoneAnimation.HazardPulse);
        }

        private static BattleVisualLayer StaticBackground(string resourcePath, Rect frame)
        {
            return new BattleVisualLayer(resourcePath, frame.center, Vector2.one, -30);
        }

        private static BattleVisualTheme StaticSceneTheme(
            string backgroundResource,
            Vector2? arenaContentOffset = null,
            bool hasKillZone = true,
            Color? arenaTint = null,
            Rect? frame = null,
            bool startAtFullFrame = false,
            BattleVisualLayer[] overlayLayers = null,
            KillZoneAnimation killZoneAnimation = null)
        {
            var cameraFrame = frame ?? SceneCameraFrame;
            return new BattleVisualTheme(
                StaticBackground(backgroundResource, cameraFrame),
                default,
                PlayerCharacter,
                OpponentCharacter,
                new Vector2(0.18f, 0.18f),
                new Vector2(0f, -0.08f),
                true,
                false,
                playerRigResourcePath: PlayerRig,
                opponentRigResourcePath: OpponentRig,
                overlayLayers: overlayLayers,
                cameraFrame: cameraFrame,
                arenaContentOffset: arenaContentOffset,
                hasKillZone: hasKillZone,
                arenaTint: arenaTint,
                startAtFullFrame: startAtFullFrame,
                killZoneAnimation: killZoneAnimation);
        }
    }
}
