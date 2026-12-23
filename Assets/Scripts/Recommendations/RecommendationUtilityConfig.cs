using System;
using UnityEngine;

namespace TaskReccoGame.Recommendations
{
    [CreateAssetMenu(menuName = "Task Recco Game/Recommendation Utility Config")]
    public sealed class RecommendationUtilityConfig : ScriptableObject
    {
        [SerializeField] private float _distanceWeight = 0.35f;
        [SerializeField] private float _coinWeight = 0.25f;
        [SerializeField] private float _scoreWeight = 0.25f;
        [SerializeField] private float _suitabilityWeight = 0.15f;
        [SerializeField] private float _referenceDistance = 30f;
        [SerializeField] private float _referenceCoins = 60f;
        [SerializeField] private float _referenceScore = 100f;
        [SerializeField] private float _suitabilityGapPenalty = 1f;

        public float DistanceWeight => _distanceWeight;
        public float CoinWeight => _coinWeight;
        public float ScoreWeight => _scoreWeight;
        public float SuitabilityWeight => _suitabilityWeight;
        public float ReferenceDistance => _referenceDistance;
        public float ReferenceCoins => _referenceCoins;
        public float ReferenceScore => _referenceScore;
        public float SuitabilityGapPenalty => _suitabilityGapPenalty;
        public double WeightTotal => (double)_distanceWeight + _coinWeight + _scoreWeight + _suitabilityWeight;

        public void Validate()
        {
            foreach (float weight in new[] { _distanceWeight, _coinWeight, _scoreWeight, _suitabilityWeight })
                if (!float.IsFinite(weight) || weight < 0)
                    throw new InvalidOperationException("Recommendation weights must be finite and nonnegative.");
            if (WeightTotal <= 0)
                throw new InvalidOperationException("Recommendation weights must have a positive total.");
            foreach (float reference in new[] { _referenceDistance, _referenceCoins, _referenceScore, _suitabilityGapPenalty })
                if (!float.IsFinite(reference) || reference <= 0)
                    throw new InvalidOperationException("Recommendation references and suitability gap penalty must be finite and positive.");
        }
    }
}
