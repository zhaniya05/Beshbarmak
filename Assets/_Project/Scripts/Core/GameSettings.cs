using UnityEngine;

namespace Beshbarmak.Core
{
    /// Настройки игрока (хранятся в PlayerPrefs).
    public static class GameSettings
    {
        const string KSens = "Besh_Sens", KInvert = "Besh_InvertY", KVol = "Besh_Volume", KFov = "Besh_Fov", KFull = "Besh_Fullscreen";

        public static float Sensitivity
        {
            get => PlayerPrefs.GetFloat(KSens, 1f);
            set => PlayerPrefs.SetFloat(KSens, Mathf.Clamp(value, 0.1f, 4f));
        }

        public static bool InvertY
        {
            get => PlayerPrefs.GetInt(KInvert, 0) == 1;
            set => PlayerPrefs.SetInt(KInvert, value ? 1 : 0);
        }

        public static float Volume
        {
            get => PlayerPrefs.GetFloat(KVol, 1f);
            set => PlayerPrefs.SetFloat(KVol, Mathf.Clamp01(value));
        }

        public static bool HasFov => PlayerPrefs.HasKey(KFov);
        public static float Fov
        {
            get => PlayerPrefs.GetFloat(KFov, 60f);
            set => PlayerPrefs.SetFloat(KFov, Mathf.Clamp(value, 50f, 110f));
        }

        public static bool Fullscreen
        {
            get => PlayerPrefs.GetInt(KFull, Screen.fullScreen ? 1 : 0) == 1;
            set => PlayerPrefs.SetInt(KFull, value ? 1 : 0);
        }

        public static void Save() => PlayerPrefs.Save();

        /// Применить настройки к уже существующим объектам (звук, FOV, режим экрана).
        public static void Apply()
        {
            AudioListener.volume = Volume;
            if (PlayerPrefs.HasKey(KFull) && Screen.fullScreen != Fullscreen) Screen.fullScreen = Fullscreen;

            if (HasFov)
            {
                var cam = Camera.main;
                if (cam == null) cam = Object.FindAnyObjectByType<Camera>();
                if (cam != null) cam.fieldOfView = Fov;
            }
        }
    }

    /// Сохранение прогресса: номер дня хранится в PlayerPrefs (его двигает DayNightCycle.Day).
    public static class GameSave
    {
        const string KHas = "Besh_HasSave";

        public static bool HasSave => PlayerPrefs.GetInt(KHas, 0) == 1;

        public static void MarkStarted()
        {
            PlayerPrefs.SetInt(KHas, 1);
            PlayerPrefs.Save();
        }

        // ---------- звёзды за дни (0…3), -1 = день ещё не сыгран ----------
        const string KStars = "Besh_Stars_";

        public static int GetStars(int day) => PlayerPrefs.GetInt(KStars + day, -1);

        /// Записывает результат дня. Засчитывается только первая попытка — перезапуск дня оценку не меняет.
        public static void RecordStars(int day, int stars)
        {
            if (GetStars(day) >= 0) return;
            PlayerPrefs.SetInt(KStars + day, Mathf.Clamp(stars, 0, 3));
            PlayerPrefs.Save();
        }

        public static int TotalStars(int maxDay)
        {
            int sum = 0;
            for (int d = 1; d <= maxDay; d++) sum += Mathf.Max(0, GetStars(d));
            return sum;
        }

        /// Стереть результаты дней (новая игра / после финала).
        public static void ResetProgress(int maxDay)
        {
            for (int d = 1; d <= maxDay; d++) PlayerPrefs.DeleteKey(KStars + d);
            PlayerPrefs.Save();
        }
    }
}
