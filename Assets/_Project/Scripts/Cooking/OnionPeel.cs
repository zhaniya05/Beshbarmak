using System;
using System.Collections.Generic;
using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Лук: сначала ножом срезают оба кончика (верх с «шейкой» и корешок), потом руками стягивают шелуху полосками сверху вниз.
    /// Строится в игре из частей: мякоть (Body) + верхний кончик + корешок + 6 полосок шелухи.
    [DisallowMultipleComponent]
    public class OnionPeel : MonoBehaviour
    {
        public const int StripCount = 6;
        public const float R = 0.05f;          // радиус луковицы, м
        public const float PhiTop = 58f;       // широта среза верхнего кончика, град
        public const float PhiRoot = -60f;     // широта среза корешка

        [Header("Цвет")]
        public Color skinColor = new Color(0.70f, 0.45f, 0.22f);
        public Color skinInner = new Color(0.86f, 0.72f, 0.52f);
        public Color fleshColor = new Color(0.94f, 0.92f, 0.82f);
        public Color cutColor = new Color(0.97f, 0.96f, 0.88f);
        public Color rootColor = new Color(0.33f, 0.26f, 0.18f);

        [Tooltip("Сколько метров вниз нужно провести прицелом по полоске, чтобы её снять")]
        public float pullLength = 0.045f;

        public bool TopTrimmed { get; private set; }
        public bool RootTrimmed { get; private set; }
        public bool EndsTrimmed => TopTrimmed && RootTrimmed;

        bool _ready;
        Transform _top, _root;
        Renderer _bodyR;
        readonly Transform[] _strips = new Transform[StripCount];
        readonly Quaternion[] _stripBase = new Quaternion[StripCount];
        readonly float[] _prog = new float[StripCount];
        readonly bool[] _torn = new bool[StripCount];
        Color _tint = new Color(-1, 0, 0);

        public float SkinLeft
        {
            get
            {
                if (!_ready) return 1f;
                // недотянутая полоска всё ещё шелуха: засчитываем максимум 80%, чтобы её нельзя было «бросить» почти снятой
                float s = 0f;
                for (int i = 0; i < StripCount; i++) if (!_torn[i]) s += 1f - 0.8f * Mathf.Clamp01(_prog[i]);
                return s / StripCount;
            }
        }

        // ------------------------------------------------------------------ форма

        /// Профиль луковицы: (радиус, высота) на широте phi. Снизу приплюснута, кверху сужается в носик.
        public static Vector2 Prof(float phiDeg)
        {
            float p = phiDeg * Mathf.Deg2Rad;
            float s = Mathf.Sin(p), c = Mathf.Cos(p);
            if (s > 0f) return new Vector2(R * c * (1f - 0.35f * s * s * s * s), R * 1.05f * s);
            return new Vector2(R * c, R * 0.85f * s);
        }

        static Vector3 P(float phi, float lam, float k)
        {
            var pr = Prof(Mathf.Clamp(phi, -90f, 90f)) * k;
            float l = lam * Mathf.Deg2Rad;
            return new Vector3(pr.x * Mathf.Cos(l), pr.y, pr.x * Mathf.Sin(l));
        }

        static Vector3 Normal(float phi, float lam, float k)
        {
            Vector3 dPhi = P(phi + 0.5f, lam, k) - P(phi - 0.5f, lam, k);
            Vector3 dLam = P(phi, lam + 0.5f, k) - P(phi, lam - 0.5f, k);
            Vector3 n = Vector3.Cross(dLam, dPhi);
            // вручную: Vector3.Normalize обнуляет векторы короче 1e-5, а тут шаги по ~1 мм
            float len = n.magnitude;
            if (len < 1e-12f) return phi > 0f ? Vector3.up : Vector3.down;
            n /= len;
            if (Vector3.Dot(n, P(phi, lam, k)) < 0f) n = -n;   // луковица выпуклая: наружу = от центра
            return n;
        }

        /// Сборщик меша из кусков поверхности вращения и дисков-срезов.
        class MB
        {
            readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
            readonly List<int>[] _sub;
            readonly Func<Vector3, Vector3> _xf, _xn;

            public MB(int subs, Func<Vector3, Vector3> xf = null, Func<Vector3, Vector3> xn = null)
            {
                _sub = new List<int>[subs];
                for (int i = 0; i < subs; i++) _sub[i] = new List<int>();
                _xf = xf ?? (p => p);
                _xn = xn ?? (n => n);
            }

            public void Grid(int s, float pa, float pb, int np, float la, float lb, int nl, float k, bool inward = false)
            {
                int start = _v.Count;
                for (int j = 0; j <= np; j++)
                for (int i = 0; i <= nl; i++)
                {
                    float phi = Mathf.Lerp(pa, pb, (float)j / np), lam = Mathf.Lerp(la, lb, (float)i / nl);
                    var n = Normal(phi, lam, k);
                    _v.Add(_xf(P(phi, lam, k)));
                    _n.Add(_xn(inward ? -n : n));
                }
                var t = _sub[s];
                for (int j = 0; j < np; j++)
                for (int i = 0; i < nl; i++)
                {
                    int a = start + j * (nl + 1) + i, b = a + 1, c = a + nl + 1, d = c + 1;
                    if (!inward) { t.Add(a); t.Add(c); t.Add(d); t.Add(a); t.Add(d); t.Add(b); }
                    else { t.Add(a); t.Add(d); t.Add(c); t.Add(a); t.Add(b); t.Add(d); }
                }
            }

            public void Disc(int s, float phi, float k, bool up, int nl = 32)
            {
                int center = _v.Count;
                var nrm = up ? Vector3.up : Vector3.down;
                _v.Add(_xf(new Vector3(0f, Prof(phi).y * k, 0f)));
                _n.Add(_xn(nrm));
                for (int i = 0; i <= nl; i++)
                {
                    _v.Add(_xf(P(phi, 360f * i / nl, k)));
                    _n.Add(_xn(nrm));
                }
                var t = _sub[s];
                for (int i = 0; i < nl; i++)
                {
                    int r0 = center + 1 + i, r1 = r0 + 1;
                    if (up) { t.Add(r0); t.Add(center); t.Add(r1); }
                    else { t.Add(r0); t.Add(r1); t.Add(center); }
                }
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(_v);
                m.SetNormals(_n);
                m.subMeshCount = _sub.Length;
                for (int i = 0; i < _sub.Length; i++) m.SetTriangles(_sub[i], i);
                m.RecalculateBounds();
                return m;
            }
        }

        /// Цельная луковица одним мешем — для вида в редакторе (в игре заменяется частями).
        public static Mesh BuildPreview()
        {
            var mb = new MB(1);
            mb.Grid(0, -90f, 90f, 24, 0f, 360f, 32, 1f);
            return mb.Build("Onion_Preview");
        }

        // ------------------------------------------------------------------ сборка

        void Awake() => EnsureInit();

        void EnsureInit()
        {
            if (_ready || !Application.isPlaying) return;
            var body = transform.Find("Body");
            if (body == null) { Debug.LogWarning("OnionPeel: нет дочернего Body", this); return; }
            _ready = true;

            // мякоть: бок + два плоских среза
            body.localPosition = Vector3.zero;
            body.localRotation = Quaternion.identity;
            body.localScale = Vector3.one;
            var fm = new MB(2);
            fm.Grid(0, PhiRoot, PhiTop, 16, 0f, 360f, 48, 0.985f);
            fm.Disc(1, PhiTop, 0.985f, true);
            fm.Disc(1, PhiRoot, 0.985f, false);
            body.GetComponent<MeshFilter>().sharedMesh = fm.Build("Onion_Flesh");
            _bodyR = body.GetComponent<Renderer>();
            SetTint(fleshColor);

            // верхний кончик с шейкой
            var topPivot = new Vector3(0f, Prof(PhiTop).y, 0f);
            var tm = new MB(2, p => p - topPivot);
            tm.Grid(0, PhiTop - 2f, 90f, 8, 0f, 360f, 32, 1.002f);   // чуть заходит на шелуху — без щели-шва
            tm.Disc(1, PhiTop, 1f, false);
            _top = Part("TopEnd", topPivot, Quaternion.identity, tm.Build("Onion_Top"),
                Mats.Runtime(skinColor), Mats.Runtime(cutColor));
            Prim(_top, PrimitiveType.Cylinder, "Neck", new Vector3(0f, Prof(90f).y - topPivot.y + 0.006f, 0f),
                new Vector3(0.011f, 0.007f, 0.011f), skinColor * 0.85f);

            // корешок
            var rootPivot = new Vector3(0f, Prof(PhiRoot).y, 0f);
            var rm = new MB(2, p => p - rootPivot);
            rm.Grid(0, -90f, PhiRoot + 2f, 8, 0f, 360f, 32, 1.002f);
            rm.Disc(1, PhiRoot, 1f, true);
            _root = Part("RootEnd", rootPivot, Quaternion.identity, rm.Build("Onion_Root"),
                Mats.Runtime(skinColor), Mats.Runtime(cutColor));
            Prim(_root, PrimitiveType.Cylinder, "Roots", new Vector3(0f, Prof(-90f).y - rootPivot.y, 0f),
                new Vector3(0.022f, 0.0015f, 0.022f), rootColor);

            // полоски шелухи: шарнир — нижний край, локальная z смотрит наружу
            float step = 360f / StripCount;
            for (int i = 0; i < StripCount; i++)
            {
                float la = i * step, lb = la + step, lm = la + step * 0.5f;
                float l = lm * Mathf.Deg2Rad;
                var outward = new Vector3(Mathf.Cos(l), 0f, Mathf.Sin(l));
                var baseRot = Quaternion.LookRotation(outward, Vector3.up);
                var inv = Quaternion.Inverse(baseRot);
                var pivot = P(PhiRoot, lm, 1f);
                var sm = new MB(2, p => inv * (p - pivot), n => inv * n);
                sm.Grid(0, PhiRoot, PhiTop, 14, la, lb, 8, 1f);
                sm.Grid(1, PhiRoot, PhiTop, 14, la, lb, 8, 0.993f, true);
                _strips[i] = Part("Skin" + i, pivot, baseRot, sm.Build("Onion_Skin" + i),
                    Mats.Runtime(skinColor), Mats.Runtime(skinInner));
                _stripBase[i] = baseRot;
            }
        }

        Transform Part(string name, Vector3 localPos, Quaternion localRot, Mesh mesh, params Material[] mats)
        {
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            g.transform.localPosition = localPos;
            g.transform.localRotation = localRot;
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterials = mats;
            return g.transform;
        }

        static void Prim(Transform parent, PrimitiveType t, string name, Vector3 pos, Vector3 scale, Color c)
        {
            var g = GameObject.CreatePrimitive(t);
            DestroyImmediate(g.GetComponent<Collider>());   // сразу: Item собирает коллайдеры луковицы
            g.name = name;
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = Mats.Runtime(c);
        }

        // ------------------------------------------------------------------ варка / цвет

        /// Цвет мякоти (сырой → варёный). Срез чуть светлее.
        public void SetTint(Color c)
        {
            EnsureInit();
            if (_bodyR == null || c == _tint) return;
            _tint = c;
            _bodyR.sharedMaterials = new[] { Mats.Runtime(c), Mats.Runtime(Color.Lerp(c, Color.white, 0.35f)) };
        }

        float Floor()
        {
            var item = GetComponent<Item>();
            return transform.position.y - (item != null ? item.restLift : R);
        }

        // ------------------------------------------------------------------ кончики

        /// Срезать кончик, ближайший к точке удара ножом (если он уже срезан — другой). Возвращает текст для игрока.
        public string TrimEnd(Vector3 worldHit, Vector3 toPlayer)
        {
            EnsureInit();
            if (EndsTrimmed) return null;
            bool top = transform.InverseTransformPoint(worldHit).y >= 0f;
            if (top && TopTrimmed) top = false;
            if (!top && RootTrimmed) top = true;

            float floor = Floor();
            Vector3 side = Vector3.ProjectOnPlane(toPlayer, Vector3.up).normalized;
            if (top)
            {
                TopTrimmed = true;
                Drop(_top, side * 0.25f + Vector3.up * 0.6f, floor, 0f, 0f);
                _top = null;
            }
            else
            {
                RootTrimmed = true;
                Drop(_root, side * 0.45f + Vector3.up * 0.35f, floor, 180f, 0.002f);
                _root = null;
                SitOnCut();
            }

            if (EndsTrimmed) return "Кончики срезаны. Теперь сними шелуху руками (ЛКМ, тяни вниз).";
            return top ? "Верхушка срезана. Осталось срезать корешок." : "Корешок срезан. Осталось срезать верхушку.";
        }

        /// Корешок срезан — луковица опускается на плоский срез.
        void SitOnCut()
        {
            var item = GetComponent<Item>();
            if (item == null) return;
            float newLift = -Prof(PhiRoot).y;
            float delta = item.restLift - newLift;
            if (delta <= 0f) return;
            item.restLift = newLift;
            transform.position -= Vector3.up * delta;
            var box = GetComponent<BoxCollider>();
            if (box != null)
            {
                box.center += Vector3.up * (delta * 0.5f);
                box.size -= Vector3.up * delta;
            }
        }

        // ------------------------------------------------------------------ шелуха

        /// Полоска под точкой прицела (если она уже снята — ближайшая оставшаяся). -1 — снимать нечего.
        public int PickStrip(Vector3 worldHit)
        {
            EnsureInit();
            Vector3 lp = transform.InverseTransformPoint(worldHit);
            float lam = Mathf.Repeat(Mathf.Atan2(lp.z, lp.x) * Mathf.Rad2Deg, 360f);
            int want = Mathf.Clamp(Mathf.FloorToInt(lam / (360f / StripCount)), 0, StripCount - 1);
            for (int d = 0; d <= StripCount / 2; d++)
            {
                int a = (want + d) % StripCount, b = (want - d + StripCount) % StripCount;
                if (!_torn[a]) return a;
                if (!_torn[b]) return b;
            }
            return -1;
        }

        /// Тянуть полоску: amount — пройденный вниз путь в метрах. true — полоска оторвалась.
        public bool Pull(int i, float meters)
        {
            if (i < 0 || i >= StripCount || _torn[i] || meters <= 0f) return false;
            _prog[i] += meters / pullLength;
            var s = _strips[i];
            if (_prog[i] < 1f)
            {
                // полоска отгибается от верха наружу, шарнир — внизу
                float ang = Mathf.SmoothStep(0f, 80f, _prog[i]);
                s.localRotation = _stripBase[i] * Quaternion.Euler(ang, 0f, 0f);
                return false;
            }

            _torn[i] = true;
            _prog[i] = 1f;
            Vector3 outward = transform.TransformDirection(_stripBase[i] * Vector3.forward);
            Drop(s, outward * 0.35f + Vector3.up * 0.5f, Floor(), -90f, 0.008f);
            _strips[i] = null;
            return true;
        }

        void Drop(Transform part, Vector3 velocity, float floorY, float landX, float lift)
        {
            if (part == null) return;
            part.SetParent(transform.parent, true);
            PeelFlake.Drop(part.gameObject, velocity, floorY, landX, lift, 12f);
        }

        /// Луковицу начали резать — оставшиеся кончики и шелуха больше не нужны (кожура учтена в кусочках).
        public void OnCut()
        {
            if (_top != null) Destroy(_top.gameObject);
            if (_root != null) Destroy(_root.gameObject);
            for (int i = 0; i < StripCount; i++) if (_strips[i] != null) Destroy(_strips[i].gameObject);
        }
    }
}
