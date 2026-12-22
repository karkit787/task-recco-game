using System;

namespace TaskReccoGame.Objectives
{
    public sealed class ObjectiveInstance
    {
        public ObjectiveDefinition Definition { get; }
        public ObjectiveState State { get; private set; } = ObjectiveState.Available;
        public int CollectionProgress { get; private set; }
        public int DefeatProgress { get; private set; }
        public DeliveryStage DeliveryStage { get; private set; }

        internal bool TryAddDefeat()
        {
            if (Definition.Type != ObjectiveType.Combat || State != ObjectiveState.Available ||
                DefeatProgress >= Definition.RequiredQuantity)
                return false;

            DefeatProgress++;
            return true;
        }

        internal bool TryPickup()
        {
            if (Definition.Type != ObjectiveType.Delivery || State != ObjectiveState.Available ||
                DeliveryStage != DeliveryStage.AwaitingPickup)
            {
                return false;
            }

            DeliveryStage = DeliveryStage.CarryingParcel;
            return true;
        }

        public ObjectiveInstance(ObjectiveDefinition definition)
        {
            Definition = definition != null ? definition : throw new ArgumentNullException(nameof(definition));
        }

        public bool TryComplete()
        {
            if (State != ObjectiveState.Available || (Definition.Type == ObjectiveType.Combat ? DefeatProgress : CollectionProgress) < Definition.RequiredQuantity || (Definition.Type == ObjectiveType.Delivery && DeliveryStage != DeliveryStage.CarryingParcel))
            {
                return false;
            }

            if (Definition.Type == ObjectiveType.Delivery)
            {
                DeliveryStage = DeliveryStage.Delivered;
            }
            State = ObjectiveState.Completed;
            return true;
        }

        internal bool TryAddCollection()
        {
            if (Definition.Type != ObjectiveType.Collection || State != ObjectiveState.Available || CollectionProgress >= Definition.RequiredQuantity)
            {
                return false;
            }

            CollectionProgress++;
            return true;
        }
    }
}
