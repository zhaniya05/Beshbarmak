using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Картошка: бугристая форма (из seed) + пиксельная текстура кожуры, которую счищают чистилкой.
    /// Каждый тексель знает свою точку на поверхности — кисть чистилки снимает кожуру в радиусе вокруг точки касания.
    [DisallowMultipleComponent]
    public class PotatoPeel : MonoBehaviour
    {
        public const int TexW = 96, TexH = 48;   // низкое разрешение — «пиксельный» край очистки
        public const int Lon = 28, Lat = 18;     // сетка меша

        [Header("Форма")]
        public int seed = 1;
        [Range(0f, 0.25f)] public float lumpiness = 0.12f;
        [Range(0, 10)] public int eyes = 5;

        [Header("Цвет")]
        public Color skinColor = new Color(0.72f, 0.55f, 0.34f);
        public Color fleshColor = new Color(0.95f, 0.88f, 0.6f);

        [Header("Чистка")]
        [Tooltip("Радиус кисти чистилки, м")]
        public float brushRadius = 0.013f;
        [Tooltip("Сколько м² очищенной кожуры даёт одну стружку")]
        public float flakeArea = 0.00022f;

        struct Bump { public Vector3 dir; public float amp, sharp; }

        bool _ready;
        Transform _body;
        Renderer _renderer;
        Texture2D _tex;
        Color32[] _px;
        bool[] _peeled;
        Vector3[] _texPos;      // точка поверхности каждого текселя (локально в корне картошки)
        float[] _weight;        // доля площади
        float _wTotal, _wPeeled;
        Bump[] _bumps;
        Vector3[] _eyes;
        MaterialPropertyBlock _mpb;
        Color _tint = Color.white;
        bool _dirty;
        Vector3 _lastLocal;
        float _lastTime = -10f;
        float _flakeAcc;
        float _rMax;

        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int MainTex = Shader.PropertyToID("_MainTex");
        static readonly int MainColor = Shader.PropertyToID("_Color");

        public float SkinLeft
        {
            get
            {
                EnsureInit();
                return _wTotal <= 0f ? 1f : Mathf.Clamp01(1f - _wPeeled / _wTotal);
            }
        }

        // ------------------------------------------------------------------ форма

        static Bump[] MakeBumps(int seed, float lump, out Vector3[] eyeDirs, int eyeCount)
        {
            var rng = new System.Random(seed * 7919 + 17);
            float R() => (float)rng.NextDouble();
            Vector3 Dir() => new Vector3(R() * 2f - 1f, R() * 2f - 1f, R() * 2f - 1f).normalized;

            var b = new Bump[6];
            for (int i = 0; i < b.Length; i++)
                b[i] = new Bump { dir = Dir(), amp = (R() * 2f - 1f) * lump, sharp = 1.5f + R() * 3.5f };

            eyeDirs = new Vector3[eyeCount];
            for (int i = 0; i < eyeCount; i++) eyeDirs[i] = Dir();
            return b;
        }

        static float Radius(Vector3 d, Bump[] bumps, Vector3[] eyeDirs)
        {
            float r = 1f;
            foreach (var b in bumps) r += b.amp * Mathf.Exp(-b.sharp * (1f - Vector3.Dot(d, b.dir)));
            foreach (var e in eyeDirs) r -= 0.03f * Mathf.Exp(-400f * (1f - Vector3.Dot(d, e)));   // маленькая ямка-глазок
            return 0.5f * r;
        }

        static Vector3 DirFromUV(float u, float v)
        {
            float lat = -Mathf.PI * 0.5f + v * Mathf.PI;
            float phi = u * Mathf.PI * 2f;
            float c = Mathf.Cos(lat);
            return new Vector3(c * Mathf.Cos(phi), Mathf.Sin(lat), c * Mathf.Sin(phi));
        }

        /// Меш картошки в единичном пространстве (радиус ~0.5, как у примитива Sphere). Масштаб даёт Body.
        public static Mesh BuildMesh(int seed, float lump, int eyeCount)
        {
            var bumps = MakeBumps(seed, lump, out var eyeDirs, eyeCount);
            int n = (Lon + 1) * (Lat + 1);
            var verts = new Vector3[n];
            var uvs = new Vector2[n];
            for (int j = 0; j <= Lat; j++)
            for (int i = 0; i <= Lon; i++)
            {
                float u = (float)i / Lon, v = (float)j / Lat;
                var d = DirFromUV(u, v);
                int k = j * (Lon + 1) + i;
                verts[k] = d * Radius(d, bumps, eyeDirs);
                uvs[k] = new Vector2(u, v);
            }

            var tris = new int[Lon * Lat * 6];
            int t = 0;
            for (int j = 0; j < Lat; j++)
            for (int i = 0; i < Lon; i++)
            {
                int a = j * (Lon + 1) + i, b = a + 1, c = a + Lon + 1, d = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = d;
                tris[t++] = a; tris[t++] = d; tris[t++] = b;
            }

            var m = new Mesh { name = "Potato_" + seed };
            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();

            // сшиваем нормали на шве и полюсах, чтобы не было видимой линии
            var nr = m.normals;
            for (int j = 0; j <= Lat; j++)
            {
                int a = j * (Lon + 1), b = a + Lon;
                var avg = (nr[a] + nr[b]).normalized;
                nr[a] = nr[b] = avg;
            }
            foreach (int j in new[] { 0, Lat })
            {
                Vector3 s = Vector3.zero;
                for (int i = 0; i <= Lon; i++) s += nr[j * (Lon + 1) + i];
                s = s.normalized;
                for (int i = 0; i <= Lon; i++) nr[j * (Lon + 1) + i] = s;
            }
            m.normals = nr;
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ init

        void Awake() => EnsureInit();

        void EnsureInit()
        {
            if (_ready || !Application.isPlaying) return;
            _ready = true;

            _body = transform.Find("Body");
            if (_body == null) { Debug.LogWarning("PotatoPeel: нет дочернего Body", this); return; }
            _renderer = _body.GetComponent<Renderer>();

            _bumps = MakeBumps(seed, lumpiness, out _eyes, eyes);
            var mf = _body.GetComponent<MeshFilter>();
            if (mf != null) mf.sharedMesh = BuildMesh(seed, lumpiness, eyes);

            _rMax = 0.5f;
            foreach (var b in _bumps) _rMax += 0.5f * Mathf.Max(0f, b.amp);
            _rMax *= 1.05f;

            BuildTexture();
            ApplyBlock();
        }

        void BuildTexture()
        {
            int n = TexW * TexH;
            _px = new Color32[n];
            _peeled = new bool[n];
            _texPos = new Vector3[n];
            _weight = new float[n];
            _wTotal = 0f;

            var rng = new System.Random(seed * 31 + 5);
            for (int y = 0; y < TexH; y++)
            for (int x = 0; x < TexW; x++)
            {
                int k = y * TexW + x;
                float u = (x + 0.5f) / TexW, v = (y + 0.5f) / TexH;
                var d = DirFromUV(u, v);
                var p = d * Radius(d, _bumps, _eyes);
                _texPos[k] = transform.InverseTransformPoint(_body.TransformPoint(p));
                float w = Mathf.Cos(-Mathf.PI * 0.5f + v * Mathf.PI);
                _weight[k] = w;
                _wTotal += w;

                // кожура: ровный цвет с едва заметной крапинкой + тёмные глазки
                float speck = 1f + ((float)rng.NextDouble() - 0.5f) * 0.08f;
                Color c = skinColor * speck;
                foreach (var e in _eyes)
                    if (Vector3.Dot(d, e) > 0.9965f) { c = skinColor * 0.45f; break; }
                c.a = 1f;
                _px[k] = c;
            }

            _tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false)
            {
                name = "PotatoSkin_" + seed,
                filterMode = FilterMode.Point,
                wrapModeU = TextureWrapMode.Repeat,
                wrapModeV = TextureWrapMode.Clamp
            };
            _tex.SetPixels32(_px);
            _tex.Apply(false);
        }

        void ApplyBlock()
        {
            if (_renderer == null) return;
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            _renderer.GetPropertyBlock(_mpb);
            _mpb.SetTexture(BaseMap, _tex);
            _mpb.SetTexture(MainTex, _tex);
            _mpb.SetColor(BaseColor, _tint);
            _mpb.SetColor(MainColor, _tint);
            _renderer.SetPropertyBlock(_mpb);
        }

        /// Множитель цвета (варка/пригорание). Белый — сырая картошка.
        public void SetTint(Color c)
        {
            EnsureInit();
            c.a = 1f;
            if (c == _tint) return;
            _tint = c;
            ApplyBlock();
        }

        // ------------------------------------------------------------------ чистка

        /// Луч в мире → точка на настоящей (бугристой) поверхности и нормаль.
        public bool RaycastSurface(Ray ray, out Vector3 point, out Vector3 normal)
        {
            EnsureInit();
            point = normal = default;
            if (_body == null) return false;

            Vector3 o = _body.InverseTransformPoint(ray.origin);
            Vector3 dir = _body.InverseTransformVector(ray.direction);   // с учётом масштаба — тело неравномерно сжато
            float len = dir.magnitude;
            if (len < 1e-6f) return false;
            dir /= len;

            // вход/выход из ограничивающей сферы
            float bq = Vector3.Dot(o, dir);
            float cq = o.sqrMagnitude - _rMax * _rMax;
            float disc = bq * bq - cq;
            if (disc < 0f) return false;
            float sq = Mathf.Sqrt(disc);
            float t0 = Mathf.Max(0f, -bq - sq), t1 = -bq + sq;
            if (t1 <= 0f) return false;

            float F(float t)
            {
                var p = o + dir * t;
                float m = p.magnitude;
                return m < 1e-6f ? -1f : m - Radius(p / m, _bumps, _eyes);
            }

            const int steps = 48;
            float prev = t0;
            if (F(prev) < 0f) return false;   // камера внутри — не чистим
            bool found = false;
            float hitT = 0f;
            for (int s = 1; s <= steps; s++)
            {
                float t = Mathf.Lerp(t0, t1, (float)s / steps);
                if (F(t) < 0f)
                {
                    float lo = prev, hi = t;
                    for (int it = 0; it < 8; it++)
                    {
                        float mid = (lo + hi) * 0.5f;
                        if (F(mid) < 0f) hi = mid; else lo = mid;
                    }
                    hitT = hi;
                    found = true;
                    break;
                }
                prev = t;
            }
            if (!found) return false;

            Vector3 lp = o + dir * hitT;
            // нормаль — градиент f(p) = |p| - r(p̂)
            const float h = 0.004f;
            Vector3 g = new Vector3(
                Field(lp + Vector3.right * h) - Field(lp - Vector3.right * h),
                Field(lp + Vector3.up * h) - Field(lp - Vector3.up * h),
                Field(lp + Vector3.forward * h) - Field(lp - Vector3.forward * h));
            Vector3 sc = _body.lossyScale;
            Vector3 ln = new Vector3(g.x / sc.x, g.y / sc.y, g.z / sc.z);
            normal = _body.rotation * ln;
            normal = normal.sqrMagnitude > 1e-10f ? normal.normalized : (_body.TransformPoint(lp) - _body.position).normalized;
            point = _body.TransformPoint(lp);
            return true;
        }

        float Field(Vector3 p)
        {
            float m = p.magnitude;
            return m < 1e-6f ? -0.5f : m - Radius(p / m, _bumps, _eyes);
        }

        /// Снять кожуру кистью в точке (мир). Если только что тоже чистили — ведём линию от прошлой точки.
        /// Возвращает очищенную площадь (м², приблизительно).
        public float Peel(Vector3 worldPoint, Vector3 worldNormal)
        {
            EnsureInit();
            if (_peeled == null) return 0f;

            Vector3 local = transform.InverseTransformPoint(worldPoint);
            bool continuous = Time.time - _lastTime <= 0.15f && (local - _lastLocal).magnitude < 0.08f;
            Vector3 from = continuous ? _lastLocal : local;
            _lastLocal = local;
            _lastTime = Time.time;

            float r = brushRadius;
            float r2 = r * r;
            float dist = (local - from).magnitude;
            int samples = Mathf.Max(1, Mathf.CeilToInt(dist / (r * 0.35f)));

            float gained = 0f;
            for (int s = 0; s <= samples; s++)
            {
                if (s == 0 && continuous) continue;   // начало отрезка уже очищено в прошлом кадре
                Vector3 c = Vector3.Lerp(from, local, (float)s / samples);
                for (int k = 0; k < _texPos.Length; k++)
                {
                    if (_peeled[k]) continue;
                    if ((_texPos[k] - c).sqrMagnitude > r2) continue;
                    _peeled[k] = true;
                    _px[k] = fleshColor;
                    _wPeeled += _weight[k];
                    gained += _weight[k];
                }
            }
            if (gained <= 0f) return 0f;

            _dirty = true;
            // перевод доли в м²: площадь эллипсоида ≈ 4πR² (R — средний радиус в мире)
            Vector3 sc = _body.lossyScale;
            float rad = 0.5f * (sc.x + sc.y + sc.z) / 3f;
            float area = gained / _wTotal * 4f * Mathf.PI * rad * rad;

            _flakeAcc += area;
            while (_flakeAcc >= flakeArea)
            {
                _flakeAcc -= flakeArea;
                SpawnFlake(worldPoint, worldNormal);
            }
            return area;
        }

        void SpawnFlake(Vector3 p, Vector3 n)
        {
            float floor = _renderer != null ? _renderer.bounds.min.y : p.y - 0.05f;
            PeelFlake.Spawn(p + n * 0.004f, n, floor, skinColor * _tint, transform.parent);
        }

        void LateUpdate()
        {
            if (!_dirty || _tex == null) return;
            _dirty = false;
            _tex.SetPixels32(_px);
            _tex.Apply(false);
        }

        void OnDestroy()
        {
            if (_tex != null) Destroy(_tex);
        }
    }
}
