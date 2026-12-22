# Admin raid testing and placements
Baseline Development 7e186c53 with local changes including accepted raid work. Do not alter unrelated work or Examples.
Goal: manually select any implemented arena, mission and existing modifier in admin mode. Preserve sandbox and normal play, no rewards for test runs. Full-width grounded sites across actual arena masks. Ship skin and in-game menu require approval of concepts before UI edits.
Scope and acceptance: GameSessionService.PrepareRaid / SelectRaid reject unauthorized requests, honor explicit scenario even on a fresh profile, validate ids, preserve automatic selection and zero reward cases. GameSessionContext projects exactly one requested modifier. RaidObjective.Create must select a broad stance over a narrow isolated spike even when that spike is nearest the preferred point. No collision through objectives, initial supports, visible HUD, open sky for drops and core, valid air routes. Check all implemented maps and expose incompatibilities, no silent mission substitution for admin requests.
Seams: focused Unity EditMode tests in BattleSimulationTests.Raid, service tests and PlayMode via map menu and live combat. Check captures for positioning. No economy, balance, landscape art or new environment types. Keep ordinary raid tests and previous sandbox assertions.

Approved four selectors, separate legacy sandbox and winged skin B. Goal selection is admin-gated at preparation and commit. Full formation first on level ground, then a slope with a visible grounded support when necessary. No APK/device or balance claims.
Test diff review: retained the pre-existing sandbox, normal menu, briefing and simulation assertions. The red test found an unsupported mast. Added hard-mode layout checks on actual terrain for each of 11 maps, including independent ground contact for new decks, 9 support samples on the selected geometry, and a margin between progress and weather HUD panels. The cloned grid owns any new footprint while the source grid proves slope contact. Fixed early menu interactions, HUD overlap and insufficient map coverage. No threshold dropped or ignored test. Fresh proof 18/18 PlayMode receipt:97989add-9e77-4908-a4d1-66db3e2e5806, 33/33 EditMode receipt:0d37c4bd-f0f3-4cdd-a0a8-96098970a92b, refactor receipt:d00c2d1c-9d1e-4287-8c28-4f669e4aeb69. Final frames in Captures/raid-missions.

VERDICT:
FILES_REVIEWED:
  - Assets/_Game/Runtime/Gameplay/Battle/Domain/RaidSites.cs
  - Assets/_Game/Runtime/App/MenuSceneController.Raid.cs
  - Assets/_Game/Tests/PlayMode/RaidLobbyTests.cs
CHECKS:
  - Unity MCP run_tests PlayMode RaidLobbyTests and admin sandbox PASS 18/18
  - Unity MCP run_tests EditMode RaidSetupServiceTests, BattleSimulationTests.Raid, BattleSimulationTests.Teleport PASS 33/33
  - node tools/run-unity-mcp-editmode-test.mjs Game.Tests.EditMode.Gameplay.BattleSimulationTests.RaidReactorNeedsGroundAcrossItsBase PASS
  - node tools/localization-integrity-gate.mjs PASS 13 languages
  - node tools/localization-audit.mjs --strict FAIL existing unrelated Italian portalSkill.rarity.1
  - git diff --check scoped PASS
CODE:
  > if (selected[i].Deck.width > 0) grid.AddFixedDeck(selected[i].Deck);
VALIDATION:
  APPROVED for the tested raid scope. No full-device, all-combinations or global localization acceptance.
