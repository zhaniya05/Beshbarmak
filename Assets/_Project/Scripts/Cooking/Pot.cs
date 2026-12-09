using System.Collections.Generic;
using System.Text;
using Beshbarmak.Interaction;
using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Кастрюля: вода, температура, кипение, соль/перец, содержимое (мясо, картофель, лук, тесто).
    public class Pot : Item, IItemReceiver, IUseTarget
    {
        [Header("Pot")]
        public float capacity = CookingRules.BigPotCapacity;
        public float rimHeight = 0.32f;
        public float innerRadius = 0.17f;
        public int maxContents = 4;

        public float Water { get; private set; }
        public float SaltG { get; private set; }
        public float PepperG { get; private set; }
        public float Temp { get; private set; } = 20f;
        public bool Boiling { get; private set; }
        public bool HighFlame { get; private set; }
        public int BoilOvers { get; private set; }
        public readonly List<Item> Contents = new List<Item>();

        public float SaltPerL => Water > 0.05f ? SaltG / Water : 0f;
        public float PepperPerL => Water > 0.05f ? PepperG / Water : 0f;

        Transform _contentRoot;
        Transform _waterDisc;
        Renderer _waterRenderer;
        bool _lastBoilVisual;
        float _highTime;
        bool _boilAnnounced;
        bool _dryAnnounced;
        float _burnTimer;

        protected override void Awake()
        {
            // У кастрюль из сцены может не быть коллайдера — тогда в них не попасть лучом. Добавляем.
            if (GetComponentInChildren<Collider>(true) == null)
            {
                var b = transform.Find("Body");
                float w = b != null ? b.localScale.x + 0.14f : 0.5f;
                float h = b != null ? b.localScale.y * 2f : rimHeight;
                var bc = gameObject.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, h * 0.5f, 0f);
                bc.size = new Vector3(w, h, b != null ? b.localScale.z + 0.02f : 0.4f);
            }
            base.Awake();

            // Делаем кастрюлю полой: прячем сплошной цилиндр и строим дно + стенки (коллайдер остаётся прежним).
            float outer = innerRadius + 0.02f;
            Material shellMat = null;
            var body = transform.Find("Body");
            if (body != null)
            {
                outer = body.localScale.x * 0.5f;
                rimHeight = body.localScale.y * 2f;
                var br = body.GetComponent<Renderer>();
                if (br != null) { shellMat = br.sharedMaterial; br.enabled = false; }
                innerRadius = outer - 0.02f;
            }
            BuildShell(outer, shellMat);

            var cr = new GameObject("Contents").transform;
            cr.SetParent(transform, false);
            cr.localPosition = new Vector3(0f, WaterLevel, 0f);
            _contentRoot = cr;

            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(disc.GetComponent<Collider>());
            disc.name = "WaterSurface";
            disc.transform.SetParent(transform, false);
            disc.transform.localPosition = new Vector3(0f, WaterLevel, 0f);
            disc.transform.localScale = new Vector3(innerRadius * 2f, 0.003f, innerRadius * 2f);
            _waterRenderer = disc.GetComponent<Renderer>();
            _waterRenderer.sharedMaterial = Mats.Runtime(new Color(0.35f, 0.6f, 0.85f));
            _waterDisc = disc.transform;
            _waterDisc.gameObject.SetActive(false);
        }

        float WaterLevel => 0.03f + Mathf.Clamp01(Water / capacity) * (rimHeight - 0.1f);

        void BuildShell(float outer, Material mat)
        {
            const int segs = 24;
            const float wall = 0.02f;
            var root = new GameObject("Shell").transform;
            root.SetParent(transform, false);
            if (mat == null) mat = Mats.Runtime(new Color(0.7f, 0.72f, 0.75f));

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(floor.GetComponent<Collider>());
            floor.name = "Bottom";
            floor.transform.SetParent(root, false);
            floor.transform.localPosition = new Vector3(0f, 0.01f, 0f);
            floor.transform.localScale = new Vector3(outer * 2f, 0.01f, outer * 2f);
            floor.GetComponent<Renderer>().sharedMaterial = mat;

            float arc = 2f * Mathf.PI * outer / segs * 1.08f;
            for (int i = 0; i < segs; i++)
            {
                float th = i * Mathf.PI * 2f / segs;
                var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(w.GetComponent<Collider>());
                w.name = "Wall" + i;
                w.transform.SetParent(root, false);
                w.transform.localPosition = new Vector3(Mathf.Cos(th) * (outer - wall * 0.5f), rimHeight * 0.5f, Mathf.Sin(th) * (outer - wall * 0.5f));
                w.transform.localRotation = Quaternion.Euler(0f, -(th * Mathf.Rad2Deg + 90f), 0f);
                w.transform.localScale = new Vector3(arc, rimHeight, wall);
                w.GetComponent<Renderer>().sharedMaterial = mat;
            }
        }

        // ------------------------------------------------------------------ симуляция

        void Update()
        {
            float dt = Time.deltaTime;

            var burner = IsHeld ? null : GetComponentInParent<BurnerSlot>();
            float power = burner != null ? burner.Power : 0f;
            HighFlame = burner != null && burner.IsHigh;

            var sinkSlot = IsHeld ? null : GetComponentInParent<SinkSlot>();
            if (sinkSlot != null && sinkSlot.sink != null && sinkSlot.sink.Running)
                Fill(CookingRules.TapFlow * dt, 15f);

            float mass = Water + 0.4f;
            float loss = 0.004f * (Temp - 20f);
            if (Water > 0.03f)
            {
                Temp += (power / mass - loss) * dt;
                if (Temp > 100f) Temp = 100f;
            }
            else
            {
                Temp += (power * 0.6f - loss) * dt;    // пустая кастрюля греется без предела
            }

            bool was = Boiling;
            Boiling = Water > 0.03f && Temp >= 98.5f;
            if (Boiling && !was && !_boilAnnounced && Contents.Count > 0)
            {
                _boilAnnounced = true;
                Say.Show("Вода закипела! Убавь огонь, чтобы мясо варилось ровно.");
            }
            if (!Boiling && Water > 0.03f && Temp < 90f) _boilAnnounced = false;

            if (Boiling)
            {
                Water = Mathf.Max(0f, Water - (HighFlame ? 0.006f : 0.0015f) * dt);

                if (HighFlame)
                {
                    _highTime += dt;
                    if (_highTime > 14f)
                    {
                        _highTime = 5f;
                        Water = Mathf.Max(0f, Water - 0.25f);
                        BoilOvers++;
                        Say.Show("Вода убегает через край! Убавь огонь!");
                    }
                }
                else _highTime = Mathf.Max(0f, _highTime - dt * 2f);

                foreach (var c in Contents)
                    if (c is ICookable ck) ck.Cook(dt, this);
            }
            else _highTime = Mathf.Max(0f, _highTime - dt * 2f);

            // выкипела и пригорело
            if (Water <= 0.03f && Temp > 160f && Contents.Count > 0)
            {
                _burnTimer += dt;
                if (_burnTimer > 3f)
                {
                    foreach (var c in Contents) if (c is Ingredient ing) ing.MarkBurnt();
                    if (!_dryAnnounced)
                    {
                        _dryAnnounced = true;
                        Say.Show("Вода выкипела — всё пригорело!");
                    }
                }
            }
            else _burnTimer = 0f;

            UpdateVisual();
        }

        void UpdateVisual()
        {
            float lvl = WaterLevel;
            _waterDisc.localPosition = new Vector3(0f, lvl, 0f);
            _contentRoot.localPosition = new Vector3(0f, lvl + 0.004f, 0f);
            bool show = Water > 0.02f;
            if (_waterDisc.gameObject.activeSelf != show) _waterDisc.gameObject.SetActive(show);
            if (show && Boiling != _lastBoilVisual)
            {
                _lastBoilVisual = Boiling;
                _waterRenderer.sharedMaterial = Mats.Runtime(Boiling ? new Color(0.8f, 0.88f, 0.95f) : new Color(0.35f, 0.6f, 0.85f));
            }
        }

        public void Fill(float amount, float temp)
        {
            float add = Mathf.Min(amount, capacity - Water);
            if (add <= 0f) return;
            Temp = (Temp * Water + temp * add) / (Water + add);
            Water += add;
        }

        // ------------------------------------------------------------------ положить / налить

        public string ReceivePrompt(Item held)
        {
            switch (held)
            {
                case Ingredient ing:
                    return Contents.Count >= maxContents ? null : "Положить в кастрюлю: " + ing.displayName;
                case Dough d:
                    return d.IsCut ? "Положить тесто в кастрюлю" : null;
                case Ladle l:
                    if (l.Amount > 0.001f) return "Вылить половник в кастрюлю";
                    return Water > 0.05f ? "Набрать бульон половником" : null;
            }
            return null;
        }

        public void Receive(Item held, PlayerInteractor who)
        {
            switch (held)
            {
                case Ingredient ing:
                    if (ing.type == IngredientType.Meat && Temp > 60f)
                    {
                        who.ShowMessage("Вода уже горячая. Мясо кладут в холодную воду.");
                        return;
                    }
                    if (Water > 0.6f && Temp < 60f && ing.type == IngredientType.Meat)
                        Say.Show("Мясо лучше класть до воды — но и так сойдёт.", 2f);
                    if (ing.type == IngredientType.Potato)
                    {
                        Ingredient meat = null;
                        foreach (var c in Contents) if (c is Ingredient m && m.type == IngredientType.Meat) meat = m;
                        ing.addMeatRatio = meat != null ? meat.cook / CookingRules.MeatDone : -1f;
                        if (meat != null)
                            Say.Show($"Картофель добавлен. Мясо сварилось на {Mathf.RoundToInt(ing.addMeatRatio * 100f)}%.", 4f);
                    }
                    who.ClearHeld();
                    AddContent(ing);
                    break;

                case Dough d:
                    if (Water < 0.6f)
                    {
                        who.ShowMessage("Слишком мало воды/бульона, чтобы варить тесто.");
                        return;
                    }
                    who.ClearHeld();
                    AddContent(d);
                    break;

                case Ladle l:
                    if (l.Amount > 0.001f)
                    {
                        float space = capacity - Water;
                        float amt = Mathf.Min(l.Amount, space);
                        float frac = amt / l.Amount;
                        Temp = (Temp * Water + l.Temp * amt) / Mathf.Max(0.001f, Water + amt);
                        Water += amt;
                        SaltG += l.SaltG * frac;
                        PepperG += l.PepperG * frac;
                        l.Empty();
                    }
                    else
                    {
                        float take = Mathf.Min(l.capacity, Water);
                        float frac = take / Water;
                        l.Fill(take, SaltG * frac, PepperG * frac, Temp);
                        SaltG -= SaltG * frac;
                        PepperG -= PepperG * frac;
                        Water -= take;
                    }
                    break;
            }
        }

        void AddContent(Item it)
        {
            it.ReleaseSurface();
            it.IsContained = true;
            it.SetCollidersEnabled(false);
            it.transform.SetParent(_contentRoot, false);

            // слоты внутри кастрюли, чтобы продукты не сливались друг с другом
            float k = innerRadius / 0.17f;
            Vector3[] slots =
            {
                Vector3.zero,
                new Vector3(0f, 0f, 0.1f * k),
                new Vector3(0f, 0f, -0.1f * k),
                new Vector3(0.1f * k, 0f, 0f)
            };
            float sc = it is Dough ? 0.35f : (it is Ingredient ? 0.7f : 1f);
            var slot = slots[Mathf.Min(Contents.Count, slots.Length - 1)];
            it.transform.localPosition = slot + new Vector3(0f, it.restLift * sc, 0f);
            it.transform.localRotation = Quaternion.identity;
            it.transform.localScale = it.BaseScale * sc;
            Contents.Add(it);
        }

        // ------------------------------------------------------------------ ЛКМ / F

        public string UseHint(Item held)
        {
            if (held != null)
            {
                if (held.kind == ItemKind.Salt) return "Сыпать соль (держи ЛКМ)";
                if (held.kind == ItemKind.Pepper) return "Сыпать перец (держи ЛКМ)";
                return null;
            }
            if (Contents.Count > 0) return "Достать: " + Contents[Contents.Count - 1].displayName + " (ЛКМ)";
            return null;
        }

        public void Use(Item held, RaycastHit hit, float dt, bool pressed, PlayerInteractor who)
        {
            if (held != null)
            {
                if (held.kind == ItemKind.Salt) SaltG += held.pourRate * dt;
                else if (held.kind == ItemKind.Pepper) PepperG += held.pourRate * dt;
                return;
            }
            if (pressed && Contents.Count > 0) TakeOutLast(who);
        }

        void TakeOutLast(PlayerInteractor who)
        {
            var it = Contents[Contents.Count - 1];
            Contents.RemoveAt(Contents.Count - 1);
            it.IsContained = false;
            if (it is Ingredient ing) ing.OnLeavePot(this);
            who.TryPick(it);
        }

        public string AltHint(Item held) => null;
        public void Alt(Item held, RaycastHit hit, PlayerInteractor who) { }

        // ------------------------------------------------------------------ HUD

        public override string Info
        {
            get
            {
                var sb = new StringBuilder();
                sb.Append(displayName).Append(": ");
                sb.Append(Water > 0.02f ? $"вода {Water:0.0} л" : "пустая");
                sb.Append($", {Temp:0}°C");
                if (Boiling) sb.Append(HighFlame ? " — бурно кипит!" : " — кипит");
                foreach (var c in Contents)
                    sb.Append("\n • ").Append(c.Info);
                return sb.ToString();
            }
        }
    }
}
