using TaskReccoGame.Objectives;
using TaskReccoGame.Combat;
using TaskReccoGame.Player;
using TMPro;
using UnityEngine;

namespace TaskReccoGame.UI
{
    [DefaultExecutionOrder(100)]
    public sealed class GameplayHud : MonoBehaviour
    {
        [SerializeField] private PlayerInteraction _interaction;
        [SerializeField] private PlayerActiveObjectives _activeObjectives;
        [SerializeField] private TMP_Text _prompt;
        [SerializeField] private TMP_Text _notification;
        [SerializeField, Min(0.1f)] private float _notificationDuration = 3f;

        private float _notificationExpiresAt;
        private PlayerCombat _combat;
        private PlayerHealth _health;
        [SerializeField] private TMP_Text _healthLabel;

        private void OnEnable()
        {
            _combat = _interaction.GetComponent<PlayerCombat>();
            _health = _interaction.GetComponent<PlayerHealth>();
            if (_health != null)
            {
                _health.Changed += RefreshHealth;
                _health.Damaged += ShowDamage;
                _health.Defeated += ShowDefeat;
                RefreshHealth();
            }
            if (_combat != null)
                _combat.Feedback += Show;
            _interaction.InteractionSucceeded += ShowPickup;
            _interaction.GuildFeedback += Show;
            _activeObjectives.Accepted += ShowAcceptance;
            _activeObjectives.Completed += ShowCompletion;
            _notification.transform.parent.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (_health != null)
            {
                _health.Changed -= RefreshHealth;
                _health.Damaged -= ShowDamage;
                _health.Defeated -= ShowDefeat;
            }
            if (_combat != null)
                _combat.Feedback -= Show;
            _interaction.InteractionSucceeded -= ShowPickup;
            _interaction.GuildFeedback -= Show;
            _activeObjectives.Accepted -= ShowAcceptance;
            _activeObjectives.Completed -= ShowCompletion;
        }

        private void LateUpdate()
        {
            var target = _interaction.FindEligibleTarget();
            _prompt.transform.parent.gameObject.SetActive(target != null);
            if (target != null)
            {
                string text = target is TaskReccoGame.Recommendations.GuildRepresentative ? "E — Talk to Guild" : target is TaskReccoGame.Progression.UpgradeMerchant merchant ? merchant.Prompt : target is DeliveryEndpoint endpoint ? (endpoint.IsPickup ? "E - Collect parcel" : "E - Deliver parcel") : target is CollectibleResource resource ? $"E — Collect {resource.ResourceName}" :
                    _interaction.IsAccepted(target.Objective) ? "E — Complete objective" : "E — Inspect objective";
                if (_prompt.text != text)
                {
                    _prompt.text = text;
                }
            }

            if ((_health == null || !_health.IsDefeated) && Time.unscaledTime >= _notificationExpiresAt)
            {
                _notification.transform.parent.gameObject.SetActive(false);
            }
        }

        private void RefreshHealth()
        {
            if (_healthLabel != null)
                _healthLabel.text = $"HP: {_health.CurrentHealth} / {_health.MaxHealth}";
        }

        private void ShowDamage(int damage, Vector2 source) => Show($"-{damage} HP");

        private void ShowDefeat() => Show("Defeated. Press R to retry.");

        private void ShowAcceptance(WorldObjective objective) => Show($"Objective accepted: {objective.DisplayName}");

        private void ShowCompletion(WorldObjective objective) =>
            Show($"Objective completed: {objective.DisplayName}\n+{objective.Definition.CoinReward} Coins, +{objective.Definition.ScoreReward} Score");

        private void ShowPickup(WorldObjective objective)
        {
            if (objective.IsAvailable)
            {
                Show(objective.Definition.Type == ObjectiveType.Delivery ? $"Parcel collected.\n{objective.TrackingInstruction}" : $"Resource collected ({objective.CollectionProgress}/{objective.RequiredQuantity})");
            }
        }

        private void Show(string message)
        {
            if (_health != null && _health.IsDefeated)
                message = "Defeated. Press R to retry.";
            _notification.text = message;
            _notificationExpiresAt = Time.unscaledTime + _notificationDuration;
            _notification.transform.parent.gameObject.SetActive(true);
        }
    }
}

