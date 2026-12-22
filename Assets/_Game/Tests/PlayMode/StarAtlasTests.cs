using System.Collections;
using System.Collections.Generic;
using System.IO;
using Game.App;
using Game.Core;
using Game.Data.Save;
using Game.Progression;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class StarAtlasTests
    {
        private sealed class AtlasCalendar : Game.Infrastructure.IServerTimeService, Game.Infrastructure.IRemoteConfigService
        {
            public bool IsServerAuthoritative => true;
            public System.DateTime UtcNow { get; set; } = new(2026, 12, 18, 15, 59, 59, System.DateTimeKind.Utc);
            public int Arena = 5, Bosses = 6;
            public bool GetBool(string key, bool fallback) => fallback;
            public int GetInt(string key, int fallback) => key switch
            {
                "arena_unlock_level" => Arena, "bosses_unlock_level" => Bosses, _ => fallback
            };
            public float GetFloat(string key, float fallback) => fallback;
            public string GetString(string key, string fallback) => key switch
            {
                "seasonal_event_id" => "ice_signal",
                "seasonal_event_start_utc" => "2026-12-18T16:00:01Z",
                "seasonal_event_end_utc" => "2026-12-19T16:00:00Z",
                _ => fallback
            };
        }

        [TestCase(12, 18, 16)]
        [TestCase(7, 17, 15)]
        [TestCase(3, 27, 16)]
        [TestCase(10, 23, 15)]
        public void PortalOpensAtKyivSixAndRunsFor48Hours(int month, int day, int hourUtc)
        {
            var start = new System.DateTime(2026, month, day, hourUtc, 0, 0, System.DateTimeKind.Utc);
            var window = AtlasEventWindow.WeeklyPortal(start.AddSeconds(-1));
            Assert.That(window.StartUtc, Is.EqualTo(start));
            Assert.That(window.Contains(start.AddSeconds(-1)), Is.False);
            Assert.That(window.Contains(start), Is.True);
            var end = start.AddHours(48);
            Assert.That(AtlasEventWindow.WeeklyPortal(end.AddSeconds(-1)).EndUtc, Is.EqualTo(end));
            Assert.That(window.Contains(end), Is.False);
            var next = start.AddDays(7).AddHours(month == 3 ? -1 : month == 10 ? 1 : 0);
            Assert.That(AtlasEventWindow.WeeklyPortal(end).StartUtc, Is.EqualTo(next));
        }

        [UnityTest]
        public IEnumerator AccessAndCalendarChangeWhileAtlasIsOpen()
        {
            MenuSceneController.EnsureCreated();
            var previousSave = AppServices.SaveService;
            var previousEconomy = AppServices.Economy;
            var previousConfig = AppServices.RemoteConfig;
            var previousClock = AppServices.ServerTime;
            var language = AppServices.Localization.LanguageCode;
            var previousForce = Game.Data.Progression.CommanderProgressionTable.ForceMaxLevel;
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".json"));
            save.LoadOrCreate().Data.settings.hasSelectedLanguage = true;
            var calendar = new AtlasCalendar();
            string captureDir = Path.Combine(Application.dataPath, "../Logs/AtlasQa");
            void Capture(string name)
            {
                if (File.Exists(Path.Combine(captureDir, "capture.enabled")))
                    CrewLoungeTests.Capture(name, captureDir, width: 1846, height: 852);
            }
            bool Can(string mode) => GameObject.Find("Campaign Mode Tab " + mode).GetComponent<Button>().IsInteractable();
            void Level(int level)
            {
                int required = Game.Data.Progression.CommanderProgressionTable.GetExperienceRequiredForLevel(level);
                int delta = required - AppServices.Economy.CommanderExperience;
                if (delta > 0)
                    AppServices.Economy.Grant(new Game.Data.Progression.ProgressionReward(0,delta,0),
                        "test", "atlas", "atlas-" + level);
            }
            void Advance() => calendar.UtcNow = calendar.UtcNow.AddSeconds(1);
            try
            {
                SetService(nameof(AppServices.SaveService), save);
                SetService(nameof(AppServices.Economy), new Game.Economy.EconomyService(save.Current));
                SetService(nameof(AppServices.RemoteConfig), calendar);
                SetService(nameof(AppServices.ServerTime), calendar);
                Game.Data.Progression.CommanderProgressionTable.ForceMaxLevel = false;
                save.Current.settings.adminModeEnabled = false;
                save.Current.campaign.completedMissionIds.Clear();
                Level(1);
                AppServices.Localization.SetLanguage("uk");
                yield return null;
                DismissDailyLogin();
                Click("Play Button");
                yield return null;
                AssertAtlasHit("Atlas Sector 1");
                AssertAtlasHit("Atlas Seasonal Dock");
                Assert.That(Can("Raid") || Can("Arena") || Can("Bosses"), Is.False);
                Assert.That(GameObject.Find("Atlas Portal Art").GetComponent<Image>().sprite.texture.name, Is.EqualTo("atlas_portal_closed"));
                string LocalDate(System.DateTime utc) => utc.ToLocalTime().ToString("dd.MM HH:mm",
                    System.Globalization.CultureInfo.GetCultureInfo("uk"));
                Assert.That(Text("Atlas Portal Schedule"), Does.Contain(LocalDate(calendar.UtcNow.AddSeconds(1))));
                Capture("01-start");
                Click("Atlas Seasonal Dock");
                yield return null;
                Assert.That(Text("Dock Message"), Is.EqualTo(AppServices.Localization.Translate("starAtlas.dockInfo")));
                Capture("02-notice");
                Click("Close Seasonal Dock");
                Advance();
                yield return null;
                Assert.That(Text("Atlas Portal Schedule"), Does.Contain("48:00:00"));
                Assert.That(GameObject.Find("Atlas Portal Art").GetComponent<Image>().sprite.texture.name, Is.EqualTo("atlas_portal"));
                Capture("03-portal");
                Advance();
                yield return null;
                Assert.That(Text("Atlas Portal Schedule"), Does.Contain("47:59:59"));
                Assert.That(GameObject.Find("Atlas Dock Art").GetComponent<Image>().sprite.texture.name, Is.EqualTo("atlas_dock_ice"));
                Capture("04-event");
                Click("Atlas Seasonal Dock");
                yield return null;
                Assert.That(GameObject.Find("Ice Signal Window"), Is.Not.Null);
                Capture("05-window");
                Click("Close Seasonal Dock");
                foreach (var mission in AppServices.Missions)
                    if (mission.ChapterId == "chapter.basics") save.Current.campaign.completedMissionIds.Add(mission.MissionId);
                Level(5);
                Advance();
                yield return null;
                Assert.That(Can("Raid"), Is.False);
                Assert.That(Can("Arena"), Is.True);
                Assert.That(Can("Bosses"), Is.False);
                calendar.Arena = 7;
                Level(6);
                Advance();
                yield return null;
                Assert.That(Can("Arena"), Is.False);
                Assert.That(Can("Bosses"), Is.True);
                calendar.Arena = 5;
                foreach (var planet in CampaignPlanetCatalog.Sectors[0].Planets)
                    foreach (var mission in AppServices.Missions)
                        if (mission.ChapterId == planet.ChapterId && !save.Current.campaign.completedMissionIds.Contains(mission.MissionId))
                            save.Current.campaign.completedMissionIds.Add(mission.MissionId);
                calendar.UtcNow = new System.DateTime(2026,12,20,15,59,59,System.DateTimeKind.Utc);
                yield return null;
                Assert.That(Can("Raid") && Can("Arena") && Can("Bosses"), Is.True);
                Assert.That(Text("Atlas Portal Schedule"), Does.Contain("00:00:01"));
                Capture("06-unlocked");
                Advance();
                yield return null;
                Assert.That(Text("Atlas Portal Schedule"), Does.Contain(LocalDate(calendar.UtcNow.AddDays(5))));
                Assert.That(GameObject.Find("Atlas Portal Art").GetComponent<Image>().sprite.texture.name, Is.EqualTo("atlas_portal_closed"));
                Click("Atlas Next Page");
                yield return null;
                Assert.That(Text("Atlas Sector Range"), Is.EqualTo("05–08"));
                Capture("07-page");
            }
            finally
            {
                DestroyMenu();
                SetService(nameof(AppServices.SaveService), previousSave);
                SetService(nameof(AppServices.Economy), previousEconomy);
                SetService(nameof(AppServices.RemoteConfig), previousConfig);
                SetService(nameof(AppServices.ServerTime), previousClock);
                Game.Data.Progression.CommanderProgressionTable.ForceMaxLevel = previousForce;
                AppServices.Localization.SetLanguage(language);
                save.Delete();
            }
        }

        [UnityTest]
        public IEnumerator PlayOpensLocalizedAtlasAndEachDestinationReturnsToIt()
        {
            AppServices.Initialize();
            DestroyMenu();
            var localization = AppServices.Localization;
            var initialLanguage = localization.LanguageCode;
            var unlocked = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid() + ".json"));
            unlocked.LoadOrCreate().Data.settings.hasSelectedLanguage = true;
            var oldSave = AppServices.SaveService;
            var oldEconomy = AppServices.Economy;
            try
            {
                unlocked.Current.profile.commanderExperience = Game.Data.Progression.CommanderProgressionTable.GetExperienceRequiredForLevel(6);
                foreach (var mission in AppServices.Missions)
                    unlocked.Current.campaign.completedMissionIds.Add(mission.MissionId);
                SetService(nameof(AppServices.SaveService), unlocked);
                SetService(nameof(AppServices.Economy), new Game.Economy.EconomyService(unlocked.Current));
                MenuSceneController.EnsureCreated();
                yield return null;
                DismissDailyLogin();
                Click("Play Button");
                Assert.That(GameObject.Find("Star Atlas"), Is.Not.Null, "Play must open the atlas.");
                yield return null;
                Canvas.ForceUpdateCanvases();
                var header = GameObject.Find("Atlas Header").GetComponent<GlassMenuHeader>();
                Assert.That(header.Title.text, Is.EqualTo(localization.Translate("starAtlas.title")));
                Assert.That(Text("Atlas Coins Value"), Is.EqualTo(Text("Coins Value")));
                Assert.That(Text("Atlas Premium Value"), Is.EqualTo(Text("Premium Value")));
                AssertAtlasHit("Atlas Settings");
                AssertAtlasHit("Atlas Back");
                var arena = (RectTransform)GameObject.Find("Campaign Mode Tab Arena").transform;
                var wallet = (RectTransform)GameObject.Find("Atlas Coins").transform;
                Assert.That(arena.TransformPoint(arena.rect.max).y, Is.LessThan(wallet.TransformPoint(wallet.rect.min).y));
                var backdrop = GameObject.Find("Star Atlas").GetComponent<Image>();
                Assert.That(backdrop.sprite, Is.Not.Null);
                Assert.That(backdrop.rectTransform.rect.size, Is.EqualTo(((RectTransform)backdrop.canvas.transform).rect.size));
                foreach (var name in new[] { "Atlas Route", "Atlas Sector Badge", "Atlas Arena Plaque", "Atlas Pagination" })
                {
                    var renderer = GameObject.Find(name).GetComponent<CanvasRenderer>();
                    Assert.That(renderer, Is.Not.Null, name);
                    Assert.That(renderer.GetMesh()?.vertexCount ?? 0, Is.GreaterThan(3), name);
                }
                foreach (var language in new[] { "en", "de", "ar", "uk" })
                {
                    localization.SetLanguage(language);
                    Assert.That(Text("Play Label"), Is.EqualTo(localization.Translate("mode.map")));
                    Assert.That(Text("Atlas Title"), Is.EqualTo(localization.Translate("starAtlas.title")));
                    Assert.That(Text("Atlas Sector Name 1"), Is.EqualTo(localization.Translate(CampaignPlanetCatalog.Sectors[0].LocalizationKey)));
                    Canvas.ForceUpdateCanvases();
                    foreach (var text in GameObject.Find("Star Atlas").GetComponentsInChildren<TMP_Text>())
                    {
                        text.ForceMeshUpdate();
                        Assert.That(text.isTextTruncated, Is.False, language + " " + text.name);
                    }
                }
                Assert.That(Text("Atlas Sector Range"), Is.EqualTo("01–04"));
                Assert.That(CampaignPlanetCatalog.Sectors.Length, Is.EqualTo(2));
                Assert.That(GameObject.Find("Atlas Sector 3").GetComponent<Button>().interactable, Is.False);
                Assert.That(GameObject.Find("Atlas Sector 4").GetComponent<Button>().interactable, Is.False);
                var stills = System.Environment.GetEnvironmentVariable("GAME_ATLAS_REVIEW_STILLS");
                CrewLoungeTests.Capture("atlas-01-04", stills);
                // A language change rebuilds the atlas. Sample positions after its first rendered layout.
                yield return null;
                var backdropArt = GameObject.Find("Star Atlas").GetComponent<Image>();
                var fixedArt = GameObject.Find("Atlas Raid Art").GetComponent<Image>();
                var raidPosition = fixedArt.transform.position;
                AssertAtlasHit("Atlas Next Page");
                Click("Atlas Next Page");
                yield return null;
                Assert.That(Text("Atlas Sector Range"), Is.EqualTo("05–08"));
                Assert.That(GameObject.Find("Star Atlas").GetComponent<Image>(), Is.SameAs(backdropArt));
                Assert.That(GameObject.Find("Atlas Raid Art").GetComponent<Image>(), Is.SameAs(fixedArt));
                Assert.That(fixedArt.transform.position, Is.EqualTo(raidPosition));
                var regionTextures = new List<string>();
                foreach (var art in GameObject.Find("Atlas Sectors").GetComponentsInChildren<Image>())
                    if (art.name == "Atlas Region Art")
                    {
                        regionTextures.Add(art.sprite.texture.name);
                        Assert.That(art.color, Is.EqualTo(Color.white));
                        Assert.That(art.material.name, Is.EqualTo("atlas_sectors_05_08_grade"));
                        Assert.That(art.material.shader.isSupported, Is.True);
                    }
                Assert.That(regionTextures, Is.EqualTo(new[] { "atlas_sectors_05_08" }));
                for (int index = 4; index < 8; index++)
                {
                    var name = GameObject.Find("Atlas Sector Name " + (index + 1)).GetComponent<TMP_Text>();
                    var badge = name.transform.parent;
                    Assert.That(name.text, Is.EqualTo(localization.Translate(CampaignPlanetCatalog.AtlasSectors[index].LocalizationKey)));
                    var medallion = badge.Find("Sector Medallion/Atlas Sector Number");
                    Assert.That(medallion, Is.Not.Null);
                    Assert.That(medallion.GetComponent<TMP_Text>().text, Is.EqualTo((index + 1).ToString("00")));
                    name.ForceMeshUpdate();
                    Assert.That(name.textInfo.lineCount, Is.EqualTo(1), name.text);
                    Assert.That(name.isTextTruncated, Is.False, name.text);
                }
                Assert.That(GameObject.Find("Atlas Sector 5").GetComponent<Button>().interactable, Is.False);
                Assert.That(GameObject.Find("Atlas Next Page").GetComponent<Button>().interactable, Is.False);
                CrewLoungeTests.Capture("atlas-05-08", stills);
                yield return null;
                Click("Campaign Mode Tab Bosses");
                Assert.That(GameObject.Find("Bosses Map"), Is.Not.Null);
                Click("Close Campaign Card");
                Assert.That(Text("Atlas Sector Range"), Is.EqualTo("05–08"));
                AssertAtlasHit("Atlas Previous Page");
                Click("Atlas Previous Page");
                Assert.That(Text("Atlas Sector Range"), Is.EqualTo("01–04"));
                Assert.That(GameObject.Find("Atlas Boss Sphere").GetComponent<Image>().sprite.texture.name, Is.Not.Empty);
                foreach (var pair in new[] {
                    ("Atlas Sector 2", "Campaign Sector Header"), ("Campaign Mode Tab Raid", "Raid Preview"),
                    ("Campaign Mode Tab Arena", "Campaign Mode Content"), ("Campaign Mode Tab Bosses", "Boss Name"),
                    ("Campaign Mode Tab Portal", "Portal Gate") })
                {
                    // The GraphicRaycaster receives draw depths after the rebuilt Canvas renders.
                    yield return null;
                    AssertAtlasHit(pair.Item1);
                    Click(pair.Item1);
                    var overlay = GameObject.Find("Campaign Card Overlay");
                    var atlas = backdropArt.GetComponent<CanvasGroup>();
                    Assert.That(overlay.transform.GetSiblingIndex(), Is.GreaterThan(atlas.transform.GetSiblingIndex()));
                    Assert.That(atlas.interactable || atlas.blocksRaycasts, Is.False);
                    if (pair.Item1 == "Campaign Mode Tab Portal")
                    {
                        Assert.That(GameObject.Find("Atlas Header"), Is.Not.Null);
                        Assert.That(GameObject.Find("Campaign Header"), Is.Null);
                    }
                    else
                    {
                        Assert.That(GameObject.Find("Atlas Header"), Is.Null);
                        Assert.That(GameObject.Find("Campaign Header"), Is.Not.Null);
                    }
                    Assert.That(overlay.transform.Find("Campaign Card/Campaign Mode Tab Map"), Is.Null);
                    Assert.That(GameObject.Find(pair.Item2), Is.Not.Null, pair.Item1);
                    if (pair.Item1 != "Atlas Sector 2")
                        CrewLoungeTests.Capture("modal-" + pair.Item1.Replace("Campaign Mode Tab ", "").ToLowerInvariant(), stills);
                    if (pair.Item1 == "Atlas Sector 2")
                        Assert.That(Text(pair.Item2), Is.EqualTo(localization.Translate(CampaignPlanetCatalog.Sectors[1].LocalizationKey)));
                    Click("Close Campaign Card");
                    Assert.That(GameObject.Find("Star Atlas").GetComponent<Image>(), Is.SameAs(backdropArt));
                    Assert.That(atlas.interactable && atlas.blocksRaycasts, Is.True);
                    Assert.That(GameObject.Find("Atlas Header"), Is.Not.Null);
                }
                Click("Atlas Back");
                Assert.That(GameObject.Find("Star Atlas"), Is.Null);
            }
            finally
            {
                DestroyMenu();
                SetService(nameof(AppServices.SaveService), oldSave);
                SetService(nameof(AppServices.Economy), oldEconomy);
                unlocked.Delete();
                localization.SetLanguage(initialLanguage);
            }
        }

        [UnityTest]
        public IEnumerator AllSectorDetailsShareTheSettingsRightEdge()
        {
            MenuSceneController.EnsureCreated();
            try
            {
                yield return null;
                DismissDailyLogin();
                Click("Play Button");
                yield return null;
                Click("Atlas Sector 1");
                for (var i = 0; i < CampaignPlanetCatalog.Sectors.Length; i++)
                {
                    yield return null;
                    Canvas.ForceUpdateCanvases();
                    Assert.That(GameObject.Find("Campaign Sector Progress Card"), Is.Null);
                    float RightEdge(string name)
                    {
                        var rect = (RectTransform)GameObject.Find(name).transform;
                        return RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(new Vector3(rect.rect.xMax, 0f))).x;
                    }
                    Assert.That(RightEdge("Campaign Map Details"), Is.EqualTo(RightEdge("Campaign Settings")).Within(1f));
                    CrewLoungeTests.Capture($"sector-{i + 1}", System.Environment.GetEnvironmentVariable("GAME_ATLAS_REVIEW_STILLS"));
                    if (i + 1 < CampaignPlanetCatalog.Sectors.Length)
                    {
                        Click("Close Campaign Card");
                        Click($"Atlas Sector {i + 2}");
                    }
                }
            }
            finally
            {
                DestroyMenu();
            }
        }

        [UnityTest]
        public IEnumerator SectorMapShowsConstellationsAndUsesLiveProgress()
        {
            MenuSceneController.EnsureCreated();
            var originalSave = AppServices.SaveService;
            var localization = AppServices.Localization;
            var initialLanguage = localization.LanguageCode;
            var save = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath,
                $"sector-map-{System.Guid.NewGuid():N}.json"));
            save.LoadOrCreate().Data.settings.hasSelectedLanguage = true;
            try
            {
                SetService(nameof(AppServices.SaveService), save);
                foreach (var mission in AppServices.Missions)
                    if (mission != null && mission.ChapterId == CampaignPlanetCatalog.Sectors[0].Planets[0].ChapterId && mission.Difficulty == 0)
                        save.Current.campaign.completedMissionIds.Add(mission.MissionId);
                localization.SetLanguage("uk");
                yield return null;
                DismissDailyLogin();
                AssertAtlasHit("Play Button");
                Click("Play Button");
                yield return null;
                AssertAtlasHit("Atlas Sector 1");
                Click("Atlas Sector 1");
                yield return null;

                Assert.That(GameObject.Find("Campaign Planet 6"), Is.Null);
                Assert.That(GameObject.Find("Campaign Planet 5/Planet Skin").GetComponent<Image>().sprite.texture.name, Is.EqualTo("atlas_planet_skelomist"));
                AssertConstellationSpacing(CampaignPlanetCatalog.Sectors[0]);
                Assert.That(GameObject.Find("Campaign Mission Card 2").GetComponent<Button>().interactable, Is.True);
                Assert.That(GameObject.Find("Campaign Mission Card 3").GetComponent<Button>().interactable, Is.False,
                    "A regular profile must complete Normal before selecting Hard");
                var destination = System.Environment.GetEnvironmentVariable("GAME_ATLAS_REVIEW_STILLS");
                void CaptureMap(string name) => CrewLoungeTests.Capture(name, destination, "Menu Canvas", 1846, 852);
                GameObject Row(int i) => GameObject.Find($"Campaign Mission Card {i}");
                Assert.That(GameObject.Find("Difficulty Progress Number"), Is.Null);
                Assert.That(GameObject.Find("Campaign Mission 1 Completed"), Is.Not.Null);
                Assert.That(GameObject.Find("Selected Mission Marker").transform.parent.gameObject, Is.EqualTo(Row(2)));
                Assert.That(GameObject.Find("Open Selected Mission"), Is.Not.Null);
                AssertAtlasHit("Open Selected Mission");
                for (int i = 1; i <= 2; i++)
                {
                    var link = GameObject.Find("Difficulty Progress Arrow " + i).GetComponent<Image>();
                    Assert.That(link.rectTransform.position.y, Is.LessThan(Row(i).transform.position.y));
                    Assert.That(link.rectTransform.position.y, Is.GreaterThan(Row(i+1).transform.position.y));
                }
                Assert.That(GameObject.Find("Difficulty Progress Arrow 1").GetComponent<Image>().color,
                    Is.Not.EqualTo(GameObject.Find("Difficulty Progress Arrow 2").GetComponent<Image>().color));
                CaptureMap("pioneers");
                CrewLoungeTests.Capture("standard", destination, "Menu Canvas", 1536, 864);
                Click("Campaign Planet 2");
                yield return null;
                Assert.That(Row(1).GetComponent<Button>().interactable, Is.True);
                Assert.That(Row(2).GetComponent<Button>().interactable, Is.False);
                CaptureMap("next-planet");
                Click("Campaign Planet 1");
                yield return null;
                CaptureMap("back-planet");
                save.Current.settings.adminModeEnabled = true;
                Click("Campaign Planet 1");
                yield return null;
                Click("Campaign Mission Card 3");
                yield return null;
                Assert.That(GameObject.Find("Selected Mission Marker").transform.parent.gameObject, Is.EqualTo(Row(3)));
                save.Current.settings.adminModeEnabled = false;
                foreach (var mission in AppServices.Missions)
                    if (mission != null && mission.ChapterId == CampaignPlanetCatalog.Sectors[0].Planets[0].ChapterId && mission.Difficulty > 0)
                        save.Current.campaign.completedMissionIds.Add(mission.MissionId);
                Click("Close Campaign Card");
                Click("Atlas Sector 1");
                yield return null;
                var positions = new Vector2[5];
                for (var i = 0; i < positions.Length; i++)
                    positions[i] = ((RectTransform)GameObject.Find($"Campaign Planet {i + 1}").transform).anchoredPosition;
                for (var i = 1; i < positions.Length; i++)
                {
                    Assert.That(positions[i].x, Is.GreaterThan(positions[i - 1].x));
                    Assert.That(positions[i].y > positions[i - 1].y, Is.EqualTo(i % 2 == 0));
                }
                Click("Campaign Planet 1");
                yield return null;
                for (var i = 1; i <= 3; i++)
                {
                    var portrait = Row(i).transform.Find("Difficulty Droid").GetComponent<Image>();
                    Assert.That(portrait.sprite.texture.name, Is.EqualTo(new[] { "raid_scout", "raid_assault", "raid_heavy" }[i-1]));
                    Assert.That(Row(i).GetComponent<Button>().interactable, Is.False);
                    Assert.That(Row(i).GetComponentInChildren<TMP_Text>().isTextTruncated, Is.False);
                    Assert.That(GameObject.Find($"Campaign Mission {i} Completed").GetComponent<Image>().sprite.texture.name,
                        Is.EqualTo("liberated-hologram"));
                }
                Assert.That(GameObject.Find("Open Selected Mission"), Is.Null);
                Assert.That(GameObject.Find("Planet Liberation Seal"), Is.Not.Null);
                CaptureMap("liberated");
                Assert.That(GameObject.Find("Campaign Planet 1 Liberated").GetComponent<Image>().sprite.texture.name,
                    Is.EqualTo("liberated-hologram"));
                var locked = GameObject.Find("Campaign Planet 3");
                Assert.That(locked.GetComponent<Button>().interactable, Is.False);
                Assert.That(locked.transform.Find("Campaign Planet 3 Lock").GetComponent<Image>().sprite.texture.name,
                    Is.EqualTo("planet-lock"));
                Click("Campaign Planet 2");
                yield return null;
                Assert.That(Text("Campaign Planet Title"), Is.EqualTo(localization.Translate(CampaignPlanetCatalog.Sectors[0].Planets[1].LocalizationKey)));
                var halo = GameObject.Find("Planet Selection Halo").GetComponent<Image>();
                Assert.That(halo.transform.parent.name, Is.EqualTo("Campaign Planet 2"));
                Assert.That(GameObject.Find("Planet Pointer").transform.parent.name, Is.EqualTo("Campaign Planet 2"));
                Assert.That(GameObject.Find("Near Orbit").transform.parent.name, Is.EqualTo("Campaign Planet 2"));
                // Offscreen capture resizes the canvas. Keep the same live objects throughout the pulse check.
                var minOpacity = halo.color.a;
                var maxOpacity = minOpacity;
                var skin = halo.transform.parent.Find("Planet Skin");
                var caption = GameObject.Find("Planet 2 Caption").transform;
                var captionPosition = caption.position;
                Assert.That(halo.sprite.texture.name, Is.EqualTo("selection_glow_valtara"));
                Assert.That(halo.material.GetFloat("_PeakGain"), Is.EqualTo(1.5f));
                Assert.That(halo.transform.GetSiblingIndex(), Is.LessThan(skin.GetSiblingIndex()));
                Assert.That(GameObject.Find("Campaign Planet 1").transform.Find("Planet Selection Halo").gameObject.activeSelf, Is.False);
                var until = Time.realtimeSinceStartup + 2.1f;
                while (Time.realtimeSinceStartup < until)
                {
                    minOpacity = Mathf.Min(minOpacity, halo.color.a);
                    maxOpacity = Mathf.Max(maxOpacity, halo.color.a);
                    Assert.That(skin.localScale, Is.EqualTo(Vector3.one));
                    Assert.That(halo.rectTransform.localScale, Is.EqualTo(Vector3.one));
                    yield return null;
                }
                Assert.That(maxOpacity, Is.GreaterThan(.97f));
                Assert.That(minOpacity, Is.InRange(.54f, .60f));
                Assert.That(caption.position, Is.EqualTo(captionPosition));
                Assert.That(GameObject.Find("Campaign Planet 1/Planet Skin").transform.localScale, Is.EqualTo(Vector3.one));
                Assert.That(maxOpacity - minOpacity, Is.GreaterThan(.25f));
                Assert.That(GameObject.Find("Open Selected Mission"), Is.Not.Null);
                Assert.That(GameObject.Find("Campaign Mission 1 Description"), Is.Null);
                AssertAtlasHit("Close Campaign Card");
                AssertAtlasHit("Campaign Planet 2");
                // Repeat the hit test after the capture camera has restored the live canvas.
                CaptureMap("valtara");
                yield return null;
                AssertAtlasHit("Campaign Planet 2");
                Click("Close Campaign Card");
                Click("Atlas Sector 2");
                yield return null;
                Assert.That(Text("Campaign Sector Header"), Is.EqualTo(localization.Translate(CampaignPlanetCatalog.Sectors[1].LocalizationKey)));
                var sectorTwo = CampaignPlanetCatalog.Sectors[1];
                Assert.That(sectorTwo.Planets.Length, Is.EqualTo(7));
                Assert.That(GameObject.Find("Campaign Planet Lock Message"), Is.Not.Null);
                Assert.That(GameObject.Find("Open Selected Mission"), Is.Null);
                CaptureMap("locked");
                yield return null;
                AssertConstellationSpacing(sectorTwo);
                for (var i = 0; i < sectorTwo.Planets.Length; i++)
                {
                    var node = GameObject.Find($"Campaign Planet {i + 1}");
                    var rect = (RectTransform)node.transform;
                    Assert.That(rect.rect.width, Is.GreaterThan(260f));
                    Assert.That(node.transform.Find("Planet Skin").GetComponent<Image>().sprite.texture.name, Is.EqualTo(sectorTwo.Planets[i].MapResource));
                    Assert.That(node.GetComponent<Button>().interactable, Is.False);
                }
                foreach (var planet in CampaignPlanetCatalog.Sectors[0].Planets)
                    foreach (var mission in AppServices.Missions)
                        if (mission != null && mission.ChapterId == planet.ChapterId
                            && !save.Current.campaign.completedMissionIds.Contains(mission.MissionId))
                            save.Current.campaign.completedMissionIds.Add(mission.MissionId);
                Click("Close Campaign Card");
                yield return null;
                foreach (var mission in AppServices.Missions)
                    if (mission != null && mission.ChapterId == sectorTwo.Planets[0].ChapterId && mission.Difficulty < 2)
                        save.Current.campaign.completedMissionIds.Add(mission.MissionId);
                Click("Atlas Sector 2");
                yield return null;
                Assert.That(GameObject.Find("Campaign Planet 1").GetComponent<Button>().interactable, Is.True);
                Assert.That(GameObject.Find("Campaign Planet 8"), Is.Null);
                Assert.That(GameObject.Find("Campaign Cluster Right"), Is.Null);
                Assert.That(GameObject.Find("Campaign Cluster Left"), Is.Null);
                Assert.That(GameObject.Find("Campaign Sector Page 1"), Is.Null);
                Assert.That(GameObject.Find("Campaign Mission 2 Completed"), Is.Not.Null);
                Assert.That(GameObject.Find("Campaign Mission 3 Completed"), Is.Null);
                Assert.That(GameObject.Find("Campaign Planet 1 Liberated"), Is.Null);
                Assert.That(Row(3).GetComponent<Button>().interactable, Is.True);
                Assert.That(GameObject.Find("Selected Mission Marker").transform.parent.gameObject, Is.EqualTo(Row(3)));
                CaptureMap("storm");
                foreach (var planet in sectorTwo.Planets)
                    foreach (var mission in AppServices.Missions)
                        if (mission != null && mission.ChapterId == planet.ChapterId && mission.ChapterId != "chapter.robots"
                            && !save.Current.campaign.completedMissionIds.Contains(mission.MissionId))
                            save.Current.campaign.completedMissionIds.Add(mission.MissionId);
                save.Current.campaign.lastPlayedPlanetChapterId = "chapter.robots";
                save.Save(save.Current);
                Click("Close Campaign Card");
                Click("Atlas Back");
                yield return null;
                Click("Play Button");
                yield return null;
                Click("Atlas Sector 2");
                yield return null;
                Assert.That(Text("Campaign Planet Title"), Is.EqualTo(localization.Translate("campaign.planet.mechanis")));
                Assert.That(GameObject.Find("Campaign Planet 5").GetComponent<Button>().interactable, Is.True);
                Assert.That(GameObject.Find("Campaign Planet 6").GetComponent<Button>().interactable, Is.False);
                Click("Close Campaign Card");
                Assert.That(GameObject.Find("Star Atlas"), Is.Not.Null);
            }
            finally
            {
                SetService(nameof(AppServices.SaveService), originalSave);
                localization.SetLanguage(initialLanguage);
                save.Delete();
                DestroyMenu();
            }
        }

        private static void AssertConstellationSpacing(CampaignPlanetCatalog.Sector sector)
        {
            var template = sector.Constellation;
            var points = new Vector2[template.Length];
            var min = template[0];
            var max = min;
            for (var i = 0; i < points.Length; i++)
            {
                points[i] = ((RectTransform)GameObject.Find($"Campaign Planet {i + 1}").transform).anchoredPosition;
                min = Vector2.Min(min, template[i]);
                max = Vector2.Max(max, template[i]);
            }
            var bounds = new Bounds(points[0], Vector3.zero);
            foreach (var point in points) bounds.Encapsulate(point);
            Assert.That(bounds.size.y, Is.GreaterThan((max.y - min.y) * 1.10f));
            if (Screen.safeArea.width / Screen.safeArea.height >= 2f)
                Assert.That(bounds.size.x, Is.GreaterThan((max.x - min.x) * 1.18f));
            for (var i = 0; i < points.Length; i++)
            {
                Assert.That(Mathf.InverseLerp(bounds.min.x, bounds.max.x, points[i].x),
                    Is.EqualTo(Mathf.InverseLerp(min.x, max.x, template[i].x)).Within(.001f));
                Assert.That(Mathf.InverseLerp(bounds.min.y, bounds.max.y, points[i].y),
                    Is.EqualTo(Mathf.InverseLerp(min.y, max.y, template[i].y)).Within(.001f));
            }
        }

        [Test]
        public void BossSphereTracksVictoriesAndSkipsUnavailableEncounters()
        {
            MenuSceneController.EnsureCreated();
            var originalSave = AppServices.SaveService;
            var originalSession = AppServices.Session;
            var originalActivity = AppServices.ActivityProgress;
            var originalEconomy = AppServices.Economy;
            var path = Path.Combine(Application.temporaryCachePath, $"atlas-{System.Guid.NewGuid():N}.json");
            var save = new JsonFileSaveService(path);
            save.LoadOrCreate();
            var campaign = save.Current.campaign;
            try
            {
                SetService(nameof(AppServices.SaveService), save);
                SetService(nameof(AppServices.Session), new GameSessionService(save.Current, AppServices.Campaign, AppServices.Content));
                SetService(nameof(AppServices.ActivityProgress), new ActivityProgressService(save.Current));
                save.Current.profile.commanderExperience = Game.Data.Progression.CommanderProgressionTable.GetExperienceRequiredForLevel(6);
                SetService(nameof(AppServices.Economy), new Game.Economy.EconomyService(save.Current));
                campaign.defeatedBossIds = JsonUtility.FromJson<SaveCampaignData>("{}").defeatedBossIds;
                campaign.EnsureDefaults();
                Click("Play Button");
                AssertSphere("hunter");
                Click("Campaign Mode Tab Bosses");
                Click("Boss Slot 2");
                Click("Close Campaign Card");
                AssertSphere("hunter");
                AppServices.Session.SelectHunterBoss();
                BattleActivityBridge.ReportBattleFinished(false, false, false);
                Assert.That(save.Current.inventory.unlockedWeaponIds, Does.Not.Contain("weapon.laser-fence"));
                ReopenAtlas();
                AssertSphere("hunter");
                BattleActivityBridge.ReportBattleFinished(true, false, false);
                Assert.That(save.Current.inventory.unlockedWeaponIds, Does.Contain("weapon.laser-fence"));
                BattleActivityBridge.ReportBattleFinished(true, false, false);
                Assert.That(campaign.defeatedBossIds, Is.EqualTo(new[] { "hunter" }));
                var restored = new JsonFileSaveService(path);
                restored.LoadOrCreate();
                Assert.That(restored.Current.campaign.defeatedBossIds, Is.EqualTo(new[] { "hunter" }));
                Assert.That(restored.Current.inventory.unlockedWeaponIds.FindAll(id => id == "weapon.laser-fence").Count, Is.EqualTo(1));
                SetService(nameof(AppServices.SaveService), restored);
                campaign = restored.Current.campaign;
                ReopenAtlas();
                AssertSphere("salvager");
                Click("Campaign Mode Tab Bosses");
                Assert.That(Text("Boss Name"), Is.EqualTo(AppServices.Localization.Translate("bossLobby.salvage")));
                Click("Close Campaign Card");
                campaign.defeatedBossIds.AddRange(new[] { "salvager", "miner", "echo", "relay" });
                ReopenAtlas();
                AssertSphere("guard");
                campaign.defeatedBossIds.AddRange(new[] { "guard", "barrage" });
                ReopenAtlas();
                AssertSphere("barrage");
            }
            finally
            {
                SetService(nameof(AppServices.SaveService), originalSave);
                SetService(nameof(AppServices.Session), originalSession);
                SetService(nameof(AppServices.ActivityProgress), originalActivity);
                SetService(nameof(AppServices.Economy), originalEconomy);
                originalSession.SelectNextMission();
                save.Delete();
                DestroyMenu();
            }
        }

        private static void SetService(string name, object service) =>
            typeof(AppServices).GetProperty(name).SetValue(null, service);

        private static void DestroyMenu()
        {
            var menu = Object.FindAnyObjectByType<MenuSceneController>();
            if (menu != null) Object.DestroyImmediate(menu.gameObject);
            foreach (var name in new[] { "Menu Canvas", "Menu Camera", "Menu EventSystem" })
            {
                var obj = GameObject.Find(name);
                if (obj != null) Object.DestroyImmediate(obj);
            }
        }

        private static void AssertAtlasHit(string name)
        {
            Canvas.ForceUpdateCanvases();
            var target = GameObject.Find(name);
            var rect = (RectTransform)target.transform;
            var pointer = new PointerEventData(EventSystem.current) {
                position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.That(hits, Is.Not.Empty, name);
            Assert.That(hits[0].gameObject.GetComponentInParent<Button>()?.gameObject, Is.EqualTo(target),
                $"{name}: first hit {hits[0].gameObject.name} at {pointer.position}; screen {Screen.width}×{Screen.height}");
        }

        private static void AssertSphere(string resource) =>
            Assert.That(GameObject.Find("Atlas Boss Sphere").GetComponent<Image>().sprite.texture.name, Is.EqualTo(resource));

        private static void ReopenAtlas()
        {
            Click("Atlas Back");
            Click("Play Button");
        }

        private static void DismissDailyLogin()
        {
            if (GameObject.Find("Daily Login Close") != null)
                Click("Daily Login Close");
        }

        private static string Text(string name) => GameObject.Find(name).GetComponent<TMP_Text>().text;

        private static void Click(string name)
        {
            var obj = GameObject.Find(name);
            Assert.That(obj, Is.Not.Null, name);
            var button = obj.GetComponent<Button>();
            Assert.That(button.IsInteractable(), Is.True, name);
            button.onClick.Invoke();
        }
    }
}
