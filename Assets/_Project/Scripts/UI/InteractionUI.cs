using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Beshbarmak.UI
{
    public class InteractionUI : MonoBehaviour
    {
        [SerializeField] private Image crosshair;
        [SerializeField] private Text promptText;
        [SerializeField] private Text messageText;

        [Header("Crosshair")]
        [SerializeField] private Color idleColor = new Color(1f, 1f, 1f, 0.45f);
        [SerializeField] private Color focusColor = new Color(1f, 0.85f, 0.4f, 1f);
        [SerializeField] private float idleSize = 6f;
        [SerializeField] private float focusSize = 12f;

        [Header("Message")]
        [SerializeField] private float fadeIn = 0.2f;
        [SerializeField] private float fadeOut = 0.6f;

        private Coroutine _messageRoutine;

        private void Awake()
        {
            SetFocus(null);
            if (messageText != null)
            {
                messageText.text = string.Empty;
                SetAlpha(messageText, 0f);
            }
        }

        public void SetFocus(string prompt)
        {
            bool hasFocus = !string.IsNullOrEmpty(prompt);

            if (promptText != null)
            {
                promptText.text = hasFocus ? $"[E] {prompt}" : string.Empty;
                promptText.enabled = hasFocus;
            }

            if (crosshair != null)
            {
                crosshair.color = hasFocus ? focusColor : idleColor;
                float size = hasFocus ? focusSize : idleSize;
                crosshair.rectTransform.sizeDelta = new Vector2(size, size);
            }
        }

        public void ShowMessage(string text, float duration = 3f)
        {
            if (messageText == null) return;
            if (_messageRoutine != null) StopCoroutine(_messageRoutine);
            _messageRoutine = StartCoroutine(MessageRoutine(text, duration));
        }

        private IEnumerator MessageRoutine(string text, float duration)
        {
            messageText.text = text;

            for (float t = 0f; t < fadeIn; t += Time.deltaTime)
            {
                SetAlpha(messageText, t / fadeIn);
                yield return null;
            }
            SetAlpha(messageText, 1f);

            yield return new WaitForSeconds(duration);

            for (float t = 0f; t < fadeOut; t += Time.deltaTime)
            {
                SetAlpha(messageText, 1f - t / fadeOut);
                yield return null;
            }
            SetAlpha(messageText, 0f);
            _messageRoutine = null;
        }

        private static void SetAlpha(Graphic g, float a)
        {
            Color c = g.color;
            c.a = a;
            g.color = c;
        }
    }
}
