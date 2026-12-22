using TMPro;
using UnityEngine;

namespace TaskReccoGame.Combat
{
    [DisallowMultipleComponent]
    public sealed class EnemyHitFeedback : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer _spark;
        [SerializeField] private TMP_Text _number;
        [SerializeField, Min(0.05f)] private float _duration = 0.38f;
        private EnemyHealth _health;
        private float _expires;
        private Vector3 _numberOrigin;
        public int FeedbackCount { get; private set; }

        private void Awake()
        {
            _health = GetComponent<EnemyHealth>();
            _numberOrigin = _number.transform.localPosition;
            Hide();
        }

        private void OnEnable() => _health.HitConfirmed += Show;
        private void OnDisable() => _health.HitConfirmed -= Show;

        private void Show(int damage)
        {
            FeedbackCount++;
            _expires = Time.time + _duration;
            _number.text = damage.ToString();
            _number.transform.localPosition = _numberOrigin;
            _number.enabled = true;
            _spark.enabled = true;
        }

        private void LateUpdate()
        {
            if (!_number.enabled)
                return;
            float remaining = _expires - Time.time;
            if (remaining <= 0f)
            {
                Hide();
                return;
            }
            _number.transform.localPosition = _numberOrigin + Vector3.up * (0.4f * (1f - remaining / _duration));
            _spark.enabled = remaining > _duration - 0.12f;
        }

        private void Hide()
        {
            _number.enabled = false;
            _spark.enabled = false;
        }
    }
}
