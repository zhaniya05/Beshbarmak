using Beshbarmak.Interaction;
using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Любой предмет, который можно взять в руки и поставить.
    public class Item : InteractableBase
    {
        [Header("Item")]
        public ItemKind kind;
        public string displayName = "Предмет";
        public Vector3 holdPos = new Vector3(0.24f, -0.28f, 0.6f);
        public Vector3 holdEuler;
        [Tooltip("Насколько точка опоры предмета выше его низа (для предметов с центром-пивотом)")]
        public float restLift;
        public bool placeable = true;
        [Tooltip("Для дозаторов: г/с (соль, перец) или стаканов/с (мука)")]
        public float pourRate;
        [Tooltip("Для коробки яиц: сколько осталось (-1 = бесконечно)")]
        public int charges = -1;

        public bool IsHeld { get; private set; }
        public bool IsContained { get; set; }
        public PlacementSurface Surface { get; private set; }
        public Transform Snap { get; private set; }
        public Quaternion RestRotation { get; private set; } = Quaternion.identity;
        public Vector3 BaseScale { get; private set; } = Vector3.one;

        Collider[] _cols;

        public override string Prompt => "Взять: " + displayName;
        public override bool CanInteract => base.CanInteract && !IsHeld && !IsContained;

        /// Строка состояния для HUD, когда смотрим на предмет / держим его.
        public virtual string Info => null;
        /// Подсказка по ЛКМ, когда предмет в руках и целиться не во что (например, попробовать с половника).
        public virtual string HeldUseHint => null;
        public virtual bool OnHeldUse(PlayerInteractor who, bool pressed, float dt) => false;

        protected virtual void OnPickedUp() { }
        protected virtual void OnPlacedDown() { }

        protected virtual void Awake()
        {
            _cols = GetComponentsInChildren<Collider>(true);
            BaseScale = transform.localScale;
            RestRotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        }

        protected virtual void Start()
        {
            if (!IsHeld && !IsContained && Surface == null) AutoSnap();
        }

        void AutoSnap()
        {
            SetCollidersEnabled(false);
            var hits = Physics.RaycastAll(transform.position + Vector3.up * 0.5f, Vector3.down, 3f, ~0,
                QueryTriggerInteraction.Ignore);
            SetCollidersEnabled(true);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            foreach (var h in hits)
            {
                var s = h.collider.GetComponentInParent<PlacementSurface>();
                if (s == null) continue;
                var other = h.collider.GetComponentInParent<Item>();
                if (other != null && other != this && other.gameObject != s.gameObject) continue;
                s.Adopt(this, h.point);
                return;
            }
        }

        public override void Interact(PlayerInteractor who) => who.TryPick(this);

        /// Габарит предмета в его локальных координатах — по всем видимым мешам (а не по одному коллайдеру):
        /// так учитываются ручки кастрюли, лезвие ножа, крышка, нарезанные куски.
        public bool LocalBounds(out Bounds b)
        {
            b = default;
            bool any = false;
            Matrix4x4 toLocal = transform.worldToLocalMatrix;
            foreach (var mr in GetComponentsInChildren<MeshRenderer>())
            {
                if (!mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Matrix4x4 m = toLocal * mr.transform.localToWorldMatrix;
                Bounds mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 c = mb.center + Vector3.Scale(mb.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 p = m.MultiplyPoint3x4(c);
                    if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                    else b.Encapsulate(p);
                }
            }
            return any;
        }

        /// Налезет ли предмет на другие предметы/стены, если поставить его сюда.
        /// onto — поверхность, на которую ставим (её собственные коллайдеры не мешают);
        /// itemsOnly — проверять только другие предметы (для слотов: конфорки, доска).
        public bool WouldOverlapAt(Vector3 pos, Quaternion rot, PlacementSurface onto = null, bool itemsOnly = false)
        {
            if (!LocalBounds(out var lb)) return false;
            Vector3 sc = BaseScale;
            sc = new Vector3(Mathf.Abs(sc.x), Mathf.Abs(sc.y), Mathf.Abs(sc.z));
            Vector3 half = Vector3.Scale(lb.extents, sc);
            const float tol = 0.006f;   // допускаем касание вплотную
            half = new Vector3(Mathf.Max(0.004f, half.x - tol), Mathf.Max(0.003f, half.y - tol), Mathf.Max(0.004f, half.z - tol));
            Vector3 center = pos + rot * Vector3.Scale(lb.center, sc) + Vector3.up * 0.008f;

            foreach (var c in Physics.OverlapBox(center, half, rot, ~0, QueryTriggerInteraction.Ignore))
            {
                if (c.transform.IsChildOf(transform)) continue;
                if (c.GetComponentInParent<CharacterController>() != null) continue;
                var it = c.GetComponentInParent<Item>();
                if (it != null && (it.IsHeld || it.IsContained)) continue;
                bool isSurfaceItself = onto != null && c.GetComponentInParent<PlacementSurface>() == onto
                                       && (it == null || it.gameObject == onto.gameObject);
                if (isSurfaceItself) continue;
                if (itemsOnly && it == null) continue;
                return true;
            }
            return false;
        }

        public void SetCollidersEnabled(bool on)
        {
            if (_cols == null) return;
            foreach (var c in _cols) if (c != null) c.enabled = on;
        }

        public void OnPicked(Transform hand)
        {
            var thrown = GetComponent<ThrownItem>();
            if (thrown != null) thrown.Cancel();
            ReleaseSurface();
            IsHeld = true;
            IsContained = false;
            SetCollidersEnabled(false);
            transform.SetParent(hand, false);
            transform.localPosition = holdPos;
            transform.localRotation = Quaternion.Euler(holdEuler);
            transform.localScale = BaseScale;
            OnPickedUp();
        }

        public void ReleaseSurface()
        {
            if (Surface != null) Surface.Release(this);
            Surface = null;
            Snap = null;
        }

        public void PlaceOn(PlacementSurface s, Transform snap, Vector3 point, Quaternion rot, Transform parent)
        {
            ReleaseSurface();
            IsHeld = false;
            IsContained = false;
            Surface = s;
            Snap = snap;
            if (s != null) s.Occupy(snap, this);
            transform.SetParent(parent, true);
            transform.position = point + Vector3.up * restLift;
            transform.rotation = rot;
            transform.localScale = BaseScale;
            SetCollidersEnabled(true);
            OnPlacedDown();
        }

        /// Предмет уже стоит на поверхности в сцене — просто запоминаем её.
        public void Adopt(PlacementSurface s, Transform parent)
        {
            Surface = s;
            transform.SetParent(parent, true);
            OnPlacedDown();
        }

        public virtual void Rotate() => transform.Rotate(0f, 90f, 0f, Space.World);

        // ------------------------------------------------------------------ бросок

        /// Бросить из рук. false — у предмета нет коллайдера, он бы провалился сквозь пол.
        public bool Throw(Vector3 velocity, Collider ignore)
        {
            if (_cols == null || _cols.Length == 0) return false;
            IsHeld = false;
            IsContained = false;
            transform.SetParent(null, true);
            transform.localScale = BaseScale;
            SetCollidersEnabled(true);
            ThrownItem.Launch(this, velocity, ignore);
            return true;
        }

        /// Брошенный предмет успокоился: если под ним стол — встать на него ровно, иначе лежать как упал.
        public void Land()
        {
            SetCollidersEnabled(false);
            var hits = Physics.RaycastAll(transform.position + Vector3.up * 0.3f, Vector3.down, 1f, ~0,
                QueryTriggerInteraction.Ignore);
            SetCollidersEnabled(true);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            foreach (var h in hits)
            {
                if (h.collider.GetComponentInParent<CharacterController>() != null) continue;
                var s = h.collider.GetComponentInParent<PlacementSurface>();
                var other = h.collider.GetComponentInParent<Item>();
                if (other != null && (s == null || other.gameObject != s.gameObject)) continue;
                if (s == null) return;   // пол или мебель без места — лежит как лежит
                RestRotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
                SetCollidersEnabled(false);   // не мешать себе же при проверке «тесно»
                s.TryPlaceAt(this, h.point, h.normal, out _);   // не вышло (тесно) — остаётся лежать как упал
                SetCollidersEnabled(true);
                return;
            }
        }
    }
}
