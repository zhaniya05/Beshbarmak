using Beshbarmak.Core;
using Beshbarmak.UI;
using UnityEngine;

namespace Beshbarmak.Interaction
{
    public class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] private Camera playerCamera;
        [SerializeField] private float interactDistance = 2.5f;
        [SerializeField] private LayerMask interactMask = ~0;
        [SerializeField] private InteractionUI ui;
        [SerializeField] private bool drawDebugRay = true;

        private IInteractable _current;

        public InteractionUI UI => ui;
        public IInteractable Current => _current;

        private void Awake()
        {
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
            if (ui == null)
            {
#if UNITY_2023_1_OR_NEWER
                ui = FindFirstObjectByType<InteractionUI>();
#else
                ui = FindObjectOfType<InteractionUI>();
#endif
            }
        }

        private void Update()
        {
            IInteractable found = CastRay();

            if (!ReferenceEquals(found, _current))
            {
                _current = found;
                if (ui != null) ui.SetFocus(_current != null ? _current.Prompt : null);
            }

            if (_current != null && _current.CanInteract && GameInput.InteractPressed)
            {
                _current.Interact(this);
                // подсказка могла измениться после взаимодействия
                if (ui != null) ui.SetFocus(_current.Prompt);
            }
        }

        private IInteractable CastRay()
        {
            if (playerCamera == null) return null;

            Transform camT = playerCamera.transform;
            var ray = new Ray(camT.position, camT.forward);

            if (drawDebugRay)
                Debug.DrawRay(ray.origin, ray.direction * interactDistance, Color.yellow);

            if (Physics.Raycast(ray, out RaycastHit hit, interactDistance, interactMask,
                    QueryTriggerInteraction.Ignore))
            {
                var interactable = hit.collider.GetComponentInParent<IInteractable>();
                // проверка на уничтоженный объект
                if (interactable is Object obj && obj == null) return null;
                if (interactable != null && interactable.CanInteract) return interactable;
            }
            return null;
        }

        /// <summary>Удобный вызов сообщения из любого интерактивного объекта.</summary>
        public void ShowMessage(string text, float duration = 3f)
        {
            if (ui != null) ui.ShowMessage(text, duration);
            else Debug.Log(text);
        }
    }
}
