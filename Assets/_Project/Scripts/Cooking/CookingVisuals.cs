using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Beshbarmak.Cooking
{
    /// Материалы: в редакторе — ассеты в Art/Materials/Cooking, в игре — кэш runtime-материалов.
    public static class Mats
    {
        static readonly Dictionary<int, Material> Cache = new Dictionary<int, Material>();
        static Shader _shader;

        static Shader Sh
        {
            get
            {
                if (_shader == null)
                {
                    _shader = Shader.Find("Universal Render Pipeline/Lit");
                    if (_shader == null) _shader = Shader.Find("Standard");
                }
                return _shader;
            }
        }

        static void Paint(Material m, Color c, float smooth)
        {
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        }

        public static Material Runtime(Color c)
        {
            Color32 k = c;
            int key = (k.r << 16) | (k.g << 8) | k.b;
            if (!Cache.TryGetValue(key, out var m) || m == null)
            {
                m = new Material(Sh) { name = "rt_" + key.ToString("X6") };
                Paint(m, c, 0.25f);
                Cache[key] = m;
            }
            return m;
        }

        public static Material Get(string key, Color c, float smooth = 0.25f)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                const string dir = "Assets/_Project/Art/Materials/Cooking";
                if (!AssetDatabase.IsValidFolder(dir))
                    AssetDatabase.CreateFolder("Assets/_Project/Art/Materials", "Cooking");
                string path = dir + "/" + key + ".mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = new Material(Sh);
                    Paint(m, c, smooth);
                    AssetDatabase.CreateAsset(m, path);
                }
                return m;
            }
