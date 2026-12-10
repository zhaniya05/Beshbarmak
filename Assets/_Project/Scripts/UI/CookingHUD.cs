using Beshbarmak.Cooking;
using Beshbarmak.Core;
using Beshbarmak.Interaction;
using UnityEngine;

namespace Beshbarmak.UI
{
    /// Простой HUD на OnGUI: что в руках, подсказки ЛКМ/F, информация о предмете, рецепт (Tab), итог.
    public class CookingHUD : MonoBehaviour
    {
        bool _showRecipe;
        GUIStyle _label, _title, _box, _big;
        Texture2D _bg;

        const string Recipe =
@"<b>БЕШБАРМАК — порядок готовки</b>

<b>1. Мясо.</b> Положи сырое мясо в большую кастрюлю (E), поставь её в раковину под кран (E по крану — вода течёт), набери воды ~2 л (около 2/3 кастрюли), поставь на плиту (на конфорку), включи сильный огонь (E по ручке).
<b>2.</b> Как закипит — убавь до слабого огня. Посоли бульон (соль, ЛКМ) и пробуй половником (ЛКМ с полным половником) — в самый раз, не больше. Мясо варится ~80 с кипения — когда готово, сразу достань (ЛКМ по кастрюле, руки пустые).
<b>3. Овощи.</b> Положи картофель/лук на доску. Картофель чистят чистилкой, лук — ножом (держи ЛКМ и води мышью; R — повернуть). Нарежь ножом для овощей (F): картофель 3–6 см, лук тонко.
<b>4. Тесто</b> (по рецепту): мука 2–2,5 ст., 2 яйца, соль ¾ ч.л., 1 половник (0,5 ст.) воды или бульона, 1 ст.л. масла. Замеси (держи ЛКМ над миской, води мышью) ~20–40 с — гладкое, упругое. Накрой крышкой на отдых (~15 с).
<b>5. Картофель</b> закинь в кастрюлю, когда мясо сварилось на ~3/4 (по Info кастрюли), варить, пока не станет готов.
<b>6. Тесто:</b> достань (F, без крышки), положи на стол, раскатай скалкой (ЛКМ + движение мышью): не тонко (порвётся) и не толсто. Ножом для теста (F) нарежь на ромбики/квадраты 3–9 см.
<b>7. Лук:</b> перелей половником бульон в маленькую кастрюлю с луком (3–4 половника), поставь на плиту, посоли и поперчи, свари.
<b>8.</b> Мясо и картофель достань, нарежь мясо ножом для мяса. Свари тесто в бульоне и достань вовремя.
<b>9.</b> Положи на большую тарелку тесто, мясо, картофель и лук.

<b>Управление:</b> E — взять/положить/налить/включить, ЛКМ (держать) — сыпать, месить, чистить, раскатывать, достать из кастрюли; F — резать / достать тесто; R — повернуть предмет; G — бросить предмет из рук; Tab — эта подсказка.";

        void Update()
        {
            if (GameInput.PanelPressed) _showRecipe = !_showRecipe;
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
        }

        void OnGUI()
        {
            Init();
            float k = Screen.height / 900f;
            float W = Screen.width, H = Screen.height;
            _label.fontSize = Mathf.RoundToInt(18 * k);
            _title.fontSize = Mathf.RoundToInt(20 * k);
            _big.fontSize = Mathf.RoundToInt(30 * k);

            var pi = PlayerInteractor.Instance;
            var gd = GameDirector.Instance;

            if (pi != null)
            {
                // Что в руках — слева внизу
                string held = pi.Held != null
                    ? "<b>В руках:</b> " + pi.Held.displayName + "  <size=" + Mathf.RoundToInt(14 * k) + ">(" + GameInput.ThrowKey + " — бросить)</size>"
                    : "<b>Руки свободны</b>";
                if (pi.Held != null && !string.IsNullOrEmpty(pi.Held.Info) && !(pi.Held is Pot))
                    held += "\n" + pi.Held.Info;
                DrawBox(new Rect(12 * k, H - 110 * k, 520 * k, 98 * k), held + "\n<size=" + Mathf.RoundToInt(14 * k) + ">Tab — рецепт и управление</size>");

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

            if (_showRecipe)
            {
                float w = Mathf.Min(W - 40 * k, 980 * k);
                var r = new Rect(W * 0.5f - w * 0.5f, 20 * k, w, H - 40 * k);
                DrawBox(r, Recipe);
            }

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
                if (gd.Phase == GamePhase.Won && gd.SleepFade <= 0f)
                {
                    string msg;
                    if (gd.GameComplete)
                        msg = "<b>БЕШБАРМАК УДАЛСЯ! Все 5 дней пройдены.</b>\nМонстр ушёл голодным.\nЛяг спать (кровать, E) — начнётся первый день заново";
                    else
                    {
                        int nd = DayNightCycle.Day + 1;
                        msg = "<b>БЕШБАРМАК УДАЛСЯ!</b> Монстр ушёл голодным. Иди к кровати и ляг спать (E).\n" +
                              $"Завтра солнце сядет уже в {DayNightCycle.FormatHours(DayNightCycle.SunsetFor(nd))} (день {nd}).";
                    }
                    float w = Mathf.Min(W - 40 * k, 900 * k);
                    DrawBox(new Rect(W * 0.5f - w * 0.5f, H * 0.08f, w, 110 * k), msg);
                }
                else if (gd.Phase == GamePhase.Bitten)
                    Overlay(new Color(0.5f, 0f, 0f, 0.85f), "МОНСТР ТЕБЯ СЪЕЛ", gd.Reasons);
            }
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
                t += $"\nEnter — повторить день {DayNightCycle.Day}";
                float w = Mathf.Min(Screen.width * 0.8f, 1000f);
                GUI.Label(new Rect(Screen.width * 0.5f - w * 0.5f, Screen.height * 0.25f, w, Screen.height * 0.7f), t, _label);
            }
        }
    }
}
