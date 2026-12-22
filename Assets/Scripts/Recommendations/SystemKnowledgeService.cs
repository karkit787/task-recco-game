using System;
using System.Collections.Generic;
using System.Linq;
using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TaskReccoGame.Recommendations
{
    [DisallowMultipleComponent]
    public sealed class SystemKnowledgeService : MonoBehaviour
    {
        [SerializeField] private PlayerPerception[] _authorizedSources = Array.Empty<PlayerPerception>();
        private readonly Dictionary<string, ObjectiveKnowledgeRecord> _current = new(StringComparer.Ordinal);
        private readonly Dictionary<string, ObjectiveKnowledgeRecord> _sacrificed = new(StringComparer.Ordinal);
        private readonly List<KnowledgeContribution> _history = new();
        private readonly HashSet<string> _utilised = new(StringComparer.Ordinal);
        private long _sequence;

        public IReadOnlyList<ObjectiveKnowledgeRecord> CurrentQueue => Ordered(_current.Values);
        public IReadOnlyList<ObjectiveKnowledgeRecord> SacrificedQueue => Ordered(_sacrificed.Values);
        public IReadOnlyList<KnowledgeContribution> ContributionHistory => Array.AsReadOnly(_history.ToArray());
        public IReadOnlyList<string> UtilisedQueue => Array.AsReadOnly(_utilised.OrderBy(id => id, StringComparer.Ordinal).ToArray());
        public IReadOnlyList<ObjectiveKnowledgeRecord> SystemQueue => Ordered(
            _current.Values.Where(record => !_sacrificed.ContainsKey(record.InstanceId)).Concat(_sacrificed.Values));

        private IReadOnlyList<ObjectiveKnowledgeRecord> Ordered(IEnumerable<ObjectiveKnowledgeRecord> records) =>
            Array.AsReadOnly(records.Where(record => !_utilised.Contains(record.InstanceId))
                .OrderBy(record => record.InstanceId, StringComparer.Ordinal).ToArray());

        private void Awake() => WorldObjective.InstanceCompleted += OnCompleted;
        private void OnDestroy() => WorldObjective.InstanceCompleted -= OnCompleted;

        private void OnCompleted(Scene scene, string instanceId)
        {
            if (scene == gameObject.scene && ValidId(instanceId))
                _utilised.Add(instanceId);
        }

        internal bool IsAuthorizedSource(PlayerPerception source) =>
            isActiveAndEnabled && source != null && source.isActiveAndEnabled &&
            source.gameObject.scene == gameObject.scene && ValidId(source.KnowledgeSourceId) &&
            _authorizedSources.Contains(source) &&
            _authorizedSources.Count(other => other != null && other.KnowledgeSourceId == source.KnowledgeSourceId) == 1;

        // Trusted gameplay entry point, invoked only after an explicit sharing decision.
        // The caller cannot supply observation data or a claimed source identifier.
        public bool TryContribute(PlayerPerception source)
        {
            if (!IsAuthorizedSource(source)) return false;
            source.RefreshForSharing();
            var records = new List<ObjectiveKnowledgeRecord>();
            var ids = new HashSet<string>(StringComparer.Ordinal);
            long sequence = _sequence + 1;
            foreach (var objective in source.PerceivedAvailableObjectives)
            {
                if (objective.gameObject.scene != gameObject.scene || !ValidId(objective.InstanceId) ||
                    !_utilised.Contains(objective.InstanceId) && !ids.Add(objective.InstanceId))
                    return false;
                if (!_utilised.Contains(objective.InstanceId))
                    records.Add(new ObjectiveKnowledgeRecord(objective, source.KnowledgeSourceId, sequence));
            }

            _sequence = sequence;
            foreach (var record in records)
                _sacrificed[record.InstanceId] = record;
            _history.Add(new KnowledgeContribution(source.KnowledgeSourceId, source.transform.position, sequence, records));
            return true;
        }

        // Advance the research equation: retain the currently usable union for the next cycle.
        public void RetainContributions()
        {
            var retained = SystemQueue;
            _current.Clear();
            foreach (var record in retained)
                _current.Add(record.InstanceId, record);
            _sacrificed.Clear();
        }

        // Future authoritative cancellation can invalidate known IDs without disclosing new information.
        public bool TryMarkUnavailable(string instanceId)
        {
            if (!ValidId(instanceId) || (!_current.ContainsKey(instanceId) && !_sacrificed.ContainsKey(instanceId)))
                return false;
            return _utilised.Add(instanceId);
        }

        private static bool ValidId(string id) => !string.IsNullOrWhiteSpace(id) && id == id.Trim();
    }
}
