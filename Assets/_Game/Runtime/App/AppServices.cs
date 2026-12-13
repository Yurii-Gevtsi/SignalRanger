using System;
using System.Linq;
using Game.Audio;
using Game.App.Content;
using Game.Core;
using Game.Core.Localization;
using Game.Core.Modes;
using Game.Data.Progression;
using Game.Data.Save;
using Game.Economy;
using Game.Inventory;
using Game.Infrastructure;
using Game.Progression.Missions;
using Game.Progression;
using Game.Progression.Modes;
using Game.Tutorial;

namespace Game.App
{
    public static class AppServices
    {
        private static bool _pendingLoadoutReviewConsumed;
        private static IAdsService _activityAdsSource;
        private const string ShopAdPlacementPrefix = "reward.shop.";
        private static (string Id, SaveData Save, ShopAdCurrency Currency, int Amount) _shopAd;
        internal static event Action ShopAdRewardGranted;

        internal enum ShopAdCurrency { Coins, ArenaTokens, DungeonDarkMatter }
        internal enum ShopAdStatus { Started, Unavailable, DailyLimit }

        internal static int ShopAdAmount(ShopAdCurrency currency) => currency switch
        {
            ShopAdCurrency.Coins => 100,
            ShopAdCurrency.ArenaTokens => 10,
            _ => 20
        };

        internal static ShopAdStatus ShowShopAd(ShopAdCurrency currency)
        {
            var save = SaveService?.Current;
            if (save == null || Ads == null)
                return ShopAdStatus.Unavailable;
            if (AdDailyLimitReached(save, DateTime.UtcNow))
                return ShopAdStatus.DailyLimit;

            var placement = ShopAdPlacementPrefix + Guid.NewGuid().ToString("N");
            if (!Ads.IsRewardedAdReady(placement))
                return ShopAdStatus.Unavailable;

            _shopAd = (placement, save, currency, ShopAdAmount(currency));
            Ads.ShowRewardedAd(placement);
            return ShopAdStatus.Started;
        }

        private static bool AdDailyLimitReached(SaveData save, DateTime utcNow) =>
            save.activity.rewardedAdUtcDayTicks == utcNow.Date.Ticks &&
            save.activity.rewardedAdCompletions >= RewardedAdPolicy.MaxRewardedCompletionsPerUtcDay;

        public static bool IsInitialized { get; private set; }
        internal static bool IsDailyLoginTerminalPending { get; private set; }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal const bool PreviewDailyLoginTerminalOnEveryLaunch = true;
#else
        internal const bool PreviewDailyLoginTerminalOnEveryLaunch = false;
#endif
        public static ISceneLoadingService SceneLoader { get; private set; }
        public static bool IsAdminModeEnabled => SaveService?.Current?.settings?.adminModeEnabled == true;
        public static ILocalizationService Localization { get; private set; }
        public static GameSessionService Session { get; private set; }
        public static ISaveService SaveService { get; private set; }
        public static SaveLoadResult LastSaveLoadResult { get; private set; }
        public static RuntimeGameContentCatalog Content { get; private set; }
        public static MissionDefinition[] Missions { get; private set; }
        public static CampaignProgressionService Campaign { get; private set; }
        public static TutorialService Tutorial { get; private set; }
        public static IEconomyService Economy { get; private set; }
        public static HistoricalPowerService HistoricalPower { get; private set; }
        public static WeaponUpgradeService WeaponUpgrades { get; private set; }
        public static BattleRewardService BattleRewards { get; private set; }

        /// <summary>Banks raid and duel rewards under the shared daily budget.</summary>
        public static RepeatableBattleRewardService RepeatableBattleRewards { get; private set; }
        public static ActivityProgressService ActivityProgress { get; private set; }
        public static InventoryService Inventory { get; private set; }
        public static IAudioService Audio { get; private set; }
        public static IAnalyticsService Analytics { get; private set; }
        public static IAdsService Ads { get; private set; }
        public static RewardedAdPolicy RewardedAdsPolicy { get; private set; }
        public static IPurchaseService Purchases { get; private set; }
        public static IRemoteConfigService RemoteConfig { get; private set; }
        public static INotificationService Notifications { get; private set; }
        public static IAuthService Auth { get; private set; }
        public static ICloudSyncService CloudSync { get; private set; }
        public static IServerTimeService ServerTime { get; private set; }
        public static IPremiumStatusService PremiumStatus { get; private set; }

