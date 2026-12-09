using Beshbarmak.Core;
using Beshbarmak.Interaction;
using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Миска для теста: мука, яйца, вода/бульон (половником), соль, масло → месим → крышка (отдых) → достаём тесто.
    public class Bowl : Item, IItemReceiver, IUseTarget
    {
        [Header("Bowl")]
        public Transform lidSnap;
        public Item lid;
        public Dough dough;

        public float flour;
        public float waterCups;
        public float eggs;
        public float saltG;
        public float oil;
        public float kneadTime;
        public float restTime;
        public bool doughTaken;

        Renderer _fill;
        float _lastMsgKnead;
        bool _restMsg;
        int _fillKey = -1;

        public bool LidOn => lid != null && lidSnap != null && lid.transform.parent == lidSnap;

        protected override void Awake()
        {
            base.Awake();
            var f = transform.Find("Fill");
            if (f != null) _fill = f.GetComponent<Renderer>();
            RefreshFill();
        }

        void Update()
        {
            if (!doughTaken && LidOn && kneadTime >= 5f)
            {
                restTime += Time.deltaTime;
                if (!_restMsg && restTime >= CookingRules.RestNeeded)
                {
                    _restMsg = true;
                    Say.Show("Тесто отдохнуло под крышкой. Можно доставать (сними крышку, F).", 4f);
                }
            }
        }

        // ------------------------------------------------------------------ E с предметом в руках

        public string ReceivePrompt(Item held)
        {
            if (doughTaken) return held == lid ? "Накрыть миску крышкой" : null;
            if (held is Ladle l && l.Amount > 0.001f) return "Влить в миску (вода / бульон)";
            if (held.kind == ItemKind.Eggs && held.charges != 0) return "Разбить яйцо в миску";
            if (held.kind == ItemKind.Oil) return "Добавить ложку масла";
            if (held == lid && lid != null) return "Накрыть миску крышкой";
            return null;
        }

        public void Receive(Item held, PlayerInteractor who)
        {
            if (LidOn && held != lid)
            {
                who.ShowMessage("Сначала сними крышку.");
                return;
            }

            if (held == lid)
            {
                who.ClearHeld();
                lid.PlaceOn(null, lidSnap, lidSnap.position, lidSnap.rotation, lidSnap);
                if (!doughTaken && kneadTime >= 5f) who.ShowMessage("Тесто накрыто — пусть отдохнёт.", 2.5f);
                return;
            }

            if (held is Ladle l)
            {
                waterCups += l.Amount / CookingRules.CupLiters;
                saltG += l.SaltG;
                who.ShowMessage($"В миске воды/бульона: {waterCups:0.0#} ст.", 2f);
                l.Empty();
            }
            else if (held.kind == ItemKind.Eggs)
            {
                eggs += 1f;
                if (held.charges > 0) held.charges--;
                who.ShowMessage($"Яиц в миске: {eggs:0}", 1.8f);
            }
            else if (held.kind == ItemKind.Oil)
            {
                oil += 1f;
                who.ShowMessage($"Масла: {oil:0} ст. л.", 1.8f);
            }
            RefreshFill();
        }

        // ------------------------------------------------------------------ ЛКМ: сыпать / месить

        public string UseHint(Item held)
        {
            if (doughTaken) return null;
            if (held != null)
            {
                if (held.kind == ItemKind.Flour) return "Сыпать муку (держи ЛКМ)";
                if (held.kind == ItemKind.Salt) return "Сыпать соль (держи ЛКМ)";
                return null;
            }
            if (flour > 0.1f) return "Месить тесто (держи ЛКМ и води мышью)";
            return null;
        }

        public void Use(Item held, RaycastHit hit, float dt, bool pressed, PlayerInteractor who)
        {
            if (doughTaken) return;
            if (LidOn)
            {
                if (pressed) who.ShowMessage("Сначала сними крышку.");
                return;
            }

            if (held != null)
            {
                if (held.kind == ItemKind.Flour) flour += held.pourRate * dt;
                else if (held.kind == ItemKind.Salt) saltG += held.pourRate * dt;
                RefreshFill();
                return;
            }

            // замес
            if (flour < 0.2f || (eggs < 0.5f && waterCups < 0.1f))
            {
                if (pressed) who.ShowMessage("Нечего месить — добавь муку, яйца и воду.");
                return;
            }
            if (GameInput.Look.sqrMagnitude < 0.0004f) return;

            kneadTime += dt;
            if (_lastMsgKnead < 5f && kneadTime >= 5f) who.ShowMessage("Тесто собирается в комок…", 2f);
            if (_lastMsgKnead < CookingRules.KneadMin && kneadTime >= CookingRules.KneadMin)
                who.ShowMessage("Тесто гладкое и упругое, как пластилин — в самый раз!", 3f);
            if (_lastMsgKnead < CookingRules.KneadMax && kneadTime >= CookingRules.KneadMax)
                who.ShowMessage("Перемесили! Тесто становится жёстким.", 3f);
            _lastMsgKnead = kneadTime;
            RefreshFill();
        }

        // ------------------------------------------------------------------ F: достать тесто

        public string AltHint(Item held)
        {
            if (held == null && !doughTaken && kneadTime >= 5f) return "Достать тесто (F)";
            return null;
        }

        public void Alt(Item held, RaycastHit hit, PlayerInteractor who)
        {
            if (held != null || doughTaken || kneadTime < 5f) return;
            if (LidOn) { who.ShowMessage("Сначала сними крышку."); return; }
            if (dough == null) return;

            dough.Setup(new DoughMix
            {
                flour = flour,
                waterCups = waterCups,
                eggs = eggs,
                saltG = saltG,
                oil = oil,
                knead = kneadTime,
                rested = restTime >= CookingRules.RestNeeded
            });
            dough.gameObject.SetActive(true);
            doughTaken = true;
            who.TryPick(dough);
            RefreshFill();
        }

        // ------------------------------------------------------------------ вид / HUD

        void RefreshFill()
        {
            if (_fill == null) return;
            int key;
            Color c;
            if (doughTaken || (flour < 0.02f && waterCups < 0.02f && eggs < 0.5f && oil < 0.5f && saltG < 0.1f))
            { key = 0; c = default; }
            else if (kneadTime >= 5f) { key = 3; c = new Color(0.93f, 0.85f, 0.68f); }
            else if (waterCups > 0.02f || eggs > 0.5f) { key = 2; c = new Color(0.95f, 0.88f, 0.6f); }
            else { key = 1; c = new Color(0.97f, 0.97f, 0.94f); }

            if (key == _fillKey) return;
            _fillKey = key;
            _fill.gameObject.SetActive(key != 0 ? true : false);
            if (key == 0) { _fill.sharedMaterial = Mats.Runtime(new Color(0.2f, 0.3f, 0.45f)); _fill.gameObject.SetActive(true); }
            else _fill.sharedMaterial = Mats.Runtime(c);
            _fill.transform.localPosition = new Vector3(0f, key == 0 ? 0.121f : 0.1215f, 0f);
        }

        public override string Info
        {
            get
            {
                if (doughTaken) return "Миска пуста";
                string s = $"Миска: мука {flour:0.0#} ст., яйца {eggs:0}, вода {waterCups:0.0#} ст., соль {saltG / 6f:0.0#} ч.л., масло {oil:0} ст.л.";
                if (kneadTime > 0.5f) s += $"\nВымешивание: {kneadTime:0} с";
                if (LidOn) s += $", под крышкой: {Mathf.Min(restTime, CookingRules.RestNeeded):0}/{CookingRules.RestNeeded:0} с";
                return s;
            }
        }
    }
}
