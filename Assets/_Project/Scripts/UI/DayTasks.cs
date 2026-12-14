using System.Collections.Generic;

namespace Beshbarmak.UI
{
    /// Условия и мини-задания по дням — показываются в панели по Tab.
    /// Добавляй строки в нужный день, они сразу появятся в игре.
    public static class DayTasks
    {
        static readonly Dictionary<int, string[]> ByDay = new Dictionary<int, string[]>
        {
            { 1, new string[0] },
            { 2, new string[0] },
            { 3, new string[0] },
            { 4, new string[0] },
            { 5, new string[0] },
        };

        public static IEnumerable<string> For(int day) =>
            ByDay.TryGetValue(day, out var list) ? list : System.Array.Empty<string>();
    }
}