        /// <summary>Duel opponent search. Offline stand-in until the network adapter lands.</summary>
        public static IMatchmakingService Matchmaking { get; private set; }

        /// <summary>Duel transport; null while the game is offline.</summary>
        public static IPvpSessionService PvpSession { get; private set; }

        /// <summary>True once live online adapters have replaced the no-op ones.</summary>
        public static bool AreOnlineServicesAttached { get; private set; }

        /// <summary>
        /// Raised once the online bootstrap has signed in and swapped the no-op
        /// services. Adapters that need a signed-in session - duel matchmaking and
        /// transport - hook this instead of racing the bootstrap.
        /// </summary>
        public static event Action OnlineServicesAttached;
        public static MissionCompletionResult LastMissionCompletionResult { get; set; }

#if UNITY_EDITOR
        internal static void PrepareDuelPlayMode()
        {
            if (!EditorDuelScenario.IsActive && SaveService is not EditorDuelSaveService)
            {
                return;
            }

            _cloudSyncCoordinator?.Dispose();
            _cloudSyncCoordinator = null;
            AreOnlineServicesAttached = false;
            OnlineServicesAttached = null;
            PvpSession = null;
            IsInitialized = false;
        }
#endif

        public static void Initialize()
        {
            if (IsInitialized)
            {
                // With domain reload disabled, static services outlive the runtime
                // ScriptableObjects destroyed when the previous Play session ends.
                if (Content == null || Missions == null || Missions.Length == 0
                    || Missions.Any(mission => mission == null)
                    || Content.Weapons.Any(weapon => weapon == null)
                    || Content.Arenas.Any(arena => arena == null))
                {
                    InitializeRuntimeContent();
                }
                return;
            }

            SceneLoader = new UnitySceneLoadingService();
            SceneLoadingBridge.LoadHandler = SceneLoader.Load;
#if UNITY_EDITOR
            SaveService = EditorDuelScenario.IsActive ? new EditorDuelSaveService() : new JsonFileSaveService();
#else
            SaveService = new JsonFileSaveService();
#endif
            LastSaveLoadResult = SaveService.LoadOrCreate();
            GameSessionContext.SelectDroid(RoundFighterRig.PlayableId(SaveService.Current.inventory.selectedSpecies));
            Localization = new JsonLocalizationService(SaveService.Current.settings.languageCode);
            LocalizationRuntime.Service = Localization;
            Economy = new EconomyService(SaveService.Current);
            Economy.ProgressionChanged += () => RefreshHistoricalPower();
            Game.Data.Progression.CommanderProgressionTable.ForceMaxLevel = SaveService.Current.settings.adminModeEnabled;
            WeaponUpgrades = new WeaponUpgradeService(SaveService.Current, Economy);
            BattleRewards = new BattleRewardService(Economy);
            RepeatableBattleRewards = new RepeatableBattleRewardService(SaveService.Current, BattleRewards);
            ActivityProgress = new ActivityProgressService(SaveService.Current);
            IsDailyLoginTerminalPending |= ActivityProgress.RecordLogin();
            var loginPeriod = SaveService.Current.activity.dailyPeriodStartUtcTicks;
            Economy.Grant(
                200,
                "daily.login",
                "day.1",
                $"daily.login.{loginPeriod}");
            ConfigureActivityProgressBridge();
            Inventory = new InventoryService(SaveService.Current);
            HistoricalPower = new HistoricalPowerService(SaveService.Current);
            HistoricalPower.Refresh();
            Audio = new NoOpAudioService(SaveService.Current);
            Analytics = new NoOpAnalyticsService();
            Ads = new NoOpAdsService();
            RewardedAdsPolicy = new RewardedAdPolicy(DateTime.UtcNow);
            SubscribeActivityProgressToAds();
            Purchases = new NoOpPurchaseService();
            RemoteConfig = new NoOpRemoteConfigService();
            Notifications = new NoOpNotificationService();
            Auth = new NoOpAuthService(SaveService.Current);
            CloudSync = new NoOpCloudSyncService();
            ServerTime = new NoOpServerTimeService();
            PremiumStatus = new NoOpPremiumStatusService();
            Matchmaking = new LocalPvpMatchmakingService();
            InitializeRuntimeContent();
            GameSessionContext.AdminModeEnabled = () => IsAdminModeEnabled;
            Game.Core.BattleFeedbackBridge.Sink = new AppBattleFeedbackSink(Audio,
                () => UnityEngine.Application.isMobilePlatform && SaveService.Current.settings.vibrationEnabled,
                UnityEngine.Handheld.Vibrate);
            Game.Core.Battle.BattleHudFactoryBridge.Factory = new Game.UI.Battle.BattleHudViewFactory();
            Game.Core.Battle.BattleSettingsBridge.OpenHandler =
                (onClosed, onRestart, onMenu) => SettingsScreenController.Open(onClosed, onRestart, onMenu);
            Game.Data.Save.WeaponProgressionBridge.Resolver =
                weaponId => SaveService.Current.inventory.GetOrCreateWeaponProgress(weaponId);
            Game.Data.Save.WeaponProgressionBridge.EquippedGearResolver = () =>
                (string[])SaveService.Current.inventory.portalGear.LoadoutFor(
                    RoundFighterRig.PlayableId(GameSessionContext.SelectedDroidId)).Clone();
            Game.Data.Save.WeaponProgressionBridge.UnlockedResolver = Inventory.IsWeaponUnlocked;
            Game.Core.BattleRewardBridge.WeaponBlueprintsGranted =
                (amount, sourceType, sourceId) => GrantWeaponBlueprintReward(amount, sourceType, sourceId);
            Game.Core.BattleRewardBridge.CoinsGranted =
                (amount, sourceType, sourceId) => Economy?.Grant(amount, sourceType, sourceId, null);
            Game.Core.BattleRewardBridge.CommanderExperienceResolver = () => Economy?.CommanderExperience ?? 0;
            Game.Core.BattleRewardBridge.ArenaRewardGranter = GrantRepeatableBattleReward;
            Game.Core.PvpSessionBridge.Resolver = () => PvpSession;
            LastMissionCompletionResult = default;
            SaveService.Save(SaveService.Current);
            IsInitialized = true;
        }

