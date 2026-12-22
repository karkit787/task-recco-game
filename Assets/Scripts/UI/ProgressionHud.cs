using TaskReccoGame.Progression;
using TMPro;
using UnityEngine;

namespace TaskReccoGame.UI
{
    public sealed class ProgressionHud : MonoBehaviour
    {
        [SerializeField] private PlayerProgression _progression;
        [SerializeField] private TMP_Text _coins;
        [SerializeField] private TMP_Text _score;

        private void OnEnable()
        {
            if (_progression == null || _coins == null || _score == null)
            {
                Debug.LogError("ProgressionHud requires a player and both balance labels.", this);
                enabled = false;
                return;
            }

            _progression.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            if (_progression != null)
            {
                _progression.Changed -= Refresh;
            }
        }

        private void Refresh()
        {
            _coins.text = $"Coins  {_progression.Coins}";
            _score.text = $"Score  {_progression.Score}";
        }
    }
}
