using System;
using UnityEngine;

namespace Adm
{
    /// <summary>
    /// Часы интерфейса. В обычной работе — часы Unity без масштаба времени. При съёмке ролика (FilmDirector) кадры
    /// считаются дольше, чем показываются, поэтому время идёт строго по кадрам ролика.
    /// </summary>
    public static class AdmClock
    {
        public static bool Film;
        public static float FilmNow, FilmDt;
        static readonly DateTime FilmStart = new DateTime(2026, 12, 24, 10, 30, 0);

        public static float Now => Film ? FilmNow : Time.unscaledTime;
        public static float Dt => Film ? FilmDt : Time.unscaledDeltaTime;
        public static DateTime Date => Film ? FilmStart.AddSeconds(FilmNow) : DateTime.Now;
    }
}
