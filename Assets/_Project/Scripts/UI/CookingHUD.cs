using Beshbarmak.Cooking;
using Beshbarmak.Core;
using Beshbarmak.Interaction;
using UnityEngine;

namespace Beshbarmak.UI
{
    /// Простой HUD на OnGUI: что в руках, подсказки ЛКМ/F, информация о предмете, условия дня (Tab), рецепт со стены, итог.
    public class CookingHUD : MonoBehaviour
    {
        bool _showRecipe;
        float _tab; // 0 = панель спрятана, 1 = выдвинута
        GUIStyle _label, _title, _box, _big, _paper;
        Texture2D _bg;

        const string Recipe =
@"<b><size=26>БЕШБАРМАК — рецепт</size></b>

<b>1. Мясо.</b> Положи сырое мясо в большую кастрюлю (E), набери воды ~2 л в раковине (около 2/3 кастрюли), поставь на плиту и включи сильный огонь. Как закипит — убавь до слабого. Посоли бульон и пробуй половником. Мясо варится ~80 с с момента кипения — когда готово, сразу достань (ЛКМ по кастрюле, руки пустые). Не недовари и не переваривай.
<b>2. Овощи.</b> Почисть картофель чистилкой и лук ножом (держи ЛКМ и води мышью). Нарезать можно как удобно.
<b>3. Тесто:</b> мука 2–2,5 ст., 2 яйца, соль ¾ ч.л., 1 половник (0,5 ст.) воды или бульона, 1 ст.л. масла. Замеси, накрой крышкой, дай отдохнуть. Раскатай и нарежь на квадраты. Свари в бульоне и достань вовремя — не сырое и не разваренное.
<b>4. Картофель</b> закинь в кастрюлю, когда мясо сварилось на ~3/4 (по Info кастрюли), вари до готовности.
<b>5. Лук:</b> перелей половником бульон в маленькую кастрюлю с луком (3–4 половника), поставь на плиту, посоли и поперчи, свари.
<b>6.</b> Положи на большую тарелку тесто, мясо, картофель и лук и подай.

<size=14>E / Tab / Esc — закрыть</size>";

        const string Controls =
@"<b>Управление:</b> E — взять/положить/налить/включить; ЛКМ (держать) — сыпать, месить, чистить, раскатывать; F — резать / достать тесто; R — повернуть предмет; G — бросить предмет из рук; Tab — условия дня. Рецепт висит на стене справа от двери — подойди и нажми E.";

        static string DayConditions()
        {
            string s = $"<b>День {DayNightCycle.Day} из {DayNightCycle.MaxDay} — условия</b>\n\n" +
                       $"• Приготовь бешбармак и подай его до заката ({DayNightCycle.FormatHours(DayNightCycle.SunsetFor(DayNightCycle.Day))}).\n";
            foreach (var task in DayTasks.For(DayNightCycle.Day)) s += "• " + task + "\n";
            s += "\n<b>Оценки прошлых дней:</b> ";
            if (DayNightCycle.Day == 1) s += "—";
            for (int d = 1; d < DayNightCycle.Day; d++) s += $"день {d}: {Mathf.Max(0, GameSave.GetStars(d))}/3  ";
            s += $"\n(для хорошей концовки нужно набрать {GameDirector.GoodEndingStars} из {DayNightCycle.MaxDay * 3})\n";
            return s + "\n" + Controls;
        }

        void Update()
        {
            if (GameInput.PanelPressed && !RecipeNote.Reading) _showRecipe = !_showRecipe;
            float target = _showRecipe && !RecipeNote.Reading ? 1f : 0f;
            _tab = Mathf.MoveTowards(_tab, target, Time.unscaledDeltaTime * 4f);
            DebugUpdate();
        }

        // ------------------------------------------------------------------ отладочная панель (F1)

        bool _debugOpen;

        static float Sunset => DayNightCycle.Instance != null ? DayNightCycle.Instance.SunsetHour : 20f;

