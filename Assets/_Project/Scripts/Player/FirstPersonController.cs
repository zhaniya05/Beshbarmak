using Beshbarmak.Core;
using UnityEngine;

namespace Beshbarmak.Player
{
    [RequireComponent(typeof(CharacterController))]
    public class FirstPersonController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform cameraRoot;

        [Header("Movement")]
        [SerializeField] private float walkSpeed = 2.2f;
        [SerializeField] private float sprintSpeed = 3.8f;
        [SerializeField] private float gravity = -20f;

        [Header("Look")]
        [SerializeField] private float mouseSensitivity = 2f;
        [SerializeField] private float maxPitch = 85f;

        [Header("Head Bob")]
        [SerializeField] private bool headBob = true;
        [SerializeField] private float bobFrequency = 9f;
        [SerializeField] private float bobAmplitude = 0.035f;

        private CharacterController _controller;
        private Vector3 _cameraDefaultLocalPos;
        private float _pitch;
        private float _verticalVelocity;
        private float _bobTimer;
        private bool _cursorLocked;

        public bool InputLocked { get; set; }

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            if (cameraRoot == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraRoot = cam.transform;
            }
            if (cameraRoot != null) _cameraDefaultLocalPos = cameraRoot.localPosition;
        }

        private void Start() => SetCursorLocked(true);

        private void Update()
        {
            if (Beshbarmak.UI.MenuUI.IsOpen) return;
            HandleCursor();

            if (!InputLocked && _cursorLocked)
                HandleLook();

            HandleMovement();
        }

        private void HandleCursor()
        {
            if (GameInput.PausePressed) SetCursorLocked(false);
            else if (!_cursorLocked && GameInput.ClickPressed) SetCursorLocked(true);
        }

        private void HandleLook()
        {
            Vector2 delta = GameInput.Look * mouseSensitivity * GameSettings.Sensitivity;
            if (GameSettings.InvertY) delta.y = -delta.y;
            transform.Rotate(0f, delta.x, 0f);

            _pitch = Mathf.Clamp(_pitch - delta.y, -maxPitch, maxPitch);
            if (cameraRoot != null)
                cameraRoot.localEulerAngles = new Vector3(_pitch, 0f, 0f);
        }

        private void HandleMovement()
        {
            Vector2 input = InputLocked ? Vector2.zero : GameInput.Move;
            float speed = GameInput.SprintHeld ? sprintSpeed : walkSpeed;

            Vector3 move = (transform.right * input.x + transform.forward * input.y) * speed;

            if (_controller.isGrounded && _verticalVelocity < 0f)
                _verticalVelocity = -2f;
            _verticalVelocity += gravity * Time.deltaTime;
            move.y = _verticalVelocity;

            _controller.Move(move * Time.deltaTime);

            UpdateHeadBob(input.sqrMagnitude > 0.01f, speed);
        }

        private void UpdateHeadBob(bool isMoving, float speed)
        {
            if (!headBob || cameraRoot == null) return;

            if (isMoving && _controller.isGrounded)
            {
                _bobTimer += Time.deltaTime * bobFrequency * (speed / walkSpeed);
                float offset = Mathf.Sin(_bobTimer) * bobAmplitude;
                cameraRoot.localPosition = _cameraDefaultLocalPos + new Vector3(0f, offset, 0f);
            }
            else
            {
                _bobTimer = 0f;
                cameraRoot.localPosition = Vector3.Lerp(
                    cameraRoot.localPosition, _cameraDefaultLocalPos, Time.deltaTime * 8f);
            }
        }

        public void SetCursorLocked(bool locked)
        {
            _cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
