using System.Collections.Generic;
using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Поверхность, на которую можно ставить предметы (стол, столешница, конфорки, раковина, доска).
    public class PlacementSurface : MonoBehaviour
    {
        [Tooltip("Куда вешать поставленные предметы, если сам объект масштабирован")]
        public Transform parentOverride;
        public List<Transform> snaps = new List<Transform>();
        public bool snapOnly;
        public float snapRadius = 0.3f;
        public bool isBoard;
        [Tooltip("Пусто = принимает всё")]
        public ItemKind[] accepts;

        readonly Dictionary<Transform, Item> _occ = new Dictionary<Transform, Item>();

        public Transform ItemParent => parentOverride != null ? parentOverride : transform;

        public bool Accepts(Item i)
        {
            if (accepts == null || accepts.Length == 0) return true;
            foreach (var k in accepts) if (k == i.kind) return true;
            return false;
        }

        Transform Nearest(Vector3 p, out float dist)
        {
            Transform best = null;
            dist = float.MaxValue;
            foreach (var s in snaps)
            {
                if (s == null) continue;
                float d = Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(s.position.x, 0, s.position.z));
                if (d < dist) { dist = d; best = s; }
            }
            return best;
        }

        bool Busy(Transform snap, Item except)
        {
            return _occ.TryGetValue(snap, out var o) && o != null && o != except && o.Snap == snap;
        }

        /// Ближайшее свободное место-слот в радиусе (занятые пропускаем).
        Transform NearestFree(Vector3 p, Item item, out bool anyInRange)
        {
            Transform best = null;
            float bestD = float.MaxValue;
            anyInRange = false;
            foreach (var s in snaps)
            {
                if (s == null) continue;
                float d = Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(s.position.x, 0, s.position.z));
                if (d > snapRadius) continue;
                anyInRange = true;
                if (Busy(s, item) || d >= bestD) continue;
                // слот свободен, но рядом может стоять что-то большое (кастрюля, доска) — не ставим «внутрь» него
                if (item.WouldOverlapAt(s.position + Vector3.up * item.restLift, SnapRot(s), this, true)) continue;
                bestD = d;
                best = s;
            }
            return best;
        }

        static Quaternion SnapRot(Transform s) => Quaternion.Euler(0f, s.eulerAngles.y, 0f);

        /// Точка на верхней грани именно этой поверхности под (x, z)? Не даёт «съехать» на пол или соседний стол.
        bool TopAt(Vector3 p, float expectY, out Vector3 top)
        {
            top = default;
            var hits = Physics.RaycastAll(new Vector3(p.x, expectY + 0.3f, p.z), Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            bool found = false;
            foreach (var h in hits)
            {
                if (h.collider.GetComponentInParent<PlacementSurface>() != this) continue;
                var other = h.collider.GetComponentInParent<Item>();
                if (other != null && other.gameObject != gameObject) continue;
                if (h.normal.y < 0.7f || h.distance >= best) continue;
                best = h.distance;
                top = h.point;
                found = true;
            }
            return found && Mathf.Abs(top.y - expectY) < 0.03f;
        }

        public bool TryPlace(Item item, RaycastHit hit, out string fail) => TryPlaceAt(item, hit.point, hit.normal, out fail);

        /// Ставит предмет в точку; если там тесно — ищет ближайшее свободное место рядом на этой же поверхности.
        public bool TryPlaceAt(Item item, Vector3 point, Vector3 normal, out string fail)
        {
            fail = null;
            if (!Accepts(item)) { fail = "Сюда это не поставить"; return false; }

            if (snaps.Count > 0)
            {
                var s = NearestFree(point, item, out bool inRange);
                if (s != null)
                {
                    item.PlaceOn(this, s, s.position, SnapRot(s), s);
                    return true;
                }
                if (inRange && snapOnly) { fail = "Все места заняты"; return false; }
                if (snapOnly) { fail = "Ставить нужно на специальное место"; return false; }
            }

            if (normal.y < 0.7f) { fail = "Нужна ровная поверхность"; return false; }
            var rot = item.RestRotation;
            if (FindFreeSpot(item, point, rot, out var spot))
            {
                item.PlaceOn(this, null, spot, rot, ItemParent);
                return true;
            }
            fail = "Здесь тесно — некуда поставить.";
            return false;
        }

        bool FindFreeSpot(Item item, Vector3 point, Quaternion rot, out Vector3 spot)
        {
            spot = point;
            if (!item.WouldOverlapAt(point + Vector3.up * item.restLift, rot, this)) return true;

            // кольца вокруг точки прицела: 12 направлений, шаг 2.5 см, до 20 см
            for (float r = 0.025f; r <= 0.2f + 1e-4f; r += 0.025f)
            for (int a = 0; a < 12; a++)
            {
                float ang = a * Mathf.PI / 6f + r * 7f;   // сдвиг фазы между кольцами
                var p = point + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * r;
                if (!TopAt(p, point.y, out var top)) continue;
                if (item.WouldOverlapAt(top + Vector3.up * item.restLift, rot, this)) continue;
                spot = top;
                return true;
            }
            return false;
        }

        /// Начальная расстановка предметов из сцены.
        public void Adopt(Item item, Vector3 point)
        {
            if (snaps.Count > 0)
            {
                var s = Nearest(point, out float d);
                if (s != null && d <= snapRadius && !Busy(s, item) && Accepts(item))
                {
                    item.PlaceOn(this, s, s.position, SnapRot(s), s);
                    return;
                }
            }
            item.Adopt(this, ItemParent);
            item.transform.position = new Vector3(item.transform.position.x, point.y + item.restLift, item.transform.position.z);
        }

        public void Occupy(Transform snap, Item item)
        {
            if (snap != null) _occ[snap] = item;
        }

        public void Release(Item item)
        {
            var keys = new List<Transform>();
            foreach (var kv in _occ) if (kv.Value == item) keys.Add(kv.Key);
            foreach (var k in keys) _occ.Remove(k);
        }
    }
}
