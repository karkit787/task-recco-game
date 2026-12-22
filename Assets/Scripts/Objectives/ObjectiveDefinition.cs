using UnityEngine;

namespace TaskReccoGame.Objectives
{
    [CreateAssetMenu(fileName = "Objective", menuName = "Task Recco Game/Objective Definition")]
    public sealed class ObjectiveDefinition : ScriptableObject
    {
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField] private string _instruction;
        [SerializeField] private ObjectiveType _type;
        [SerializeField, Min(1)] private int _requiredQuantity = 1;
        [SerializeField, Min(0)] private int _coinReward;
        [SerializeField, Min(0)] private int _scoreReward;
        [SerializeField] private ObjectiveDifficulty _difficulty;
        [SerializeField] private ObjectiveCapabilityRequirements _capabilityRequirements;

        public string Id => _id;
        public string DisplayName => _displayName;
        public string Instruction => _instruction;
        public string CompletionInstruction => !string.IsNullOrWhiteSpace(_instruction) ? _instruction :
            _type == ObjectiveType.Collection ? "Collect resources" : _type == ObjectiveType.Combat ? "Defeat enemies" : "Approach the marker and press E";
        public ObjectiveType Type => _type;
        public int RequiredQuantity => (_type == ObjectiveType.Collection || _type == ObjectiveType.Combat) ? _requiredQuantity : 0;
        public int CoinReward => _coinReward;
        public int ScoreReward => _scoreReward;
        public ObjectiveDifficulty Difficulty => _difficulty;
        public ObjectiveCapabilityRequirements CapabilityRequirements => _capabilityRequirements;

        private void OnValidate()
        {
            _requiredQuantity = Mathf.Max(1, _requiredQuantity);
            _coinReward = Mathf.Max(0, _coinReward);
            _scoreReward = Mathf.Max(0, _scoreReward);
        }
    }
}