        private static void InitializeRuntimeContent()
        {
            Content = DefaultGameContentCatalog.Create();
            Missions = Content.Missions;
            Campaign = new CampaignProgressionService(SaveService.Current, Missions, Economy);
            Tutorial = new TutorialService(SaveService.Current, TutorialStepLibrary.CreateCampaignSteps());
            Game.Core.BattleTutorialBridge.Feed = new AppBattleTutorialFeed(Tutorial, SaveService);
            Session = new GameSessionService(SaveService.Current, Campaign, Content);
        }

        /// <summary>
        /// Banks a finished raid or duel. Saving here rather than leaving it to the
        /// next scene keeps the payout durable even if the player kills the app on
        /// the result card.
        /// </summary>
        private static Game.Core.Battle.BattleArenaReward GrantRepeatableBattleReward(
            Game.Core.Battle.BattleArenaRewardRequest request)
        {
            if (!IsInitialized || RepeatableBattleRewards == null)
            {
                return Game.Core.Battle.BattleArenaReward.None;
            }

            var reward = RepeatableBattleRewards.Grant(request);
            if (reward.Granted)
            {
                SaveService?.Save(SaveService.Current);
            }

            return reward;
        }

        /// <summary>Refreshes and persists the monotonic account-strength high-water mark.</summary>
        public static long RefreshHistoricalPower()
        {
            if (!IsInitialized || HistoricalPower == null || SaveService == null)
            {
                return 0;
            }

            var value = HistoricalPower.Refresh();
            SaveService.Save(SaveService.Current);
            return value;
        }

        /// <summary>
        /// QA/debug toggle: max commander level and unlimited currency/blueprints
        /// while enabled. Non-destructive - it overrides checks rather than mutating
        /// the player's real saved balance/experience, so turning it back off
        /// restores their true progress.
        /// </summary>
        public static void SetAdminMode(bool enabled)
        {
            if (!IsInitialized)
            {
                return;
            }

            SaveService.Current.settings.adminModeEnabled = enabled;
            if (!enabled)
            {
                GameSessionContext.SelectDroid(RoundFighterRig.PlayableId(SaveService.Current.inventory.selectedSpecies));
            }
            Game.Data.Progression.CommanderProgressionTable.ForceMaxLevel = enabled;
            SaveService.Save(SaveService.Current);
        }

        public static void SetLanguage(string languageCode)
        {
            if (!IsInitialized || Localization == null)
            {
                return;
            }

            Localization.SetLanguage(languageCode);
            SaveService.Current.settings.languageCode = Localization.LanguageCode;
            SaveService.Current.settings.hasSelectedLanguage = true;
            SaveService.Save(SaveService.Current);
        }

