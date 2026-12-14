using Beshbarmak.Core;
using UnityEngine;

namespace Beshbarmak.Interaction
{
    /// Бумажка с рецептом на стене. Чтобы прочитать — подойти и нажать E; закрывается по E / Tab / Esc или если отойти.
    public class RecipeNote : InteractableBase
    {
        /// Рецепт сейчас открыт (HUD рисует текст).
        public static bool Reading { get; private set; }

        const float CloseDistance = 3.2f;
        int _openedFrame;

        static readonly Vector3 WallPos = new Vector3(1.5f, 1.55f, -2.285f);

        /// Создаёт бумажку на передней стене справа от двери (если её ещё нет).
        public static void Spawn()
        {
            if (FindAnyObjectByType<RecipeNote>() != null) return;

            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            g.name = "RecipeNote";
            g.transform.position = WallPos;
            g.transform.localScale = new Vector3(0.42f, 0.58f, 0.012f);
            g.GetComponent<Renderer>().sharedMaterial = Cooking.Mats.Runtime(new Color(0.93f, 0.89f, 0.76f));
            g.AddComponent<RecipeNote>();

            // «строчки текста» на бумаге
            for (int i = 0; i < 7; i++)
            {
                var line = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(line.GetComponent<Collider>());
                line.transform.SetParent(g.transform, false);
                float w = (i == 0) ? 0.55f : 0.78f - (i % 3) * 0.1f;
                line.transform.localPosition = new Vector3(0f, 0.36f - i * 0.1f, 0.7f);
                line.transform.localScale = new Vector3(w, (i == 0) ? 0.06f : 0.035f, 0.3f);
                line.GetComponent<Renderer>().sharedMaterial = Cooking.Mats.Runtime(new Color(0.25f, 0.2f, 0.15f));
            }

            // кнопка-«булавка»
            var pin = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(pin.GetComponent<Collider>());
            pin.transform.SetParent(g.transform, false);
            pin.transform.localPosition = new Vector3(0f, 0.46f, 1.2f);
            pin.transform.localScale = new Vector3(0.05f, 0.04f, 1f);
            pin.GetComponent<Renderer>().sharedMaterial = Cooking.Mats.Runtime(new Color(0.8f, 0.1f, 0.1f));
        }

        void Awake() => prompt = "Прочитать рецепт";

        void OnDisable() => Reading = false;

        public override void Interact(PlayerInteractor interactor)
        {
            Reading = true;
            _openedFrame = Time.frameCount;
        }

        void Update()
        {
            if (!Reading || Time.frameCount == _openedFrame) return;

            var pi = PlayerInteractor.Instance;
            bool far = pi != null && Vector3.Distance(pi.transform.position, transform.position) > CloseDistance;
            if (GameInput.InteractPressed || GameInput.PanelPressed || GameInput.PausePressed || far)
                Reading = false;
        }
    }
}
