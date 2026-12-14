using System.Text;
using Beshbarmak.Core;
using Beshbarmak.Interaction;
using UnityEngine;

namespace Beshbarmak.Cooking
{
    public enum IngredientType { Meat, Potato, Onion }

    /// Мясо / картофель / лук: чистка (картофель — чистилкой, лук — ножом), нарезка, варка.
    public class Ingredient : Item, ICookable, IUseTarget, ICutPreview
    {
        [Header("Ingredient")]
        public IngredientType type;
        public Vector3 size = new Vector3(0.09f, 0.07f, 0.07f);
        public Color rawColor = Color.white;
        public Color cookedColor = Color.white;
        public Color skinColor = new Color(0.5f, 0.35f, 0.2f);
        public float peelTime = 1.0f;

        // --- состояние варки ---
        public float cook;
        public float toughTime;
        public bool burnt;
        public float firstBoilWater = -1f;
        public float addMeatRatio = -1f;
        public float saltConc;
        public float pepperConc;
        public float waterAtRemoval;

        // Зон чистки: 7 у картофеля, 4 у лука (каждая зона — один «заход» ЛКМ примерно на секунду)
        int PatchCount => type == IngredientType.Potato ? 7 : 4;
        static readonly Quaternion[] Orients =
        {
            Quaternion.identity,
            Quaternion.Euler(90f, 0f, 0f), Quaternion.Euler(180f, 0f, 0f), Quaternion.Euler(270f, 0f, 0f),
            Quaternion.Euler(0f, 0f, 90f), Quaternion.Euler(0f, 0f, 270f)
        };

        Transform _body;
        Renderer _bodyR;
        PotatoPeel _peel;       // если есть — чистка по текстуре (картошка), иначе зоны-заплатки
        OnionPeel _onion;       // если есть — лук: срезать кончики ножом, шелуху снять руками
        bool _cleanMsg;
        int _pullStrip = -1;
        float _pullY;
        PieceSet _pieces;
        Vector3[] _dirs;
        float[] _prog;
        Transform[] _patches;
        Quaternion _baseRot = Quaternion.identity;
        int _orient;
        float _skinFixed;
        bool _doneMsg, _overMsg;
        int _lastTintKey = -1;
        float _patchDiam = 0.065f;

        public bool HasSkin => type != IngredientType.Meat;
        public bool IsCut => _pieces != null && _pieces.IsCut;
        public bool OnBoard => Surface != null && Surface.isBoard;

        public float DoneTime => type == IngredientType.Meat ? CookingRules.MeatDone
                               : type == IngredientType.Potato ? CookingRules.PotatoDone : CookingRules.OnionDone;
        public float OverTime => type == IngredientType.Meat ? CookingRules.MeatOver
                               : type == IngredientType.Potato ? CookingRules.PotatoOver : CookingRules.OnionOver;
        public bool Cooked => cook >= DoneTime * 0.95f;

        public float SkinLeft
        {
            get
            {
                if (!HasSkin) return 0f;
                if (IsCut) return _skinFixed;
                if (_peel != null) return _peel.SkinLeft;
                if (_onion != null) return _onion.SkinLeft;
                if (_prog == null) return 1f;
                float sum = 0f;
                foreach (float p in _prog) sum += Mathf.Clamp01(p);
                return 1f - sum / _prog.Length;
            }
        }

        public float PieceMin => type == IngredientType.Meat ? CookingRules.MeatPieceMin
                               : type == IngredientType.Potato ? CookingRules.PotatoPieceMin : CookingRules.OnionPieceMin;
        public float PieceMax => type == IngredientType.Meat ? CookingRules.MeatPieceMax
                               : type == IngredientType.Potato ? CookingRules.PotatoPieceMax : CookingRules.OnionPieceMax;

        public bool PiecesOk => IsCut && _pieces.FractionInRange(PieceMin, PieceMax) >= CookingRules.PiecesOkFraction;

        // ------------------------------------------------------------------ init

        protected override void Awake()
        {
            base.Awake();
            _body = transform.Find("Body");
            if (_body != null) _bodyR = _body.GetComponent<Renderer>();
            _baseRot = transform.rotation;
            _peel = HasSkin ? GetComponent<PotatoPeel>() : null;
            _onion = HasSkin ? GetComponent<OnionPeel>() : null;
            if (HasSkin && _peel == null && _onion == null) BuildPatches();
            Refresh(true);
        }

