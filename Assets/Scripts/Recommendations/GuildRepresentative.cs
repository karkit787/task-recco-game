using TaskReccoGame.Objectives;
using TaskReccoGame.Player;
using TaskReccoGame.Progression;
using UnityEngine;

namespace TaskReccoGame.Recommendations
{
    [DisallowMultipleComponent]
    public sealed class GuildRepresentative : MonoBehaviour, IInteractionTarget
    {
        [SerializeField] private SystemKnowledgeService _knowledge;
        public string InteractionId => "adventurers-guild";
        public WorldObjective Objective => null;
        public Vector2 WorldPosition => transform.position;
        public bool CanInteract => isActiveAndEnabled && _knowledge != null && _knowledge.isActiveAndEnabled;
        internal SystemKnowledgeService Knowledge => _knowledge;
        internal bool CanShare(PlayerPerception source) => CanInteract && _knowledge.IsAuthorizedSource(source);

        public bool TryInteract(PlayerProgression player) =>
            player != null && player.TryGetComponent<PlayerInteraction>(out var interaction) && interaction.OpenGuild(this);

        internal bool TryShare(PlayerPerception source, out string message)
        {
            if (!CanShare(source) || !_knowledge.TryContribute(source))
            {
                message = "Information could not be shared. Please try again.";
                return false;
            }

            var history = _knowledge.ContributionHistory;
            message = history[history.Count - 1].Records.Count == 0
                ? "Location shared. No nearby available objectives were found."
                : "Information shared with the Adventurer's Guild.";
            return true;
        }
    }
}

