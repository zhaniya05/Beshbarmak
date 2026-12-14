using Beshbarmak.Cooking;
using Beshbarmak.Core;
using Beshbarmak.UI;
using UnityEngine;

namespace Beshbarmak.Interaction
{
    /// Луч из камеры: E — взять / положить / налить / включить, ЛКМ — действие инструментом (держать), F — резать/достать, R — повернуть.
    public class PlayerInteractor : MonoBehaviour
    {
        public static PlayerInteractor Instance { get; private set; }

        [SerializeField] private Camera playerCamera;
        [SerializeField] private float interactDistance = 2.5f;
        [SerializeField] private LayerMask interactMask = ~0;
        [SerializeField] private InteractionUI ui;
        [SerializeField] private Transform holdPoint;
        [SerializeField] private bool drawDebugRay = true;
        [Tooltip("Скорость броска (G), м/с")]
        [SerializeField] private float throwSpeed = 4.5f;

        private IInteractable _current;
        private string _lastPrompt;

        public InteractionUI UI => ui;
        public IInteractable Current => _current;
        public Camera PlayerCamera => playerCamera;

        /// Предмет в руках.
        public Item Held { get; private set; }

        // Данные для HUD
        public string TargetInfo { get; private set; }
        public string UseHint { get; private set; }
        public string AltHint { get; private set; }

