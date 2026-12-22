using TaskReccoGame.Objectives;
using UnityEngine;

namespace TaskReccoGame.Player
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Animator), typeof(PlayerActiveObjectives))]
    public sealed class PlayerParcelCarry : MonoBehaviour
    {
        [SerializeField] private AnimatorOverrideController _carryController;
        [SerializeField] private SpriteRenderer _parcel;

        private Animator _animator;
        private RuntimeAnimatorController _normalController;
        private PlayerActiveObjectives _activeObjectives;
        private bool _carrying;

        private void Awake()
        {
            _animator = GetComponent<Animator>();
            _normalController = _animator.runtimeAnimatorController;
            _activeObjectives = GetComponent<PlayerActiveObjectives>();
            if (_carryController == null || _parcel == null || _normalController == null)
            {
                Debug.LogError("PlayerParcelCarry requires a carry controller and parcel renderer.", this);
                enabled = false;
            }
        }

        private void LateUpdate()
        {
            Sprite sprite = null;
            foreach (var objective in _activeObjectives.Objectives)
            {
                if (objective.Definition.Type == ObjectiveType.Delivery &&
                    objective.DeliveryStage == DeliveryStage.CarryingParcel)
                {
                    sprite = objective.Pickup.ParcelSprite;
                    break;
                }
            }

            bool carrying = sprite != null;
            if (carrying != _carrying)
            {
                _carrying = carrying;
                _animator.runtimeAnimatorController = carrying ? _carryController : _normalController;
            }

            _parcel.sprite = sprite;
            _parcel.enabled = carrying;
        }

        private void OnDisable()
        {
            if (_animator != null && _normalController != null)
                _animator.runtimeAnimatorController = _normalController;
            if (_parcel != null)
                _parcel.enabled = false;
            _carrying = false;
        }
    }
}
