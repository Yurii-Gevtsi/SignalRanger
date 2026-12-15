using System;
using Game.Data.Save;
using Game.Economy;
using TMPro;
using UnityEngine;

namespace Game.App
{
    /// <summary>Keeps one header-currency label synchronized with the economy service.</summary>
    [DisallowMultipleComponent]
    public sealed class CurrencyBalanceText : MonoBehaviour
    {
        [SerializeField] private bool _premium;
        private TMP_Text _label;
        private IEconomyService _economy;
        private ISaveService _save;
        private Func<SaveData, int> _savedBalance;

        public static void Bind(TMP_Text label, bool premium)
        {
            if (label == null) return;
            var binding = GetBinding(label);
            binding._savedBalance = null;
            binding._premium = premium;
            binding.RefreshValue();
        }

        internal static void BindSaved(TMP_Text label, Func<SaveData, int> balance)
        {
            if (label == null) return;
            var binding = GetBinding(label);
            binding._savedBalance = balance;
            binding.RefreshValue();
        }

        private static CurrencyBalanceText GetBinding(TMP_Text label) =>
            label.TryGetComponent<CurrencyBalanceText>(out var binding)
                ? binding : label.gameObject.AddComponent<CurrencyBalanceText>();

        private void OnEnable()
        {
            _label = GetComponent<TMP_Text>();
            _economy = AppServices.Economy;
            if (_economy != null)
            {
                _economy.BalanceChanged += RefreshValue;
            }

            _save = AppServices.SaveService;
            if (_save != null)
                _save.Saved += RefreshSavedValue;

            RefreshValue();
        }

        private void OnDisable()
        {
            if (_economy != null)
            {
                _economy.BalanceChanged -= RefreshValue;
                _economy = null;
            }
            if (_save != null)
            {
                _save.Saved -= RefreshSavedValue;
                _save = null;
            }
        }

        internal void RefreshValue()
        {
            if (_label == null)
            {
                _label = GetComponent<TMP_Text>();
            }

            if (_label == null) return;
            if (_savedBalance != null)
                RefreshSavedValue(_save?.Current);
            else if (_economy != null)
                _label.text = AppServices.DisplayCurrency(_premium ? _economy.PremiumCurrency : _economy.SoftCurrency).ToString();
        }

        private void RefreshSavedValue(SaveData data)
        {
            if (_savedBalance != null && _label != null && data != null)
                _label.text = AppServices.DisplayCurrency(_savedBalance(data)).ToString();
            else if (_savedBalance == null)
                RefreshValue();
        }
    }
}
