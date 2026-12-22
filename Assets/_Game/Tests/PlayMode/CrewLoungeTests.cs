using System.Collections;
using System.IO;
using System.Linq;
using Game.App;
using Game.Core;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Economy;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public sealed class CrewLoungeTests
    {
        [UnityTest]
        public IEnumerator MainPortraitOpensCrewAndBackReturnsToBridge()
        {
            AppServices.Initialize();
            var originalSave = AppServices.SaveService;
            var originalEconomy = AppServices.Economy;
            var originalSpecies = GameSessionContext.SelectedDroidId;
            var originalOverride = CommanderProgressionTable.ForceMaxLevel;
            var path = Path.Combine(Application.temporaryCachePath, "crew-" + System.Guid.NewGuid() + ".json");
            var fixture = new JsonFileSaveService(path);
            fixture.LoadOrCreate();
            fixture.Current.settings.hasSelectedLanguage = true;
            fixture.Save(fixture.Current);
            var saveProperty = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var economyProperty = typeof(AppServices).GetProperty(nameof(AppServices.Economy));
            saveProperty.SetValue(null, fixture);
            economyProperty.SetValue(null, new EconomyService(fixture.Current));
            CommanderProgressionTable.ForceMaxLevel = false;
#if UNITY_EDITOR
            var inputSettings = InputSystem.settings;
            var previousFocus = inputSettings.editorInputBehaviorInPlayMode;
            var previousBackground = inputSettings.backgroundBehavior;
            inputSettings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            inputSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#endif
            var touch = InputSystem.AddDevice<Touchscreen>();
            try
            {
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                MenuSceneController.EnsureCreated();
                yield return null;
                foreach (var name in new[] { "Daily Login Close", "Rewards Back", "Arsenal Back" })
                {
                    if (GameObject.Find(name) != null)
                        Click(name);
                    yield return null;
                }

                Click("Menu Character");
                yield return null;
                Assert.That(GameObject.Find("Crew Profile"), Is.Not.Null);
                Click("Crew Equipment");
                yield return null;
                Assert.That(GameObject.Find("Crew Gear Page"), Is.Not.Null);
                Assert.That(GameObject.Find("Portal Inventory Filters").transform.childCount, Is.EqualTo(6));
                Assert.That(GameObject.Find("Portal Inventory Item ice_weapon"), Is.Null);
                Assert.That(GameObject.Find("Portal Worn Slot portalMenu.helmets"), Is.Not.Null);
                Click("Crew Gear Back");
                yield return null;
                Assert.That(GameObject.Find("Crew Gear Page"), Is.Null);
                Assert.That(GameObject.Find("Crew Profile"), Is.Not.Null);
                Click("Crew Profile Close");
                yield return null;
                yield return null;
                Assert.That(GameObject.Find("Crew Lounge"), Is.Null);
                Assert.That(GameObject.Find("Menu Character"), Is.Not.Null);
                Assert.That(fixture.Current.inventory.selectedSpecies, Is.EqualTo("raccoon"));

                Click("Crew Button");
                Assert.That(GameObject.Find("Crew Seat raccoon"), Is.Null);
                Assert.That(GameObject.Find("Crew Seat golem"), Is.Not.Null);
                Assert.That(GameObject.Find("Crew Coins Value"), Is.Not.Null);
                Assert.That(GameObject.Find("Crew Premium Value"), Is.Not.Null);
                Capture("01-starter");
                yield return Tap(touch, "Crew Recruit", new Vector2(.18f, .30f));
                Click("Crew Candidate golem");
                Assert.That(GameObject.Find("Crew Hire").GetComponent<Button>().interactable, Is.False);
                fixture.Current.profile.commanderExperience = CommanderProgressionTable.GetExperienceRequiredForLevel(9);
                fixture.Current.economy.softCurrency = 1000;
                fixture.Save(fixture.Current);
                yield return null;
                Assert.That(GameObject.Find("Crew Profile Close").GetComponent<RectTransform>().rect.width, Is.EqualTo(105f));
                yield return Tap(touch, "Crew Profile Close", new Vector2(.50f, .50f));
                foreach (var id in new[] { "golem", "alien", "robot", "dragon" })
                {
                    yield return Tap(touch, "Crew Recruit", new Vector2(.18f, .30f));
                    yield return Tap(touch, "Crew Candidate " + id, new Vector2(.50f, .50f));
                    if (id == "golem") Capture("02a-hire-target");
                    yield return Tap(touch, "Crew Hire", new Vector2(.82f, .29f));
                    yield return null;
                    Assert.That(GameObject.Find("Crew Seat " + id), Is.Null);
                    Assert.That(GameObject.Find("Inspect " + id), Is.Not.Null);
                    if (id == "golem")
                    {
                        Capture("02-recruited");
                        Assert.That(GameObject.Find("Crew Equipment").GetComponent<Button>().interactable, Is.True,
                            "A recruited fighter must be able to open their own equipment screen.");
                        Click("Crew Activate");
                        Assert.That(fixture.Current.inventory.crew.active[1], Is.EqualTo("golem"));
                    }
                    yield return Tap(touch, "Crew Profile Close", new Vector2(.22f, .39f));
                }
                Assert.That(fixture.Current.economy.softCurrency, Is.EqualTo(340));
                Assert.That(GameObject.Find("Crew Coins Value").GetComponent<TMP_Text>().text, Is.EqualTo("340"));
                Assert.That(GameObject.Find("Crew Recruit"), Is.Null);
                Capture("03-full");
                Click("Crew Back");
                Click("Inspect alien");
                Click("Crew Slot 1");
                Capture("04-profile");
                Click("Crew Activate");
                Capture("05-activated");
                Click("Crew Profile Close");
                var readBack = new JsonFileSaveService(path);
                readBack.LoadOrCreate();
                Assert.That(readBack.Current.inventory.selectedSpecies, Is.EqualTo("alien"));
                Assert.That(GameSessionContext.SelectedDroidId, Is.EqualTo("alien"));
                Assert.That(readBack.Current.inventory.crew.active[1], Is.EqualTo("golem"));
                Assert.That(readBack.Current.inventory.crew.hired.Count, Is.EqualTo(5));
                Assert.That(readBack.Current.economy.softCurrency, Is.EqualTo(340));

                Object.FindAnyObjectByType<MenuSceneController>().OpenCrewLounge(3);
                Click("Crew Seat dragon");
                Click("Crew Slot 3");
                Click("Crew Activate");
                Assert.That(GameObject.Find("Crew Name dragon").GetComponent<TMP_Text>().text, Does.StartWith("3"));
                Click("Crew Profile Close");
                Click("Crew Back");
            }
            finally
            {
                InputSystem.RemoveDevice(touch);
#if UNITY_EDITOR
                inputSettings.editorInputBehaviorInPlayMode = previousFocus;
                inputSettings.backgroundBehavior = previousBackground;
#endif
                saveProperty.SetValue(null, originalSave);
                economyProperty.SetValue(null, originalEconomy);
                CommanderProgressionTable.ForceMaxLevel = originalOverride;
                GameSessionContext.SelectDroid(originalSpecies);
                fixture.Delete();
            }
        }

        private static IEnumerator Tap(Touchscreen touch, string name, Vector2 pointInButton)
        {
            // A button created in the previous input callback needs a rendered Canvas depth.
            yield return new WaitForEndOfFrame();
            var target = GameObject.Find(name);
            Assert.That(target, Is.Not.Null, name);
            var rect = (RectTransform)target.transform;
            var screenPoint = RectTransformUtility.WorldToScreenPoint(null,
                rect.TransformPoint(rect.rect.min + Vector2.Scale(rect.rect.size, pointInButton)));
            Assert.That(screenPoint.x, Is.InRange(0f, Screen.width));
            Assert.That(screenPoint.y, Is.InRange(0f, Screen.height));
            var raycasts = new System.Collections.Generic.List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screenPoint }, raycasts);
            var hit = raycasts.FirstOrDefault().gameObject;
            Assert.That(hit, Is.Not.Null, name);
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit), Is.SameAs(target), hit.name);
            InputSystem.QueueStateEvent(touch, new TouchState
            {
                touchId = 1, position = screenPoint, phase = UnityEngine.InputSystem.TouchPhase.Began
            });
            yield return null;
            Assert.That(touch.primaryTouch.press.isPressed, Is.True, name + " input press");
            InputSystem.QueueStateEvent(touch, new TouchState
            {
                touchId = 1, position = screenPoint, phase = UnityEngine.InputSystem.TouchPhase.Ended
            });
            yield return null;
        }

        [UnityTest]
        public IEnumerator EachHiredFighterKeepsTheirOwnHatAfterReload()
        {
            AppServices.Initialize();
            var previousSave = AppServices.SaveService;
            var previousLeader = GameSessionContext.SelectedDroidId;
            var property = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var fixture = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath,
                "crew-headwear-" + System.Guid.NewGuid() + ".json"));
            fixture.LoadOrCreate();
            var data = fixture.Current;
            var outfits = new[] { ("raccoon", "centurion"), ("golem", "pirate"), ("alien", "pharaoh"),
                ("robot", "astronaut"), ("dragon", "wizard") };
            data.inventory.portalGear.tokens = 2500;
            foreach (var (fighter, _) in outfits)
            {
                if (!data.inventory.crew.hired.Contains(fighter)) data.inventory.crew.hired.Add(fighter);
            }
            foreach (var set in PortalGearCatalog.Current.sets)
                Assert.That(data.inventory.portalGear.Buy(set.id, PortalGearCatalog.HeadSlot), Is.True, set.id);
            fixture.Save(data);
            property.SetValue(null, fixture);
            try
            {
                for (int pass = 0; pass < 2; pass++)
                {
                    if (pass == 1) fixture.LoadOrCreate();
                    yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                    MenuSceneController.EnsureCreated();
                    yield return null;
                    foreach (var back in new[] { "Rewards Back", "Arsenal Back" })
                        if (GameObject.Find(back)) { Click(back); yield return null; }
                    foreach (var (fighter, hat) in outfits)
                    {
                        Click(fighter == "raccoon" ? "Menu Character" : "Inspect " + fighter);
                        Click("Crew Equipment");
                        yield return null;
                        var preview = GameObject.Find("Crew Gear Fighter Preview");
                        var rig = preview.GetComponentInChildren<RoundFighterRig>();
                        Assert.That(rig.name, Is.EqualTo("Round Fighter " + fighter));
                        if (pass == 0)
                        {
                            Assert.That(GameObject.Find("Portal Worn Slot portalMenu.helmets").transform.Find("Item Icon"), Is.Null, fighter);
                            Click("Portal Inventory Item " + hat + "_helmet");
                            Click("Portal Equip Selected");
                            yield return null;
                        }
                        var art = GameObject.Find("Portal Worn Slot portalMenu.helmets").transform.Find("Item Icon").GetComponent<Image>();
                        Assert.That(art.sprite.name, Is.EqualTo(hat + "_helmet"), fighter);
                        Assert.That(fixture.Current.inventory.portalGear.HeadwearFor(fighter), Is.EqualTo(hat));
                        if (pass == 1) Capture("fitting-" + fighter);
                        Click("Crew Gear Back");
                        yield return null;
                        Assert.That(GameObject.Find("Crew Profile"), Is.Not.Null);
                        Click("Crew Profile Close");
                        yield return null;
                    }
                }
                Click("Inspect golem");
                Click("Crew Slot 1");
                Click("Crew Activate");
                Click("Crew Profile Close");
                Click("Inspect golem");
                Click("Crew Equipment");
                yield return null;
                Assert.That(GameObject.Find("Crew Gear Fighter Preview").GetComponentInChildren<RoundFighterRig>().name,
                    Is.EqualTo("Round Fighter golem"));
                Assert.That(GameObject.Find("Portal Worn Slot portalMenu.helmets").transform.Find("Item Icon").GetComponent<Image>().sprite.name,
                    Is.EqualTo("pirate_helmet"));
                Click("Crew Gear Back");
                yield return null;
                Click("Crew Profile Close");
                foreach (var (fighter, _) in outfits)
                    Assert.That(fixture.Current.inventory.portalGear.Equip("", PortalGearCatalog.HeadSlot, fighter), Is.True);
                fixture.Save(fixture.Current);
                var sets = PortalGearCatalog.Current.sets.Where(set => set.id != "trickster")
                    .Append(PortalGearCatalog.GetSet("trickster"));
                foreach (var set in sets)
                {
                    var hat = set.id;
                    var helmetKey = PortalGearCatalog.Key(hat, PortalGearCatalog.HeadSlot);
                    foreach (var (fighter, _) in outfits)
                    {
                        Click(fighter == "raccoon" ? "Menu Character" : "Inspect " + fighter);
                        Click("Crew Equipment");
                        yield return null;
                        if (fixture.Current.inventory.portalGear.HeadwearFor(fighter) != hat)
                        {
                            Click("Portal Inventory Item " + helmetKey);
                            Click("Portal Equip Selected");
                            yield return null;
                        }
                        var rig = GameObject.Find("Crew Gear Fighter Preview").GetComponentInChildren<RoundFighterRig>();
                        var fit = set.FitFor(fighter);
                        Assert.That(fit, Is.Not.Null, $"{hat}/{fighter}");
                        var helmet = rig.transform.Find("helmet").GetComponent<SpriteRenderer>();
                        Assert.That(helmet.sprite.name, Is.EqualTo(helmetKey));
                        Assert.That(helmet.transform.localPosition.x, Is.EqualTo(fit.x + fit.width / 2 - 250).Within(.01f));
                        Assert.That(helmet.transform.localPosition.y, Is.EqualTo(410 - fit.y - fit.height / 2).Within(.01f));
                        Assert.That(helmet.sprite.bounds.size.x * helmet.transform.localScale.x, Is.EqualTo(fit.width).Within(.01f));
                        Assert.That(helmet.sprite.bounds.size.y * helmet.transform.localScale.y, Is.EqualTo(fit.height).Within(.01f));
                        var fittedBody = set.showEars ? "body"
                            : !string.IsNullOrEmpty(fit.bodySprite) ? Path.GetFileName(fit.bodySprite)
                            : fighter is ("raccoon" or "dragon") ? "body_earless" : "body";
                        Assert.That(rig.Body.sprite.name, Is.EqualTo(fittedBody));
                        var helmetImage = GameObject.Find("helmet Preview").GetComponent<Image>();
                        Assert.That(helmetImage.sprite, Is.SameAs(helmet.sprite));
                        yield return null;
                        var slot = GameObject.Find("Portal Worn Slot portalMenu.helmets").GetComponent<RectTransform>();
                        var helmetRect = helmetImage.rectTransform;
                        Assert.That(helmetRect.TransformPoint(0f, helmetRect.rect.yMax, 0f).y,
                            Is.LessThan(slot.TransformPoint(0f, slot.rect.yMin, 0f).y), $"{hat}/{fighter} above the slot");
                        Capture(hat + "-" + fighter);
                        if (hat != "trickster" || fighter != outfits[^1].Item1)
                        {
                            Click("Portal Worn Slot portalMenu.helmets");
                            yield return null;
                            Click("Portal Unequip Current");
                            yield return null;
                        }
                        Click("Crew Gear Back");
                        yield return null;
                        Click("Crew Profile Close");
                        yield return null;
                    }
                }
                var wardrobe = fixture.Current.inventory.portalGear;
                Assert.That(wardrobe.Equip("", PortalGearCatalog.HeadSlot, outfits[^1].Item1), Is.True);
                Assert.That(wardrobe.Equip("trickster", PortalGearCatalog.HeadSlot, "golem"), Is.True);
                fixture.Save(fixture.Current);
                Click("Play Button");
                yield return null;
                Click("Campaign Mode Tab Portal");
                yield return null;
                Click("Enter Portal");
                yield return null;
                Click("Portal Start Dungeon");
                float deadline = Time.realtimeSinceStartup + 15f;
                while (SceneManager.GetActiveScene().name != GameSceneNames.Dungeon && Time.realtimeSinceStartup < deadline)
                    yield return null;
                yield return null;
                Assert.That(GameObject.Find("RaccoonRig").GetComponentInChildren<RoundFighterRig>()
                    .transform.Find("helmet").GetComponent<SpriteRenderer>().sprite.name, Is.EqualTo("trickster_helmet"));
                Capture("trickster-dungeon", canvasName: "DungeonCanvas");
            }
            finally
            {
                property.SetValue(null, previousSave);
                GameSessionContext.SelectDroid(previousLeader);
                fixture.Delete();
            }
        }

        [UnityTest]
        public IEnumerator EveryPawEquipmentSetFitsEachCrewMember()
        {
            AppServices.Initialize();
            var property = typeof(AppServices).GetProperty(nameof(AppServices.SaveService));
            var previousSave = AppServices.SaveService;
            var fixture = new JsonFileSaveService(Path.Combine(Application.temporaryCachePath,
                "crew-paw-collection-" + System.Guid.NewGuid() + ".json"));
            fixture.LoadOrCreate();
            var data = fixture.Current;
            var wardrobe = data.inventory.portalGear;
            var gearSlots = new[] { PortalGearCatalog.HeadSlot, PortalGearCatalog.GloveSlot, PortalGearCatalog.BootSlot };
            wardrobe.tokens = 10000;
            foreach (var fighter in RoundFighterRig.Playable)
                if (!data.inventory.crew.hired.Contains(fighter)) data.inventory.crew.hired.Add(fighter);
            foreach (var set in PortalGearCatalog.Current.sets)
                foreach (var slot in gearSlots)
                    Assert.That(wardrobe.Buy(set.id, slot), Is.True, set.id);
            fixture.Save(data);
            property.SetValue(null, fixture);
            try
            {
                yield return SceneManager.LoadSceneAsync(GameSceneNames.Menu);
                MenuSceneController.EnsureCreated();
                yield return null;
                foreach (var back in new[] { "Daily Login Close", "Rewards Back", "Arsenal Back" })
                    if (GameObject.Find(back)) { Click(back); yield return null; }
                foreach (var fighter in RoundFighterRig.Playable)
                {
                    foreach (var set in PortalGearCatalog.Current.sets)
                    {
                        foreach (var slot in gearSlots)
                            Assert.That(wardrobe.Equip(set.id, slot, fighter), Is.True, $"{set.id}/{fighter}");
                        fixture.Save(data);
                        Click(fighter == "raccoon" ? "Menu Character" : "Inspect " + fighter);
                        Click("Crew Equipment");
                        yield return null;
                        var preview = GameObject.Find("Crew Gear Fighter Preview");
                        var rig = preview.GetComponentInChildren<RoundFighterRig>();
                        Assert.That(rig.name, Is.EqualTo("Round Fighter " + fighter));
                        BossesLobbyTests.AssertPawGear(rig, set.id);
                        Assert.That(GameObject.Find("idle_near Preview").GetComponent<Image>().sprite.name,
                            Is.EqualTo(set.id + "_gloves"));
                        Assert.That(GameObject.Find("foot_near Preview").GetComponent<Image>().sprite.name,
                            Is.EqualTo(set.id + "_boots"));
                        Capture(set.id + "-" + fighter);
                        Click("Crew Gear Back");
                        yield return null;
                        Click("Crew Profile Close");
                        yield return null;
                    }
                    foreach (var slot in gearSlots) Assert.That(wardrobe.Equip("", slot, fighter), Is.True, fighter);
                }
            }
            finally
            {
                property.SetValue(null, previousSave);
                fixture.Delete();
            }
        }

        private static void Click(string name)
        {
            var target = GameObject.Find(name);
            Assert.That(target, Is.Not.Null, name);
            var button = target.GetComponent<Button>();
            Assert.That(button != null && button.interactable, Is.True, name);
            button.onClick.Invoke();
        }

        internal static void Capture(string name, string destination = null, string canvasName = "Menu Canvas",
            int width = 1560, int height = 720)
        {
            destination ??= System.Environment.GetEnvironmentVariable("GAME_CREW_CAPTURE_DIR");
            if (string.IsNullOrWhiteSpace(destination))
                return;

            var camera = Camera.main;
            var temporaryCamera = camera == null;
            if (temporaryCamera)
                camera = new GameObject("Capture Camera").AddComponent<Camera>();
            var canvas = GameObject.Find(canvasName).GetComponent<Canvas>();
            var target = RenderTexture.GetTemporary(width, height, 24);
            var previousTarget = camera.targetTexture;
            var previousTexture = RenderTexture.active;
            var previousMode = canvas.renderMode;
            var previousCamera = canvas.worldCamera;
            var previousDistance = canvas.planeDistance;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = camera.nearClipPlane + .5f;
                Canvas.ForceUpdateCanvases();
                foreach (var label in canvas.GetComponentsInChildren<TMP_Text>().Where(label => label.isActiveAndEnabled))
                    label.ForceMeshUpdate();
                camera.Render();
                RenderTexture.active = target;
                texture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                texture.Apply();
                Directory.CreateDirectory(destination);
                File.WriteAllBytes(Path.Combine(destination, name + ".png"), texture.EncodeToPNG());
            }
            finally
            {
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousDistance;
                camera.targetTexture = previousTarget;
                RenderTexture.active = previousTexture;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(texture);
                if (temporaryCamera)
                    Object.DestroyImmediate(camera.gameObject);
                Canvas.ForceUpdateCanvases();
            }
        }
    }
}
