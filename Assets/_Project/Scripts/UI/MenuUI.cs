using Beshbarmak.Cooking;
using Beshbarmak.Core;
using Beshbarmak.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Beshbarmak.UI
{
    /// Главное меню + пауза (Esc) + настройки (чувствительность, инверсия, звук, FOV, экран, переназначение клавиш).
    /// Создаётся сам при запуске сцены — вручную в сцену добавлять ничего не нужно.
    public class MenuUI : MonoBehaviour
    {
        enum Page { None, Main, Pause, Settings }

        public static bool IsOpen { get; private set; }

        static bool _mainShown;
        static MenuUI _inst;

        Page _page = Page.None;
        Page _settingsFrom;
        Vector2 _scroll;
        GameInput.BindingEntry _waiting;
        GUIStyle _title, _btn, _label, _box, _small;
        Texture2D _bg;
        Camera _menuCam, _playerCam;
        readonly System.Collections.Generic.List<Renderer> _hidden = new System.Collections.Generic.List<Renderer>();
        bool _camOn;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _mainShown = false; _inst = null; IsOpen = false; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (_inst != null) return;
            var go = new GameObject("MenuUI");
            _inst = go.AddComponent<MenuUI>();
            DontDestroyOnLoad(go);
        }

        void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;
        void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

        void Start() { GameSettings.Apply(); ShowMainIfNeeded(); }

        void OnSceneLoaded(Scene s, LoadSceneMode m)
        {
            // объекты старой сцены уничтожены — забываем камеру меню и скрытые потолки
            _camOn = false; _menuCam = null; _playerCam = null; _hidden.Clear();
            GameSettings.Apply();
            ShowMainIfNeeded();
        }

        void ShowMainIfNeeded()
        {
            if (_mainShown) { SetPage(Page.None); return; }
            _mainShown = true;
            SetPage(Page.Main);
        }

        void SetPage(Page p)
        {
            _page = p;
            bool open = p != Page.None;
            IsOpen = open;
            Time.timeScale = open ? 0f : 1f;
            if (open)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else
            {
                var fpc = FindAnyObjectByType<FirstPersonController>();
                if (fpc != null) fpc.SetCursorLocked(true);
            }
        }

        void Update()
        {
            if (_waiting != null && !GameInput.Rebinding) _waiting = null;
            if (GameInput.Rebinding || Time.frameCount < GameInput.RebindBusyUntilFrame) return;

            UpdateBackdrop();

            if (GameInput.PausePressed)
            {
                switch (_page)
                {
                    case Page.None: SetPage(Page.Pause); break;
                    case Page.Pause: SetPage(Page.None); break;
                    case Page.Settings: GameSettings.Save(); _page = _settingsFrom; break;
                }
            }
        }

        void OnDestroy() { if (IsOpen) { IsOpen = false; Time.timeScale = 1f; } }

        // ------------------------------------------------------------------ фон главного меню: дом сверху под углом 3/4

        // Положение камеры: расстояние, высота, куда смотрит, амплитуда покачивания (градусы).
        const float CamRadius = 8.5f, CamHeight = 10f, CamSway = 22f, CamBaseYaw = -35f;
        static readonly Vector3 CamTarget = new Vector3(0f, 0.8f, 0f);

        void UpdateBackdrop()
        {
            bool want = _page == Page.Main || (_page == Page.Settings && _settingsFrom == Page.Main);
            if (want != _camOn) SetBackdrop(want);
            if (!_camOn || _menuCam == null) return;

            float yaw = (CamBaseYaw + Mathf.Sin(Time.unscaledTime * 0.18f) * CamSway) * Mathf.Deg2Rad;
            var pos = CamTarget + new Vector3(Mathf.Sin(yaw) * CamRadius, CamHeight, -Mathf.Cos(yaw) * CamRadius);
            _menuCam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(CamTarget - pos));
        }

        void SetBackdrop(bool on)
        {
            _camOn = on;
            if (on)
            {
                if (_playerCam == null)
                {
                    var fpc = FindAnyObjectByType<FirstPersonController>();
                    if (fpc != null) _playerCam = fpc.GetComponentInChildren<Camera>();
                }
                if (_menuCam == null)
                {
                    var go = new GameObject("MenuCamera");
                    _menuCam = go.AddComponent<Camera>();
                    _menuCam.fieldOfView = 38f;
                    _menuCam.nearClipPlane = 0.3f;
                    _menuCam.farClipPlane = 200f;
                    _menuCam.depth = 50f;
                    _menuCam.clearFlags = CameraClearFlags.Skybox;
                }
                _menuCam.enabled = true;
                if (_playerCam != null) _playerCam.enabled = false;

                // крыша мешает смотреть внутрь дома — прячем потолок
                _hidden.Clear();
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
                    if (r.name == "Ceiling" && r.enabled) { r.enabled = false; _hidden.Add(r); }
            }
            else
            {
                if (_menuCam != null) _menuCam.enabled = false;
                if (_playerCam != null) _playerCam.enabled = true;
                foreach (var r in _hidden) if (r != null) r.enabled = true;
                _hidden.Clear();
            }
        }

        // ------------------------------------------------------------------ GUI

        void Styles()
        {
            if (_title != null) return;
            UIKit.Ensure();
            _bg = Texture2D.whiteTexture;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 64, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _title.normal.textColor = UIKit.TitleColor;
            _btn = new GUIStyle(UIKit.MenuButton) { fontSize = 30 };
            _label = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleLeft };
            _label.normal.textColor = UIKit.MenuTextColor;
            _small = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            _small.normal.textColor = UIKit.MenuTextColor;
            _box = new GUIStyle(GUI.skin.box);
        }

        void OnGUI()
        {
            if (_page == Page.None) return;
            Styles();

            float k = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(k, k, 1f));
            float W = Screen.width / k, H = 1080f;

            float dim = _page == Page.Main ? UIKit.MainDimAlpha : _page == Page.Pause ? UIKit.PauseDimAlpha : UIKit.SettingsDimAlpha;
            var oldColor = GUI.color;
            GUI.color = new Color(UIKit.MenuDim.r, UIKit.MenuDim.g, UIKit.MenuDim.b, dim);
            GUI.DrawTexture(new Rect(0, 0, W, H), _bg);
            GUI.color = oldColor;
            GUI.Label(new Rect(0, 60, W, 100), "БЕШБАРМАК", _title);

            switch (_page)
            {
                case Page.Main: DrawMain(W); break;
                case Page.Pause: DrawPause(W); break;
                case Page.Settings: DrawSettings(W, H); break;
            }
        }

        bool Btn(float W, float y, string text, float w = 520f)
            => GUI.Button(new Rect((W - w) * 0.5f, y, w, 68), text, _btn);

        void DrawMain(float W)
        {
            float y = 260;
            bool has = GameSave.HasSave || DayNightCycle.Day > 1;
            if (has && Btn(W, y, $"Продолжить (день {DayNightCycle.Day})")) { GameSave.MarkStarted(); SetPage(Page.None); }
            if (has) y += 90;
            if (Btn(W, y, "Новая игра")) NewGame();
            y += 90;
            if (Btn(W, y, "Настройки")) { _settingsFrom = Page.Main; _page = Page.Settings; }
            y += 90;
#if !UNITY_WEBGL
            if (Btn(W, y, "Выйти")) Quit();
#endif
            GUI.Label(new Rect(0, 1000, W, 40), "Прогресс сохраняется автоматически: пройденные дни не пропадают.", _small);
        }

        void DrawPause(float W)
        {
            GUI.Label(new Rect(0, 190, W, 50), $"Пауза — день {DayNightCycle.Day}", _small);
            float y = 260;
            if (Btn(W, y, "Продолжить")) SetPage(Page.None);
            y += 90;
            if (Btn(W, y, "Начать день заново")) Restart();
            y += 90;
            if (Btn(W, y, "Настройки")) { _settingsFrom = Page.Pause; _page = Page.Settings; }
            y += 90;
            if (Btn(W, y, "В главное меню")) ToMain();
            y += 90;
#if !UNITY_WEBGL
            if (Btn(W, y, "Выйти")) Quit();
#endif
        }

        void DrawSettings(float W, float H)
        {
            float pw = 1000f, x = (W - pw) * 0.5f;
            var view = new Rect(x, 170, pw, H - 330);
            var content = new Rect(0, 0, pw - 30, 480 + GameInput.Rebindable.Count * 60);
            _scroll = GUI.BeginScrollView(view, _scroll, content);

            float y = 0;
            GUI.Label(new Rect(0, y, 400, 50), "Чувствительность", _label);
            GameSettings.Sensitivity = Slider(new Rect(420, y + 15, 400, 30), GameSettings.Sensitivity, 0.1f, 4f);
            GUI.Label(new Rect(840, y, 140, 50), GameSettings.Sensitivity.ToString("0.00"), _label);
            y += 60;

            GameSettings.InvertY = GUI.Toggle(new Rect(0, y, 600, 50), GameSettings.InvertY, "  Инвертировать взгляд по вертикали", Toggle());
            y += 60;

            GUI.Label(new Rect(0, y, 400, 50), "Громкость", _label);
            GameSettings.Volume = Slider(new Rect(420, y + 15, 400, 30), GameSettings.Volume, 0f, 1f);
            GUI.Label(new Rect(840, y, 140, 50), Mathf.RoundToInt(GameSettings.Volume * 100) + "%", _label);
            y += 60;

            GUI.Label(new Rect(0, y, 400, 50), "Поле зрения (FOV)", _label);
            float fov = Slider(new Rect(420, y + 15, 400, 30), GameSettings.Fov, 50f, 110f);
            if (!Mathf.Approximately(fov, GameSettings.Fov)) GameSettings.Fov = fov;
            GUI.Label(new Rect(840, y, 140, 50), Mathf.RoundToInt(GameSettings.Fov).ToString(), _label);
            y += 60;

            bool full = GUI.Toggle(new Rect(0, y, 600, 50), GameSettings.Fullscreen, "  Полный экран", Toggle());
            if (full != GameSettings.Fullscreen) GameSettings.Fullscreen = full;
            y += 80;

            GUI.Label(new Rect(0, y, pw, 50), "Управление (нажми на кнопку и затем на новую клавишу, Esc — отмена)", _label);
            y += 60;

            foreach (var e in GameInput.Rebindable)
            {
                GUI.Label(new Rect(0, y, 560, 50), e.Label, _label);
                string txt = _waiting == e ? "Нажми клавишу…" : GameInput.DisplayName(e);
                if (GUI.Button(new Rect(580, y, 300, 50), txt, _btn) && !GameInput.Rebinding)
                {
                    _waiting = e;
                    GameInput.StartRebind(e, () => _waiting = null);
                }
                y += 60;
            }
            y += 10;
            if (GUI.Button(new Rect(580, y, 300, 50), "Сбросить клавиши", _btn) && !GameInput.Rebinding)
                GameInput.ResetBindings();

            GUI.EndScrollView();

            if (Btn(W, H - 130, "Назад") && !GameInput.Rebinding)
            {
                GameSettings.Save();
                GameSettings.Apply();
                _page = _settingsFrom;
            }
            GameSettings.Apply();
        }

        GUIStyle _tog;
        GUIStyle Toggle()
        {
            if (_tog == null) { _tog = new GUIStyle(GUI.skin.toggle) { fontSize = 26 }; _tog.normal.textColor = UIKit.MenuTextColor; _tog.onNormal.textColor = UIKit.MenuTextColor; _tog.hover.textColor = UIKit.MenuTextColor; _tog.onHover.textColor = UIKit.MenuTextColor; }
            return _tog;
        }

        static float Slider(Rect r, float v, float min, float max) => GUI.HorizontalSlider(r, v, min, max);

        // ------------------------------------------------------------------ действия

        void NewGame()
        {
            DayNightCycle.Day = 1;
            GameSave.ResetProgress(DayNightCycle.MaxDay);
            GameSave.MarkStarted();
            ReloadAndPlay();
        }

        void Restart() => ReloadAndPlay();

        void ToMain()
        {
            _mainShown = false;
            Time.timeScale = 1f;
            IsOpen = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void ReloadAndPlay()
        {
            SetPage(Page.None);
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void Quit()
        {
            GameSettings.Save();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
