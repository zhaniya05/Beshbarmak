using System.Collections.Generic;
using Beshbarmak.Core;
using Beshbarmak.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Beshbarmak.Cooking
{
    public enum GamePhase { Cooking, MonsterComing, Bitten, Won }

    /// Принимает готовое блюдо, проверяет все условия успешной готовки и либо радуется, либо зовёт монстра.
    public class GameDirector : MonoBehaviour
    {
        public static GameDirector Instance { get; private set; }

        public GamePhase Phase { get; private set; } = GamePhase.Cooking;
        public readonly List<string> Reasons = new List<string>();
        public bool InputBlocked => Phase == GamePhase.Bitten || _sleeping || EndingActive;

        /// Хорошая концовка — от стольких звёзд из 15 (3 звезды × 5 дней).
        public const int GoodEndingStars = 9;

        public int LastStars { get; private set; }
        public bool EndingActive { get; private set; }
        public bool GoodEnding { get; private set; }
        public int EndingTotal { get; private set; }
        public int[] EndingStars { get; private set; }
        public float SleepFade { get; private set; }

        bool _sleeping;
        Beshbarmak.Interaction.BedInteractable _bed;

        int _totalPotatoes;
        Monster _monster;

        void Awake() => Instance = this;

        void Start()
        {
            Beshbarmak.Interaction.RecipeNote.Spawn();
            _bed = FindAnyObjectByType<Beshbarmak.Interaction.BedInteractable>();
            if (_bed != null) { _bed.SetCanSleep(false); _bed.Slept += OnSlept; }

            foreach (var i in FindObjectsByType<Ingredient>(FindObjectsInactive.Include))
                if (i.type == IngredientType.Potato) _totalPotatoes++;
        }

        void Update()
        {
            if (EndingActive)
            {
                if (GameInput.RestartPressed) SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                return;
            }

            if (Phase == GamePhase.Bitten && GameInput.RestartPressed) AdvanceDay();

            if (_sleeping)
            {
                SleepFade = Mathf.Min(1f, SleepFade + Time.deltaTime / 2.5f);
                if (SleepFade >= 1f) { _sleeping = false; AdvanceDay(); }
            }
        }

        /// Следующий день — или финал, если пройден последний.
        void AdvanceDay()
        {
            if (DayNightCycle.Day >= DayNightCycle.MaxDay) { ShowEnding(); return; }
            DayNightCycle.Day++;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        void ShowEnding()
        {
            EndingStars = new int[DayNightCycle.MaxDay];
            EndingTotal = 0;
            for (int d = 1; d <= DayNightCycle.MaxDay; d++)
            {
                EndingStars[d - 1] = Mathf.Max(0, GameSave.GetStars(d));
                EndingTotal += EndingStars[d - 1];
            }
            GoodEnding = EndingTotal >= GoodEndingStars;
            EndingActive = true;
            // игра окончена: следующий запуск начнётся с первого дня
            GameSave.ResetProgress(DayNightCycle.MaxDay);
            DayNightCycle.Day = 1;
        }

        /// 0 ошибок — 3 звезды, 1–3 — 2, 4–7 — 1, 8 и больше — 0 (монстр кусает).
        public static int StarsFor(int errors) => errors == 0 ? 3 : errors <= 3 ? 2 : errors <= 7 ? 1 : 0;

        void OnDestroy()
        {
            if (_bed != null) _bed.Slept -= OnSlept;
        }

        void OnSlept()
        {
            if (Phase == GamePhase.Won && !_sleeping) _sleeping = true;
        }

        // ------------------------------------------------------------------ отладка

        /// Выставить день и перезапустить сцену.
        public void DebugSetDay(int day)
        {
            DayNightCycle.Day = day;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        /// Засчитать блюдо как удавшееся (можно ложиться спать).
        public void DebugWin()
        {
            if (Phase != GamePhase.Cooking) return;
            Phase = GamePhase.Won;
            LastStars = 3;
            GameSave.RecordStars(DayNightCycle.Day, 3);
            if (_bed != null) _bed.SetCanSleep(true);
            Say.Show("[DEBUG] Бешбармак засчитан.", 3f);
        }

        /// Засчитать блюдо и сразу уйти спать (смена дня).
        public void DebugSleepNow()
        {
            DebugWin();
            if (Phase == GamePhase.Won) _sleeping = true;
        }

        public bool GameComplete => Phase == GamePhase.Won && DayNightCycle.Day >= DayNightCycle.MaxDay;
        public int MistakeCount => Reasons.Count;

        /// Солнце село, а блюдо не подано.
        public void TimeUp()
        {
            if (Phase != GamePhase.Cooking) return;
            Reasons.Clear();
            Reasons.Add("Солнце село, а бешбармак не подан вовремя.");
            LastStars = 0;
            GameSave.RecordStars(DayNightCycle.Day, 0);
            Phase = GamePhase.MonsterComing;
            Say.Show("Солнце село… за дверью послышались шаги.", 5f);
            SpawnMonster();
        }

        public void Serve(Plate plate)
        {
            if (Phase != GamePhase.Cooking) return;
            Dough dough = null;
            Ingredient meat = null, onion = null;
            var potatoes = new List<Ingredient>();
            foreach (var it in plate.Contents)
            {
                if (it is Dough d) dough = d;
                else if (it is Ingredient ing)
                {
                    if (ing.type == IngredientType.Meat) meat = ing;
                    else if (ing.type == IngredientType.Onion) onion = ing;
                    else potatoes.Add(ing);
                }
            }

            var r = Reasons;
            r.Clear();
            CheckMeat(meat, r);
            CheckPotatoes(potatoes, r);
            CheckOnion(onion, r);
            CheckDough(dough, r);

            LastStars = StarsFor(r.Count);
            GameSave.RecordStars(DayNightCycle.Day, LastStars);

            if (LastStars > 0)
            {
                Phase = GamePhase.Won;
                if (_bed != null) _bed.SetCanSleep(true);
                Say.Show(r.Count == 0
                    ? "Бешбармак удался! Монстр обнюхал тарелку и схавал."
                    : "Монстр поморщился, но съел. Можно идти спать.", 6f);
            }
            else
            {
                Phase = GamePhase.MonsterComing;
                Say.Show("Что-то не так… в дверях послышались шаги.", 5f);
                SpawnMonster();
            }
        }

        void SpawnMonster()
        {
            var g = new GameObject("Monster");
            g.transform.position = new Vector3(0f, 0.9f, -3.2f);
            _monster = g.AddComponent<Monster>();
            _monster.onBite = OnBitten;
        }

        void OnBitten()
        {
            Phase = GamePhase.Bitten;
            var fpc = FindAnyObjectByType<FirstPersonController>();
            if (fpc != null) fpc.InputLocked = true;
        }

        // ------------------------------------------------------------------ проверки

        static string Range(float v, float min, float max, string low, string high)
        {
            if (v < min) return low;
            if (v > max) return high;
            return null;
        }

        // Правила упрощены: нарезка нигде не проверяется, у мяса — только степень готовности,
        // у теста — пропорции и готовность.

        void CheckMeat(Ingredient m, List<string> r)
        {
            if (m.burnt) r.Add("Мясо пригорело — вода выкипела.");
            if (m.cook < CookingRules.MeatDone * 0.95f) r.Add("Мясо недоварено — монстр не любит сырое.");
            else if (m.cook > CookingRules.MeatOver) r.Add("Мясо переварено — его вовремя не вытащили.");
        }

        void CheckPotatoes(List<Ingredient> ps, List<string> r)
        {
            if (ps.Count < _totalPotatoes) r.Add("Положили не весь картофель.");
            foreach (var p in ps)
            {
                if (p.SkinLeft > CookingRules.SkinLeftMax) { r.Add("Картофель плохо очищен — осталась кожура."); break; }
            }
            foreach (var p in ps)
            {
                if (p.addMeatRatio >= 0f && (p.addMeatRatio < CookingRules.PotatoAddMin || p.addMeatRatio > CookingRules.PotatoAddMax))
                { r.Add("Картофель закинули не вовремя (нужно на ¾ времени варки мяса)."); break; }
            }
            foreach (var p in ps)
            {
                if (p.cook < CookingRules.PotatoDone * 0.9f) { r.Add("Картофель недоварен."); break; }
                if (p.cook > CookingRules.PotatoOver) { r.Add("Картофель разварился в кашу."); break; }
            }
        }

        void CheckOnion(Ingredient o, List<string> r)
        {
            if (o.SkinLeft > CookingRules.SkinLeftMax) r.Add("Лук плохо очищен — осталась шелуха.");
            if (o.burnt) r.Add("Лук пригорел — в маленькой кастрюле выкипел бульон.");
            if (o.cook < CookingRules.OnionDone * 0.9f) r.Add("Лук недоварен.");
            else if (o.cook > CookingRules.OnionOver) r.Add("Лук переварен.");
            string salt = Range(o.saltConc, CookingRules.SaltOnionMin, CookingRules.SaltOnionMax,
                "Лук в бульоне недосолен.", "Лук в бульоне пересолен.");
            if (salt != null) r.Add(salt);
            string pep = Range(o.pepperConc, CookingRules.PepperOnionMin, CookingRules.PepperOnionMax,
                "В луковом бульоне нет перца.", "Лук переперчили.");
            if (pep != null) r.Add(pep);
        }

        void CheckDough(Dough d, List<string> r)
        {
            var m = d.mix;
            if (m.flour < CookingRules.FlourMin) r.Add("Муки в тесте слишком мало — тесто липкое и жидкое.");
            else if (m.flour > CookingRules.FlourMax) r.Add("Муки в тесте слишком много — тесто сухое и крошится.");
            if (m.waterCups < CookingRules.DoughWaterMin) r.Add("В тесто налили мало воды — тесто крошится.");
            else if (m.waterCups > CookingRules.DoughWaterMax) r.Add("В тесто налили слишком много воды — тесто густое и жидкое.");
            if (Mathf.RoundToInt(m.eggs) != CookingRules.DoughEggs) r.Add($"В тесто нужно 2 яйца, а положили {m.eggs:0}.");
            string salt = Range(m.saltG, CookingRules.DoughSaltMin, CookingRules.DoughSaltMax,
                "Тесто недосолено.", "Тесто пересолено.");
            if (salt != null) r.Add(salt);
            if (m.oil < 0.5f) r.Add("В тесто забыли масло.");
            else if (m.oil > 1.5f) r.Add("В тесто налили слишком много масла.");
            if (d.cook < CookingRules.DoughDone * 0.95f) r.Add("Тесто недоварено.");
            else if (d.cook > CookingRules.DoughOver) r.Add("Тесто переварено.");
        }
    }

    /// Простой монстр: идёт от двери к игроку и кусает.
    public class Monster : MonoBehaviour
    {
        public System.Action onBite;
        Vector3[] _path;
        int _i;
        Transform _player;
        bool _bit;

        void Awake()
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(transform, false);
            body.transform.localScale = new Vector3(1.0f, 1.0f, 1.0f);
            body.GetComponent<Renderer>().sharedMaterial = Mats.Runtime(new Color(0.12f, 0.05f, 0.08f));
            for (int s = -1; s <= 1; s += 2)
            {
                var eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(eye.GetComponent<Collider>());
                eye.transform.SetParent(transform, false);
                eye.transform.localPosition = new Vector3(0.18f * s, 0.55f, 0.4f);
                eye.transform.localScale = Vector3.one * 0.14f;
                eye.GetComponent<Renderer>().sharedMaterial = Mats.Runtime(new Color(1f, 0.1f, 0.05f));
            }
        }

        void Start()
        {
            _player = PlayerInteractorTransform();
            _path = new[] { new Vector3(0f, 0.9f, -2.2f) };
        }

        static Transform PlayerInteractorTransform()
        {
            var pi = Beshbarmak.Interaction.PlayerInteractor.Instance;
            return pi != null ? pi.transform : null;
        }

        void Update()
        {
            if (_bit || _player == null) return;

            Vector3 target = _i < _path.Length ? _path[_i] : new Vector3(_player.position.x, 0.9f, _player.position.z);
            Vector3 d = target - transform.position;
            if (_i < _path.Length && d.magnitude < 0.2f) { _i++; return; }

            transform.position += d.normalized * 1.7f * Time.deltaTime;
            var look = new Vector3(d.x, 0f, d.z);
            if (look.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(look);

            if (_i >= _path.Length && d.magnitude < 1.0f)
            {
                _bit = true;
                onBite?.Invoke();
            }
        }
    }
}
