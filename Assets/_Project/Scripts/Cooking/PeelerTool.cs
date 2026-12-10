using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Чистилка в руках: пока чистим — лезвие прижато к картошке в точке касания, иначе возвращается в руку.
    [RequireComponent(typeof(Item))]
    public class PeelerTool : MonoBehaviour
    {
        [Tooltip("Точка лезвия в локальных координатах чистилки")]
        public Vector3 bladeTip = new Vector3(0f, 0.01f, 0.052f);
        [Tooltip("Насколько лезвие утоплено в кожуру (м)")]
        public float bite = 0.001f;

        const float HoldOn = 0.15f;   // сек: держим позу между кадрами касания (рывки кадров, край картошки)

        Item _item;
        float _touchTime = -10f;
        Vector3 _targetPos;
        Quaternion _targetRot;

        void Awake() => _item = GetComponent<Item>();

        /// Вызывать каждый кадр, пока лезвие касается поверхности.
        public void Touch(Vector3 point, Vector3 normal, Transform cam)
        {
            Vector3 grip = cam != null
                ? cam.position + cam.right * 0.14f - cam.up * 0.14f + cam.forward * 0.2f
                : point + normal * 0.1f;

            Vector3 fwd = point - grip;
            Vector3 tangent = fwd - Vector3.Dot(fwd, normal) * normal;
            if (tangent.sqrMagnitude < 1e-6f)
                tangent = cam != null ? Vector3.ProjectOnPlane(cam.up, normal) : Vector3.ProjectOnPlane(Vector3.forward, normal);
            tangent.Normalize();

            // ручка смотрит к игроку и чуть приподнята над поверхностью
            Vector3 dir = (tangent - normal * 0.35f).normalized;
            _targetRot = Quaternion.LookRotation(dir, normal);
            _targetPos = point - normal * bite - _targetRot * bladeTip;
            _touchTime = Time.time;
        }

        void LateUpdate()
        {
            if (_item == null || !_item.IsHeld) return;
            float k = 1f - Mathf.Exp(-25f * Time.deltaTime);

            if (Time.time - _touchTime <= HoldOn)
            {
                transform.SetPositionAndRotation(
                    Vector3.Lerp(transform.position, _targetPos, k),
                    Quaternion.Slerp(transform.rotation, _targetRot, k));
            }
            else
            {
                transform.localPosition = Vector3.Lerp(transform.localPosition, _item.holdPos, k);
                transform.localRotation = Quaternion.Slerp(transform.localRotation, Quaternion.Euler(_item.holdEuler), k);
            }
        }
    }
}
