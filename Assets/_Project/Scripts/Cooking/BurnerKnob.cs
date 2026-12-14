using Beshbarmak.Interaction;
using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Ручка конфорки: E — выкл → слабый → сильный → выкл.
    public class BurnerKnob : InteractableBase
    {
        public BurnerSlot slot;

        public override string Prompt => slot == null ? prompt : $"Конфорка: {slot.Label}. Переключить";

        public override void Interact(PlayerInteractor interactor)
        {
            if (slot == null) return;
            slot.Cycle();
            Say.Show("Конфорка: " + slot.Label, 1.5f);
        }
    }
}
