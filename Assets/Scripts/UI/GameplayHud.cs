using TaskReccoGame.Objectives;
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

        private void OnEnable()
        {
            _interaction.InteractionSucceeded += ShowPickup;
            _activeObjectives.Accepted += ShowAcceptance;
            _activeObjectives.Completed += ShowCompletion;
            _notification.transform.parent.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            _interaction.InteractionSucceeded -= ShowPickup;
            _activeObjectives.Accepted -= ShowAcceptance;
            _activeObjectives.Completed -= ShowCompletion;
        }

        private void LateUpdate()
        {
            var target = _interaction.FindEligibleTarget();
            _prompt.transform.parent.gameObject.SetActive(target != null);
            if (target != null)
            {
                string text = target is DeliveryEndpoint endpoint ? (endpoint.IsPickup ? "E - Collect parcel" : "E - Deliver parcel") : target is CollectibleResource ? "E — Collect herb" :
                    _interaction.IsAccepted(target.Objective) ? "E — Complete objective" : "E — Inspect objective";
                if (_prompt.text != text)
                {
                    _prompt.text = text;
                }
            }

            if (Time.unscaledTime >= _notificationExpiresAt)
            {
                _notification.transform.parent.gameObject.SetActive(false);
            }
        }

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
            _notification.text = message;
            _notificationExpiresAt = Time.unscaledTime + _notificationDuration;
            _notification.transform.parent.gameObject.SetActive(true);
        }
    }
}
