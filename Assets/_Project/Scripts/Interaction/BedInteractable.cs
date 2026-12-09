using UnityEngine;
using UnityEngine.Events;

namespace Beshbarmak.Interaction
{
    /// Bed functionality where level is switched by sleeping
    public class BedInteractable : InteractableBase
    {
        [SerializeField] private bool canSleep;
        [SerializeField] private string notReadyMessage = "Ещё рано спать. Сначала бешбармак.";
        [SerializeField] private string sleepMessage = "Глаза закрываются сами...";
        [SerializeField] private UnityEvent onSleep;

        private void Reset() => prompt = "Лечь спать";

        public event System.Action Slept;

        public void SetCanSleep(bool value) => canSleep = value;

        public override void Interact(PlayerInteractor interactor)
        {
            if (!canSleep)
            {
                interactor.ShowMessage(notReadyMessage);
                return;
            }

            interactor.ShowMessage(sleepMessage);
            onSleep?.Invoke();
            Slept?.Invoke();
        }
    }
}
