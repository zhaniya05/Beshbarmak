using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Игровые часы и смена дня и ночи. Каждый день начинается в 12:00, а солнце садится всё раньше —
    /// к закату бешбармак должен быть подан, иначе приходит монстр.
    public class DayNightCycle : MonoBehaviour
    {
        public static DayNightCycle Instance { get; private set; }

        public const int MaxDay = 5;
        /// Час заката по дням (1…5). 1 игровой час = SecondsPerHour реальных секунд.
        static readonly float[] Sunsets = { 20f, 19.5f, 19f, 18.5f, 18f };
        public const float StartHour = 12f;
        public const float SecondsPerHour = 90f;

        const string PrefKey = "Besh_Day";

        public static int Day
        {
            get { try { return Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 1), 1, MaxDay); } catch { return 1; } }
            set { PlayerPrefs.SetInt(PrefKey, Mathf.Clamp(value, 1, MaxDay)); PlayerPrefs.Save(); }
        }

        public static float SunsetFor(int day) => Sunsets[Mathf.Clamp(day, 1, MaxDay) - 1];

        public float SunsetHour => SunsetFor(Day);
        public float LimitSeconds => (SunsetHour - StartHour) * SecondsPerHour;
        public float Elapsed { get; private set; }
        public float Hours => StartHour + Elapsed / SecondsPerHour;
        public float TimeLeft => Mathf.Max(0f, LimitSeconds - Elapsed);

        Light _sun, _lamp;
        float _lampBase = 1f, _sunYaw;
        Color _dayAmbient = new Color(0.5f, 0.5f, 0.55f);
        Material _sky;
        bool _fired;

        void Awake()
        {
            Instance = this;
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (l.type == LightType.Directional && _sun == null) _sun = l;
                else if (l.name == "Lamp_Light") _lamp = l;
            }
            if (_sun != null) _sunYaw = _sun.transform.eulerAngles.y;
            if (_lamp != null) _lampBase = _lamp.intensity;

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            if (RenderSettings.skybox != null)
            {
                _sky = new Material(RenderSettings.skybox);
                RenderSettings.skybox = _sky;
            }
        }

        void Update()
        {
            var gd = GameDirector.Instance;
            var phase = gd != null ? gd.Phase : GamePhase.Cooking;

            if (phase != GamePhase.Bitten)
            {
                // после победы герой ложится спать: время бежит быстро до ночи
                float speed = phase == GamePhase.Won ? 25f : 1f;
                float cap = (SunsetHour + 2f - StartHour) * SecondsPerHour;
                Elapsed = Mathf.Min(cap, Elapsed + Time.deltaTime * speed);
            }

            if (!_fired && phase == GamePhase.Cooking && Elapsed >= LimitSeconds)
            {
                _fired = true;
                if (gd != null) gd.TimeUp();
            }

            ApplySky();
        }

        void ApplySky()
        {
            float h = Hours, ss = SunsetHour;
            const float sunrise = 6f;

            float elev, night;
            if (h <= ss)
            {
                elev = 65f * Mathf.Sin(Mathf.PI * Mathf.Clamp01((h - sunrise) / (ss - sunrise)));
                night = 0f;
            }
            else
            {
                night = Mathf.Clamp01((h - ss) / 1.0f);
                elev = -10f * night;
            }

            float dusk = 1f - Mathf.Clamp01(elev / 28f);             // 0 — день, 1 — закат
            float dayK = Mathf.Clamp01(1f - night);

            if (_sun != null)
            {
                _sun.transform.rotation = Quaternion.Euler(Mathf.Max(elev, 1f), _sunYaw, 0f);
                _sun.color = Color.Lerp(new Color(1f, 0.96f, 0.88f), new Color(1f, 0.42f, 0.13f), dusk);
                _sun.intensity = Mathf.Lerp(1.2f, 0.55f, dusk) * dayK;
            }

            Color nightAmb = new Color(0.025f, 0.03f, 0.07f);
            Color duskAmb = new Color(0.32f, 0.2f, 0.18f);
            Color amb = Color.Lerp(_dayAmbient, duskAmb, dusk);
            RenderSettings.ambientLight = Color.Lerp(amb, nightAmb, night);

            if (_lamp != null)
                _lamp.intensity = _lampBase * Mathf.Lerp(0.7f, 1.8f, Mathf.Max(dusk * 0.6f, night));

            if (_sky != null)
            {
                float expo = Mathf.Lerp(1.2f, 0.08f, Mathf.Max(dusk * 0.5f, night));
                if (_sky.HasProperty("_Exposure")) _sky.SetFloat("_Exposure", expo);
                if (_sky.HasProperty("_Tint"))
                    _sky.SetColor("_Tint", Color.Lerp(Color.gray, new Color(0.7f, 0.35f, 0.25f), dusk * (1f - night)));
            }
        }

        /// Отладка: перемотать игровые часы на заданный час (не дальше конца ночи).
        public void DebugSetHour(float hour)
        {
            float cap = (SunsetHour + 2f - StartHour) * SecondsPerHour;
            Elapsed = Mathf.Clamp((hour - StartHour) * SecondsPerHour, 0f, cap);
        }

        public static string FormatHours(float h)
        {
            int total = Mathf.FloorToInt(h * 60f);
            return $"{(total / 60) % 24:00}:{total % 60:00}";
        }
    }

    /// Аналоговые часы на стене. Красная метка — час заката.
    public class WallClock : MonoBehaviour
    {
        public Transform hourPivot;
        public Transform minutePivot;
        public Transform sunsetMarker;
        public float markerRadius = 0.215f;

        void Start()
        {
            var c = DayNightCycle.Instance;
            if (c != null && sunsetMarker != null)
            {
                float a = (c.SunsetHour % 12f) * 30f * Mathf.Deg2Rad;
                sunsetMarker.localPosition = new Vector3(Mathf.Sin(a) * markerRadius, Mathf.Cos(a) * markerRadius, -0.016f);
                sunsetMarker.localRotation = Quaternion.Euler(0f, 0f, -a * Mathf.Rad2Deg);
            }
        }

        void Update()
        {
            var c = DayNightCycle.Instance;
            if (c == null) return;
            float h = c.Hours;
            if (hourPivot != null) hourPivot.localRotation = Quaternion.Euler(0f, 0f, -(h % 12f) * 30f);
            if (minutePivot != null) minutePivot.localRotation = Quaternion.Euler(0f, 0f, -(h % 1f) * 360f);
        }
    }
}
