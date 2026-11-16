using UnityEngine;

namespace Beshbarmak.Interaction
{
    /// Base class for food
    public abstract class InteractableBase : MonoBehaviour, IInteractable
    {
        [SerializeField] protected string prompt = "Взаимодействовать";
        [SerializeField] protected bool interactable = true;

        public virtual string Prompt => prompt;
        public virtual bool CanInteract => interactable && isActiveAndEnabled;

        public abstract void Interact(PlayerInteractor interactor);
    }
}
