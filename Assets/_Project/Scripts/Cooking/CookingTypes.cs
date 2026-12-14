using Beshbarmak.Interaction;
using UnityEngine;

namespace Beshbarmak.Cooking
{
    public enum ItemKind
    {
        Pot, SmallPot, Meat, Potato, Onion, Dough,
        KnifeMeat, KnifeVeg, KnifeDough, Peeler, RollingPin,
        Bowl, Lid, Ladle, Plate, Board,
        Salt, Pepper, Flour, Eggs, Oil
    }

    /// Куда можно положить / налить / вставить предмет из рук (клавиша E с предметом в руках).
    public interface IItemReceiver
    {
        /// null — принять нельзя.
        string ReceivePrompt(Item held);
        void Receive(Item held, PlayerInteractor who);
    }

    /// Действия по ЛКМ (держать) и F (нажать).
    /// Предмет, который можно резать: показывает, где пройдёт нож (линия в мире от a до b; ok=false — сюда резать нельзя).
    public interface ICutPreview
    {
        bool CutLine(Item held, RaycastHit hit, Transform cam, out Vector3 a, out Vector3 b, out bool ok);
    }

    public interface IUseTarget
    {
        string UseHint(Item held);
        void Use(Item held, RaycastHit hit, float dt, bool pressed, PlayerInteractor who);
        string AltHint(Item held);
        void Alt(Item held, RaycastHit hit, PlayerInteractor who);
    }

    /// То, что варится в кастрюле.
    public interface ICookable
    {
        void Cook(float dt, Pot pot);
    }

    public static class Say
    {
        public static void Show(string text, float seconds = 3.5f)
        {
            if (PlayerInteractor.Instance != null) PlayerInteractor.Instance.ShowMessage(text, seconds);
            else Debug.Log(text);
        }
    }

    /// Все числа баланса в одном месте. Время — в секундах игрового времени.
    public static class CookingRules
    {
        // ---------- Кастрюля ----------
        public const float BigPotCapacity = 3.5f;
        public const float SmallPotCapacity = 1.2f;
        public const float TapFlow = 0.25f;            // л/с
        public const float PowerLow = 1.6f;
        public const float PowerHigh = 7.0f;

        // ---------- Мясо ----------
        public const float WaterMin = 1.6f;            // л воды к моменту закипания
        public const float WaterMax = 2.6f;
        public const float MeatDone = 80f;             // сек кипения до готовности
        public const float MeatOver = 112f;            // после — переварено
        public const float ToughMax = 20f;             // сек на сильном огне при кипении
        public const float SaltMeatMin = 7f;           // г соли на литр бульона
        public const float SaltMeatMax = 13f;

        // ---------- Картофель ----------
        public const float PotatoAddMin = 0.60f;       // доля готовности мяса при закладке (~3/4)
        public const float PotatoAddMax = 0.90f;
        public const float PotatoDone = 20f;
        public const float PotatoOver = 42f;

        // ---------- Лук ----------
        public const float OnionDone = 15f;
        public const float OnionOver = 38f;
        public const float SaltOnionMin = 5f;
        public const float SaltOnionMax = 15f;
        public const float PepperOnionMin = 0.4f;      // г перца на литр
        public const float PepperOnionMax = 4f;

        // ---------- Тесто (по рецепту povar.ru) ----------
        public const float FlourMin = 1.9f;            // стаканов (рецепт: 2–2,5)
        public const float FlourMax = 2.6f;
        public const float DoughWaterMin = 0.4f;       // стакана воды/бульона (рецепт: 0,5)
        public const float DoughWaterMax = 0.6f;
        public const float DoughSaltMin = 3f;          // г (рецепт: 3/4 ч.л. ≈ 4,5 г)
        public const float DoughSaltMax = 6.5f;
        public const int DoughEggs = 2;
        public const float CupLiters = 0.25f;
        public const float KneadMin = 20f;
        public const float KneadMax = 40f;
        public const float RestNeeded = 15f;
        public const float RollMin = 0.0015f;          // м, тоньше — рвётся
        public const float RollMax = 0.0045f;          // м, толще — сырое
        public const float DoughDone = 14f;
        public const float DoughOver = 36f;

        // ---------- Нарезка (размер куска вдоль разреза, м) ----------
        public const float PotatoPieceMin = 0.028f, PotatoPieceMax = 0.063f;
        public const float OnionPieceMin = 0.006f, OnionPieceMax = 0.028f;
        public const float MeatPieceMin = 0.035f, MeatPieceMax = 0.085f;
        public const float DoughPieceMin = 0.03f, DoughPieceMax = 0.09f;
        public const float PiecesOkFraction = 0.6f;

        public const float SkinLeftMax = 0.12f;        // допустимо оставить кожуры
    }
}
