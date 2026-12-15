# Crew equipment completion

## Outcome

Complete the approved crew and equipment flow for all hired fighters, preserving existing player progress and the dungeon equipment experience. The selected fighter must be identifiable in the fitting screen, independently equip owned items, and retain the selection after closing and reopening the game. Equipped items and their stated effects must be represented in the applicable battle context.

## Scope and constraints

- Preserve the existing shared ownership and currencies unless an existing approved design explicitly specifies otherwise.
- Preserve the raccoon's existing equipped items when extending saved data.
- Fit and verify equipment on each species; do not simply enable a raccoon-only preview for another fighter.
- Preserve the dungeon weapon and its existing behavior. Ordinary battle excludes the dungeon sword.
- Avoid inventing unsupported multiplayer or competitive advantages. Keep the existing mechanics and their displayed descriptions consistent.
- Skill-card presentation, the inventory screen and crew lounge are also to be checked against the three original conversations; this record focuses on the confirmed cross-fighter equipment gap.

## Independent acceptance and test seams

1. Through the crew lounge, open each hired fighter's profile and fitting screen; the chosen fighter and its equipped items are visible. Capture the actual game screens.
2. Equip owned items on two different fighters, switch between them and reload the save. Each fighter retains its own equipment; the pre-existing raccoon save remains intact. Exercise save serialization and the public UI flow.
3. Enter the applicable battle through the normal player path. The selected fighter's equipped items and stated effects are present. Record an in-game GIF for dynamic behavior and test combat effects through battle domain entry points.
4. The dungeon still uses its correct equipment, weapon and stats. Exercise the existing dungeon gameplay tests and player path.
5. All selection, purchase and save failures preserve prior equipment and balances. Exercise the wardrobe and save-service public contracts.

## Current evidence and status

- `MenuSceneController.Crew.cs` explicitly permits equipment only for the raccoon.
- `MenuSceneController.CrewGear.cs` constructs a raccoon preview and uses the single Portal wardrobe.
- The existing worktree contains extensive uncommitted changes, which must be preserved. No gameplay implementation in this work item has yet been made or verified.
- `CrewLoungeTests.MainPortraitOpensCrewAndBackReturnsToBridge` now asserts that a hired golem can open equipment. The Unity PlayMode run failed at that assertion: the button was not interactable. This is an intentional failing regression test pending implementation.
- Rex work item `crew-gear-completion-20261123` is at the TDD green stage. The red receipt is `receipt:02ac288c-01b4-470f-9ff1-5eb4d1255801`; a direct Unity MCP run also reported the same failed assertion. The current preview builds raccoon-specific body parts, so enabling the button alone would show the wrong fighter.
- Art fit, battle-stat integration, save migration and the remaining two chat deliverables require further inspection before implementation. The precise equipment balance and competitive behavior must follow existing approved rules; do not infer them from static UI values.

## Active headwear collection
Replace the 29 retired sets and their wearable parts with the 15 approved head sprites. The independent catalog check compares the shipped helmet entries to the filenames under art_source/characters/crew_costumes. Verify purchases, save reload and a one-time refund of retired purchases (excluding free starter boots and weapon) using PortalGearTests. Verify the actual shop, inventory and dungeon using PortalInventoryTests. Keep ordinary arsenal weapons and dungeon attacks; matching accessories are a future design decision.

Completed the headwear replacement. All 15 shop entries use the approved original head sprites. The 29 old sets, including purchase offers and matching accessories, have been retired. Purchased parts refund their historical token price once, and the two free starter items retire without compensation. All hats currently use the basic 90-token price, 4 health and 3 armor. The dungeon's standard plasma blade remains available for its attack. Seven wardrobe EditMode tests passed; the PlayMode scenario opened all 15 shop entries, bought the tricorn, equipped it and entered the dungeon. Screenshots and Unity results are under Captures/headwear-15.

