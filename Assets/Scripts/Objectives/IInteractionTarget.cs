using TaskReccoGame.Progression;
using UnityEngine;

namespace TaskReccoGame.Objectives
{
    internal interface IInteractionTarget
    {
        string InteractionId { get; }
        WorldObjective Objective { get; }
        Vector2 WorldPosition { get; }
        bool CanInteract { get; }
        bool TryInteract(PlayerProgression player);
    }
}
