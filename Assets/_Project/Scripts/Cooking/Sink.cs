using Beshbarmak.Interaction;
using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Раковина: кран включается по E; кастрюля в чаше сама набирает воду; половником можно зачерпнуть воды.
    public class Sink : MonoBehaviour, IItemReceiver
    {
        public GameObject stream;
        public bool Running { get; private set; }

        void Awake() => Apply();

        public void Toggle()
        {
            Running = !Running;
            Apply();
        }

        void Apply()
        {
            if (stream != null) stream.SetActive(Running);
        }

        public string ReceivePrompt(Item held)
        {
            if (held is Ladle l)
            {
                if (l.Amount > 0.001f) return "Вылить из половника";
                return Running ? "Набрать воды половником" : null;
            }
            return null;
        }

        public void Receive(Item held, PlayerInteractor who)
        {
            if (held is Ladle l)
            {
                if (l.Amount > 0.001f) l.Empty();
                else l.Fill(l.capacity, 0f, 0f, 15f);
            }
        }
    }

    /// Гнездо в раковине (под краном).
    public class SinkSlot : MonoBehaviour
    {
        public Sink sink;
    }

    public class Tap : InteractableBase
    {
        public Sink sink;

        // Крупный невидимый коллайдер вокруг крана, чтобы в него было легко попасть.
        void Awake()
        {
            var bc = gameObject.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 1.4f, 0.2f);
            bc.size = new Vector3(0.3f, 0.5f, 0.45f);
        }

        public override string Prompt => sink != null && sink.Running ? "Выключить воду" : "Включить воду";

        public override void Interact(PlayerInteractor interactor)
        {
            if (sink == null) return;
            sink.Toggle();
            Say.Show(sink.Running ? "Вода течёт" : "Вода выключена", 1.5f);
        }
    }
}
