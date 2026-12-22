using TaskReccoGame.Objectives;
using TMPro;
using UnityEngine;

namespace TaskReccoGame.UI
{
    public sealed class ActiveObjectiveEntry : MonoBehaviour
    {
        [SerializeField] private TMP_Text _title;
        [SerializeField] private TMP_Text _instruction;
        [SerializeField] private TMP_Text _distance;
        [SerializeField] private RectTransform _direction;
        [SerializeField] private RectTransform _fill;

        private int _displayedProgress = -1;
        private int _displayedTenths = -1;

        public WorldObjective Objective { get; private set; }

        internal void Bind(WorldObjective objective)
        {
            Objective = objective;
            _title.text = objective.DisplayName;
            _fill.parent.gameObject.SetActive(objective.RequiredQuantity > 0);
        }

        internal void Refresh(Vector2 playerPosition)
        {
            int count = Objective.CollectionProgress;
            if (count != _displayedProgress)
            {
                _displayedProgress = count;
                int required = Objective.RequiredQuantity;
                string instruction = Objective.Definition.CompletionInstruction;
                _instruction.text = required > 0 ? $"{instruction}: {count}/{required}" : instruction;
                if (required > 0)
                {
                    _fill.anchorMax = new Vector2((float)count / required, 1f);
                }
            }

            Vector2 destination = Objective.TrackingDestination;
            Vector2 offset = destination - playerPosition;
            int tenths = Mathf.RoundToInt(Vector2.Distance(playerPosition, destination) * 10f);
            if (tenths != _displayedTenths)
            {
                _displayedTenths = tenths;
                _direction.gameObject.SetActive(tenths > 0);
                if (tenths == 0)
                {
                    _distance.text = "At destination";
                }
                else
                {
                    _distance.SetText("Distance: {0:1} units", tenths / 10f);
                }
            }

            if (tenths > 0)
            {
                _direction.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg - 90f);
            }
        }
    }
}
