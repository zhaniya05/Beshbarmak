using UnityEngine;

namespace Beshbarmak.Interaction
{
    public class PotInteractable : InteractableBase
    {
        [TextArea]
        [SerializeField] private string[] messages =
        {
            "Кастрюля пустая. Нужно налить воды.",
            "Вода есть. Теперь мясо...",
            "Странно. На дне что-то шевельнулось. Наверное, показалось."
        };

        [SerializeField] private float messageDuration = 3f;
        [SerializeField] private AudioClip interactSound;

        private int _index;

        private void Reset() => prompt = "Осмотреть кастрюлю";

        public override void Interact(PlayerInteractor interactor)
        {
            if (messages == null || messages.Length == 0) return;

            interactor.ShowMessage(messages[_index], messageDuration);
            _index = Mathf.Min(_index + 1, messages.Length - 1);

            if (interactSound != null)
                AudioSource.PlayClipAtPoint(interactSound, transform.position);
        }
    }
}
