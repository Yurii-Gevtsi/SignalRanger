# Flamethrower surface reaction review

API compatibility scope, reviewed in the implementation session. The scoped diff is `BattleSimulation.Damage.cs`, `BattleSimulation.Weapons.cs`, `BattleSimulation.StatusEffects.cs`, `SurfaceFireVisual.cs`, `MoltenFlow.shader` and the corresponding audit and smoke cases. The working-tree baseline is the retained fight in `Logs/flamethrower-before` and the original gallery clip. No separate reviewer was dispatched.

## Compatibility

`IsUnitLavaBurning` still exposes the live elemental and legacy burn states, independent of the body renderer. `GetBurnContactCount` hides the flamethrower-specific attack ID from presentation and continues to emit contacts for the shared no-attack-ID fire sources. The new ground-contact path requires an armed stream puddle already on terrain, a grounded unit and an unobstructed feet contact. Its impulse makes the motor airborne immediately, so overlapping puddles cannot launch the same unit repeatedly before the next landing. Airborne drops use the existing point damage check. Existing turn-based fire states and terrain erosion retain their owners.

## Acceptance

The approved scenario in `docs/design/weapon-range-audit-2026-11-20.md` is visible in the new battle GIF on the light scout. The live audit observed two hops, 22 damage, 5,770 removed terrain cells and no body flame contacts. The frame probe observed distinct flame silhouettes in 29 of 29 mid-shot samples. Both campaign and boss Play Mode cases passed in `Logs/flamethrower-playmode.xml`. The runtime texture is an existing asset, and the shader change selects an additional band in the existing shared mesh.

Severity: no in-scope release-blocking finding. No additional correction is required for the observed scope.

## Standards

Scoped working-tree review against `ca6417af3d80ab98f09088ffdf028e5d2e874cbc` and the pre-edit battle capture. Reviewed the added feet contact, per-drop visual and revised public battle cases. The ground-contact change uses the existing motor, damage calculation and terrain grid. The renderer continues to reuse the existing mesh, atlas and residue logic. The verification copy matched the edited sources by SHA-256. Whitespace and UTF-8 checks passed. No standards findings within the scoped change.

## Spec

The live recording shows the updated nozzle effect, burning ground during and after discharge, two hops by the light scout and a drop from 100 to 78 HP. The ground contact audit detects terrain removal and no body fire status sprites from the flamethrower. The updated campaign and boss checks also assert that the elemental status is applied, health falls, terrain erodes and the target hops after landing. No spec findings within the scoped change.
