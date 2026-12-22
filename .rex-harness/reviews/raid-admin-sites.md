# Raid admin and objective sites · 22 December 2026
Kind rex.standards-spec-review.v1

Fixed point 7e186c533443a0f2d090458487b8e35469b77206 on Development per work item raid-admin-sites-dec22. HEAD unchanged, commit-only three-dot diff and log empty. Nonempty local diff ref git diff 7e186c53 -- Assets/_Game/Runtime/App/GameSessionService.cs Assets/_Game/Runtime/App/MenuSceneController.Raid.cs Assets/_Game/Runtime/Core/GameSessionContext.cs Assets/_Game/Runtime/Gameplay/Battle/Assembly/BattleSceneController.Camera.cs Assets/_Game/Runtime/Gameplay/Battle/Terrain/TerrainGrid.cs Assets/_Game/Tests/PlayMode/RaidLobbyTests.cs. Review also covers the related untracked sites, views, mission rules, asset and targeted tests. Excludes unrelated pre-existing work.

## Standards
AGENTS.md and docs/design/ui-visual-standard.md. GameSessionService enforces access, RaidSetupService supplies configuration, RaidSites places complete sets, collision reads the same deck bounds presented by RaidObjectiveView. Shared hunt resource and existing platform. No new hardcoded player text. JSON integrity passes for all 13 languages. Prior Italian portalSkill.rarity.1 outside scope. No hard findings. No actionable findings for mysterious name, duplicated code, feature envy, data clumps, primitive obsession, repeated switches, shotgun surgery, divergent change, speculative generality, message chains, middle man or refused bequest.

## Spec
Source user approvals and docs/design/raid-and-pvp-battle-modes.md section on testing, docs/design/raid-pve-lobby-ui.md. Checked four selectors, legacy free test, baseline menu, fresh admin profile, revoked access, no award or activity on exercise, one explicit effect, skin B in menu, briefing and flight. Tested 11 real map starts and 44 hard layout probes including nine support points, deck contact and HUD clearance. Found and resolved HUD conflict with non-wind indicators in RaidObjectiveView. No outstanding spec findings. Geometry does not prove all possible routes after craters or balance. Editor memory only.

Evidence .rex-harness/testing/raid-admin-sites.md and Captures/raid-missions/admin.png, air-hunt.gif, landing.png, relay.png, tech.png. Final runs 18/18 PlayMode and 33/33 EditMode. All 11 linked captures decode. Temporary frames removed.
Standards 0 outstanding. Spec 0 outstanding. Verdict PASS for the bounded working tree review.
