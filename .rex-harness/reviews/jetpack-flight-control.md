# Jetpack flight control acceptance

Fixed point `ca6417af3d80ab98f09088ffdf028e5d2e874cbc`. Scoped working-tree diff includes the wearable call in `BattleSceneController.UnitVisuals.cs`, its forwarding parameter in `BattleUnitView.cs`, the pre-existing untracked `RoundFighterRig.cs` and the new `boost_control.png` with its Unity importer. The task baseline is the pre-edit rig and the live frames retained in `Temp/jetpack-control-red-evidence`. The final rig SHA-256 is `D5C756DCB3DADD390D21DD511DA3CDE0B1279C05DD427F12D833763943D76310`.

## Standards

No findings in the scoped diff. The existing wearable path controls sprite visibility and the unit rig owns both the mount and the stock paw. When the control is absent, the placement and scale restore from the idle hand pose. A 384 × 249 RGBA texture has zero-alpha borders and uses the neighboring runtime texture import profile. Whitespace and UTF-8 checks passed.

## Spec

No findings against the approved control and grip in `docs/design/weapon-range-audit-2026-11-20.md`. Frames `0006.jpg` and `0013.jpg` show correct facing, a connected L arm, the original paw over the grip, a clear buckle and a hidden tail. Frame `0023.jpg` and the gallery GIF show the flight pose and the thrust from the outlet. The same pixel oracle returned zero throttle and indicator pixels in both original views. The new views have 57 red and 34 cyan pixels per side. The receipt fixture path was reused for the verified before and after inputs. The full before and after sequences remain separate. Live visual QA used the raccoon.

Verdict: pass. Evidence is the gameplay screenshot and GIF in `Captures/accepted-arsenal-skins-2026-11-25/weapon.boost` and receipt `d9b43844-6100-4646-8bd7-de60fad731a0`.
