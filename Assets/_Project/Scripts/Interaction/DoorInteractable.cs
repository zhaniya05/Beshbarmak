using UnityEngine;

namespace Beshbarmak.Interaction
{
    public class DoorInteractable : InteractableBase
    {
        [SerializeField] private float openAngle = 100f;
        [SerializeField] private float speed = 4f;
        [SerializeField] private string openPrompt = "Открыть дверь";
        [SerializeField] private string closePrompt = "Закрыть дверь";

        private bool _open;
        private Quaternion _closedRot;
        private Quaternion _openRot;

        public override string Prompt => _open ? closePrompt : openPrompt;

        private void Awake()
        {
            _closedRot = transform.localRotation;
            _openRot = _closedRot * Quaternion.Euler(0f, openAngle, 0f);
        }

        public override void Interact(PlayerInteractor interactor) => _open = !_open;

        private void Update()
        {
            Quaternion target = _open ? _openRot : _closedRot;
            transform.localRotation = Quaternion.Slerp(transform.localRotation, target, 1f - Mathf.Exp(-speed * Time.deltaTime));
        }
    }
}
