using UnityEngine;

namespace TaskReccoGame.Progression
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerCapabilities), typeof(PlayerProgression))]
    public sealed class PlayerUpgradeService : MonoBehaviour
    {
        public PlayerCapabilities Capabilities => GetComponent<PlayerCapabilities>();
        public PlayerProgression Progression => GetComponent<PlayerProgression>();
        private bool _purchasing;

        public bool TryPurchaseFromMerchant(UpgradeMerchant merchant, CapabilityType type, int expectedLevel, out string message)
        {
            var interaction = GetComponent<TaskReccoGame.Player.PlayerInteraction>();
            if (merchant == null || interaction == null || interaction.ActiveMerchant != merchant ||
                !merchant.CanInteract || !merchant.Offers(Capabilities.GetDefinition(type)))
            {
                message = "Upgrade is unavailable from this merchant.";
                return false;
            }
            return TryPurchase(type, expectedLevel, out message);
        }

        public bool TryPurchase(CapabilityType type, int expectedLevel, out string message)
        {
            var capabilities = Capabilities;
            var progression = Progression;
            var definition = capabilities.GetDefinition(type);
            var merchant = GetComponent<TaskReccoGame.Player.PlayerInteraction>()?.ActiveMerchant;
            if (merchant != null && !merchant.Offers(definition))
            {
                message = "Upgrade is unavailable from this merchant.";
                return false;
            }
            if (_purchasing || definition == null || capabilities.GetLevel(type) != expectedLevel)
            {
                message = "Invalid or outdated upgrade request.";
                return false;
            }
            if (expectedLevel >= definition.MaxLevel)
            {
                message = "MAX LEVEL";
                return false;
            }
            int cost = definition.Cost(expectedLevel + 1);
            _purchasing = true;
            try
            {
                if (!progression.TrySpendCoins(cost, false))
                {
                    message = "Insufficient Coins.";
                    return false;
                }
                capabilities.Advance(type);
                message = $"{definition.DisplayName} upgraded to Level {expectedLevel + 1}.";
                progression.NotifyChanged();
                capabilities.NotifyChanged();
                return true;
            }
            finally { _purchasing = false; }
        }
    }
}