        /// <summary>
        /// Викликається онлайн-бутстрапом після успішного входу: замінює no-op
        /// реалізації на живі адаптери і запускає зведення сейву з хмарою.
        /// </summary>
        public static void AttachOnlineServices(
            IAuthService auth,
            ICloudSyncService cloudSync,
            IRemoteConfigService remoteConfig)
        {
            if (!IsInitialized || EditorDuelScenario.IsActive)
            {
                return;
            }

            if (auth != null)
            {
                Auth = auth;
            }

            if (remoteConfig != null)
            {
                RemoteConfig = remoteConfig;
            }

            if (cloudSync != null)
            {
                CloudSync = cloudSync;
                _cloudSyncCoordinator?.Dispose();
                _cloudSyncCoordinator = new CloudSaveSyncCoordinator(
                    SaveService,
                    cloudSync,
                    LastSaveLoadResult.Status == SaveLoadStatus.CreatedNew);
                _cloudSyncCoordinator.OnSignedIn(decision =>
                    Analytics?.TrackEvent($"cloud_sync_resolved.{decision}"));
            }

            AreOnlineServicesAttached = true;
            OnlineServicesAttached?.Invoke();
        }

        /// <summary>
        /// Swaps the offline stand-in for the real matchmaker once the online
        /// bootstrap has a session. Nothing above <see cref="IMatchmakingService"/>
        /// needs to know this happened.
        /// </summary>
        public static void AttachMatchmakingService(IMatchmakingService matchmaking)
        {
            if (!IsInitialized || matchmaking == null)
            {
                return;
            }

            Matchmaking = matchmaking;
        }

        /// <summary>Installs the duel transport once a match has a live session.</summary>
        public static void AttachPvpSessionService(IPvpSessionService pvpSession)
        {
            if (!IsInitialized)
            {
                return;
            }

            PvpSession = pvpSession;
        }

        public static void AttachAdsService(IAdsService ads)
        {
            if (!IsInitialized || ads == null)
            {
                return;
            }

            Ads = ads;
            SubscribeActivityProgressToAds();
        }

        private static void SubscribeActivityProgressToAds()
        {
            _shopAd = default;
            if (_activityAdsSource != null)
            {
                _activityAdsSource.RewardedAdCompleted -= OnRewardedAdCompleted;
            }

            _activityAdsSource = Ads;
            if (_activityAdsSource != null)
            {
                _activityAdsSource.RewardedAdCompleted += OnRewardedAdCompleted;
            }
        }

        private static void ConfigureActivityProgressBridge()
        {
            Game.Core.BattleActivityBridge.ShotFired = weaponId =>
            {
                ActivityProgress.RecordShotFired(weaponId);
            };
            Game.Core.BattleActivityBridge.PlayerDamageDealt = amount =>
            {
                ActivityProgress.RecordPlayerDamage(amount);
            };
            Game.Core.BattleActivityBridge.TerrainDestroyed = cells =>
            {
                ActivityProgress.RecordTerrainDestroyed(cells);
            };
            Game.Core.BattleActivityBridge.PlayerMoved = (distance, wasJumping) =>
            {
                ActivityProgress.RecordPlayerMovement(distance, wasJumping);
            };
            Game.Core.BattleActivityBridge.ResourcesCollected = count =>
            {
                ActivityProgress.RecordResourcesCollected(count);
                SaveService.Save(SaveService.Current);
            };
            Game.Core.BattleActivityBridge.BattleFinished = (playerWon, isStoryBattle, isArenaBattle) =>
            {
                ActivityProgress.RecordBattleFinished(playerWon, isStoryBattle, isArenaBattle);
                Session.RecordBossResult(playerWon);
                if (playerWon && isStoryBattle)
                {
                    ActivityProgress.RecordStoryMissionCompleted();
                }
                SaveService.Save(SaveService.Current);
            };
        }