        private void Awake()
        {
            Instance = this;
            if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
            if (ui == null)
            {
#if UNITY_2023_1_OR_NEWER
                ui = FindAnyObjectByType<InteractionUI>();
#else
                ui = FindObjectOfType<InteractionUI>();
#endif
            }
            if (holdPoint == null && playerCamera != null)
            {
                var g = new GameObject("HoldPoint");
                g.transform.SetParent(playerCamera.transform, false);
                holdPoint = g.transform;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            bool blocked = Beshbarmak.UI.MenuUI.IsOpen || RecipeNote.Reading || (GameDirector.Instance != null && GameDirector.Instance.InputBlocked);
            bool active = !blocked;

            RaycastHit hit = default;
            bool precise = false;
            bool has = active && CastRay(out hit, out precise);

            IInteractable inter = null;
            IItemReceiver recv = null;
            IUseTarget use = null;
            PlacementSurface surf = null;
            Item hitItem = null;

            if (has)
            {
                var c = hit.collider;
                inter = c.GetComponentInParent<IInteractable>();
                recv = c.GetComponentInParent<IItemReceiver>();
                use = c.GetComponentInParent<IUseTarget>();
                surf = c.GetComponentInParent<PlacementSurface>();
                hitItem = c.GetComponentInParent<Item>();
            }

            // Куда поставить предмет из рук: луч проходит сквозь другие предметы до стола под ними.
            PlacementSurface placeSurf = null;
            RaycastHit placeHit = default;
            bool canPlace = active && Held != null && Held.placeable && FindPlacement(out placeSurf, out placeHit);
            // «толстый» луч нашёл ёмкость, а точный ушёл мимо (в стол у края миски): если прицел почти на ней — это она
            bool nearTarget = has && !precise && canPlace
                              && (hit.collider.bounds.ClosestPoint(placeHit.point) - placeHit.point).sqrMagnitude < 0.2f * 0.2f;
            bool wantsReceiver = recv != null && Held != null && recv.ReceivePrompt(Held) != null;
            if (canPlace && !precise && !(nearTarget && wantsReceiver))
            {
                // «толстый» луч зацепил соседний предмет, а прицел — на столе: ставим, а не кладём в соседа
                recv = null;
                if (inter is Item) inter = null;
            }

            // ---------- подсказки ----------
            string eHint = null;
            if (Held == null)
            {
                if (inter != null && inter.CanInteract) eHint = inter.Prompt;
            }
            else
            {
                if (recv != null) eHint = recv.ReceivePrompt(Held);
                if (eHint == null && inter != null && !(inter is Item) && inter.CanInteract) eHint = inter.Prompt;
                if (eHint == null && canPlace)
                    eHint = "Поставить: " + Held.displayName;
            }

            string useHint = null, altHint = null;
            if (use != null)
            {
                useHint = use.UseHint(Held);
                altHint = use.AltHint(Held);
            }
            if (useHint == null && Held != null) useHint = Held.HeldUseHint;

            UseHint = useHint;
            AltHint = altHint;
            TargetInfo = hitItem != null && !hitItem.IsHeld ? hitItem.Info : null;

            _current = inter;
            if (eHint != _lastPrompt)
            {
                _lastPrompt = eHint;
                if (ui != null) ui.SetFocus(eHint);
            }

            UpdateCutGuide(active && has ? use as ICutPreview : null, hit);

            if (!active) return;

            // ---------- действия ----------
            if (GameInput.InteractPressed && (has || canPlace))
                HandleInteract(inter, recv, canPlace ? placeSurf : null, placeHit);

            if (GameInput.ThrowPressed && Held != null)
                ThrowHeld();

            if (GameInput.UseHeld)
            {
                if (has && use != null && useHint != null && use.UseHint(Held) != null)
                    use.Use(Held, hit, dt, GameInput.UsePressed, this);
                else if (Held != null)
                    Held.OnHeldUse(this, GameInput.UsePressed, dt);
            }

            if (GameInput.AltPressed && has && use != null && altHint != null)
                use.Alt(Held, hit, this);

            if (GameInput.RotatePressed && has && hitItem != null && !hitItem.IsHeld && !hitItem.IsContained)
                hitItem.Rotate();
        }

        /// Первый стол/доска вдоль луча прицела; другие предметы луч пропускает, стены и прочее — останавливают.
        private bool FindPlacement(out PlacementSurface surf, out RaycastHit surfHit)
        {
            surf = null;
            surfHit = default;
            if (playerCamera == null) return false;
            Transform camT = playerCamera.transform;
            var hits = Physics.RaycastAll(camT.position, camT.forward, interactDistance, interactMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (var h in hits)
            {
                var c = h.collider;
                if (c.GetComponentInParent<CharacterController>() != null) continue;
                var s = c.GetComponentInParent<PlacementSurface>();
                var it = c.GetComponentInParent<Item>();
                if (it != null && (s == null || it.gameObject != s.gameObject)) continue;   // соседний предмет — сквозь него
                if (s == null) return false;                                                 // стена, мебель без места
                if (!s.Accepts(Held)) return false;
                if (!s.snapOnly && h.normal.y < 0.7f) return false;                          // бок стола
                surf = s;
                surfHit = h;
                return true;
            }
            return false;
        }

        // ---------- линия, где пройдёт нож ----------
        Transform _cutGuide;
        Renderer _cutGuideR;
        Material _guideOk, _guideBad;

        private void UpdateCutGuide(ICutPreview cut, RaycastHit hit)
        {
            Vector3 a = default, b = default;
            bool ok = false;
            bool show = cut != null && Held != null && playerCamera != null
                        && cut.CutLine(Held, hit, playerCamera.transform, out a, out b, out ok);
            if (!show)
            {
                if (_cutGuide != null && _cutGuide.gameObject.activeSelf) _cutGuide.gameObject.SetActive(false);
                return;
            }
            if (_cutGuide == null)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = "CutGuide";
                Destroy(g.GetComponent<Collider>());
                _cutGuide = g.transform;
                _cutGuideR = g.GetComponent<Renderer>();
                _guideOk = Mats.Runtime(new Color(0.15f, 0.9f, 0.2f));
                _guideBad = Mats.Runtime(new Color(0.95f, 0.15f, 0.1f));
            }
            _cutGuide.gameObject.SetActive(true);
            Vector3 d = b - a;
            _cutGuide.position = (a + b) * 0.5f;
            _cutGuide.rotation = Quaternion.LookRotation(d.sqrMagnitude > 1e-8f ? d : Vector3.forward, Vector3.up);
            _cutGuide.localScale = new Vector3(0.003f, 0.002f, d.magnitude);
            _cutGuideR.sharedMaterial = ok ? _guideOk : _guideBad;
        }

        private void ThrowHeld()
        {
            var item = Held;
            Transform camT = playerCamera != null ? playerCamera.transform : transform;
            var cc = GetComponentInParent<CharacterController>();
            Vector3 v = camT.forward * throwSpeed + Vector3.up * 1.2f;
            if (cc != null) v += cc.velocity;
            if (!item.Throw(v, cc))
            {
                ShowMessage("Это нельзя бросить.", 1.5f);
                return;
            }
            Held = null;
        }

        private void HandleInteract(IInteractable inter, IItemReceiver recv, PlacementSurface surf, RaycastHit surfHit)
        {
            if (Held == null)
            {
                if (inter != null && inter.CanInteract) inter.Interact(this);
                return;
            }

            if (recv != null && recv.ReceivePrompt(Held) != null)
            {
                recv.Receive(Held, this);
                return;
            }

            if (inter != null && !(inter is Item) && inter.CanInteract)
            {
                inter.Interact(this);
                return;
            }

            if (surf != null)
            {
                var h = Held;
                if (surf.TryPlace(h, surfHit, out string fail)) Held = null;
                else ShowMessage(fail);
                return;
            }

            ShowMessage("Сюда нельзя ничего поставить.", 1.5f);
        }

        // ---------- руки ----------

        public bool TryPick(Item item)
        {
            if (Held != null)
            {
                ShowMessage("Руки заняты.", 1.5f);
                return false;
            }
            Held = item;
            item.OnPicked(holdPoint);
            return true;
        }

        public void ClearHeld() => Held = null;

        /// precise = попали точным лучом (а не «толстым» лучом-помощником).
        private bool CastRay(out RaycastHit hit, out bool precise)
        {
            hit = default;
            precise = false;
            if (playerCamera == null) return false;

            Transform camT = playerCamera.transform;
            var ray = new Ray(camT.position, camT.forward);

            if (drawDebugRay)
                Debug.DrawRay(ray.origin, ray.direction * interactDistance, Color.yellow);

            bool hitRay = Physics.Raycast(ray, out hit, interactDistance, interactMask, QueryTriggerInteraction.Ignore);
            precise = hitRay;
            if (hitRay && IsUseful(hit.collider)) return true;

            if (Physics.SphereCast(ray, 0.08f, out var fat, interactDistance, interactMask, QueryTriggerInteraction.Ignore)
                && IsUseful(fat.collider))
            {
                hit = fat;
                precise = false;
                return true;
            }
            return hitRay;
        }

        private static bool IsUseful(Collider c)
        {
            return c.GetComponentInParent<IInteractable>() != null
                || c.GetComponentInParent<IItemReceiver>() != null
                || c.GetComponentInParent<IUseTarget>() != null;
        }

        public void ShowMessage(string text, float duration = 3f)
        {
            if (ui != null) ui.ShowMessage(text, duration);
            else Debug.Log(text);
        }
    }
}
