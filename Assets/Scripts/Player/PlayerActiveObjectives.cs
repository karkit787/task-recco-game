using System;
using System.Collections.Generic;
using TaskReccoGame.Objectives;
using UnityEngine;
using TaskReccoGame.Progression;

namespace TaskReccoGame.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerActiveObjectives : MonoBehaviour
    {
        private readonly List<WorldObjective> _objectives = new();
        private readonly HashSet<string> _ids = new(StringComparer.Ordinal);
        private IReadOnlyList<WorldObjective> _view;

        public IReadOnlyList<WorldObjective> Objectives => _view ??= _objectives.AsReadOnly();
        public event Action Changed;
        public event Action<WorldObjective> Accepted;
        public event Action<WorldObjective> Completed;

        public bool IsAccepted(string instanceId) => _ids.Contains(instanceId);

        // Callers validate the acceptance source. This model owns the player-specific membership rules.
        public bool TryAccept(WorldObjective objective)
        {
            if (!isActiveAndEnabled || objective == null || !objective.IsAvailable ||
                !ObjectiveEligibilityEvaluator.Evaluate(GetComponent<PlayerCapabilities>(), objective.Definition).IsEligible || !_ids.Add(objective.InstanceId))
            {
                return false;
            }

            _objectives.Add(objective);
            objective.Completed += OnCompleted;
            objective.Unavailable += Remove;
            Changed?.Invoke();
            Accepted?.Invoke(objective);
            return true;
        }

        private void OnCompleted(WorldObjective objective)
        {
            Remove(objective);
            Completed?.Invoke(objective);
        }

        private void Remove(WorldObjective objective)
        {
            _ids.Remove(objective.InstanceId);
            _objectives.Remove(objective);
            Unsubscribe(objective);
            Changed?.Invoke();
        }

        private void OnDestroy()
        {
            foreach (var objective in _objectives)
            {
                Unsubscribe(objective);
            }
        }

        private void Unsubscribe(WorldObjective objective)
        {
            objective.Completed -= OnCompleted;
            objective.Unavailable -= Remove;
        }
    }
}