#endif
            return Runtime(c);
        }
    }

    /// Нарезанные кусочки (для картофеля, лука, мяса, теста). Режем по локальным осям X (и Z у теста).
    public class PieceSet
    {
        readonly Transform _parent;
        readonly Vector3 _size;
        readonly Vector3 _center;
        readonly bool _twoAxes;
        readonly float _cross;
        readonly List<GameObject> _objs = new List<GameObject>();
        public readonly List<float> CutsX = new List<float>();
        public readonly List<float> CutsZ = new List<float>();
        const float MinGap = 0.008f;

        public PieceSet(Transform parent, Vector3 size, Vector3 center, bool twoAxes, float crossSection = 1f)
        {
            _parent = parent; _size = size; _center = center; _twoAxes = twoAxes; _cross = crossSection;
        }

        public bool TwoAxes => _twoAxes;
        public bool IsCut => CutsX.Count > 0 || CutsZ.Count > 0;
        public int Count => (CutsX.Count + 1) * (_twoAxes ? CutsZ.Count + 1 : 1);

        /// Нож всегда идёт «от игрока» (вдоль взгляда), поэтому режем поперёк той оси предмета, что смотрит вправо-влево.
        /// Повернул предмет на 90° (R) — следующие разрезы пойдут перпендикулярно прежним.
        public static bool AlongZFor(Quaternion rot, Transform cam)
        {
            if (cam == null) return false;
            Vector3 r = Quaternion.Inverse(rot) * cam.right;
            return Mathf.Abs(r.z) > Mathf.Abs(r.x);
        }

        public bool CanCut(float x, float z, bool alongZ)
        {
            if (alongZ && !_twoAxes) alongZ = false;
            var list = alongZ ? CutsZ : CutsX;
            float v = alongZ ? z : x;
            float half = (alongZ ? _size.z : _size.x) * 0.5f;
            if (Mathf.Abs(v) > half - MinGap) return false;
            foreach (float e in list) if (Mathf.Abs(e - v) < MinGap) return false;
            return true;
        }

        /// Линия разреза в локальных координатах предмета (по верху кусков).
        public void LocalLine(float x, float z, bool alongZ, out Vector3 a, out Vector3 b)
        {
            if (alongZ && !_twoAxes) alongZ = false;
            float top = _center.y + _size.y * 0.5f * _cross + 0.004f;
            float hx = _size.x * 0.5f + 0.01f, hz = _size.z * 0.5f + 0.01f;
            if (alongZ) { a = new Vector3(_center.x - hx, top, _center.z + z); b = new Vector3(_center.x + hx, top, _center.z + z); }
            else { a = new Vector3(_center.x + x, top, _center.z - hz); b = new Vector3(_center.x + x, top, _center.z + hz); }
        }

        public bool AddCut(float x, float z, bool alongZ)
        {
            if (!CanCut(x, z, alongZ)) return false;
            if (alongZ && !_twoAxes) alongZ = false;
            var list = alongZ ? CutsZ : CutsX;
            float v = alongZ ? z : x;
            list.Add(v);
            list.Sort();
            return true;
        }

        static List<float> Edges(List<float> cuts, float half)
        {
            var l = new List<float> { -half };
            l.AddRange(cuts);
            l.Add(half);
            return l;
        }

        public IEnumerable<float> Lengths()
        {
            var ex = Edges(CutsX, _size.x * 0.5f);
            for (int i = 0; i < ex.Count - 1; i++) yield return ex[i + 1] - ex[i];
            if (_twoAxes)
            {
                var ez = Edges(CutsZ, _size.z * 0.5f);
                for (int i = 0; i < ez.Count - 1; i++) yield return ez[i + 1] - ez[i];
            }
        }

        /// Сколько кусков подходят по размеру. Для двух осей кусок подходит, только если ОБЕ его стороны в диапазоне (кубик/квадрат).
        public int CountInRange(float min, float max)
        {
            var ex = Edges(CutsX, _size.x * 0.5f);
            int ok = 0;
            if (!_twoAxes)
            {
                for (int i = 0; i < ex.Count - 1; i++) { float l = ex[i + 1] - ex[i]; if (l >= min && l <= max) ok++; }
                return ok;
            }
            var ez = Edges(CutsZ, _size.z * 0.5f);
            for (int i = 0; i < ex.Count - 1; i++)
            for (int j = 0; j < ez.Count - 1; j++)
            {
                float lx = ex[i + 1] - ex[i], lz = ez[j + 1] - ez[j];
                if (lx >= min && lx <= max && lz >= min && lz <= max) ok++;
            }
            return ok;
        }

        public float FractionInRange(float min, float max)
        {
            int n = Count;
            return n == 0 ? 0f : (float)CountInRange(min, max) / n;
        }

        /// Текст для HUD: «6 кусков, подходят 4 из 6 (нужно 60%: 2.8–6.3 см)».
        public string Summary(float min, float max)
        {
            int n = Count, ok = CountInRange(min, max);
            int need = Mathf.CeilToInt(n * CookingRules.PiecesOkFraction - 0.0001f);
            string mark = ok >= need ? "✓" : "✗";
            return $"кусков {n}, по размеру {ok} из {n} {mark} (нужно ≥{need}; {min * 100f:0.#}–{max * 100f:0.#} см{(_twoAxes ? " с каждой стороны" : "")})";
        }

        public void Rebuild(Color c)
        {
            foreach (var o in _objs) if (o != null) Object.Destroy(o);
            _objs.Clear();

            var ex = Edges(CutsX, _size.x * 0.5f);
            var ez = _twoAxes ? Edges(CutsZ, _size.z * 0.5f)
                              : new List<float> { -_size.z * 0.5f, _size.z * 0.5f };
            var mat = Mats.Runtime(c);
            int nx = ex.Count - 1, nz = ez.Count - 1;

            for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                float lx = ex[i + 1] - ex[i];
                float lz = ez[j + 1] - ez[j];
                float cx = (ex[i] + ex[i + 1]) * 0.5f + (i - (nx - 1) * 0.5f) * 0.004f;
                float cz = (ez[j] + ez[j + 1]) * 0.5f + (j - (nz - 1) * 0.5f) * 0.004f;

                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(g.GetComponent<Collider>());
                g.name = "Piece";
                g.transform.SetParent(_parent, false);
                g.transform.localPosition = _center + new Vector3(cx, 0f, cz);
                g.transform.localScale = new Vector3(
                    Mathf.Max(0.002f, lx - 0.002f),
                    _size.y * _cross,
                    Mathf.Max(0.002f, (lz - 0.002f) * (_twoAxes ? 1f : _cross)));
                g.GetComponent<Renderer>().sharedMaterial = mat;
                _objs.Add(g);
            }
        }

        public void Tint(Color c)
        {
            var mat = Mats.Runtime(c);
            foreach (var o in _objs) if (o != null) o.GetComponent<Renderer>().sharedMaterial = mat;
        }
    }

    /// Процедурные модели из примитивов (строятся в редакторе билдером сцены).
    public static class ModelFactory
    {
        static readonly Color Wood = new Color(0.62f, 0.45f, 0.27f);
        static readonly Color Steel = new Color(0.72f, 0.74f, 0.77f);
        static readonly Color Dark = new Color(0.16f, 0.16f, 0.18f);
        static readonly Color White = new Color(0.94f, 0.94f, 0.9f);

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
        }

        static GameObject P(Transform parent, PrimitiveType t, string name, Vector3 pos, Vector3 scale,
            string mat, Color col, Vector3 euler = default)
        {
            var g = GameObject.CreatePrimitive(t);
            g.name = name;
            var tr = g.transform;
            tr.SetParent(parent, false);
            tr.localPosition = pos;
            tr.localEulerAngles = euler;
            tr.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = Mats.Get(mat, col);
            Kill(g.GetComponent<Collider>());
            return g;
        }

        static void Box(GameObject go, Vector3 center, Vector3 size)
        {
            var b = go.GetComponent<BoxCollider>();
            if (b == null) b = go.AddComponent<BoxCollider>();
            b.center = center;
            b.size = size;
        }

        public static float RestLift(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.Meat: return 0.04f;
                case ItemKind.Potato: return 0.05f;
                case ItemKind.Onion: return -OnionPeel.Prof(-90f).y + 0.00075f;   // низ корешка
                default: return 0f;
            }
        }

        public static void HoldPose(ItemKind k, out Vector3 pos, out Vector3 euler)
        {
            euler = Vector3.zero;
            switch (k)
            {
                case ItemKind.Pot: pos = new Vector3(0f, -0.55f, 0.8f); break;
                case ItemKind.SmallPot: pos = new Vector3(0f, -0.45f, 0.7f); break;
                case ItemKind.Board: pos = new Vector3(0.1f, -0.3f, 0.65f); euler = new Vector3(15f, 0f, 0f); break;
                case ItemKind.Bowl: pos = new Vector3(0.05f, -0.38f, 0.6f); break;
                case ItemKind.Lid: pos = new Vector3(0.1f, -0.3f, 0.6f); break;
                case ItemKind.Plate: pos = new Vector3(0.05f, -0.38f, 0.65f); break;
                case ItemKind.KnifeMeat:
                case ItemKind.KnifeVeg:
                case ItemKind.KnifeDough: pos = new Vector3(0.28f, -0.25f, 0.5f); euler = new Vector3(0f, -10f, 0f); break;
                case ItemKind.Peeler: pos = new Vector3(0.28f, -0.25f, 0.5f); break;
                case ItemKind.RollingPin: pos = new Vector3(0.1f, -0.28f, 0.55f); break;
                case ItemKind.Ladle: pos = new Vector3(0.28f, -0.28f, 0.5f); euler = new Vector3(15f, 0f, 0f); break;
                case ItemKind.Flour: pos = new Vector3(0.22f, -0.3f, 0.55f); break;
                case ItemKind.Dough: pos = new Vector3(0.05f, -0.3f, 0.6f); break;
                default: pos = new Vector3(0.22f, -0.22f, 0.5f); break;
            }
        }

        public static void Build(ItemKind k, GameObject go)
        {
            var t = go.transform;
            Vector3 c, s;
            switch (k)
            {
                case ItemKind.Board:
                    P(t, PrimitiveType.Cube, "Body", new Vector3(0, 0.015f, 0), new Vector3(0.5f, 0.03f, 0.32f), "Board", new Color(0.78f, 0.6f, 0.38f));
                    c = new Vector3(0, 0.015f, 0); s = new Vector3(0.5f, 0.03f, 0.32f); break;
                case ItemKind.Bowl:
                    P(t, PrimitiveType.Cylinder, "Body", new Vector3(0, 0.06f, 0), new Vector3(0.28f, 0.06f, 0.28f), "Bowl", new Color(0.35f, 0.55f, 0.75f));
                    P(t, PrimitiveType.Cylinder, "Fill", new Vector3(0, 0.121f, 0), new Vector3(0.25f, 0.002f, 0.25f), "BowlFill", new Color(0.2f, 0.3f, 0.45f));
                    c = new Vector3(0, 0.06f, 0); s = new Vector3(0.28f, 0.12f, 0.28f); break;
                case ItemKind.Lid:
                    P(t, PrimitiveType.Cylinder, "Body", new Vector3(0, 0.01f, 0), new Vector3(0.3f, 0.01f, 0.3f), "Lid", Steel);
                    P(t, PrimitiveType.Sphere, "Knob", new Vector3(0, 0.03f, 0), new Vector3(0.04f, 0.03f, 0.04f), "Dark", Dark);
                    c = new Vector3(0, 0.015f, 0); s = new Vector3(0.3f, 0.04f, 0.3f); break;
                case ItemKind.Plate:
                    P(t, PrimitiveType.Cylinder, "Body", new Vector3(0, 0.0075f, 0), new Vector3(0.34f, 0.0075f, 0.34f), "Plate", White);
                    P(t, PrimitiveType.Cylinder, "Inner", new Vector3(0, 0.0155f, 0), new Vector3(0.27f, 0.001f, 0.27f), "PlateInner", new Color(0.82f, 0.88f, 0.95f));
                    c = new Vector3(0, 0.01f, 0); s = new Vector3(0.34f, 0.02f, 0.34f); break;
                case ItemKind.KnifeMeat:
                case ItemKind.KnifeVeg:
                case ItemKind.KnifeDough:
                {
                    Color hc = k == ItemKind.KnifeMeat ? new Color(0.75f, 0.15f, 0.15f)
                             : k == ItemKind.KnifeVeg ? new Color(0.2f, 0.65f, 0.25f)
                             : new Color(0.9f, 0.75f, 0.2f);
                    P(t, PrimitiveType.Cube, "Handle", new Vector3(0, 0.012f, -0.055f), new Vector3(0.024f, 0.024f, 0.11f), "Knife_" + k, hc);
                    P(t, PrimitiveType.Cube, "Blade", new Vector3(0, 0.026f, 0.085f), new Vector3(0.006f, 0.045f, 0.17f), "Steel", Steel);
                    c = new Vector3(0, 0.025f, 0.03f); s = new Vector3(0.03f, 0.05f, 0.28f); break;
                }
                case ItemKind.Peeler:
                {
                    // Y-образная чистилка: деревянная ручка, стальная вилка, поперечное лезвие на кончике (+Z)
                    const float py = 0.012f;   // пивот — низ ручки, чтобы лежала на столе
                    P(t, PrimitiveType.Cylinder, "Handle", new Vector3(0, py, -0.055f), new Vector3(0.022f, 0.05f, 0.022f), "PeelerWood", new Color(0.55f, 0.38f, 0.22f), new Vector3(90, 0, 0));
                    P(t, PrimitiveType.Cylinder, "Ferrule", new Vector3(0, py, -0.003f), new Vector3(0.024f, 0.006f, 0.024f), "Steel", Steel, new Vector3(90, 0, 0));
                    P(t, PrimitiveType.Cube, "ProngL", new Vector3(-0.011f, py, 0.026f), new Vector3(0.004f, 0.004f, 0.056f), "Steel", Steel, new Vector3(0, -23.7f, 0));
                    P(t, PrimitiveType.Cube, "ProngR", new Vector3(0.011f, py, 0.026f), new Vector3(0.004f, 0.004f, 0.056f), "Steel", Steel, new Vector3(0, 23.7f, 0));
                    P(t, PrimitiveType.Cube, "Blade", new Vector3(0, py, 0.052f), new Vector3(0.046f, 0.002f, 0.008f), "Steel", Steel, new Vector3(20, 0, 0));
                    c = new Vector3(0, py, -0.02f); s = new Vector3(0.05f, 0.024f, 0.16f);
                    if (go.GetComponent<PeelerTool>() == null) go.AddComponent<PeelerTool>();
                    break;
                }
                case ItemKind.RollingPin:
                    P(t, PrimitiveType.Cylinder, "Roller", new Vector3(0, 0.025f, 0), new Vector3(0.05f, 0.2f, 0.05f), "Pin", new Color(0.8f, 0.62f, 0.38f), new Vector3(0, 0, 90));
                    P(t, PrimitiveType.Cylinder, "HandleL", new Vector3(-0.26f, 0.025f, 0), new Vector3(0.03f, 0.05f, 0.03f), "PinHandle", new Color(0.55f, 0.38f, 0.2f), new Vector3(0, 0, 90));
                    P(t, PrimitiveType.Cylinder, "HandleR", new Vector3(0.26f, 0.025f, 0), new Vector3(0.03f, 0.05f, 0.03f), "PinHandle", new Color(0.55f, 0.38f, 0.2f), new Vector3(0, 0, 90));
                    c = new Vector3(0, 0.025f, 0); s = new Vector3(0.6f, 0.05f, 0.05f); break;
                case ItemKind.Ladle:
                    P(t, PrimitiveType.Cube, "Handle", new Vector3(0, 0.02f, -0.07f), new Vector3(0.014f, 0.014f, 0.26f), "Steel", Steel);
                    P(t, PrimitiveType.Sphere, "Cup", new Vector3(0, 0.02f, 0.09f), new Vector3(0.08f, 0.04f, 0.08f), "Steel", Steel);
                    c = new Vector3(0, 0.025f, 0f); s = new Vector3(0.08f, 0.05f, 0.36f); break;
                case ItemKind.Salt:
                    P(t, PrimitiveType.Cylinder, "Body", new Vector3(0, 0.045f, 0), new Vector3(0.06f, 0.045f, 0.06f), "Salt", White);
                    P(t, PrimitiveType.Cylinder, "Cap", new Vector3(0, 0.097f, 0), new Vector3(0.062f, 0.008f, 0.062f), "Steel", Steel);
                    c = new Vector3(0, 0.05f, 0); s = new Vector3(0.06f, 0.1f, 0.06f); break;
                case ItemKind.Pepper:
                    P(t, PrimitiveType.Cylinder, "Body", new Vector3(0, 0.045f, 0), new Vector3(0.06f, 0.045f, 0.06f), "Pepper", new Color(0.2f, 0.2f, 0.22f));
                    P(t, PrimitiveType.Cylinder, "Cap", new Vector3(0, 0.097f, 0), new Vector3(0.062f, 0.008f, 0.062f), "Steel", Steel);
                    c = new Vector3(0, 0.05f, 0); s = new Vector3(0.06f, 0.1f, 0.06f); break;
                case ItemKind.Flour:
                    P(t, PrimitiveType.Cube, "Body", new Vector3(0, 0.12f, 0), new Vector3(0.16f, 0.24f, 0.08f), "FlourBag", new Color(0.96f, 0.94f, 0.88f));
                    P(t, PrimitiveType.Cube, "Label", new Vector3(0, 0.12f, -0.0405f), new Vector3(0.11f, 0.09f, 0.002f), "FlourLabel", new Color(0.25f, 0.45f, 0.8f));
                    c = new Vector3(0, 0.12f, 0); s = new Vector3(0.16f, 0.24f, 0.08f); break;
                case ItemKind.Eggs:
                    P(t, PrimitiveType.Cube, "Body", new Vector3(0, 0.025f, 0), new Vector3(0.2f, 0.05f, 0.1f), "EggBox", new Color(0.7f, 0.65f, 0.55f));
                    for (int i = 0; i < 4; i++)
                        P(t, PrimitiveType.Sphere, "Egg" + i, new Vector3(-0.07f + i * 0.047f, 0.065f, 0), new Vector3(0.04f, 0.052f, 0.04f), "Egg", new Color(0.96f, 0.9f, 0.78f));
                    c = new Vector3(0, 0.045f, 0); s = new Vector3(0.2f, 0.09f, 0.1f); break;
                case ItemKind.Oil:
                    P(t, PrimitiveType.Cylinder, "Body", new Vector3(0, 0.1f, 0), new Vector3(0.065f, 0.1f, 0.065f), "Oil", new Color(0.9f, 0.75f, 0.15f));
                    P(t, PrimitiveType.Cylinder, "Neck", new Vector3(0, 0.215f, 0), new Vector3(0.025f, 0.02f, 0.025f), "Oil", new Color(0.9f, 0.75f, 0.15f));
                    P(t, PrimitiveType.Cylinder, "Cap", new Vector3(0, 0.24f, 0), new Vector3(0.03f, 0.008f, 0.03f), "Dark", Dark);
                    c = new Vector3(0, 0.12f, 0); s = new Vector3(0.065f, 0.25f, 0.065f); break;
                case ItemKind.Meat:
                    P(t, PrimitiveType.Cube, "Body", Vector3.zero, new Vector3(0.26f, 0.08f, 0.14f), "MeatBody", new Color(0.72f, 0.2f, 0.2f));
                    c = Vector3.zero; s = new Vector3(0.26f, 0.08f, 0.14f); break;
                case ItemKind.Potato:
                {
                    // форма и кожура строятся PotatoPeel из seed; в редакторе — просто цвет кожуры
                    var pp = go.GetComponent<PotatoPeel>();
                    if (pp == null) pp = go.AddComponent<PotatoPeel>();
                    var body = P(t, PrimitiveType.Sphere, "Body", Vector3.zero, new Vector3(0.13f, 0.10f, 0.10f), "PotatoSkin", pp.skinColor);
                    body.GetComponent<MeshFilter>().sharedMesh = PotatoPeel.BuildMesh(pp.seed, pp.lumpiness, pp.eyes);
                    c = Vector3.zero; s = new Vector3(0.13f, 0.10f, 0.10f); break;
                }
                case ItemKind.Onion:
                {
                    // части луковицы (кончики, шелуха полосками) строит OnionPeel в игре; в редакторе — цельная луковица
                    var op = go.GetComponent<OnionPeel>();
                    if (op == null) op = go.AddComponent<OnionPeel>();
                    var body = P(t, PrimitiveType.Sphere, "Body", Vector3.zero, Vector3.one, "OnionSkin", op.skinColor);
                    body.GetComponent<MeshFilter>().sharedMesh = OnionPeel.BuildPreview();
                    float bottom = OnionPeel.Prof(-90f).y, top = OnionPeel.Prof(90f).y + 0.0095f;
                    c = new Vector3(0, (bottom + top) * 0.5f, 0); s = new Vector3(2f * OnionPeel.R, top - bottom, 2f * OnionPeel.R); break;
                }
                case ItemKind.Dough:
                    P(t, PrimitiveType.Sphere, "Ball", new Vector3(0, 0.045f, 0), new Vector3(0.11f, 0.09f, 0.11f), "Dough", new Color(0.93f, 0.85f, 0.68f));
                    var sheet = P(t, PrimitiveType.Cube, "Sheet", new Vector3(0, 0.025f, 0), new Vector3(0.1f, 0.05f, 0.08f), "Dough", new Color(0.93f, 0.85f, 0.68f));
                    sheet.SetActive(false);
                    c = new Vector3(0, 0.045f, 0); s = new Vector3(0.11f, 0.09f, 0.11f); break;
                default:
                    c = Vector3.zero; s = Vector3.one * 0.1f; break;
            }
            Box(go, c, s);
        }
    }
}
