using System;
using System.Collections;
using System.IO;
using System.Linq;
using Game.Data.Save;
using System.Reflection;
using Game.App;
using Game.App.Dungeon;
using Game.Core;
using Game.Core.Localization;
using Game.Data.Progression;
using Game.Infrastructure;
using Game.UI;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Game.Tests.PlayMode
{
    public sealed class PortalLobbyTests
    {
        [UnityTest]
        public IEnumerator PortalHonorsExplicitScheduleAndReturnsToWeeklyCalendar()
        {
            yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
            MenuSceneController.EnsureCreated();
            var previousConfig = AppServices.RemoteConfig;
            var previousClock = AppServices.ServerTime;
            var config = new PortalConfig();
            var clock = new PortalClock { UtcNow = new DateTime(2025, 2, 3, 0, 0, 0, DateTimeKind.Utc) };
            try
            {
                SetService(nameof(AppServices.RemoteConfig), config);
                SetService(nameof(AppServices.ServerTime), clock);
                yield return null;
                foreach (var back in new[] { "Rewards Back", "Arsenal Back" })
                    if (GameObject.Find(back) != null) { Click(back); yield return null; }
                Click("Play Button");
                foreach (var state in new[] { "future", "expired", "missing", "friday" })
                {
                    bool weekly = state == "missing" || state == "friday";
                    config.Start = weekly ? null : "2025-02-04T13:00:00Z";
                    config.End = weekly ? null : "2025-02-06T00:00:00Z";
                    clock.UtcNow = state == "friday" ? new DateTime(2025, 2, 7, 16, 0, 0, DateTimeKind.Utc)
                        : state == "expired" ? new DateTime(2025, 2, 7, 0, 0, 0, DateTimeKind.Utc)
                        : new DateTime(2025, 2, 3, 0, 0, 0, DateTimeKind.Utc);
                    SetService(nameof(AppServices.RemoteConfig), config);
                    SetService(nameof(AppServices.ServerTime), clock);
                    Click("Campaign Mode Tab Portal");
                    yield return null;
                    bool open = state == "friday";
                    AssertGate(open ? "atlas_card_open" : "atlas_card_closed");
                    Assert.That(GameObject.Find("Enter Portal") != null, Is.EqualTo(open), state);
                    if (open) CaptureGear("portal-weekly-open");
                    else Click("Close Campaign Card");
                }
                Click("Enter Portal");
                yield return null;
                Assert.That(GameObject.Find("Portal Page"), Is.Not.Null);
                Assert.That((bool)typeof(MenuSceneController).GetMethod("IsPortalOpen", BindingFlags.Static | BindingFlags.NonPublic)
                    .Invoke(null, null), Is.True);
                Click("Portal Back");
                Click("Close Campaign Card");
                Click("Atlas Back");
            }
            finally
            {
                SetService(nameof(AppServices.RemoteConfig), previousConfig);
                SetService(nameof(AppServices.ServerTime), previousClock);
            }
        }

        [UnityTest]
        public IEnumerator SkillCatalogueShowsSixColumnsThreeRowsAndScrolls()
        {
            yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
            MenuSceneController.EnsureCreated();
            var previousConfig = AppServices.RemoteConfig;
            var previousClock = AppServices.ServerTime;
            var config = new PortalConfig { Start = "2025-02-04T13:00:00Z", End = "2025-02-06T00:00:00Z" };
            var clock = new PortalClock { UtcNow = new DateTime(2025, 2, 4, 15, 0, 0, DateTimeKind.Utc) };
            try
            {
                SetService(nameof(AppServices.RemoteConfig), config);
                SetService(nameof(AppServices.ServerTime), clock);
                yield return null;
                foreach (var back in new[] { "Rewards Back", "Arsenal Back" })
                    if (GameObject.Find(back) != null) { Click(back); yield return null; }
                Click("Play Button");
                SetService(nameof(AppServices.RemoteConfig), config);
                SetService(nameof(AppServices.ServerTime), clock);
                Click("Campaign Mode Tab Portal");
                yield return null;
                Click("Enter Portal");
                yield return null;
                Click("Portal Page Tab Cards");
                yield return null;
                for (int tier = 0; tier < PortalSkillCatalog.Tiers; tier++)
                {
                    Click("Skill Rarity Tab " + tier);
                    yield return null;
                    var grid = GameObject.Find("Skill Grid").transform;
                    var first = (RectTransform)grid.GetChild(0);
                    var sixth = (RectTransform)grid.GetChild(5);
                    var viewport = GameObject.Find("Skill Grid Viewport").GetComponent<RectTransform>();
                    Assert.That(viewport.rect.height, Is.EqualTo(first.rect.height * 3f).Within(.1f));
                    Assert.That(sixth.anchoredPosition.x, Is.GreaterThan(first.anchoredPosition.x));
                    Assert.That(sixth.anchoredPosition.y, Is.EqualTo(first.anchoredPosition.y).Within(.1f));
                    if (grid.childCount > 6)
                    {
                        var seventh = (RectTransform)grid.GetChild(6);
                        Assert.That(seventh.anchoredPosition.x, Is.EqualTo(first.anchoredPosition.x).Within(.1f));
                        Assert.That(seventh.anchoredPosition.y, Is.LessThan(first.anchoredPosition.y));
                    }
                    if (grid.childCount > 18)
                    {
                        var scroll = viewport.GetComponent<ScrollRect>();
                        Canvas.ForceUpdateCanvases();
                        for (int frame = 0; frame <= 6; frame++)
                        {
                            scroll.verticalNormalizedPosition = 1f - frame / 6f;
                            yield return null;
                            CaptureGear("skills-scroll-" + frame.ToString("D2"));
                        }
                        Assert.That(scroll.content.anchoredPosition.y, Is.GreaterThan(0f));
                        scroll.verticalNormalizedPosition = 1f;
                    }
                    var detail = GameObject.Find("Skill Detail Card");
                    var window = detail.transform.Find("Card/Window").GetComponent<Image>();
                    Assert.That(window.color.a, Is.EqualTo(1f));
                    Assert.That(Mathf.Max(window.color.r, window.color.g, window.color.b), Is.GreaterThan(.15f));
                    CaptureGear("skills-tier-" + tier);
                }
            }
            finally
            {
                SetService(nameof(AppServices.RemoteConfig), previousConfig);
                SetService(nameof(AppServices.ServerTime), previousClock);
            }
        }

        [UnityTest]
        public IEnumerator PortalTabShowsConfiguredStatesAndRetainsSelectionAfterLanguageChange()
        {
            AppServices.Initialize();
            var localization = AppServices.Localization;
            var language = localization.LanguageCode;
            var previousSave=AppServices.SaveService;
            var fixture=new JsonFileSaveService(Path.Combine(Application.temporaryCachePath,Guid.NewGuid()+".json"));
            fixture.LoadOrCreate();
            fixture.Current.settings.hasSelectedLanguage = true;
            SetService(nameof(AppServices.SaveService),fixture);
            var previousConfig = AppServices.RemoteConfig;
            var previousClock = AppServices.ServerTime;
            var config = new PortalConfig();
            var clock = new PortalClock { UtcNow = new DateTime(2025, 1, 31, 16, 0, 0, DateTimeKind.Utc) };

            void SetPortalServices()
            {
                SetService(nameof(AppServices.RemoteConfig), config);
                SetService(nameof(AppServices.ServerTime), clock);
            }

            try
            {
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                yield return null;
                SetPortalServices();
                localization.SetLanguage("en");
                yield return null;
                // A first login can open the daily tasks, then the arsenal review.
                foreach (var back in new[] { "Daily Login Close", "Rewards Back", "Arsenal Back" })
                {
                    if (GameObject.Find(back) == null) continue;
                    Click(back);
                    yield return null;
                }
                Click("Play Button");
                Click("Campaign Mode Tab Portal");
                var card = GameObject.Find("Campaign Card").transform;
                Assert.That(GameObject.Find("Close Campaign Card"), Is.Not.Null);
                AssertStandaloneModal(card);
                yield return null;
                AssertGate("atlas_card_open");
                Assert.That(ReadLabel("Portal Schedule"), Is.Not.EqualTo(localization.Translate("portalLobby.scheduleUnknown")));
                Assert.That(GameObject.Find("Enter Portal").GetComponent<Button>().interactable, Is.True);

                config.Start = "2025-02-04T13:00:00Z";
                config.End = "2025-02-06T00:00:00Z";
                SetPortalServices();
                Click("Close Campaign Card");
                Click("Campaign Mode Tab Portal");
                yield return null;
                AssertGate("atlas_card_closed");
                Assert.That(ReadLabel("Portal Active Status"), Is.EqualTo(localization.Translate("portalLobby.closedShort")));
                Assert.That(ReadLabel("Portal Schedule"), Is.Not.EqualTo(localization.Translate("portalLobby.scheduleUnknown")));
                Assert.That(GameObject.Find("Enter Portal"), Is.Null);

                clock.UtcNow = new DateTime(2025, 2, 4, 15, 0, 0, DateTimeKind.Utc);
                SetPortalServices();
                Click("Close Campaign Card");
                Click("Campaign Mode Tab Portal");
                yield return null;
                AssertGate("atlas_card_open");
                Assert.That(ReadLabel("Portal Active Status"), Is.EqualTo(localization.Translate("portalLobby.openShort")));
                Assert.That(ReadLabel("Portal Schedule"), Is.Not.EqualTo(localization.Translate("portalLobby.scheduleUnknown")));
                Assert.That(GameObject.Find("Enter Portal").GetComponent<Button>().interactable, Is.True);

                Click("Enter Portal");
                yield return null;
                AssertPortalPage();
                Assert.That(GameObject.Find("Campaign Card Overlay"), Is.Null);
                var raccoon = GameObject.Find("Portal Raccoon Preview").GetComponentInChildren<RoundFighterRig>();
                Assert.That(raccoon.Body.sprite, Is.Not.Null);
                AssertStarterSwordGrip(raccoon);
                Assert.That(GameObject.Find("Portal Worn Slot portalMenu.helmets"), Is.Not.Null);
                Assert.That(GameObject.Find("Portal Worn Slot portalMenu.gloves"), Is.Not.Null);
                var start = GameObject.Find("Portal Start Dungeon");
                Assert.That(start.transform.Find("Portal Entry Cost Icon")?.GetComponent<Image>().sprite, Is.Not.Null,
                    "The charge icon belongs inside the button used to enter the dungeon.");
                Assert.That(ReadLabel("Portal Entry Cost"), Is.EqualTo("1"));
                Click("Portal Page Tab Inventory");
                yield return null;
                AssertInventoryLayout();
                Click("Portal Page Tab Cards");
                yield return null;
                localization.SetLanguage("uk");
                yield return null;
                Assert.That(GameObject.Find("Portal Raccoon Preview"), Is.Null, "The card catalogue uses the full width.");
                for (int tier = 0; tier < PortalSkillCatalog.Tiers; tier++)
                {
                    Click("Skill Rarity Tab " + tier);
                    yield return null;
                    var ofTier = Enumerable.Range(1, PortalSkillCatalog.Count).Select(i => (PortalSkill)i)
                        .Where(s => s.Rarity() == tier).ToArray();
                    Assert.That(ofTier, Is.Not.Empty);
                    Assert.That(GameObject.Find("Skill Grid").transform.childCount, Is.EqualTo(ofTier.Length));
                    foreach (var skill in ofTier)
                    {
                        Click("Skill " + skill.Code());
                        yield return null;
                        var tile = GameObject.Find("Skill " + skill.Code());
                        Assert.That(tile.GetComponentInChildren<TMP_Text>(), Is.Null, "Compact cards show no name or text.");
                        Assert.That(SkillArt(tile), Is.SameAs(skill.Illustration()));
                        var detail = GameObject.Find("Skill Detail Card");
                        Assert.That(SkillArt(detail), Is.SameAs(skill.Illustration()));
                        Assert.That(detail.GetComponentsInChildren<TMP_Text>().Single().text,
                            Is.EqualTo(localization.Translate(skill.DescriptionKey())));
                        if (skill == ofTier[0]) CaptureGear("skills-tier-" + tier);
                        if (skill == PortalSkill.WeakLock) CaptureGear("skills-chance");
                        if (skill == PortalSkill.LifeReserve) CaptureGear("skills-catalog");
                    }
                }
                localization.SetLanguage("en");
                yield return null;
                Click("Portal Page Tab Shop");
                yield return null;
                Click("Shop Tab Equipment");
                yield return null;
                var scroll = GameObject.Find("Shop Catalog").GetComponent<ScrollRect>();
                Canvas.ForceUpdateCanvases();
                var sets = PortalGearCatalog.Current.sets;
                var expectedItems = sets.SelectMany(set => Enumerable.Range(0, PortalGearCatalog.Slots.Length)
                    .Select(slot => "Shop Item " + PortalGearCatalog.Key(set.id, slot)));
                CollectionAssert.AreEquivalent(expectedItems, scroll.content.Cast<Transform>().Select(t => t.name));
                Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
                scroll.verticalNormalizedPosition = 0f;
                Assert.That(scroll.content.anchoredPosition.y, Is.GreaterThan(0f));
                foreach (var id in new[] { "centurion", "pirate" })
                {
                    Click("Shop Item " + id + "_helmet");
                    Click("Purchase Primary");
                    Click("Shop Confirm Purchase");
                    yield return null;
                    Assert.That(fixture.Current.inventory.portalGear.Owns(id, 0), Is.True);
                }
                int remainingTokens = fixture.Current.inventory.portalGear.tokens;
                Assert.That(remainingTokens, Is.EqualTo(10));
                Click("Shop Item samurai_helmet");
                Click("Purchase Primary");
                Assert.That(GameObject.Find("Shop Confirm Purchase"), Is.Null);
                Assert.That(GameObject.Find("Resource Info Title").GetComponent<TMP_Text>().text,
                    Is.EqualTo(GameText.ResourceRequirementsTitle()));
                Assert.That(fixture.Current.inventory.portalGear.Owns("samurai", 0), Is.False);
                Assert.That(fixture.Current.inventory.portalGear.tokens, Is.EqualTo(remainingTokens));
                Click("Resource Info Close");
                Click("Back Button");
                yield return null;
                Click("Portal Inventory Item centurion_helmet");
                Click("Portal Equip Selected");
                yield return null;
                Click("Portal Inventory Item pirate_helmet");
                yield return null;
                Assert.That(GameObject.Find("Equipped Item"), Is.Not.Null);
                Assert.That(GameObject.Find("Selected Item"), Is.Not.Null);
                Assert.That(GameObject.Find("Portal Unequip Current"), Is.Null);
                Click("Portal Comparison Close");
                yield return null;
                Click("Portal Inventory Item centurion_helmet");
                yield return null;
                Click("Portal Unequip Current");
                yield return null;
                Assert.That(fixture.Current.inventory.portalGear.equipped[0], Is.Null.Or.Empty);
                Click("Portal Inventory Item centurion_helmet");
                Click("Portal Equip Selected");
                yield return null;
                Assert.That(GameObject.Find("helmet Preview").GetComponent<Image>().sprite.name, Is.EqualTo("centurion_helmet"));
                Assert.That(GameObject.Find("shield Preview"), Is.Null);
                SetPortalServices();
                localization.SetLanguage("en");
                yield return null;
                SetPortalServices();
                localization.SetLanguage("uk");
                yield return null;
                AssertPortalPage();
                Assert.That(GameObject.Find("Portal Header").GetComponent<GlassMenuHeader>().Title.text,
                    Is.EqualTo(localization.Translate("portalMenu.inventory")));
                SetPortalServices();
                Click("Portal Back");
                yield return null;
                Assert.That(GameObject.Find("Portal Page"), Is.Null);
                AssertGate("atlas_card_open");
                Assert.That(GameObject.Find("Portal Title"), Is.Null);
                Assert.That(ReadLabel("Campaign Mode Tab Portal Label"), Is.EqualTo(localization.Translate("mode.portal")));
                Click("Close Campaign Card");
                fixture.Current.settings.adminModeEnabled = true;
                Click("Atlas Back");
                Click("Play Button");
                Click("Campaign Mode Tab Bosses");
                yield return null;
                Assert.That(GameObject.Find("Bosses Map"), Is.Not.Null);
                Assert.That(GameObject.Find("Portal Gate"), Is.Null);

                fixture.Current.settings.adminModeEnabled = false;
                Click("Close Campaign Card");
                yield return null;
                Click("Campaign Mode Tab Portal");
                yield return null;
                Click("Enter Portal");
                yield return null;
                Click("Portal Start Dungeon");
                yield return WaitForScene(GameSceneNames.Dungeon);
                Assert.That(Object.FindAnyObjectByType<DungeonRunController>(), Is.Not.Null);
                var hero=GameObject.Find("RaccoonRig").GetComponentInChildren<RoundFighterRig>();
                Assert.That(hero.Body.sprite.name, Is.EqualTo("body_helmeted"));
                AssertStarterSwordGrip(hero);
                Assert.That(hero.transform.Find("helmet").GetComponent<SpriteRenderer>().sprite.name,Is.EqualTo("centurion_helmet"));
                Assert.That(hero.transform.Find("eye"), Is.Null);
                Assert.That(hero.transform.Find("belt"), Is.Null);
                Assert.That(hero.transform.Find("shield"), Is.Null);
                yield return null;
                Assert.That(ReadLabel("EnemiesDefeated"),Is.EqualTo("0 / 6"));
                CaptureGear("dungeon");
                Click("RouteAction");
                float next=Time.time;
                for(int i=0;i<48;i++)
                {
                    while(Time.time<next) yield return null;
                    CaptureGear("motion-"+i.ToString("D2"));
                    next+=.11f;
                }
                float deadline=Time.time+8f;
                while(fixture.Current.inventory.portalGear.tokens==remainingTokens && Time.time<deadline) yield return null;
                Assert.That(fixture.Current.inventory.portalGear.tokens,Is.GreaterThan(remainingTokens));
                var camp = GameObject.Find("Camp").GetComponent<SpriteRenderer>();
                var waypoint = GameObject.Find("RouteCamp").GetComponent<Image>();
                Assert.That(camp.sprite.texture.name, Is.EqualTo("route_anchor"));
                Assert.That(waypoint.sprite, Is.SameAs(camp.sprite));
                int cleared=int.Parse(ReadLabel("EnemiesDefeated").Split('/')[0]);
                Assert.That(cleared,Is.InRange(1,6));
                int[] bounties={12,12,20,20,28,68};
                Assert.That(fixture.Current.inventory.portalGear.tokens,Is.EqualTo(remainingTokens + bounties.Take(cleared).Sum()));
                localization.SetLanguage("uk");
                var stats = PortalGearCatalog.Resolve(fixture.Current.inventory.portalGear.equipped);
                // Pick a reproducible first-terminal draw while using the real offer pool and UI.
                int seed = 0;
                var remaining = new[] { new SkillOpponent(false,1), new SkillOpponent(true,1),
                    new SkillOpponent(false,2), new SkillOpponent(true,2) };
                for (; seed < 4096; seed++)
                {
                    UnityEngine.Random.InitState(seed);
                    var sample = new DungeonSkillRun(stats, 0, remaining, () => UnityEngine.Random.value);
                    sample.EnterCamp();
                    if (sample.Offers.Contains(PortalSkill.LifeReserve)) break;
                }
                Assert.That(seed, Is.LessThan(4096));
                deadline = Time.time + 20;
                while (!GameObject.Find("CampCards") && Time.time < deadline)
                {
                    if (ReadLabel("EnemiesDefeated").StartsWith("2")) UnityEngine.Random.InitState(seed);
                    yield return null;
                }
                Assert.That(GameObject.Find("CampCards"), Is.Not.Null);
                Assert.That(GameObject.Find("RouteAction").GetComponent<Button>().interactable, Is.False);
                CaptureGear("skills-camp");
                var choice = Enumerable.Range(1,3).Select(i => GameObject.Find("Camp Skill " + i))
                    .Single(t => SkillArt(t) == PortalSkill.LifeReserve.Illustration());
                Assert.That(choice.GetComponentInChildren<TMP_Text>().text,
                    Is.EqualTo(localization.Translate(PortalSkill.LifeReserve.DescriptionKey())));
                CaptureGear("skills-motion-00");
                Click(choice.name);
                yield return null;
                Assert.That(ReadLabel("Hero Health"), Does.Contain((stats.hp+12).ToString()));
                Assert.That(GameObject.Find("RouteAction").GetComponent<Button>().interactable, Is.True);
                CaptureGear("skills-selected");
                CaptureGear("skills-motion-01");
                Click("RouteAction");
                for (int frame=2; frame<28; frame++)
                {
                    yield return new WaitForSeconds(.11f);
                    CaptureGear("skills-motion-" + frame.ToString("D2"));
                }
                Assert.That(ReadLabel("Hero Health"), Does.Contain((stats.hp+12).ToString()));
                Assert.That(GameObject.Find("AcquiredModifier").transform.Find("Value").GetComponent<TMP_Text>().text,
                    Is.EqualTo(localization.Translate(PortalSkill.LifeReserve.NameKey())));
                CaptureGear("skills-active");
                SetPortalServices();
                Click("DungeonBack");
                yield return WaitForScene(GameSceneNames.Menu);
                AssertPortalPage();
            }
            finally
            {
                SetService(nameof(AppServices.SaveService),previousSave);
                fixture.Delete();
                SetService(nameof(AppServices.RemoteConfig), previousConfig);
                SetService(nameof(AppServices.ServerTime), previousClock);
                var currentMenu = Object.FindAnyObjectByType<MenuSceneController>();
                if (currentMenu != null) Object.DestroyImmediate(currentMenu.gameObject);
                foreach (var name in new[] { "Menu Canvas", "Menu Camera", "Menu EventSystem" })
                {
                    var target = GameObject.Find(name);
                    if (target != null) Object.DestroyImmediate(target);
                }
                localization.SetLanguage(language);
            }
        }

        private static void AssertStarterSwordGrip(RoundFighterRig rig)
        {
            var blade = rig.Held.Find("weapon").GetComponent<SpriteRenderer>();
            var paw = rig.Held.Find("sword_near").GetComponent<SpriteRenderer>();
            Assert.That(blade.sprite.name, Is.EqualTo("plasma_weapon"));
            Assert.That(paw.sprite.name, Is.EqualTo("grip"));
            Vector2 ArtworkPoint(SpriteRenderer renderer, float x, float y)
            {
                var sprite = renderer.sprite;
                var local = (new Vector2(x, sprite.rect.height - y) - sprite.pivot) / sprite.pixelsPerUnit;
                return rig.transform.InverseTransformPoint(renderer.transform.TransformPoint(local));
            }
            var wrap = ArtworkPoint(blade, 53, 172);
            var palm = ArtworkPoint(paw, 42, 34);
            Assert.That(Vector2.Distance(palm, wrap), Is.LessThan(6f), "Bare paw centered between pommel and guard");
            Vector2 pivot = rig.transform.InverseTransformPoint(rig.Held.position);
            Assert.That(Vector2.Distance(pivot, wrap), Is.LessThan(3f), "Sword rotates about its handle");
            var fingers = ArtworkPoint(paw, 67, 31) - ArtworkPoint(paw, 10, 39);
            Assert.That(Vector2.Dot(fingers.normalized, Vector2.down), Is.GreaterThan(.93f));
        }

        internal static void CaptureGear(string id)
        {
            bool skills = id.StartsWith("skills-", StringComparison.Ordinal);
            if (Environment.GetEnvironmentVariable(skills ? "PORTAL_SKILL_CAPTURE" : "PORTAL_GEAR_CAPTURE")!="1") return;
            var folder=Path.Combine(Application.dataPath,"..","Captures",skills ? "portal-skills" : id.StartsWith("headwear-", StringComparison.Ordinal) ? "headwear-15" : "portal-gear");
            Directory.CreateDirectory(folder);
            // Render the running scene with its active overlay canvases into the same output.
            var camera=Object.FindObjectsByType<Camera>(FindObjectsSortMode.None).First(c=>c.isActiveAndEnabled);
            var overlays=Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)
                .Where(c=>c.isRootCanvas && c.renderMode==RenderMode.ScreenSpaceOverlay).ToArray();
            var target=RenderTexture.GetTemporary(1280,720,24);
            var previous=RenderTexture.active;
            var oldTarget=camera.targetTexture;
            var saved=overlays.Select(c=>(c.worldCamera,c.planeDistance)).ToArray();
            var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
            try
            {
                camera.targetTexture=target;
                foreach(var canvas in overlays)
                {
                    canvas.renderMode=RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera=camera;
                    canvas.planeDistance=camera.nearClipPlane+.5f;
                }
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active=target;
                tex.ReadPixels(new Rect(0,0,1280,720),0,0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(folder,id+".png"),tex.EncodeToPNG());
            }
            finally
            {
                for(int i=0;i<overlays.Length;i++)
                {
                    overlays[i].worldCamera=saved[i].worldCamera;
                    overlays[i].planeDistance=saved[i].planeDistance;
                    overlays[i].renderMode=RenderMode.ScreenSpaceOverlay;
                }
                camera.targetTexture=oldTarget;
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(tex);
                Canvas.ForceUpdateCanvases();
            }
        }

        private static IEnumerator WaitForScene(string expected)
        {
            var deadline = Time.realtimeSinceStartup + 12f;
            while (SceneManager.GetActiveScene().name != expected && Time.realtimeSinceStartup < deadline)
                yield return null;
            yield return null;
            Assert.That(SceneManager.GetActiveScene().name, Is.EqualTo(expected));
        }

        private static void AssertStandaloneModal(Transform modal)
        {
            foreach (var mode in new[] { "Map", "Raid", "Arena", "Bosses", "Portal" })
                Assert.That(modal.Find("Campaign Mode Tab " + mode), Is.Null, mode);
            Assert.That(GameObject.Find("Star Atlas"), Is.Not.Null);
        }

        private static void Click(string name)
        {
            var target = GameObject.Find(name);
            Assert.That(target, Is.Not.Null, name);
            var pointer = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(target, pointer, ExecuteEvents.pointerClickHandler);
        }

        private static void AssertGate(string resource)
        {
            var artwork = GameObject.Find("Portal Gate");
            Assert.That(artwork, Is.Not.Null);
            var image = artwork.GetComponent<Image>();
            Assert.That(image.rectTransform.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(image.sprite.texture.name, Is.EqualTo(resource));
            Assert.That(image.raycastTarget, Is.False);
            Assert.That(artwork.transform.Find("Portal Card Frame"), Is.Not.Null);
        }

        private static void AssertPortalPage()
        {
            var page = GameObject.Find("Portal Page");
            Assert.That(page, Is.Not.Null);
            var background = page.transform.Find("Portal Menu Background").GetComponent<Image>();
            Assert.That(background.sprite.texture.name, Is.EqualTo("portal_ship_workshop"));
            Assert.That(background.rectTransform.anchorMin, Is.EqualTo(Vector2.zero));
            Assert.That(background.rectTransform.anchorMax.x, Is.EqualTo(1f));
            Assert.That(background.rectTransform.anchorMax.y, Is.EqualTo(1f));
        }

        private static void AssertInventoryLayout()
        {
            var stats = FindRect("Portal Inventory Stats");
            Assert.That(stats.GetComponent<Image>().sprite,
                Is.SameAs(GlassUiStyle.Sprite(GlassUiStyle.PearlDetails, GlassUiStyle.PearlDetailsBorder)));
            var items = FindRect("Portal Inventory Items");
            var hero = FindRect("Portal Raccoon Preview");
            var level = FindRect("Portal XP Track");
            Assert.That(stats.anchorMin.x, Is.GreaterThan(hero.anchorMax.x));
            Assert.That(items.anchorMax.x, Is.LessThan(hero.anchorMin.x));
            // The raccoon stands on the inventory pedestal, midway between the side worn-gear columns.
            Assert.That(hero.anchorMin.x, Is.EqualTo(.6125f).Within(.001f));
            Assert.That(hero.anchorMin.y, Is.EqualTo(.272f).Within(.001f));
            Assert.That(GameObject.Find("Portal Menu Background").GetComponent<Image>().sprite.texture.name,
                Is.EqualTo("portal_ship_workshop"));
            Assert.That(level.anchorMax.y, Is.LessThan(hero.anchorMin.y));
            Assert.That(FindRect("Portal Page Tab Inventory").anchorMax.y, Is.LessThan(items.anchorMin.y));
            Assert.That(FindRect("Portal Inventory Filters").childCount, Is.EqualTo(6));
            Assert.That(GameObject.Find("Portal Equipment Details"), Is.Null);
            var leftUpper = FindRect("Portal Worn Slot portalGear.artifacts").anchorMin;
            var rightUpper = FindRect("Portal Worn Slot portalMenu.shields").anchorMin;
            var leftLower = FindRect("Portal Worn Slot portalMenu.gloves").anchorMin;
            var rightLower = FindRect("Portal Worn Slot portalMenu.boots").anchorMin;
            Assert.That((leftUpper.x + rightUpper.x) * .5f, Is.EqualTo(hero.anchorMin.x).Within(.001f));
            Assert.That(leftUpper.y, Is.EqualTo(rightUpper.y));
            Assert.That(leftLower.x, Is.EqualTo(leftUpper.x));
            Assert.That(rightLower.x, Is.EqualTo(rightUpper.x));
            Assert.That(leftLower.y, Is.EqualTo(rightLower.y).And.LessThan(leftUpper.y));
            Assert.That(FindRect("Portal Worn Slot portalMenu.helmets").anchorMin.y, Is.GreaterThan(leftUpper.y));
            foreach (var key in new[] { "portalMenu.helmets", "portalGear.artifacts", "portalMenu.shields", "portalMenu.gloves", "portalMenu.boots" })
            {
                var slot = FindRect("Portal Worn Slot " + key);
                Assert.That(slot.GetComponent<Image>().sprite,
                    Is.SameAs(GlassUiStyle.Sprite(slot.Find("Item Icon") != null ? GlassUiStyle.PearlSelectedCard : GlassUiStyle.PearlCard,
                        GlassUiStyle.PearlCardBorder)), key);
                var card = Corners(slot);
                Assert.That(slot.rect.height, Is.GreaterThan(60f), key);
                Assert.That(card[0].x, Is.GreaterThanOrEqualTo(Corners(items)[2].x), key);
                Assert.That(card[2].x, Is.LessThanOrEqualTo(Corners(stats)[0].x + 1f), key);
                var icon = slot.Find("Item Icon") as RectTransform;
                if (icon == null) continue;
                // The card takes the proportions of the worn item, so the image stays inside its frame.
                var sprite = icon.GetComponent<Image>().sprite;
                float itemAspect = sprite.rect.width / sprite.rect.height;
                float cardAspect = slot.rect.width / slot.rect.height;
                Assert.That(cardAspect > 1f, Is.EqualTo(itemAspect > 1f), key);
                var inner = Corners(icon);
                Assert.That(inner[0].x >= card[0].x && inner[2].x <= card[2].x && inner[0].y >= card[0].y && inner[2].y <= card[2].y, key);
            }
            foreach (Transform filter in FindRect("Portal Inventory Filters"))
            {
                var image = filter.Find("Item Icon")?.GetComponent<Image>();
                if (image != null) Assert.That(image.sprite, Is.Not.Null, filter.name);
            }

            var xp = AppServices.Economy?.CommanderExperience ?? 0;
            Assert.That(ReadLabel("Portal Level Number"), Is.EqualTo(CommanderProgressionTable.GetLevel(xp).ToString()));
            Assert.That(GameObject.Find("weapon Preview").GetComponent<Image>().sprite, Is.Not.Null);
        }

        private static Vector3[] Corners(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return corners;
        }

        private static RectTransform FindRect(string name)
        {
            var element = GameObject.Find(name);
            Assert.That(element, Is.Not.Null, name);
            return (RectTransform)element.transform;
        }

        private static string ReadLabel(string name) => GameObject.Find(name).GetComponent<TMP_Text>().text;

        private static void SetService(string property, object value) => typeof(AppServices).GetProperty(property).SetValue(null, value);

        private sealed class PortalConfig : IRemoteConfigService
        {
            public string Start;
            public string End;
            public bool GetBool(string key, bool fallback) => fallback;
            public int GetInt(string key, int fallback) => fallback;
            public float GetFloat(string key, float fallback) => fallback;
            public string GetString(string key, string fallback) => key switch
            {
                "portal_event_start_utc" => Start ?? fallback,
                "portal_event_end_utc" => End ?? fallback,
                _ => fallback
            };
        }

        private sealed class PortalClock : IServerTimeService
        {
            public bool IsServerAuthoritative => true;
            public DateTime UtcNow { get; set; } = new(2025, 2, 3, 0, 0, 0, DateTimeKind.Utc);
        }

        private static Sprite SkillArt(GameObject card) =>
            card.GetComponentsInChildren<Image>().Single(i => i.name == "Illustration").sprite;
    }
}