        void BuildPatches()
        {
            _dirs = new Vector3[PatchCount];
            _prog = new float[PatchCount];
            _patches = new Transform[PatchCount];
            var mat = Mats.Runtime(skinColor);
            _patchDiam = type == IngredientType.Potato ? 0.095f : 0.115f;
            float diam = _patchDiam;

            for (int i = 0; i < PatchCount; i++)
            {
                float y = 1f - (i + 0.5f) * 2f / PatchCount;
                float r = Mathf.Sqrt(1f - y * y);
                float phi = i * 2.39996f;
                var dir = new Vector3(Mathf.Cos(phi) * r, y, Mathf.Sin(phi) * r);
                _dirs[i] = dir;

                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(g.GetComponent<Collider>());
                g.name = "Skin" + i;
                g.transform.SetParent(transform, false);
                g.transform.localPosition = Vector3.Scale(dir, size * 0.5f) * 0.985f;
                g.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir);
                g.transform.localScale = new Vector3(diam, 0.014f, diam);
                g.GetComponent<Renderer>().sharedMaterial = mat;
                _patches[i] = g.transform;
            }
        }

        protected override void OnPlacedDown()
        {
            _baseRot = transform.rotation;
            _orient = 0;
        }

        // ------------------------------------------------------------------ варка

        public void Cook(float dt, Pot pot)
        {
            if (firstBoilWater < 0f) firstBoilWater = pot.Water;
            cook += dt;
            if (type == IngredientType.Meat && pot.HighFlame) toughTime += dt;

            if (!_doneMsg && cook >= DoneTime)
            {
                _doneMsg = true;
                string n = type == IngredientType.Meat ? "Мясо готово!" : type == IngredientType.Potato ? "Картофель готов!" : "Лук готов!";
                Say.Show(n + " Доставай (ЛКМ по кастрюле, руки пустые).", 4f);
            }
            if (!_overMsg && cook >= OverTime)
            {
                _overMsg = true;
                Say.Show(displayName + " переваривается!", 3f);
            }
            Refresh(false);
        }

        public void MarkBurnt()
        {
            if (burnt) return;
            burnt = true;
            Refresh(true);
        }

        public void OnLeavePot(Pot pot)
        {
            saltConc = pot.SaltPerL;
            pepperConc = pot.PepperPerL;
            waterAtRemoval = pot.Water;
        }

        void Refresh(bool force)
        {
            int key = Mathf.RoundToInt(cook * 0.5f) + (burnt ? 10000 : 0) + Mathf.RoundToInt(SkinLeft * 20f) * 100000;
            if (!force && key == _lastTintKey) return;
            _lastTintKey = key;

            float f = Mathf.Clamp01(cook / DoneTime);
            Color c = Color.Lerp(rawColor, cookedColor, f);
            if (cook > OverTime) c = Color.Lerp(c, new Color(0.3f, 0.26f, 0.22f), Mathf.Clamp01((cook - OverTime) / (OverTime * 0.6f)));
            if (burnt) c = new Color(0.1f, 0.08f, 0.07f);
            if (IsCut && HasSkin && SkinLeft > 0.05f) c = Color.Lerp(c, skinColor, Mathf.Clamp01(SkinLeft * 0.9f));

            if (IsCut) _pieces.Tint(c);
            else if (_peel != null)
                // текстура уже хранит цвета кожуры и мякоти — передаём только сдвиг цвета от варки
                _peel.SetTint(new Color(c.r / Mathf.Max(0.01f, rawColor.r), c.g / Mathf.Max(0.01f, rawColor.g), c.b / Mathf.Max(0.01f, rawColor.b)));
            else if (_onion != null) _onion.SetTint(c);
            else if (_bodyR != null) _bodyR.sharedMaterial = Mats.Runtime(c);
        }

        // ------------------------------------------------------------------ чистка / нарезка

        bool CanPeelWith(Item held)
        {
            if (held == null || !HasSkin || IsCut || SkinLeft < 0.02f || _onion != null) return false;
            return (type == IngredientType.Potato && held.kind == ItemKind.Peeler)
                || (type == IngredientType.Onion && held.kind == ItemKind.KnifeVeg);
        }

        bool CanCutWith(Item held)
        {
            if (held == null) return false;
            if (type == IngredientType.Meat) return held.kind == ItemKind.KnifeMeat;
            return held.kind == ItemKind.KnifeVeg;
        }

        public string UseHint(Item held)
        {
            if (_onion != null)
            {
                if (held != null || IsCut || SkinLeft < 0.02f) return null;
                return _onion.EndsTrimmed
                    ? "Снять шелуху (держи ЛКМ и тяни мышью вниз, R — повернуть)"
                    : "Снять шелуху руками — но сначала срежь оба кончика ножом (F)";
            }
            if (!CanPeelWith(held)) return null;
            if (_peel != null) return "Чистить картофель (держи ЛКМ и веди мышью по картошке, R — повернуть)";
            return type == IngredientType.Potato
                ? "Чистить картофель (держи ЛКМ на каждой стороне, R — повернуть)"
                : "Чистить лук ножом (держи ЛКМ на каждой стороне, R — повернуть)";
        }

