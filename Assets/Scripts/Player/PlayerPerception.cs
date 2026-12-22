using System.Collections.Generic;
using System.Collections.ObjectModel;
using TaskReccoGame.Objectives;
using UnityEngine;

namespace TaskReccoGame.Player
{
    [DisallowMultipleComponent]
    public sealed class PlayerPerception : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float _radius = 10f;
        [SerializeField] private bool _driveMarkerVisibility;
        [SerializeField] private string _knowledgeSourceId;

        public string KnowledgeSourceId => _knowledgeSourceId;

        private readonly List<WorldObjective> _perceived = new();
        private ReadOnlyCollection<WorldObjective> _readOnlyPerceived;

        public float Radius
        {
            get => _radius;
            set => _radius = Mathf.Max(0f, value);
        }

        public IReadOnlyList<WorldObjective> PerceivedObjectives => _readOnlyPerceived ??= _perceived.AsReadOnly();

        public IEnumerable<WorldObjective> PerceivedAvailableObjectives
        {
            get
            {
                foreach (var objective in _perceived)
                {
                    if (objective != null && objective.IsAvailable && CanPerceive(objective))
                    {
                        yield return objective;
                    }
                }
            }
        }

        public bool CanPerceive(WorldObjective objective)
        {
            return objective != null && objective.isActiveAndEnabled &&
                   CanPerceivePosition(objective.WorldPosition);
        }

        internal bool CanPerceivePosition(Vector2 position) =>
            isActiveAndEnabled && (position - (Vector2)transform.position).sqrMagnitude <= _radius * _radius;

        private void Start() => Refresh();

        // Sample positions after gameplay updates and before rendering.
        private void LateUpdate() => Refresh();

        internal void RefreshForSharing() => Refresh();

        private void Refresh()
        {
            if (_driveMarkerVisibility)
            {
                foreach (var objective in _perceived)
                {
                    if (objective != null && !objective.isActiveAndEnabled)
                    {
                        objective.SetMarkerVisible(false);
                    }
                }
            }

            _perceived.Clear();
            Vector2 position = transform.position;
            float squaredRadius = _radius * _radius;
            var activeObjectives = WorldObjective.ActiveObjectives;
            for (int i = 0; i < activeObjectives.Count; i++)
            {
                var objective = activeObjectives[i];
                bool inRange = (objective.WorldPosition - position).sqrMagnitude <= squaredRadius;
                if (inRange)
                {
                    _perceived.Add(objective);
                }

                if (_driveMarkerVisibility)
                {
                    objective.SetMarkerVisible(inRange);
                }
            }
        }

        private void OnDisable()
        {
            if (_driveMarkerVisibility)
            {
                foreach (var objective in _perceived)
                {
                    if (objective != null)
                    {
                        objective.SetMarkerVisible(false);
                    }
                }
            }

            _perceived.Clear();
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, _radius);
        }
    }
}