        private static void OnRewardedAdCompleted(string placementId)
        {
            var save = SaveService?.Current;
            if (save == null)
                return;

            bool isShopAd = placementId?.StartsWith(ShopAdPlacementPrefix, StringComparison.Ordinal) == true;
            var reward = _shopAd;
            if (isShopAd)
            {
                if (reward.Id != placementId || reward.Save != save)
                    return;
                _shopAd = default;
            }

            var now = DateTime.UtcNow;
            if (AdDailyLimitReached(save, now))
            {
                Analytics?.TrackEvent("rewarded_ad_denied.DailyCapReached");
                return;
            }

            var decision = RewardedAdsPolicy?.TryClaim(
                RewardedAdBenefit.Generic,
                placementId,
                false,
                false,
                now);
            if (decision.HasValue && !decision.Value.Allowed)
            {
                Analytics?.TrackEvent($"rewarded_ad_denied.{decision.Value.Denial}");
                return;
            }

            var activity = save.activity;
            if (activity.rewardedAdUtcDayTicks != now.Date.Ticks)
            {
                activity.rewardedAdUtcDayTicks = now.Date.Ticks;
                activity.rewardedAdCompletions = 0;
            }
            activity.rewardedAdCompletions++;

            if (isShopAd)
            {
                switch (reward.Currency)
                {
                    case ShopAdCurrency.Coins:
                        Economy.Grant(reward.Amount, "reward.shop", "coins", reward.Id);
                        break;
                    case ShopAdCurrency.ArenaTokens:
                        save.economy.arenaGlory += reward.Amount;
                        break;
                    case ShopAdCurrency.DungeonDarkMatter:
                        save.economy.dungeonDarkMatter += reward.Amount;
                        break;
                }
            }

            ActivityProgress?.RecordRewardedAdCompleted();
            SaveService.Save(save);
            if (isShopAd)
                ShopAdRewardGranted?.Invoke();
            Analytics?.TrackEvent(isShopAd
                ? $"rewarded_ad_completed.shop.{reward.Currency}"
                : $"rewarded_ad_completed.{placementId}");
        }

        private static CloudSaveSyncCoordinator _cloudSyncCoordinator;

        // The editor can retain static services when Play Mode starts without a domain reload.
        [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void PrepareDailyLoginTerminalForLaunch()
        {
            IsDailyLoginTerminalPending = PreviewDailyLoginTerminalOnEveryLaunch;
        }

        internal static bool TryConsumeDailyLoginTerminal()
        {
            var pending = IsDailyLoginTerminalPending;
            IsDailyLoginTerminalPending = false;
            return pending;
        }

        public static bool TryConsumePendingLoadoutReview()
        {
            if (_pendingLoadoutReviewConsumed)
            {
                return false;
            }

            if (!LastMissionCompletionResult.Applied || !LastMissionCompletionResult.HasUnlock)
            {
                return false;
            }

            _pendingLoadoutReviewConsumed = true;
            return true;
        }

        public static void MarkPendingLoadoutReview(bool pending)
        {
            _pendingLoadoutReviewConsumed = !pending;
        }

        /// <summary>
        /// Grants a weapon blueprint "chip" reward, picking the target weapon at
        /// random among unlocked, not-yet-maxed weapons, and shows the reusable
        /// chip popup. Callers (daily login, quests, loot chests) never need to
        /// know or care which weapon ends up receiving it.
        /// </summary>
        public static void GrantWeaponBlueprintReward(int amount, string sourceType, string sourceId, string transactionId = null)
        {
            if (!IsInitialized || amount <= 0)
            {
                return;
            }

            if (!WeaponBlueprintRewardSelector.TrySelectEligibleWeaponId(SaveService.Current, null, out var weaponId))
            {
                return;
            }

            var balanceBefore = SaveService.Current.inventory.GetOrCreateWeaponProgress(weaponId).blueprints;
            var reward = new ProgressionReward(0, 0, amount, weaponId);
            Economy.Grant(reward, sourceType, sourceId, transactionId);
            SaveService.Save(SaveService.Current);

            var progressAfter = SaveService.Current.inventory.GetOrCreateWeaponProgress(weaponId);
            var balanceAfter = progressAfter.blueprints;
            var nextRank = progressAfter.rank + 1;
            if (nextRank > 10)
            {
                nextRank = 10;
            }

            var requiredForNextRank = 0;
            if (WeaponUpgradeEconomy.TryGetCost(nextRank, out var cost))
            {
                requiredForNextRank = cost.Blueprints;
            }

            ChipRewardPopupController.Show(weaponId, amount, balanceBefore, balanceAfter, requiredForNextRank);
        }

        public static void ResetProgression()
        {
            var saveData = SaveService?.Current;
            if (saveData == null)
            {
                return;
            }

            saveData.ResetProgression();
            SaveService.Save(saveData);
            LastMissionCompletionResult = default;
            _pendingLoadoutReviewConsumed = true;
            Session?.SelectNextMission();
            Analytics?.TrackEvent("progression_reset");
        }
    }
}
