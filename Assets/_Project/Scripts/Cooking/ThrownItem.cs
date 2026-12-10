using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Брошенный предмет: летит по физике, а когда успокоится — встаёт на стол под собой (если есть) и физика снимается.
    [RequireComponent(typeof(Item))]
    public class ThrownItem : MonoBehaviour
    {
        const float MaxFlight = 6f;

        Item _item;
        Rigidbody _rb;
        Collider[] _cols;
        Collider _ignored;
        float _age;
        float _still;
        Vector3 _start;

        public static void Launch(Item item, Vector3 velocity, Collider ignore)
        {
            var go = item.gameObject;
            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.isKinematic = false;
            rb.mass = 0.6f;
            rb.linearDamping = 0.05f;
            rb.angularDamping = 0.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.linearVelocity = velocity;
            rb.angularVelocity = Random.insideUnitSphere * 4f;

            var t = go.GetComponent<ThrownItem>();
            if (t == null) t = go.AddComponent<ThrownItem>();
            t._item = item;
            t._rb = rb;
            t._cols = go.GetComponentsInChildren<Collider>();
            t._ignored = ignore;
            t._age = 0f;
            t._still = 0f;
            t._start = go.transform.position;
            if (ignore != null) foreach (var c in t._cols) Physics.IgnoreCollision(c, ignore, true);
        }

        void FixedUpdate()
        {
            _age += Time.fixedDeltaTime;
            bool slow = _rb.linearVelocity.sqrMagnitude < 0.0025f && _rb.angularVelocity.sqrMagnitude < 0.04f;
            _still = slow ? _still + Time.fixedDeltaTime : 0f;

            if (transform.position.y < -20f)
            {
                // улетел сквозь пол — вернуть туда, откуда бросили
                _rb.linearVelocity = Vector3.zero;
                transform.position = _start;
            }

            if ((_age > 0.3f && (_still > 0.25f || _rb.IsSleeping())) || _age > MaxFlight)
                Settle();
        }

        /// Предмет снова взяли в руки или поставили — физику убрать без посадки.
        public void Cancel()
        {
            Cleanup();
        }

        void Settle()
        {
            Cleanup();
            _item.Land();
        }

        void Cleanup()
        {
            if (_ignored != null && _cols != null)
                foreach (var c in _cols) if (c != null) Physics.IgnoreCollision(c, _ignored, false);
            if (_rb != null)
            {
                _rb.isKinematic = true;
                Destroy(_rb);
            }
            Destroy(this);
        }
    }
}
