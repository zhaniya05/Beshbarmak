using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Beshbarmak.Core
{
    /// Весь ввод игры — через новый Input System, действия берутся из ассета «New Actions» (Resources).
    /// Управление: WASD/стрелки — ходьба, мышь — взгляд, Shift — бег, E — взаимодействие,
    /// ЛКМ — действие инструментом, F — резать / достать тесто, R — повернуть предмет, G — бросить, Tab — рецепт,
    /// Esc — освободить курсор, Enter — перезапуск после проигрыша.
    public static class GameInput
    {
        const string AssetName = "New Actions";
        const string BindKey = "Besh_bindings";

        static InputActionAsset _asset;
        static InputAction _move, _look, _sprint, _interact, _use, _alt, _rotate, _throw, _panel, _restart, _pause;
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
            if (_asset != null) UnityEngine.Object.Destroy(_asset);
            _asset = null;
            Entries.Clear();
            Rebinding = false;
        }

        static void Init()
        {
            if (_asset != null) return;

            var source = Resources.Load<InputActionAsset>(AssetName);
            if (source == null) throw new InvalidOperationException("Не найден ассет ввода Resources/" + AssetName);
            _asset = UnityEngine.Object.Instantiate(source); // копия: переназначения не портят сам ассет

            _move = _asset.FindAction("Move", true);
            _look = _asset.FindAction("Look", true);
            _sprint = _asset.FindAction("Sprint", true);
            _interact = _asset.FindAction("Interact", true);
            _use = _asset.FindAction("Use", true);
            _alt = _asset.FindAction("Alt", true);
            _rotate = _asset.FindAction("Rotate", true);
            _throw = _asset.FindAction("Throw", true);
            _panel = _asset.FindAction("Panel", true);
            _restart = _asset.FindAction("Restart", true);
            _pause = _asset.FindAction("Pause", true);

            // у Move индексы 1–4 — части композита WASD (вверх, вниз, влево, вправо)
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

            string json = PlayerPrefs.GetString(BindKey, "");
            if (!string.IsNullOrEmpty(json)) _asset.LoadBindingOverridesFromJson(json);

            _asset.Enable();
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
            _asset.RemoveAllBindingOverrides();
            SaveBindings();
        }

        static void SaveBindings()
        {
            PlayerPrefs.SetString(BindKey, _asset.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
        }
    }
}