## Centurion fitting, 2026-11-30

The accepted artwork and fitting reference are in `output/centurion-concept/contour-fit`. The runtime catalog stores the five rectangles in idle-rig pixels from the top left. All five fighters use the same helmet sprite. The raccoon and dragon use their body art with the crown clipped to the approved shape while wearing it. The fitting room uses the idle pose. The portal and dungeon use the raccoon's existing sword pose with the same body and helmet registration.

The acceptance check equips the helmet through each fighter's equipment screen, checks its sprite and geometry, and captures the fitting room and dungeon. The next headpiece, the pharaoh's nemes, has a separate visual proposal in `output/pharaoh-concept`.

Verified in Unity PlayMode. The five fitting-room captures, the raccoon's dungeon capture and the passing test result are in `Captures/centurion-fit`. The shipped helmet PNG and all twenty placement values also match the accepted preview source.

## Pharaoh fitting, 2026-11-30

The approved nemes in `output/pharaoh-concept` now ships with the five approved fitting rectangles, including the lowered placement on the dragon. The shared artwork uses the widened temple band and both full-length lappets. The fitted raccoon and dragon body sprites apply the approved crown clipping. Both shipped headpieces were equipped through the fitting room on all five fighters in Unity PlayMode. The captures and passing test result are in `Captures/pharaoh-fit`, including the raccoon wearing the nemes at the dungeon entrance. The next headpiece has a visual proposal in `output/trickster-concept`.

## Trickster fitting, 2026-11-30

The catalog uses the shared trickster sprite and all five approved rectangles from `output/trickster-concept/fit.json`. The expanded PlayMode scenario verified all three fitted headpieces on all five fighters and captured the trickster helm on the raccoon at the dungeon entrance. The test result and screenshots are in `Captures/trickster-fit`. The next visual proposal is the stovepipe hat in `output/stovepipe-concept`.

## Equipped headwear in battle, 2026-11-30

The fitting room and battle resolve headwear from the same per-fighter catalog rectangles. Open fitted headwear keeps the original body sprite. A closed fitted headpiece can use the species' earless body or an approved fit-specific body sprite. Both sprites are registered to the existing rig. The hat sits between the body and near paw and follows the rig's normal movement and backflip.

The campaign PlayMode scenario launched a normal battle with each hat on the raccoon and used the movement controls to run and jump back against the takeoff facing. It checked the body and helmet sprites throughout both motions. Its passing result, full battle screenshots and both motion GIFs are in `Captures/headwear-battle`.

The fitting PlayMode scenario also passed for all four fitted items. The stovepipe captures on all five fighters are in `Captures/stovepipe-fit`. In the current fitting layout, the slot icon overlaps the top of the stovepipe on the golem and robot.

## Remaining headwear fitting, 2026-11-30

The remaining eleven headpieces now use one shared sprite per item and a placement rectangle per fighter. The previously approved centurion, nemes, trickster and stovepipe placements are retained. Caesar's wreath and the winged circlet are open and preserve ears and horns. The samurai and knight eye openings were widened in the shared artwork. Fit-specific crown sprites for the knight and ninja keep protruding stone or horns under the headwear without changing the attack and movement animations.

The fitting room scales the complete fighter only when the equipped headpiece would intersect its slot icon. The same catalog rectangles apply during battle at the combat rig's existing scale.

Unity PlayMode verified the complete matrix of 75 item–fighter pairings through the fitting room. The campaign test exercised run and backflip on the raccoon with the open wreath and closed knight helmet, along with the two earlier regression cases. Screenshots of all eleven new fitting rows, both battle GIFs and test reports are in `Captures/headwear-collection`. The battle evidence covers those representative raccoon cases.

### Headwear fit refinements, 2026-12-01