        public string AltHint(Item held)
        {
            if (!CanCutWith(held)) return null;
            if (_onion != null && !IsCut && !_onion.EndsTrimmed) return "Срезать кончик (F)";
            return IsCut ? "Резать ещё (F)" : "Резать (F)";
        }

        public void Use(Item held, RaycastHit hit, float dt, bool pressed, PlayerInteractor who)
        {
            if (_onion != null)
            {
                if (held == null) PullOnionSkin(hit, pressed, who);
                return;
            }
            if (!CanPeelWith(held)) return;
            if (!OnBoard)
            {
                if (pressed) who.ShowMessage("Положи на разделочную доску (E), чтобы чистить.");
                return;
            }
            if (_peel != null)
            {
                PeelSurface(held, hit, who);
                return;
            }
            // чистим ту зону, на которую смотрим (двигать мышью не нужно — просто держи ЛКМ)
            Vector3 lp = transform.InverseTransformPoint(hit.point);
            var n = new Vector3(lp.x / (size.x * 0.5f), lp.y / (size.y * 0.5f), lp.z / (size.z * 0.5f)).normalized;

            int best = -1;
            float bestDot = -2f;
            for (int i = 0; i < PatchCount; i++)
            {
                float d = Vector3.Dot(_dirs[i], n);
                if (d > bestDot) { bestDot = d; best = i; }
            }
            if (best < 0 || _prog[best] >= 1f) return;

            _prog[best] += dt / peelTime;
            float left = 1f - Mathf.Clamp01(_prog[best]);
            _patches[best].gameObject.SetActive(left > 0.001f);
            _patches[best].localScale = new Vector3(_patchDiam * left, 0.014f, _patchDiam * left);
            Refresh(false);
            if (SkinLeft < 0.02f)
                who.ShowMessage(type == IngredientType.Potato ? "Картофель чистый!" : "Лук очищен!", 2f);
        }

        /// Чистка картошки: лезвие идёт за прицелом по настоящей поверхности, кожура снимается полосой.
        void PeelSurface(Item held, RaycastHit hit, PlayerInteractor who)
        {
            Transform cam = who.PlayerCamera != null ? who.PlayerCamera.transform : null;
            var ray = cam != null ? new Ray(cam.position, cam.forward) : new Ray(hit.point + hit.normal * 0.3f, -hit.normal);
            if (!_peel.RaycastSurface(ray, out var p, out var n)) return;

            var tool = held.GetComponent<PeelerTool>();
            if (tool != null) tool.Touch(p, n, cam);

            if (_peel.Peel(p, n) > 0f) Refresh(false);
            if (!_cleanMsg && SkinLeft < 0.02f)
            {
                _cleanMsg = true;
                who.ShowMessage("Картофель чистый!", 2f);
            }
        }

        /// Лук: держим ЛКМ и ведём прицел вниз — полоска шелухи под прицелом отгибается и отрывается.
        void PullOnionSkin(RaycastHit hit, bool pressed, PlayerInteractor who)
        {
            if (IsCut || SkinLeft < 0.02f) return;
            if (!OnBoard)
            {
                if (pressed) who.ShowMessage("Положи лук на разделочную доску (E), чтобы чистить.");
                return;
            }
            if (!_onion.EndsTrimmed)
            {
                if (pressed) who.ShowMessage("Сначала срежь оба кончика ножом для овощей (F).", 2.5f);
                return;
            }

            if (pressed || _pullStrip < 0)
            {
                _pullStrip = _onion.PickStrip(hit.point);
                _pullY = hit.point.y;
                return;
            }

            float down = _pullY - hit.point.y;
            _pullY = hit.point.y;
            if (down <= 0f) return;
            if (_onion.Pull(_pullStrip, down))
            {
                _pullStrip = -1;   // следующая полоска — та, что окажется под прицелом
                Refresh(false);
                if (SkinLeft < 0.02f && !_cleanMsg)
                {
                    _cleanMsg = true;
                    who.ShowMessage("Лук очищен!", 2f);
                }
            }
        }