        void DebugUpdate()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null) return;
            if (kb.f1Key.wasPressedThisFrame) _debugOpen = !_debugOpen;
            if (kb.f2Key.wasPressedThisFrame) DebugAction(0);
            if (kb.f3Key.wasPressedThisFrame) DebugAction(1);
            if (kb.f4Key.wasPressedThisFrame) DebugAction(2);
            if (kb.f5Key.wasPressedThisFrame) DebugAction(3);
            if (kb.f6Key.wasPressedThisFrame) DebugAction(4);
            if (kb.f7Key.wasPressedThisFrame) DebugAction(5);
            if (kb.f8Key.wasPressedThisFrame) DebugAction(6);
            if (kb.f9Key.wasPressedThisFrame) DebugAction(7);
        }

        static readonly string[] DebugLabels =
        {
            "F2  Предыдущий день", "F3  Следующий день", "F4  +1 час", "F5  За 2 мин до заката",
            "F6  Закат (монстр придёт)", "F7  Засчитать блюдо", "F8  Лечь спать сейчас (смена дня)", "F9  Перезапустить день",
        };

        void DebugAction(int i)
        {
            var gd = GameDirector.Instance;
            var dn = DayNightCycle.Instance;
            switch (i)
            {
                case 0: if (gd != null) gd.DebugSetDay(DayNightCycle.Day <= 1 ? DayNightCycle.MaxDay : DayNightCycle.Day - 1); break;
                case 1: if (gd != null) gd.DebugSetDay(DayNightCycle.Day >= DayNightCycle.MaxDay ? 1 : DayNightCycle.Day + 1); break;
                case 2: if (dn != null) dn.DebugSetHour(dn.Hours + 1f); break;
                case 3: if (dn != null) dn.DebugSetHour(Sunset - 2f / 60f); break;
                case 4: if (dn != null) dn.DebugSetHour(Sunset + 0.01f); break;
                case 5: if (gd != null) gd.DebugWin(); break;
                case 6: if (gd != null) gd.DebugSleepNow(); break;
                case 7: if (gd != null) gd.DebugSetDay(DayNightCycle.Day); break;
            }
        }

        void DebugGUI(float k)
        {
            if (!_debugOpen)
            {
                GUI.Label(new Rect(12 * k, 8 * k, 400 * k, 24 * k), "F1 — отладка", _label);
                return;
            }
            float w = 340 * k, bh = 34 * k, pad = 8 * k;
            float h = pad * 2 + 30 * k + DebugLabels.Length * (bh + 4 * k);
            var r = new Rect(12 * k, 8 * k, w, h);
            GUI.Box(r, GUIContent.none, _box);
            GUI.Label(new Rect(r.x + pad, r.y + pad, w - pad * 2, 28 * k), "<b>ОТЛАДКА</b> (Esc — курсор для кнопок)", _label);
            var old = GUI.skin.button.fontSize;
            GUI.skin.button.fontSize = Mathf.RoundToInt(16 * k);
            GUI.skin.button.alignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < DebugLabels.Length; i++)
            {
                var br = new Rect(r.x + pad, r.y + pad + 30 * k + i * (bh + 4 * k), w - pad * 2, bh);
                if (GUI.Button(br, DebugLabels[i])) DebugAction(i);
            }
            GUI.skin.button.fontSize = old;
            GUI.skin.button.alignment = TextAnchor.MiddleCenter;
        }

        void Init()
        {
            if (_label != null) return;
            _bg = new Texture2D(1, 1);
            _bg.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.6f));
            _bg.Apply();

            _label = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = true, fontSize = 18 };
            _label.normal.textColor = Color.white;
            _title = new GUIStyle(_label) { fontSize = 20, fontStyle = FontStyle.Bold };
            _box = new GUIStyle(GUI.skin.box);
            _box.normal.background = _bg;
            _big = new GUIStyle(_label) { fontSize = 30, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _paper = new GUIStyle(_label);
            _paper.normal.textColor = UIKit.InkColor;
        }

        void OnGUI()
        {
            Init();
            UIKit.Ensure();
            float k = Screen.height / 900f;
            float W = Screen.width, H = Screen.height;
            _label.fontSize = Mathf.RoundToInt(18 * k);
            _title.fontSize = Mathf.RoundToInt(20 * k);
            _big.fontSize = Mathf.RoundToInt(30 * k);
            _paper.fontSize = Mathf.RoundToInt(19 * k);
            _paper.normal.textColor = UIKit.InkColor;

            var pi = PlayerInteractor.Instance;
            var gd = GameDirector.Instance;

            DebugGUI(k);

            if (pi != null)
            {
                // Что в руках — слева внизу
                string held = pi.Held != null
                    ? "<b>В руках:</b> " + pi.Held.displayName + "  <size=" + Mathf.RoundToInt(14 * k) + ">(" + GameInput.ThrowKey + " — бросить)</size>"
                    : "<b>Руки свободны</b>";
                if (pi.Held != null && !string.IsNullOrEmpty(pi.Held.Info) && !(pi.Held is Pot))
                    held += "\n" + pi.Held.Info;
                DrawBox(new Rect(12 * k, H - 110 * k, 520 * k, 98 * k), held + "\n<size=" + Mathf.RoundToInt(14 * k) + ">Tab — условия дня</size>");

                // Подсказки под прицелом
                string hints = "";
                if (!string.IsNullOrEmpty(pi.UseHint)) hints += "[ЛКМ] " + pi.UseHint + "\n";
                if (!string.IsNullOrEmpty(pi.AltHint)) hints += "[F] " + pi.AltHint + "\n";
                if (!string.IsNullOrEmpty(pi.TargetInfo)) hints = pi.TargetInfo + "\n" + hints;
                if (!string.IsNullOrEmpty(hints))
                {
                    float w = 560 * k;
                    float h = _label.CalcHeight(new GUIContent(hints), w - 20 * k) + 16 * k;
                    DrawBox(new Rect(W * 0.5f - w * 0.5f, H * 0.5f + 70 * k, w, h), hints.TrimEnd('\n'));
                }
            }

            if (RecipeNote.Reading) DrawRecipePaper(W, H, k);
            if (_tab > 0.001f) DrawTabPaper(H, k);

            var dn = DayNightCycle.Instance;
            if (dn != null)
            {
                int left = Mathf.CeilToInt(dn.TimeLeft);
                string t = $"<b>День {DayNightCycle.Day} из {DayNightCycle.MaxDay}</b>\n" +
                           $"Сейчас {DayNightCycle.FormatHours(dn.Hours)}, закат в {DayNightCycle.FormatHours(dn.SunsetHour)}\n" +
                           (dn.Hours < dn.SunsetHour ? $"До заката: {left / 60}:{left % 60:00}" : "Стемнело");
                DrawBox(new Rect(W - 330 * k, 12 * k, 318 * k, 92 * k), t);
            }

            if (gd != null && gd.SleepFade > 0f)
            {
                var oc = GUI.color;
                GUI.color = new Color(0f, 0f, 0f, gd.SleepFade);
                GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture);
                GUI.color = new Color(1f, 1f, 1f, gd.SleepFade);
                GUI.Label(new Rect(0, H * 0.45f, W, 60 * k), "Глаза закрываются сами…", _big);
                GUI.color = oc;
            }

            if (gd != null)
            {
                if (gd.EndingActive)
                    EndingOverlay(gd, k);
                else if (gd.Phase == GamePhase.Won && gd.SleepFade <= 0f)
                {
                    string head = gd.MistakeCount == 0 ? "БЕШБАРМАК УДАЛСЯ!" : $"БЕШБАРМАК ПОДАН (ошибок: {gd.MistakeCount})";
                    string msg = $"<b>{head}</b>  Оценка дня: {gd.LastStars} из 3\n";
                    foreach (var reason in gd.Reasons) msg += "• " + reason + "\n";
                    if (gd.GameComplete)
                        msg += "Ляг спать (кровать, E) — узнаешь, чем всё закончится.";
                    else
                    {
                        int nd = DayNightCycle.Day + 1;
                        msg += $"Иди к кровати и ляг спать (E). Завтра солнце сядет в {DayNightCycle.FormatHours(DayNightCycle.SunsetFor(nd))} (день {nd}).";
                    }
                    float w = Mathf.Min(W - 40 * k, 900 * k);
                    float h = _label.CalcHeight(new GUIContent(msg), w - 20 * k) + 24 * k;
                    DrawBox(new Rect(W * 0.5f - w * 0.5f, H * 0.08f, w, h), msg);
                }
                else if (gd.Phase == GamePhase.Bitten)
                    Overlay(new Color(0.5f, 0f, 0f, 0.85f), "МОНСТР ТЕБЯ СЪЕЛ", gd.Reasons);
            }
        }

        const string GoodEndingText = "Монстр наелся и ушёл довольным. Больше он не вернётся.";
        const string BadEndingText = "Монстр так и остался голодным. Ночи на кухне теперь будут долгими…";

        void EndingOverlay(GameDirector gd, float k)
        {
            var old = GUI.color;
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;

            GUI.Label(new Rect(0, Screen.height * 0.1f, Screen.width, 80 * k),
                gd.GoodEnding ? "ХОРОШАЯ КОНЦОВКА" : "ПЛОХАЯ КОНЦОВКА", _big);

            string t = gd.GoodEnding ? GoodEndingText : BadEndingText;
            t += "\n\n<b>Итоги по дням:</b>\n";
            for (int i = 0; i < gd.EndingStars.Length; i++)
                t += $"День {i + 1}: {gd.EndingStars[i]} из 3\n";
            t += $"\n<b>Всего: {gd.EndingTotal} из {DayNightCycle.MaxDay * 3}</b> (для хорошей концовки нужно {GameDirector.GoodEndingStars})\n\nEnter — начать заново";
            float w = Mathf.Min(Screen.width * 0.8f, 900f);
            GUI.Label(new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height * 0.22f, w, Screen.height * 0.7f), t, _label);
        }

        /// Рецепт: большой лист бумаги по центру, чёрный текст.
        void DrawRecipePaper(float W, float H, float k)
        {
            var old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.4f);
            GUI.DrawTexture(new Rect(0, 0, W, H), Texture2D.whiteTexture);
            GUI.color = old;

            string txt = Recipe.Replace("<size=14>", "<size=" + Mathf.RoundToInt(15 * k) + ">")
                                .Replace("<size=26>", "<size=" + Mathf.RoundToInt(28 * k) + ">");
            float pad = 34 * k;
            float w = Mathf.Min(W - 40 * k, 780 * k);
            float h = Mathf.Min(H - 30 * k, _paper.CalcHeight(new GUIContent(txt), w - pad * 2) + pad * 2);
            var r = new Rect(W * 0.5f - w * 0.5f, H * 0.5f - h * 0.5f, w, h);
            UIKit.DrawPaper(r, 8 * k);
            GUI.Label(new Rect(r.x + pad, r.y + pad, r.width - pad * 2, r.height - pad * 2), txt, _paper);
        }

        /// Условия дня: бумажка, которая выезжает слева.
        void DrawTabPaper(float H, float k)
        {
            string txt = DayConditions();
            float pad = 22 * k;
            float w = 440 * k;
            float h = Mathf.Min(H - 70 * k, _paper.CalcHeight(new GUIContent(txt), w - pad * 2) + pad * 2);
            float ease = _tab * _tab * (3f - 2f * _tab);
            float x = Mathf.Lerp(-w - 30 * k, 14 * k, ease);
            var r = new Rect(x, 44 * k, w, h);
            UIKit.DrawPaper(r, 6 * k);
            GUI.Label(new Rect(r.x + pad, r.y + pad, r.width - pad * 2, r.height - pad * 2), txt, _paper);
        }

        void DrawBox(Rect r, string text)
        {
            GUI.Box(r, GUIContent.none, _box);
            GUI.Label(new Rect(r.x + 10, r.y + 8, r.width - 20, r.height - 16), text, _label);
        }

        void Overlay(Color c, string title, System.Collections.Generic.List<string> reasons)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;

            GUI.Label(new Rect(0, Screen.height * 0.12f, Screen.width, 80), title, _big);
            if (reasons != null)
            {
                string t = "<b>Что пошло не так:</b>\n";
                foreach (var r in reasons) t += "• " + r + "\n";
                t += DayNightCycle.Day >= DayNightCycle.MaxDay
                    ? "\nДень провален (0 звёзд). Enter — узнать итог"
                    : $"\nДень {DayNightCycle.Day} провален (0 звёзд). Enter — перейти к следующему дню";
                float w = Mathf.Min(Screen.width * 0.8f, 1000f);
                GUI.Label(new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height * 0.25f, w, Screen.height * 0.7f), t, _label);
            }
        }
    }
}
