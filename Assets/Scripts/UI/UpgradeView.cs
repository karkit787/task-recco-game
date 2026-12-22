using System;
using TaskReccoGame.Player;
using TaskReccoGame.Progression;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TaskReccoGame.UI
{
    public sealed class UpgradeView : MonoBehaviour
    {
        [SerializeField] private PlayerInteraction _interaction;
        [SerializeField] private PlayerUpgradeService _service;
        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _coins;
        [SerializeField] private TMP_Text _feedback;
        [SerializeField] private Button _close;
        [SerializeField] private TMP_Text[] _entries;
        [SerializeField] private Button[] _buttons;
        private PlayerProgression _progression;
        private PlayerCapabilities _capabilities;
        private int[] _displayedLevels;
        private UpgradeDefinition[] _displayedDefinitions;

        private void OnEnable()
        {
            _displayedLevels = new int[_entries.Length];
            _displayedDefinitions = new UpgradeDefinition[_entries.Length];
            _progression = _service.Progression;
            _capabilities = _service.Capabilities;
            _interaction.UpgradesChanged += RefreshModal;
            _progression.Changed += Refresh;
            _capabilities.Changed += Refresh;
            _close.onClick.AddListener(_interaction.CloseUpgrades);
            for (int i = 0; i < _buttons.Length; i++)
            {
                int index = i;
                _buttons[i].onClick.AddListener(() => Purchase(index));
            }
            RefreshModal();
        }

        private void OnDisable()
        {
            _interaction.UpgradesChanged -= RefreshModal;
            _progression.Changed -= Refresh;
            _capabilities.Changed -= Refresh;
            if (_close != null) _close.onClick.RemoveListener(_interaction.CloseUpgrades);
            foreach (var button in _buttons)
                if (button != null) button.onClick.RemoveAllListeners();
            if (_interaction != null) _interaction.CloseUpgrades();
            if (_panel != null) _panel.SetActive(false);
        }

        private void RefreshModal()
        {
            if (_panel == null || _interaction == null) return;
            _panel.SetActive(_interaction.UpgradesOpen);
            EventSystem.current?.SetSelectedGameObject(null);
            _feedback.text = "";
            Refresh();
        }

        private void Purchase(int index)
        {
            if (_interaction == null || !_interaction.UpgradesOpen) return;
            var definition = _displayedDefinitions[index];
            if (definition == null || !_buttons[index].interactable || !_buttons[index].gameObject.activeInHierarchy) return;
            _service.TryPurchaseFromMerchant(_interaction.ActiveMerchant, definition.Type, _displayedLevels[index], out string message);
            _feedback.text = message;
            Refresh();
        }

        private void Refresh()
        {
            if (_interaction == null || !_interaction.UpgradesOpen) return;
            var merchant = _interaction.ActiveMerchant;
            _title.text = merchant.DisplayName;
            var offerings = merchant.Offerings;
            int coins = _service.Progression.Coins;
            _coins.text = $"Coins: {coins}";
            for (int i = 0; i < _entries.Length; i++)
            {
                var definition = i < offerings.Count ? offerings[i] : null;
                _displayedDefinitions[i] = definition;
                bool visible = definition != null;
                _entries[i].gameObject.SetActive(visible);
                _buttons[i].gameObject.SetActive(visible);
                if (!visible)
                {
                    _buttons[i].interactable = false;
                    continue;
                }
                var type = definition.Type;
                int level = _service.Capabilities.GetLevel(type);
                _displayedLevels[i] = level;
                if (definition != _capabilities.GetDefinition(type))
                {
                    _entries[i].text = $"{type}: unavailable";
                    _buttons[i].interactable = false;
                    continue;
                }
                bool max = level >= definition.MaxLevel;
                string next = max ? "MAX LEVEL" : $"Next: {Describe(type, definition.Value(level + 1), level + 1)}\nCost: {definition.Cost(level + 1)} Coins";
                if (!max && coins < definition.Cost(level + 1)) next += " (Insufficient Coins)";
                _entries[i].text = $"{definition.DisplayName} - Level {level} / {definition.MaxLevel}\n{definition.Description}\n{next}";
                _buttons[i].interactable = !max;
            }
        }

        private static string Describe(CapabilityType type, float value, int level) => type switch
        {
            CapabilityType.Movement => $"{value * 100:0}% base movement speed",
            CapabilityType.Combat => $"{value:0} sword damage",
            CapabilityType.Armour => $"{value:0} maximum HP",
            _ => $"Gathering Level {level}"
        };
    }
}