The shared pirate sprite has one continuous lower edge through the right tip. Its canvas and five fitted rectangles are retained. On the dragon, the astronaut visor was enlarged toward the right cheek, and Caesar's wreath was lowered 16 rig pixels. The samurai was approved as fitted. The fitting-room captures show the pirate hat on the five fighters and both adjustments on the dragon. The corresponding campaign captures and Unity test report are under `Captures/headwear-round-two`.

### Wizard, ninja, thunderer and infernal fitting, 2026-12-01

The knight and cowboy fittings were approved. The wizard sprite uses a continuous curved brim and is lowered seven rig pixels to match the new edge. The ninja is enlarged for the raccoon, golem, robot and dragon, with the eye opening anchored and the alien fit retained. The thunderer is wider on all five fighters. The infernal helmet is larger on the golem and robot, with adjustments around the eye opening.

The druid concept replaces bright leaves and the acorn with bark, muted cloth, moss and a bronze clasp. The concept sprite and its preview fits are under `output/headwear-wizard-ninja`. The alternate druid is present in the isolated Unity preview for review. The main project's catalog and art retain the currently approved druid.

The fitting-room captures and representative campaign captures of the applied changes are under `Captures/headwear-wizard-ninja`.

### Final brim and sizing refinements, 2026-12-01

The wizard hat is lower on the dragon. The ninja is wider on the raccoon, golem, robot and dragon, and taller on the dragon. The infernal helmet is smaller on the alien and wider on the golem and dragon. The thunderer uses a shared shallow lower arc with the winged outline and jewel retained. The catalog aligns the reshaped band clear of the eyes across all five fighters.

The druid preview uses brighter emerald cloth and copper-toned bark, with straighter cheek panels. The preview is fitted on all five with a lowered dragon fit. The candidate artwork and placement file are under `output/headwear-refinement`. The candidate remains in the isolated preview build. See `Captures/headwear-refinement` for fitting-room screenshots and representative campaign frames.

### Approved druid and final placement pass, 2026-12-01

Promoted the approved druid artwork into the shared item sprite. The druid is smaller on the raccoon and alien, moved left on the golem and robot, and moved right on the dragon. Lowered the wizard brim on all five while keeping its eye clearance. Enlarged the ninja on the four fighters other than the alien, shifted the golem fit left, enlarged the dragon's infernal helmet and enlarged the thunderer across the crew.

See `Captures/headwear-final-fitting` for the in-game fitting and campaign evidence. The existing per-fighter catalog entries drive the fitting room and battle.

### Ninja and thunderer placement, 2026-12-01

The ninja is larger and shifted left on the golem and robot. The thunderer is wider on the raccoon, alien, golem and robot, with the smallest width change on the alien. The dragon's thunderer keeps its dimensions and moves down nine rig pixels. Both items use their existing shared sprites. The fitting room and campaign evidence are under `Captures/headwear-ninja-thunder`.

### Far-edge contour check, 2026-12-01

The thunderer placement is evaluated against the brow and the far edge of the body as well as eye visibility. The golem needed the largest width change to bring the far wing beyond the eyes. The other four adjustments use width and small placement changes, with a vertical-only adjustment on the dragon. The ninja moves left on the golem, robot and dragon, and moves down on the dragon, preserving the common artwork and fitted texture sizes. Full game and fitting captures are under `Captures/headwear-contour-check`.

### Approved ninja and thunderer, 2026-12-01

The ninja fitting is approved. The thunderer was adjusted after approval of the artwork. It moves left on the raccoon, alien, golem and robot, and down on the raccoon and alien. The shared sprite and all five dimensions are retained. The fitting grid and campaign evidence are under `Captures/headwear-thunder-approved`.

### Matching equipment concepts, 2026-12-01

Prepared a complete review set for each of the fifteen approved headpieces. Each card shows the artifact, armor item, glove and boot as separate concepts and the same items equipped on the existing raccoon rig with the shipped headwear and fit. The approved centurion set and the existing artifact designs were reused. The remaining forty-two armor, glove and boot concepts are new. The review sheets, fifteen equipped PNGs and sixty individual transparent item PNGs are distributed in `output/crew-equipment-visuals`. This pass delivers visual concepts for review.

