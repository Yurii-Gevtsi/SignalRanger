# toxic-rain-a2-unity

Development already had pending changes including previous weather modules. No reset or pull. Compared the current behavior with the pre-change route test. The graph initially lacked the fire rain partial, so call sites were checked directly.

- GameSessionService, GameSessionContext, BattleSceneController.Arena and Hud, IBattleHud, BattleHudView.Frost register mutual exclusion, sector gating, normal raid draw and the manual admin switch.
- BattleSimulation.FireRain owns shared surface sampling and separate clocks. Damage, Weapons and StatusEffects implement fire removal, repair, independent weapon and weather durations, and one end-of-turn tick. WalkReachabilityScanner and BotPositionPlanner avoid poisoned walks and landings.
- ElementalSurfaceVisual draws forecasts, showers, pools and vapor. SurfaceFireVisual skips toxin. FighterExposureVisual, FighterExposure.shader, BattleCombatText and BattleUnitView share tint, bubbles and the radiation marker.
- BattleSimulationTests.ToxicRain and FrostBattleTests exercise simulation and gameplay. The project route receipt covers manual-vs-normal selection. Design record in docs/design/raid-toxic-rain.md.
- No changes to localization or saves, no new raster files in Assets.
