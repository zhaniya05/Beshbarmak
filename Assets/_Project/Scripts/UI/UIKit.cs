using UnityEngine;

namespace Beshbarmak.UI
{
    /// Общий внешний вид интерфейса: бумага (рецепт, Tab) и кнопки меню.
    /// ВСЕ ЦВЕТА ЗДЕСЬ — меняй значения в блоке «ЦВЕТА» ниже и смотри, как выглядит в игре.
    public static class UIKit
    {
        // ======================================================== ЦВЕТА (RGB от 0 до 1)

        // --- бумага (рецепт на стене и панель Tab)
        public static readonly Color PaperColor = new Color(0.96f, 0.92f, 0.81f);   // цвет листа
        public static readonly Color PaperEdge = new Color(0.66f, 0.54f, 0.36f);    // тонкая рамка листа
        public static readonly Color InkColor = new Color(0.07f, 0.06f, 0.05f);     // цвет текста на бумаге (чёрный)
        public static readonly Color PaperShadow = new Color(0f, 0f, 0f, 0.35f);    // тень под листом

        // --- кнопки меню
        public static readonly Color ButtonColor = new Color(0.90f, 0.78f, 0.52f);      // обычная кнопка (жёлто-бежевая)
        public static readonly Color ButtonHoverColor = new Color(0.97f, 0.87f, 0.62f); // когда навёл мышь
        public static readonly Color ButtonPressColor = new Color(0.78f, 0.66f, 0.42f); // когда нажал
        public static readonly Color ButtonEdge = new Color(0.55f, 0.42f, 0.22f);       // рамка кнопки
        public static readonly Color ButtonTextColor = new Color(0.20f, 0.12f, 0.05f);  // буквы на кнопке

        // --- меню в целом
        public static readonly Color TitleColor = new Color(1f, 0.88f, 0.58f);          // заголовок «БЕШБАРМАК»
        public static readonly Color MenuTextColor = new Color(1f, 0.96f, 0.88f);       // обычный текст в меню (подписи, настройки)
        public static readonly Color MenuDim = new Color(0.06f, 0.04f, 0.03f);           // цвет затемнения за меню
        public const float MainDimAlpha = 0.45f;      // прозрачность затемнения: главное меню (дом виден сквозь него)
        public const float PauseDimAlpha = 0.65f;     // пауза
        public const float SettingsDimAlpha = 0.88f;  // настройки (нужно хорошо читать)

        // ======================================================== стили

        public static GUIStyle PaperBox { get; private set; }
        public static GUIStyle ShadowBox { get; private set; }
        public static GUIStyle MenuButton { get; private set; }

        static Texture2D _paper, _shadow, _btn, _btnHover, _btnPress;

        /// Вызывать из OnGUI перед использованием стилей.
        public static void Ensure()
        {
            if (PaperBox != null && _paper != null && MenuButton != null && _btn != null) return;

            _paper = Rounded(PaperColor, PaperEdge, 10, 2f);
            _shadow = Rounded(PaperShadow, PaperShadow, 10, 0f);
            _btn = Rounded(ButtonColor, ButtonEdge, 12, 2.5f);
            _btnHover = Rounded(ButtonHoverColor, ButtonEdge, 12, 2.5f);
            _btnPress = Rounded(ButtonPressColor, ButtonEdge, 12, 2.5f);

            PaperBox = Box(_paper, 12);
            ShadowBox = Box(_shadow, 12);

            MenuButton = new GUIStyle(GUI.skin.button)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                border = new RectOffset(14, 14, 14, 14),
            };
            SetAll(MenuButton, _btn, _btnHover, _btnPress, ButtonTextColor);
        }

        /// Лист бумаги с тенью.
        public static void DrawPaper(Rect r, float shadow)
        {
            Ensure();
            GUI.Box(new Rect(r.x + shadow * 0.6f, r.y + shadow, r.width, r.height), GUIContent.none, ShadowBox);
            GUI.Box(r, GUIContent.none, PaperBox);
        }

        static GUIStyle Box(Texture2D tex, int border)
        {
            var s = new GUIStyle { border = new RectOffset(border, border, border, border) };
            s.normal.background = tex;
            return s;
        }

        static void SetAll(GUIStyle s, Texture2D n, Texture2D h, Texture2D a, Color text)
        {
            s.normal.background = n;   s.normal.textColor = text;
            s.hover.background = h;    s.hover.textColor = text;
            s.active.background = a;   s.active.textColor = text;
            s.focused.background = n;  s.focused.textColor = text;
            s.onNormal.background = n; s.onNormal.textColor = text;
            s.onHover.background = h;  s.onHover.textColor = text;
            s.onActive.background = a; s.onActive.textColor = text;
            s.onFocused.background = n; s.onFocused.textColor = text;
        }

        /// Скруглённый прямоугольник с рамкой — маленькая текстура, растягивается как 9-slice.
        static Texture2D Rounded(Color fill, Color border, int radius, float borderWidth)
        {
            int size = radius * 2 + 4;
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                float d = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                          + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                float inside = Mathf.Clamp01(0.5f - d);
                float edge = borderWidth > 0f ? Mathf.Clamp01(d + borderWidth + 0.5f) : 0f;
                Color c = Color.Lerp(fill, border, edge);
                c.a *= inside;
                t.SetPixel(x, y, c);
            }
            t.Apply();
            return t;
        }
    }
}