### Grip and equipment scale review, 2026-12-01

Updated the equipped concept views for all fifteen sets. The displayed weapons and shields scale to 130% of their prior size in the raccoon rig. Every weapon has its own grip landmark and the near glove uses its transverse finger pose. The curved blades are registered by the hilt axis and the staff grips use straight local sections. The original isolated item sprites are preserved. Updated cards, the grip detail sheet and the archive are under `output/crew-equipment-grip`.

### Right-facing grip and Pharaoh color pass, 2026-12-01

Corrected the glove orientation in all fifteen concept previews to match the right-facing raccoon while retaining perpendicular fingers and the previous displayed weapon and shield scale. The Pharaoh shield now has a red enamel field and gold scarab. The accompanying upright crook uses ivory and red with a separate wrapped grip. The revised cards, individual transparent items and comparison views are under `output/crew-equipment-right-grip`.

### Shop and equipment audit, 2026-12-01

Unity PlayMode opened the main shop and toggled admin mode through Settings on an isolated save. All fifteen hats had an item card and detail art. The shield, glove, boot and artifact filters were empty in the shop and inventory, so mixed equipment sets cannot be tested in the current build. Admin mode still requires dungeon tokens for gear. Five purchased hats cost 450 tokens total. The UI showed comparison, replacement, removal and the independent fittings for all five recruited fighters. Both selected items had readable comparison labels. The equipped hats persisted to the fixture save.

The ownership audit reproduced a violation of the requested exclusivity rule. A single Pharaoh headwear purchase could be equipped on the raccoon and golem simultaneously and both assignments appeared in the persisted save. The audit recorded current behavior and did not change the equipment implementation. Screenshots, the interaction sequence and the PlayMode report are under `Captures/crew-equipment-audit`.

### Equipment collection implementation contract, 2026-12-01

The approved headwear and accessory sheets define the 15 sets and their five items. The shop equipment tab must show 75 offers under All and exactly 15 under each type. Every offer must resolve to the matching localized name, price, icon and slot. Buying through the existing shop flow must persist ownership, debit the existing token currency once and block repeat purchases of the same item. Equipment must filter owned items by those same slots, display each chosen fighter and render independently selected parts together.

The acceptance seam is the normal PlayMode shop and crew fitting flow, with a temporary save and admin mode selected in the settings UI. The scenario verifies mixed sets, seeing both comparison cards, replacing, removing, handing an item to another fighter after removal, and saving and reopening. It checks three representative visual fittings across different species and all 75 purchase cards and filtered icons. Every item key may be assigned to one fighter at a time. A held item stays visible in another fighter's inventory with the Equip action disabled. Existing duplicated headwear is reconciled deterministically with priority to the raccoon, then the serialized crew order. Retired receipts keep their prior refund behavior.

Public wardrobe methods and serialized saves are the domain test seam for all slot types, ownership collisions, legacy headwear migration, and rollback on write failure. The prior audit at `Captures/crew-equipment-audit` supplies the starting observations. Acceptance requires actual screenshots from the updated Unity game and passing focused domain and PlayMode tests. Matchmaking, new item effects and new currencies fall outside this implementation.

The implementation uses the existing ownership key for each set and slot. The approved 60 accessory sprites and 15 existing helmets resolve from the same catalogue used by shop offers and fitting inventory. Prices keep the historical slot values. All items in a slot share the same base effect: 4 health and 3 armor for helmets, 1 evasion for boots, 1 critical chance for gloves, 3 damage for artifacts, and 5 armor for shields. Ordinary competitive combat remains outside the artifact-bonus rule.

