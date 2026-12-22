using TaskReccoGame.Player;
using TaskReccoGame.Objectives;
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

            _title.text = objective.DisplayName;
            _details.text = FormatDetails(objective);
            UpdateDistance();
            _decline.Select();
        }

        internal static string FormatDetails(WorldObjective objective)
        {
            var definition = objective.Definition;
            var requirements = definition.CapabilityRequirements;
            string details = $"{definition.Type} · {definition.Difficulty}\n{objective.InspectionInstruction}\n" +
                $"Reward: {definition.CoinReward} Coins, {definition.ScoreReward} Score";
            if (requirements.MovementLevel > 0 || requirements.CombatLevel > 0 || !string.IsNullOrWhiteSpace(requirements.EquipmentId))
            {
                string equipment = string.IsNullOrWhiteSpace(requirements.EquipmentId) ? "None" : requirements.EquipmentId;
                details += $"\nRequirements: Movement {requirements.MovementLevel}, Combat {requirements.CombatLevel}, Equipment {equipment}";
            }
            return details;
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
