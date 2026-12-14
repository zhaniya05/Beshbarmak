using System.Text;
using Beshbarmak.Core;
using Beshbarmak.Interaction;
using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Параметры замеса — запоминаются при выемке теста из миски.
    [System.Serializable]
    public struct DoughMix
    {
        public float flour;       // стаканов
        public float waterCups;   // стаканов воды/бульона
        public float eggs;
        public float saltG;
        public float oil;         // ст. ложек
        public float knead;       // секунд вымешивания
        public bool rested;       // отлежалось под крышкой
    }

    /// Тесто: ком → раскатывается скалкой в пласт → режется ножом на ромбики/квадраты → варится.
    public class Dough : Item, ICookable, IUseTarget, ICutPreview
    {
        const float Volume = 0.0004f;     // м³
        const float Aspect = 1.25f;       // ширина / глубина пласта

        public DoughMix mix;
        public float thickness = 0.05f;
        public bool rolled;
        public bool torn;
        public float cook;
        public float cutThickness = -1f;

        Transform _ball, _sheet;
        BoxCollider _box;
        PieceSet _pieces;
        bool _doneMsg, _overMsg;
        int _lastKey = -1;

        public bool IsCut => _pieces != null && _pieces.IsCut;
        public float TearThickness => mix.rested ? CookingRules.RollMin : CookingRules.RollMin * 1.45f;

        float Depth => Mathf.Sqrt(Volume / (Aspect * thickness));
        float Width => Depth * Aspect;

        public bool PiecesOk => IsCut && _pieces.FractionInRange(CookingRules.DoughPieceMin, CookingRules.DoughPieceMax)
                                          >= CookingRules.PiecesOkFraction;

        public void Setup(DoughMix m) { mix = m; }

        protected override void Awake()
        {
            base.Awake();
            _ball = transform.Find("Ball");
            _sheet = transform.Find("Sheet");
            _box = GetComponent<BoxCollider>();
            ApplyShape();
            Tint(true);
        }

        void ApplyShape()
        {
            if (_ball != null) _ball.gameObject.SetActive(!rolled && !IsCut);
            if (_sheet != null)
            {
                _sheet.gameObject.SetActive(rolled && !IsCut);
                _sheet.localScale = new Vector3(Width, thickness, Depth);
                _sheet.localPosition = new Vector3(0f, thickness * 0.5f, 0f);
            }
            if (_box != null && rolled)
            {
                _box.size = new Vector3(Width, Mathf.Max(thickness, 0.01f), Depth);
                _box.center = new Vector3(0f, Mathf.Max(thickness, 0.01f) * 0.5f, 0f);
            }
        }

        void Tint(bool force)
        {
            int key = Mathf.RoundToInt(cook * 0.5f) + (torn ? 1000 : 0);
            if (!force && key == _lastKey) return;
            _lastKey = key;

            Color c = Color.Lerp(new Color(0.93f, 0.85f, 0.68f), new Color(0.97f, 0.93f, 0.78f), Mathf.Clamp01(cook / CookingRules.DoughDone));
            if (cook > CookingRules.DoughOver) c = Color.Lerp(c, new Color(0.7f, 0.65f, 0.55f), 0.7f);
            if (torn) c = Color.Lerp(c, new Color(0.75f, 0.45f, 0.35f), 0.4f);

            var mat = Mats.Runtime(c);
            if (_ball != null) _ball.GetComponent<Renderer>().sharedMaterial = mat;
            if (_sheet != null) _sheet.GetComponent<Renderer>().sharedMaterial = mat;
            if (_pieces != null) _pieces.Tint(c);
        }

        // ------------------------------------------------------------------ варка

        public void Cook(float dt, Pot pot)
        {
            cook += dt;
            if (!_doneMsg && cook >= CookingRules.DoughDone)
            {
                _doneMsg = true;
                Say.Show("Тесто сварилось! Доставай (ЛКМ по кастрюле, руки пустые).", 4f);
            }
            if (!_overMsg && cook >= CookingRules.DoughOver)
            {
                _overMsg = true;
                Say.Show("Тесто разваривается!", 3f);
            }
            Tint(false);
        }

        // ------------------------------------------------------------------ раскатка / нарезка

        public string UseHint(Item held)
        {
            if (held != null && held.kind == ItemKind.RollingPin && !IsCut)
                return "Раскатать тесто (держи ЛКМ и води мышью вперёд-назад)";
            return null;
        }

        public void Use(Item held, RaycastHit hit, float dt, bool pressed, PlayerInteractor who)
        {
            if (held == null || held.kind != ItemKind.RollingPin || IsCut) return;
            if (Surface == null)
            {
                if (pressed) who.ShowMessage("Положи тесто на стол (E), чтобы раскатывать.");
                return;
            }

            float mag = GameInput.Look.magnitude;
            if (mag < 0.01f) return;

            if (!rolled)
            {
                rolled = true;
                thickness = 0.04f;
            }
            thickness = Mathf.Max(0.0008f, thickness * (1f - 0.01f * Mathf.Min(mag, 5f)));

            if (!torn && thickness < TearThickness)
            {
                torn = true;
                who.ShowMessage("Тесто порвалось — раскатано слишком тонко!", 3.5f);
                Tint(true);
            }
            ApplyShape();
        }

        public string AltHint(Item held)
        {
            if (held != null && held.kind == ItemKind.KnifeDough) return IsCut ? "Резать ещё (F)" : "Резать тесто (F)";
            return null;
        }

        void EnsurePieces()
        {
            if (_pieces == null)
                _pieces = new PieceSet(transform, new Vector3(Width, thickness, Depth),
                                       new Vector3(0f, thickness * 0.5f, 0f), true);
        }

        public bool CutLine(Item held, RaycastHit hit, Transform cam, out Vector3 a, out Vector3 b, out bool ok)
        {
            a = b = default; ok = false;
            if (held == null || held.kind != ItemKind.KnifeDough || !rolled || Surface == null) return false;
            EnsurePieces();
            Vector3 lp = transform.InverseTransformPoint(hit.point);
            bool alongZ = PieceSet.AlongZFor(transform.rotation, cam);
            ok = _pieces.CanCut(lp.x, lp.z, alongZ);
            _pieces.LocalLine(lp.x, lp.z, alongZ, out var la, out var lb);
            a = transform.TransformPoint(la);
            b = transform.TransformPoint(lb);
            return true;
        }

        public void Alt(Item held, RaycastHit hit, PlayerInteractor who)
        {
            if (held == null || held.kind != ItemKind.KnifeDough) return;
            if (!rolled) { who.ShowMessage("Сначала раскатай тесто скалкой."); return; }
            if (Surface == null) { who.ShowMessage("Положи тесто на стол, чтобы резать."); return; }

            bool first = !IsCut;
            EnsurePieces();
            var cam = who.PlayerCamera != null ? who.PlayerCamera.transform : null;
            bool alongZ = PieceSet.AlongZFor(transform.rotation, cam);
            Vector3 lp = transform.InverseTransformPoint(hit.point);
            if (!_pieces.AddCut(lp.x, lp.z, alongZ))
            {
                who.ShowMessage("Здесь уже разрез или слишком близко к краю.", 1.5f);
                return;
            }

            if (first)
            {
                cutThickness = thickness;
                if (_sheet != null) _sheet.gameObject.SetActive(false);
                if (_ball != null) _ball.gameObject.SetActive(false);
            }
            _lastKey = -1;
            _pieces.Rebuild(Color.white);
            Tint(true);
        }

        // ------------------------------------------------------------------ HUD

        public override string Info
        {
            get
            {
                var sb = new StringBuilder("Тесто");
                if (rolled) sb.Append($": толщина {thickness * 1000f:0.0} мм");
                else sb.Append(": ком");
                if (torn) sb.Append(", порвано");
                if (IsCut) sb.Append(", ").Append(_pieces.Summary(CookingRules.DoughPieceMin, CookingRules.DoughPieceMax));
                if (cook > 0.5f)
                    sb.Append(cook < CookingRules.DoughDone * 0.95f ? ", сыроватое"
                            : cook <= CookingRules.DoughOver ? ", СВАРИЛОСЬ" : ", разварилось");
                return sb.ToString();
            }
        }
    }
}