The focused PlayMode scenario has passed on the current game assets, with 75 visible offers, 15 per type, and all 17 selected purchases charged and equipped through the UI. It confirmed that the item remains visible to another fighter, while the equip button is blocked until the current fighter removes it. The complete acceptance log and screenshots are in `Captures/crew-equipment-75`. The legacy portal inventory and all-fighter headwear tests also passed after adjusting the fixtures for the current crew and item rules.

The test review kept the original purchase and comparison assertions. The fifteen-headwear fit matrix now releases each item before using it for the next wearer. The purchase details assertion resolves the detail panel title explicitly because the catalogue tiles also use an Item Name label. The dungeon assertion uses the active fighter. No product acceptance assertion was dropped.

### Acceptance review

Reviewed the bounded working-tree implementation against the audit and implementation contract. The tracked baseline and exact runtime and test file digests are recorded in `Captures/crew-equipment-75/review-digests.txt`. The current changes retain a single catalogue identity per purchase across previews, shops and save data. Both the button and public domain API reject a second wearer, and normalization repairs already-duplicated saves. Purchase rollback and ordinary save loading retain previous valid choices. The 75-item sprite audit confirms each asset and placement, and the 13 dictionaries have exact key parity. The strict localization audit retains only previously existing findings outside this equipment work.

The shop and fitting acceptance scenario passed, as did the two neighboring portal and crew tests. All ten gear domain tests passed, including duplicate protections for every slot, transfer, failed writes, previous refunds, mixed stats and migration of both duplicated and independent legacy headwear. No unresolved finding blocks the requested shop and equipment workflow.

The supplementary campaign check used the current atlas route and the configured Pharaoh crown sprite for the raccoon. It passed and captured the full mixed loadout during the walk. The menu interaction sequence and campaign walk are in `equipment-flow.gif` and `campaign-walk.gif` under `Captures/crew-equipment-75`. The final result set contains ten successful gear domain checks and four distinct successful PlayMode checks.

### Approved crew limbs, 2026-12-02

The five shared standing rigs use the approved hand sizes and larger animal feet. The reference is the final sheet under `output/crew-limb-standard/v4`, with the smoother light-gray dragon limbs from `output/dragon-scale-concepts/soft-paws`. The dragon uses the original smooth body. The existing ground contact and helmet positions relative to each body carry forward. The dungeon retains its dedicated sword grip. New glove or boot artwork and combat rules are outside this pass.

The independent check opens each fighter’s equipment view and starts a campaign battle through the atlas. It compares the displayed paw widths to the approved values, checks sprite identity, and records movement through the player controls. The rig inspection confirmed both pose families use the same feet, the sole registration changes by less than one art pixel, and all 75 helmet fits retain their offsets from the body.

Unity PlayMode passed the five-fighter equipment and campaign check and the dragon flight check. The full equipment captures, campaign walk and dragon flight are in `Captures/crew-limb-integration`, alongside the PlayMode result.

The all-fighter helmet fitting matrix passed. Bridge turns give wider paws more clearance based on their rendered width. The bridge regression check and its turn capture passed after closing the daily login overlay in the fixture. The older portal scenario passed its initial sword-grip assertion and stopped at a shop assertion that expects 15 cards where the active collection contains 75.

### Centurion paw equipment, 2026-12-02

The approved Centurion glove and boot textures replace the same two item keys. The glove uses two forward fingers and a short inward thumb. The far hand mirrors that sprite, including during palm gestures. The boot fits the sole of each fighter while preserving a small clearance between the pair. The item catalog carries the orientation, grip and clearance settings so the fitting room and combat share them. Pharaoh glove and boot proposals are prepared in `output/pharaoh-paw-gear` for visual review.

The PlayMode check opens the normal equipment screen and runs in a campaign battle with each of the five fighters wearing the set. It checks the glove orientation, shared sprite, boot aspect ratio and boot clearance. The live captures and test result are in `Captures/centurion-paw-gear`.

### Complete paw equipment collection, 2026-12-02

