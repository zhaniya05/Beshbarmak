using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Стружка кожуры: отлетает от картошки, падает на доску, лежит и исчезает. Без коллайдера и физики.
    public class PeelFlake : MonoBehaviour
    {
        const int MaxAlive = 60;
        const float Life = 10f;
        const float FadeTime = 1f;
        static int _alive;

        Vector3 _vel;
        Vector3 _spin;
        float _floor;
        float _age;
        bool _landed;
        Vector3 _scale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _alive = 0;

        public static void Spawn(Vector3 pos, Vector3 normal, float floorY, Color color, Transform parent)
        {
            if (_alive >= MaxAlive) return;

            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.name = "PeelFlake";
            g.GetComponent<Renderer>().sharedMaterial = Mats.Runtime(color);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            g.transform.rotation = Random.rotation;

            var f = g.AddComponent<PeelFlake>();
            f._scale = new Vector3(Random.Range(0.010f, 0.016f), 0.0025f, Random.Range(0.006f, 0.010f));
            g.transform.localScale = f._scale;
            f._vel = normal * Random.Range(0.25f, 0.45f) + Random.insideUnitSphere * 0.15f + Vector3.up * 0.2f;
            f._spin = Random.insideUnitSphere * 720f;
            f._floor = floorY + 0.0015f;
            _alive++;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _age += dt;

            if (!_landed)
            {
                _vel += Physics.gravity * dt;
                transform.position += _vel * dt;
                transform.Rotate(_spin * dt, Space.World);
                if (transform.position.y <= _floor)
                {
                    _landed = true;
                    var p = transform.position;
                    transform.position = new Vector3(p.x, _floor, p.z);
                    transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), Random.Range(-8f, 8f));
                }
            }

            if (_age > Life)
            {
                float k = 1f - (_age - Life) / FadeTime;
                if (k <= 0f) { Destroy(gameObject); return; }
                transform.localScale = _scale * k;
            }
        }

        void OnDestroy() => _alive = Mathf.Max(0, _alive - 1);
    }
}
