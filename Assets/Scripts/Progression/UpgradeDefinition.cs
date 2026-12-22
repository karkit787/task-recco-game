using UnityEngine;

namespace TaskReccoGame.Progression
{
    [CreateAssetMenu(menuName = "Progression/Upgrade Definition")]
    public sealed class UpgradeDefinition : ScriptableObject
    {
        [SerializeField] private string _id;
        [SerializeField] private string _displayName;
        [SerializeField] private CapabilityType _type;
        [SerializeField] private string _description;
        [SerializeField] private int[] _costs;
        [SerializeField] private float[] _values;
        [SerializeField] private Sprite _icon;

        public string Id => _id;
        public string DisplayName => _displayName;
        public string Description => _description;
        public CapabilityType Type => _type;
        public int MaxLevel => _values?.Length ?? 0;
        public int Cost(int level) => _costs[level - 2];
        public float Value(int level) => _values[level - 1];

        public bool IsValid
        {
            get
            {
                if (string.IsNullOrWhiteSpace(_id) || string.IsNullOrWhiteSpace(_displayName) ||
                    !System.Enum.IsDefined(typeof(CapabilityType), _type) || MaxLevel < 1 ||
                    _costs == null || _costs.Length != MaxLevel - 1)
                    return false;
                foreach (int cost in _costs)
                    if (cost < 0) return false;
                foreach (float value in _values)
                    if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0 ||
                        ((_type == CapabilityType.Combat || _type == CapabilityType.Armour) && (value != Mathf.Floor(value) || value > 1000000)))
                        return false;
                return true;
            }
        }
    }
}