All fifteen sets use three-digit gloves and low rounded boots. The approved Pharaoh art and thirteen new pairs use the Centurion orientation and boot-clearance policy through the existing catalog metadata. Each set keeps its own palette and motifs. The selection, prices and effects continue to resolve through the same item keys.

The review gallery under `output/paw-gear-collection` includes separate item art, a fitting on all five fighters, and actual Unity equipment captures for each set. The visual generation brief matches the approved silhouette and proportions while preserving each set's materials. The independent PlayMode matrix passed all 75 equipment combinations and the five-fighter Pharaoh campaign scenario passed in motion. Raw evidence and results are in `Captures/paw-gear-collection`.

### Contrast between paw equipment pairs, 2026-12-02

Centurion supplied the approved reference for Samurai. Samurai uses rectangular lacquer plates, Pirate uses broad ivory wraps, Infernal uses dark facets and a prominent lava seam, Druid uses bark and moss, and Trickster uses a prominent polished serpent plate. The gallery includes a side-by-side comparison at reduced size. The five pairs use the catalog's shared three-finger orientation and sole clearance settings.

PlayMode passed all 75 equipment fittings and a campaign walk with each of the five redesigned sets. The gallery shows the updated equipment captures. The campaign GIF and test results are in `Captures/paw-gear-contrast`.

### Steel Knight and closed footwear, 2026-12-02

The Knight uses light steel, white plates, and graphite trim across all five pieces. Dark crosses distinguish the helmet and shield at battle scale. The helmet, sword, and shield retain their original transparency masks and fit settings. All fifteen boots use a continuous closed toe, a low rounded shape, and the existing sole clearance. Each boot retains the material and broad motifs of its set. Item keys, acquisition, and bonuses remain outside this art pass.

PlayMode passed all 75 equipment fittings and a campaign walk in the full Knight set with each of the five fighters. The tests check the equipped sprite, existing boot clearance, and Knight sword orientation. The shop check also passed and captured all fifteen footwear cards and all five Knight pieces through the normal equipment filter. See `Captures/closed-boot-collection` for the shop and fitting captures and campaign GIF. The updated gallery is in `output/paw-gear-collection`.

### Open equipment issue

The robot's palm-rubbing gesture with Crusader gloves still exceeds the expected wrist-to-fingertip angle in the admin test raid. After the test uses the inward-thumb contact points from the equipment layout, Unity Play Mode measures a 100.1° angle against a limit below 90°. See `Logs/idle-pace-glove.xml`.

### Світла примірочна на містку, 15 грудня 2026

Затверджений вигляд використовує перламутрові таби, плитки й панелі магазину. Ліворуч сітка спорядження, у центрі п’ять слотів і підставка для персонажа, праворуч секції атаки, захисту, ухилення й бонусів. Дві круглі стрілки під підставкою перемикають найнятих персонажів у примірочній. Склад бойового екіпажу й дані характеристик каталогу поза межами цього оновлення.

Для порожнього слота відкривається одна картка, для зайнятого — дві картки однакового оформлення зі спільними рядами характеристик і ширшою лівою карткою. Золота рамка в сітці позначає предмет, відкритий у прев’ю. Підставку й полиці підготовано як один фоновий ресурс.

Приймання — Play Mode через кнопку «Інвентар» на містку з окремим профілем. Перевірити обидва напрями перемикання, спорядження різних бійців, підсвічування вибору, одинарне й подвійне прев’ю та збереження предмета для вибраного бійця. Кадри сценарію зберігаються в `output/inventory-pearl/`.

Стан — виконано. У Unity Play Mode пройшли два сценарії інвентаря, запуск `cb07f164c37c40e1a775c295aad67c14`. Збережено кадри екіпірування, обох видів прев’ю та GIF перемикання. Каталог містить числові бонуси за слотами. Окремих описів та унікальних властивостей предметів у цих даних наразі немає.