        public void Alt(Item held, RaycastHit hit, PlayerInteractor who)
        {
            if (!CanCutWith(held)) return;
            if (_onion != null && !IsCut && !_onion.EndsTrimmed)
            {
                if (!OnBoard) { who.ShowMessage("Положи лук на разделочную доску (E), чтобы резать."); return; }
                var cam = who.PlayerCamera != null ? who.PlayerCamera.transform.position : hit.point + hit.normal;
                who.ShowMessage(_onion.TrimEnd(hit.point, cam - transform.position), 2.5f);
                return;
            }
            if (!OnBoard) { who.ShowMessage("Положи на разделочную доску (E), чтобы резать."); return; }
            if (type == IngredientType.Meat && !Cooked)
            {
                who.ShowMessage("Сырое мясо не режут — сначала его нужно сварить.");
                return;
            }

            bool first = !IsCut;
            EnsurePieces();
            Vector3 lp = CutFrame().inverse.MultiplyPoint3x4(hit.point);
            bool alongZ = PieceSet.AlongZFor(CutRot, who.PlayerCamera != null ? who.PlayerCamera.transform : null);
            if (!_pieces.AddCut(lp.x, lp.z, alongZ))
            {
                who.ShowMessage("Здесь уже разрез или слишком близко к краю.", 1.5f);
                return;
            }

            if (first)
            {
                _skinFixed = SkinLeft;
                if (_patches != null) foreach (var p in _patches) if (p != null) Destroy(p.gameObject);
                if (_onion != null) _onion.OnCut();
                _patches = null;
                if (_body != null) _body.gameObject.SetActive(false);
                transform.rotation = _baseRot;
                _orient = 0;
            }

            _lastTintKey = -1;
            _pieces.Rebuild(Color.white);
            Refresh(true);
        }

        // ------------------------------------------------------------------ нарезка: направление и превью

        void EnsurePieces()
        {
            if (_pieces != null) return;
            float cross = type == IngredientType.Meat ? 1f : 0.88f;
            // картофель режем в двух направлениях — получаются кубики; мясо и лук — ломтиками
            _pieces = new PieceSet(transform, size, Vector3.zero, type == IngredientType.Potato, cross);
        }

        // До первого разреза картошка может лежать «боком» (для чистки) — режем всё равно в её базовой позе.
        Quaternion CutRot => IsCut ? transform.rotation : _baseRot;
        Matrix4x4 CutFrame() => Matrix4x4.TRS(transform.position, CutRot, transform.lossyScale);

        public bool CutLine(Item held, RaycastHit hit, Transform cam, out Vector3 a, out Vector3 b, out bool ok)
        {
            a = b = default; ok = false;
            if (!CanCutWith(held) || !OnBoard) return false;
            if (_onion != null && !IsCut && !_onion.EndsTrimmed) return false;
            if (type == IngredientType.Meat && !Cooked) return false;
            EnsurePieces();
            var m = CutFrame();
            Vector3 lp = m.inverse.MultiplyPoint3x4(hit.point);
            bool alongZ = PieceSet.AlongZFor(CutRot, cam);
            ok = _pieces.CanCut(lp.x, lp.z, alongZ);
            _pieces.LocalLine(lp.x, lp.z, alongZ, out var la, out var lb);
            a = m.MultiplyPoint3x4(la);
            b = m.MultiplyPoint3x4(lb);
            return true;
        }

        public override void Rotate()
        {
            if (_onion != null && !IsCut)
            {
                // лук всегда стоит ровно — поворачиваем вокруг оси на одну полоску шелухи
                transform.Rotate(0f, 360f / OnionPeel.StripCount, 0f, Space.World);
                return;
            }
            if (HasSkin && !IsCut && OnBoard)
            {
                _orient = (_orient + 1) % Orients.Length;
                transform.rotation = Orients[_orient] * _baseRot;
                return;
            }
            if (IsCut) { base.Rotate(); return; }
            base.Rotate();
        }

        // ------------------------------------------------------------------ HUD

        public override string Info
        {
            get
            {
                var sb = new StringBuilder(displayName);
                var parts = new System.Collections.Generic.List<string>();
                if (_onion != null && !IsCut && !_onion.EndsTrimmed)
                    parts.Add(_onion.TopTrimmed ? "срезать корешок" : _onion.RootTrimmed ? "срезать верхушку" : "кончики не срезаны");
                if (HasSkin)
                    parts.Add(SkinLeft < 0.02f ? "очищен" : $"не очищен ({Mathf.RoundToInt(SkinLeft * 100f)}% кожуры)");
                parts.Add(IsCut ? _pieces.Summary(PieceMin, PieceMax) : "целый");
                if (cook > 0.5f || type == IngredientType.Meat)
                {
                    string st;
                    if (burnt) st = "пригорел";
                    else if (cook < DoneTime * 0.4f) st = "сырой";
                    else if (cook < DoneTime * 0.95f) st = "почти готов";
                    else if (cook <= OverTime) st = "ГОТОВ";
                    else st = "переварен";
                    parts.Add(st);
                }
                sb.Append(": ").Append(string.Join(", ", parts));
                return sb.ToString();
            }
        }
    }
}
