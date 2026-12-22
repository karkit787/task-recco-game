using TaskReccoGame.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TaskReccoGame.UI
{
    public sealed class ObjectiveInspectionView : MonoBehaviour
    {
        [SerializeField] private PlayerInteraction _interaction;
        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _details;
        [SerializeField] private TMP_Text _distance;
        [SerializeField] private Button _accept;
        [SerializeField] private Button _decline;

        private void OnEnable()
        {
            _interaction.InspectionChanged += Refresh;
            _accept.onClick.AddListener(_interaction.AcceptInspected);
            _decline.onClick.AddListener(_interaction.CloseInspection);
            Refresh();
        }

        private void OnDisable()
        {
            _interaction.InspectionChanged -= Refresh;
            _accept.onClick.RemoveListener(_interaction.AcceptInspected);
            _decline.onClick.RemoveListener(_interaction.CloseInspection);
            _interaction.CloseInspection();
        }

        private void Refresh()
        {
            var objective = _interaction.InspectedObjective;
            _panel.SetActive(objective != null);
            if (objective == null)
            {
                return;
            }

            var definition = objective.Definition;
            var requirements = definition.CapabilityRequirements;
            _title.text = objective.DisplayName;
            _details.text = $"{definition.Type} · {definition.Difficulty}\n{definition.CompletionInstruction}\n" +
                $"Reward: {definition.CoinReward} Coins, {definition.ScoreReward} Score";
            if (requirements.MovementLevel > 0 || requirements.CombatLevel > 0 || !string.IsNullOrWhiteSpace(requirements.EquipmentId))
            {
                string equipment = string.IsNullOrWhiteSpace(requirements.EquipmentId) ? "None" : requirements.EquipmentId;
                _details.text += $"\nRequirements: Movement {requirements.MovementLevel}, Combat {requirements.CombatLevel}, Equipment {equipment}";
            }
            UpdateDistance();
            _decline.Select();
        }

        private void LateUpdate()
        {
            if (_panel.activeSelf)
            {
                UpdateDistance();
            }
        }

        private void UpdateDistance()
        {
            var objective = _interaction.InspectedObjective;
            if (objective != null)
            {
                float distance = Vector2.Distance(_interaction.transform.position, objective.WorldPosition);
                _distance.SetText("Distance: {0:1} units", distance);
            }
        }
    }
}
