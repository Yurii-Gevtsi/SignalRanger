# Unit burn contact loops

Show the approved steady flame on first contact and through the first affected turn, then cut directly to smolder at the same attachments until the existing status expires. Stronger fire can light more sites. Preserve all combat damage, weapon behavior, timing and other overlays.

Oracle: enter the first campaign mission through the menu, select and fire the fire gun, observe a damaged target carrying a changing flame sprite, advance the target turn and observe animated smoke at the same sites, then verify removal. Record consecutive game-camera frames. The public rendering seam is the live target's enabled SpriteRenderers and their atlas/frame plus world positions. Existing simulation tests cover friendly and enemy elemental damage and expiry.

2026-11-20 implementation and evidence
* BattleSimulation reports contact count from existing fire tick damage and switches the visual phase on the first carrier turn tick. Radial and stream hits supply the horizontal contact offset.
* BattleUnitView replaces the single lava overlay with shared atlas frames. BurnContactVisual attaches up to three sites to sprite geometry, mirrors the local point with its carrier and animates the two phases around the same pivot.
* Baseline campaign hit showed zero approved flame frames. The revised campaign and boss-tab scenarios passed animation, fixed-site transition and expiry assertions. Isolated test opponents are placed within stream range. Each 8.8 second GIF was encoded from 176 consecutive battle-camera captures at 20 FPS. Matching adjacent frames share a GIF delay.
* Unity results: Logs/burn-contact-campaign-boss.xml. Evidence: Captures/pve-fire/campaign-burn-contacts.gif and Captures/pve-fire/hunter-burn-contacts.gif.

Test review: the baseline used the same campaign route and weapon hit. The final fixture additionally tracks the changing atlas frames of one particular renderer and exercises the boss route. Status expiry, sprite attachment across the cut, and the successful hit assertions remain active. A separate campaign rerun passed its assertions before a Unity import-worker shutdown crash. A subsequent complete run returned exit code 0.

Acceptance review against working tree at ca6417af3d80ab98f09088ffdf028e5d2e874cbc, limited to the burn contact renderer, its view and status inputs, two imported atlases and the new PlayMode scenarios.

Standards. The presentation consumes existing simulation damage and turn expiry. Both atlases are shared across units. Outline sampling runs when binding an attachment. Sprite animation does not modify combat state. Scoped review found no acceptance blocker.

Specification. Steady looping flame, direct same-site smoke switch, count scaled from damage, and cleanup after the status ends were observed on the campaign and boss routes. The PNGs match the approved art byte for byte. Allied units share the same unfiltered unit presentation loop. Allied and device-specific rendering were not separately captured.

The isolated campaign reruns exited successfully after the one editor teardown crash. See the two passing cases in Logs/burn-contact-campaign-boss.xml and both GIFs in Captures/pve-fire.
