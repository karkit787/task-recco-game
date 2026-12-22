using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace TaskReccoGame.UI
{
    [DefaultExecutionOrder(110)]
    public sealed class ObjectivePreviewView : MonoBehaviour
    {
        [SerializeField] private PlayerPerception _perception;
        [SerializeField] private PlayerInteraction _interaction;
        [SerializeField] private UnityEngine.Camera _worldCamera;
        [SerializeField] private RectTransform _canvas;
        [SerializeField] private RectTransform _panel;
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _details;
        [SerializeField] private TMP_Text _status;
        [SerializeField, Min(0f)] private float _previewRadius = 1.6f;
        [SerializeField] private float _heightAboveMarker = 1.85f;
        [SerializeField] private Color _availableColor = new(0.76f, 0.84f, 0.80f);
        [SerializeField] private Color _acceptedColor = new(0.98f, 0.82f, 0.42f);
        [SerializeField] private Color _completedColor = new(0.56f, 0.86f, 0.67f);

        private WorldObjective _displayed;
        private ObjectiveState _displayedState;
        private bool _displayedAcceptance;

        public WorldObjective PreviewedObjective => _displayed;

        private void LateUpdate()
        {
            var objective = _interaction.InspectedObjective == null ? FindNearestMarker() : null;
            if (objective == null)
            {
                _displayed = null;
                _panel.gameObject.SetActive(false);
                return;
            }

            bool accepted = _interaction.IsAccepted(objective);
            if (_displayed != objective || _displayedState != objective.State || _displayedAcceptance != accepted)
            {
                _displayed = objective;
                _displayedState = objective.State;
                _displayedAcceptance = accepted;
                _title.text = objective.DisplayName;
                _details.text = ObjectiveInspectionView.FormatDetails(objective);
                _status.text = objective.State == ObjectiveState.Completed ? "Completed" :
                    accepted ? "Accepted" : "Available";
                _status.color = objective.State == ObjectiveState.Completed ? _completedColor :
                    accepted ? _acceptedColor : _availableColor;
                _panel.gameObject.SetActive(true);
                LayoutRebuilder.ForceRebuildLayoutImmediate(_panel);
            }

            PositionPanel(objective);
        }

        private WorldObjective FindNearestMarker()
        {
            Vector2 position = _perception.transform.position;
            float radiusSquared = _previewRadius * _previewRadius;
            float bestDistance = float.PositiveInfinity;
            WorldObjective nearest = null;
            foreach (var objective in _perception.PerceivedObjectives)
            {
                if (!_perception.CanPerceive(objective))
                    continue;

                float distance = (objective.WorldPosition - position).sqrMagnitude;
                if (distance > radiusSquared)
                    continue;

                if (distance < bestDistance ||
                    (distance == bestDistance && string.CompareOrdinal(objective.InstanceId, nearest.InstanceId) < 0))
                {
                    nearest = objective;
                    bestDistance = distance;
                }
            }
            return nearest;
        }

        private void PositionPanel(WorldObjective objective)
        {
            Vector3 worldPosition = objective.transform.position + Vector3.up * _heightAboveMarker;
            Vector3 screenPosition = _worldCamera.WorldToScreenPoint(worldPosition);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvas, screenPosition, null, out var position);

            const float margin = 12f;
            Rect bounds = _canvas.rect;
            Rect size = _panel.rect;
            position.x = Mathf.Clamp(position.x, bounds.xMin + size.width * 0.5f + margin,
                bounds.xMax - size.width * 0.5f - margin);
            position.y = Mathf.Clamp(position.y, bounds.yMin + margin, bounds.yMax - size.height - margin);
            _panel.anchoredPosition = position;
        }

        private void OnDisable()
        {
            _displayed = null;
            if (_panel != null)
                _panel.gameObject.SetActive(false);
        }
    }
}
