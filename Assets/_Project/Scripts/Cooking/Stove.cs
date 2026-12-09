using Beshbarmak.Interaction;
using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Конфорка. Вешается на точку-«гнездо» на плите; кастрюля, стоящая в гнезде, греется.
    public class BurnerSlot : MonoBehaviour
    {
        public enum Flame { Off, Low, High }

        public Flame state = Flame.Off;
        public Renderer knobRenderer;
        public GameObject flameLow;
        public GameObject flameHigh;

        public float Power => state == Flame.Off ? 0f : state == Flame.Low ? CookingRules.PowerLow : CookingRules.PowerHigh;
        public bool IsHigh => state == Flame.High;

        public string Label => state == Flame.Off ? "выключена" : state == Flame.Low ? "слабый огонь" : "сильный огонь";

        void Awake() => Refresh();

        public void Cycle()
        {
            state = (Flame)(((int)state + 1) % 3);
            Refresh();
        }

        void Refresh()
        {
            if (flameLow != null) flameLow.SetActive(state == Flame.Low);
            if (flameHigh != null) flameHigh.SetActive(state == Flame.High);
            if (knobRenderer != null && Application.isPlaying)
            {
                Color c = state == Flame.Off ? new Color(0.15f, 0.15f, 0.15f)
                        : state == Flame.Low ? new Color(1f, 0.6f, 0.1f)
                        : new Color(1f, 0.15f, 0.1f);
                knobRenderer.sharedMaterial = Mats.Runtime(c);
            }
        }
    }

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
