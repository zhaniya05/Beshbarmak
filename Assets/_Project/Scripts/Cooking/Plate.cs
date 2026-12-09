using System.Collections.Generic;
using System.Text;
using Beshbarmak.Interaction;
using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Большая тарелка: сюда накладывают готовый бешбармак. Когда есть тесто, мясо, картофель и лук — подаём монстру.
    public class Plate : Item, IItemReceiver
    {
        public readonly List<Item> Contents = new List<Item>();
        Transform _root;
        bool _served;

        protected override void Awake()
        {
            base.Awake();
            _root = new GameObject("Contents").transform;
            _root.SetParent(transform, false);
            _root.localPosition = new Vector3(0f, 0.017f, 0f);
        }

        public string ReceivePrompt(Item held)
        {
            if (_served) return null;
            if (held is Ingredient ing) return "Положить на тарелку: " + ing.displayName;
            if (held is Dough d && d.IsCut) return "Положить на тарелку: тесто";
            return null;
        }

        public void Receive(Item held, PlayerInteractor who)
        {
            who.ClearHeld();
            held.ReleaseSurface();
            held.IsContained = true;
            held.SetCollidersEnabled(false);
            held.transform.SetParent(_root, false);
            held.transform.localRotation = Quaternion.identity;

            int potatoes = 0;
            foreach (var c in Contents) if (c is Ingredient i && i.type == IngredientType.Potato) potatoes++;

            if (held is Dough)
            {
                held.transform.localScale = held.BaseScale * 0.5f;
                held.transform.localPosition = Vector3.zero;
            }
            else if (held is Ingredient ing)
            {
                held.transform.localScale = held.BaseScale * 0.85f;
                switch (ing.type)
                {
                    case IngredientType.Meat:
                        held.transform.localPosition = new Vector3(0f, 0.02f + held.restLift * 0.85f, 0.03f); break;
                    case IngredientType.Potato:
                        held.transform.localPosition = new Vector3(potatoes == 0 ? -0.08f : 0.08f, 0.02f + held.restLift * 0.85f, -0.07f); break;
                    default:
                        held.transform.localPosition = new Vector3(0f, 0.025f + held.restLift * 0.85f, 0.09f); break;
                }
            }
            Contents.Add(held);
        }

        bool Has(IngredientType t)
        {
            foreach (var c in Contents) if (c is Ingredient i && i.type == t) return true;
            return false;
        }
        bool HasDough()
        {
            foreach (var c in Contents) if (c is Dough) return true;
            return false;
        }

        void Update()
        {
            if (_served) return;
            if (HasDough() && Has(IngredientType.Meat) && Has(IngredientType.Potato) && Has(IngredientType.Onion))
            {
                _served = true;
                if (GameDirector.Instance != null) GameDirector.Instance.Serve(this);
            }
        }

        public override string Info
        {
            get
            {
                var sb = new StringBuilder("Большая тарелка");
                if (Contents.Count == 0) { sb.Append(": пусто. Нужны тесто, мясо, картофель и лук."); return sb.ToString(); }
                sb.Append(":");
                foreach (var c in Contents) sb.Append("\n • ").Append(c.Info);
                return sb.ToString();
            }
        }
    }
}
