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

        static Quaternion SnapRot(Transform s) => Quaternion.Euler(0f, s.eulerAngles.y, 0f);

        public bool TryPlace(Item item, RaycastHit hit, out string fail)
        {
            fail = null;
            if (!Accepts(item)) { fail = "Сюда это не поставить"; return false; }

            if (snaps.Count > 0)
            {
                var s = Nearest(hit.point, out float d);
                if (s != null && d <= snapRadius)
                {
                    if (Busy(s, item)) { fail = "Это место уже занято"; return false; }
                    item.PlaceOn(this, s, s.position, SnapRot(s), s);
                    return true;
                }
                if (snapOnly) { fail = "Ставить нужно на специальное место"; return false; }
            }

            if (hit.normal.y < 0.7f) { fail = "Нужна ровная поверхность"; return false; }
            if (item.WouldOverlapAt(hit.point + Vector3.up * item.restLift, item.RestRotation))
            {
                fail = "Здесь тесно — предметы наложатся. Поставь чуть в сторону.";
                return false;
            }
            item.PlaceOn(this, null, hit.point, item.RestRotation, ItemParent);
            return true;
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
