using Beshbarmak.Interaction;
using UnityEngine;

namespace Beshbarmak.Cooking
{
    /// Половник: набирает воду/бульон (0,12 л ≈ 0,5 стакана), переливает, даёт попробовать на соль.
    public class Ladle : Item
    {
        public float capacity = 0.12f;
        public float Amount { get; private set; }
        public float SaltG { get; private set; }
        public float PepperG { get; private set; }
        public float Temp { get; private set; } = 20f;

        public void Fill(float amount, float salt, float pepper, float temp)
        {
            Amount = amount; SaltG = salt; PepperG = pepper; Temp = temp;
        }

        public void Empty()
        {
            Amount = 0f; SaltG = 0f; PepperG = 0f;
        }

        public override string Info => Amount > 0.001f
            ? $"Половник: {Amount * 1000f:0} мл, {Temp:0}°C"
            : "Половник пуст";

        public override string HeldUseHint => Amount > 0.001f ? "Попробовать (ЛКМ)" : null;

        public override bool OnHeldUse(PlayerInteractor who, bool pressed, float dt)
        {
            if (!pressed || Amount <= 0.001f) return false;

            float conc = SaltG / Amount;     // г/л
            string s;
            if (conc < 2.5f) s = "Почти пресно — соли нет.";
            else if (conc < CookingRules.SaltMeatMin - 1.5f) s = "Недосолено. Нужно ещё соли.";
            else if (conc < CookingRules.SaltMeatMin) s = "Чуть недосолено.";
            else if (conc <= CookingRules.SaltMeatMax) s = "Солёность в самый раз!";
            else if (conc <= CookingRules.SaltMeatMax + 3f) s = "Пересолено, чуть-чуть.";
            else s = "Пересолено! Очень солёно.";

            if (PepperG / Amount > 0.4f) s += " Чувствуется перец.";
            if (Temp > 70f) s = "Горячо! " + s;

            // отпили глоток
            float sip = Mathf.Min(0.015f, Amount);
            float frac = sip / Amount;
            SaltG -= SaltG * frac; PepperG -= PepperG * frac; Amount -= sip;

            who.ShowMessage("Пробуешь бульон: " + s, 3.5f);
            return true;
        }
    }
}
