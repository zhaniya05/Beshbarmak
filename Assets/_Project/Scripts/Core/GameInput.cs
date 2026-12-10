using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Beshbarmak.Core
{
    /// Весь ввод игры — только через новый Input System (InputAction'ы создаются в коде, без старого UnityEngine.Input).
    /// Управление: WASD/стрелки — ходьба, мышь — взгляд, Shift — бег, E — взаимодействие,
    /// ЛКМ — действие инструментом, F — резать / достать тесто, R — повернуть предмет, G — бросить, Tab — рецепт,
    /// Esc — освободить курсор, Enter — перезапуск после проигрыша.
    public static class GameInput
    {
        static InputAction _move, _look, _sprint, _interact, _use, _alt, _rotate, _throw, _panel, _restart, _pause;
        static bool _ready;
        static readonly List<BindingEntry> Entries = new List<BindingEntry>();

        /// Привязка, которую можно переназначить в меню.
        public class BindingEntry
        {
            public string Label;
            public InputAction Action;
            public int Index;
        }

        public static bool Rebinding { get; private set; }
        /// Кадр, после которого Esc снова можно считать открытием паузы (Esc отменяет перебиндинг).
        public static int RebindBusyUntilFrame { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            // нужен, если в настройках отключён Domain Reload при входе в Play Mode
            foreach (var a in new[] { _move, _look, _sprint, _interact, _use, _alt, _rotate, _throw, _panel, _restart, _pause })
                a?.Dispose();
            _move = _look = _sprint = _interact = _use = _alt = _rotate = _throw = _panel = _restart = _pause = null;
            _ready = false;
            Entries.Clear();
            Rebinding = false;
        }

        static InputAction Button(string name, params string[] paths)
        {
            var a = new InputAction(name, InputActionType.Button);
            foreach (var p in paths) a.AddBinding(p);
            a.Enable();
            return a;
        }

        static void Init()
        {
            if (_ready) return;
            _ready = true;

            _move = new InputAction("Move", InputActionType.Value);
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            _move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            _move.Enable();

            _look = new InputAction("Look", InputActionType.Value, "<Mouse>/delta");
            _look.Enable();

            _sprint = Button("Sprint", "<Keyboard>/leftShift");
            _interact = Button("Interact", "<Keyboard>/e");
            _use = Button("Use", "<Mouse>/leftButton");
            _alt = Button("Alt", "<Keyboard>/f");
            _rotate = Button("Rotate", "<Keyboard>/r");
            _throw = Button("Throw", "<Keyboard>/g");
            _panel = Button("Panel", "<Keyboard>/tab");
            _restart = Button("Restart", "<Keyboard>/enter", "<Keyboard>/numpadEnter");
            _pause = Button("Pause", "<Keyboard>/escape");

            Entries.Add(new BindingEntry { Label = "Вперёд", Action = _move, Index = 1 });
            Entries.Add(new BindingEntry { Label = "Назад", Action = _move, Index = 2 });
            Entries.Add(new BindingEntry { Label = "Влево", Action = _move, Index = 3 });
            Entries.Add(new BindingEntry { Label = "Вправо", Action = _move, Index = 4 });
            Entries.Add(new BindingEntry { Label = "Бег", Action = _sprint, Index = 0 });
            Entries.Add(new BindingEntry { Label = "Взаимодействие", Action = _interact, Index = 0 });
            Entries.Add(new BindingEntry { Label = "Действие (чистить, месить, сыпать)", Action = _use, Index = 0 });
            Entries.Add(new BindingEntry { Label = "Резать / достать тесто", Action = _alt, Index = 0 });
            Entries.Add(new BindingEntry { Label = "Повернуть предмет", Action = _rotate, Index = 0 });
            Entries.Add(new BindingEntry { Label = "Бросить предмет", Action = _throw, Index = 0 });
            Entries.Add(new BindingEntry { Label = "Рецепт", Action = _panel, Index = 0 });

            LoadBindings();
        }

        public static Vector2 Move
        {
            get { Init(); return Vector2.ClampMagnitude(_move.ReadValue<Vector2>(), 1f); }
        }

        public static Vector2 Look
        {
            get { Init(); return _look.ReadValue<Vector2>() * 0.1f; }
        }

        public static bool SprintHeld { get { Init(); return _sprint.IsPressed(); } }
        public static bool InteractPressed { get { Init(); return _interact.WasPressedThisFrame(); } }
        public static bool PausePressed { get { Init(); return _pause.WasPressedThisFrame(); } }
        public static bool UsePressed { get { Init(); return _use.WasPressedThisFrame(); } }
        public static bool UseHeld { get { Init(); return _use.IsPressed(); } }
        public static bool ClickPressed => UsePressed;
        public static bool AltPressed { get { Init(); return _alt.WasPressedThisFrame(); } }
        public static bool RotatePressed { get { Init(); return _rotate.WasPressedThisFrame(); } }
        public static bool ThrowPressed { get { Init(); return _throw.WasPressedThisFrame(); } }
        /// Текущая клавиша броска (с учётом переназначения) — для подсказок.
        public static string ThrowKey
        {
            get { Init(); return _throw.GetBindingDisplayString(0, InputBinding.DisplayStringOptions.DontIncludeInteractions); }
        }
        public static bool PanelPressed { get { Init(); return _panel.WasPressedThisFrame(); } }
        public static bool RestartPressed { get { Init(); return _restart.WasPressedThisFrame(); } }

        // ------------------------------------------------------------------ переназначение клавиш

        const string BindPrefix = "Besh_bind_";

        public static IReadOnlyList<BindingEntry> Rebindable { get { Init(); return Entries; } }

        public static string DisplayName(BindingEntry e)
        {
            Init();
            return e.Action.GetBindingDisplayString(e.Index, InputBinding.DisplayStringOptions.DontIncludeInteractions);
        }

        public static void StartRebind(BindingEntry e, Action done)
        {
            Init();
            if (Rebinding) return;
            Rebinding = true;
            e.Action.Disable();

            e.Action.PerformInteractiveRebinding(e.Index)
                .WithControlsExcluding("<Mouse>/position")
                .WithControlsExcluding("<Mouse>/delta")
                .WithControlsExcluding("<Mouse>/scroll")
                .WithControlsExcluding("<Pointer>/position")
                .WithCancelingThrough("<Keyboard>/escape")
                .OnComplete(op => { op.Dispose(); FinishRebind(e, done); })
                .OnCancel(op => { op.Dispose(); FinishRebind(e, done); })
                .Start();
        }

        static void FinishRebind(BindingEntry e, Action done)
        {
            e.Action.Enable();
            Rebinding = false;
            RebindBusyUntilFrame = Time.frameCount + 2;
            SaveBindings();
            done?.Invoke();
        }

        public static void ResetBindings()
        {
            Init();
            foreach (var a in new[] { _move, _sprint, _interact, _use, _alt, _rotate, _throw, _panel })
                a.RemoveAllBindingOverrides();
            SaveBindings();
        }

        static IEnumerable<InputAction> Rebindables()
        {
            yield return _move; yield return _sprint; yield return _interact; yield return _use;
            yield return _alt; yield return _rotate; yield return _throw; yield return _panel;
        }

        static void SaveBindings()
        {
            foreach (var a in Rebindables())
                PlayerPrefs.SetString(BindPrefix + a.name, a.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
        }

        static void LoadBindings()
        {
            foreach (var a in Rebindables())
            {
                string json = PlayerPrefs.GetString(BindPrefix + a.name, "");
                if (!string.IsNullOrEmpty(json)) a.LoadBindingOverridesFromJson(json);
            }
        }
    }
}
