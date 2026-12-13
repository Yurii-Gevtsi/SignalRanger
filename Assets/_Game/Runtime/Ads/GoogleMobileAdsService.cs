using System;
using Game.App;
using Game.Infrastructure;
using GoogleMobileAds.Api;
using UnityEngine;

namespace Game.Ads
{
    public sealed class GoogleMobileAdsService : IAdsService
    {
        private const string ProductionRewardedAdUnitId = "ca-app-pub-7156983977329719/2022971178";
        private const string TestRewardedAdUnitId = "ca-app-pub-3940256099942544/5224354917";

        private RewardedAd _rewardedAd;
        private bool _initialized;
        private bool _loadingRewardedAd;
        private bool _showingRewardedAd;

        public event Action<string> RewardedAdCompleted;

        public void Initialize()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            MobileAds.Initialize(_ =>
            {
                Debug.Log("[AdMob] SDK initialized.");
                LoadRewardedAd();
            });
        }

        public bool IsRewardedAdReady(string placementId)
        {
            if (string.IsNullOrWhiteSpace(placementId) || !_initialized || _showingRewardedAd)
                return false;
            if (_rewardedAd != null && _rewardedAd.CanShowAd())
                return true;

            LoadRewardedAd();
            return false;
        }

        public void ShowRewardedAd(string placementId)
        {
            if (!IsRewardedAdReady(placementId))
            {
                Debug.Log("[AdMob] Rewarded ad is not ready.");
                return;
            }

            var ad = _rewardedAd;
            _rewardedAd = null;
            _showingRewardedAd = true;
            ad.OnAdFullScreenContentClosed += Finish;
            ad.OnAdFullScreenContentFailed += _ => Finish();
            ad.Show(_ =>
            {
                Debug.Log("[AdMob] Rewarded ad completed.");
                RewardedAdCompleted?.Invoke(placementId);
            });

            void Finish()
            {
                _showingRewardedAd = false;
                ad.Destroy();
                LoadRewardedAd();
            }
        }

        public void ShowInterstitial(string placementId)
        {
            Debug.Log("[AdMob] Interstitial is not configured yet.");
        }

        private void LoadRewardedAd()
        {
            if (_loadingRewardedAd)
                return;
            _loadingRewardedAd = true;
            var adUnitId = Debug.isDebugBuild ? TestRewardedAdUnitId : ProductionRewardedAdUnitId;
            _rewardedAd?.Destroy();
            _rewardedAd = null;

            RewardedAd.Load(adUnitId, new AdRequest(), (ad, error) =>
            {
                _loadingRewardedAd = false;
                if (error != null || ad == null)
                {
                    Debug.LogWarning($"[AdMob] Rewarded load failed: {error}");
                    return;
                }

                _rewardedAd = ad;
                Debug.Log($"[AdMob] Rewarded ad loaded ({(Debug.isDebugBuild ? "test" : "production")}).");
            });
        }
    }
}
