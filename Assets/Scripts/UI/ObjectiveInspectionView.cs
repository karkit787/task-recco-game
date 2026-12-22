using TaskReccoGame.Player;
using TaskReccoGame.Objectives;
using TMPro;
using TaskReccoGame.Progression;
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
            RefreshEligibility(objective);
            UpdateDistance();
            _decline.Select();
        }

        internal static string FormatDetails(WorldObjective objective)
        {
            var definition = objective.Definition;
            string details = $"{definition.Type} · {definition.Difficulty}\n{objective.InspectionInstruction}\n" +
                $"Reward: {definition.CoinReward} Coins, {definition.ScoreReward} Score";
            return details;
        }

        private void RefreshEligibility(WorldObjective objective)
        {
            var capabilities = _interaction.GetComponent<PlayerCapabilities>();
            var result = ObjectiveEligibilityEvaluator.Evaluate(capabilities, objective.Definition);
            string details = FormatDetails(objective);
            foreach (var requirement in result.Requirements)
            {
                details += $"\n{requirement.Type} Level {requirement.RequiredLevel} required — current {requirement.CurrentLevel} ({(requirement.IsSatisfied ? "Met" : "Missing")})";
                if (!requirement.IsSatisfied)
                {
                    string merchant = requirement.Type switch
                    {
                        CapabilityType.Gathering => "Herbalist",
                        _ => "Blacksmith"
                    };
                    details += $"\nVisit the {merchant} to upgrade {capabilities?.GetDefinition(requirement.Type)?.DisplayName ?? requirement.Type.ToString()}.";
                }
            }
            if (result.HasUnsupportedEquipment)
                details += "\nUnsupported equipment requirement.";
            details += result.IsEligible ? "\nStatus: Eligible" : "\nStatus: Requirements not met";
            _details.text = details;
            _accept.interactable = result.IsEligible;
        }

        private void LateUpdate()
        {
            if (_panel.activeSelf)
            {
                if (_interaction.InspectedObjective != null) RefreshEligibility(_interaction.InspectedObjective);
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

