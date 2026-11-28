using System;

namespace PenguinTwitchBot.Bot.Commands.Games.Common
{
    /// <summary>
    /// Shared decibel (dB) volume conversion utilities for overlay minigames.
    /// 0 dB = full volume (1.0 linear gain), negative dB attenuates by 10^(dB / 20),
    /// and &lt;= -100 dB represents muted (0.0 linear gain).
    /// </summary>
    public static class AudioDecibels
    {
        public const double MinDb = -100.0;
        public const double MaxDb = 0.0;
        public const double SliderMinDb = -60.0;

        public static double ClampDb(double db)
        {
            if (!double.IsFinite(db) || db <= MinDb)
                return MinDb;
            if (db >= MaxDb)
                return MaxDb;
            return Math.Round(db, 1, MidpointRounding.AwayFromZero);
        }

        public static bool IsMuted(double db) => !double.IsFinite(db) || db <= MinDb;

        public static double DbToGain(double db)
        {
            if (IsMuted(db))
                return 0.0;
            if (db >= MaxDb)
                return 1.0;
            return Math.Pow(10.0, db / 20.0);
        }

        public static double GainToDb(double gain)
        {
            if (!double.IsFinite(gain) || gain <= 0.0)
                return MinDb;
            if (gain >= 1.0)
                return MaxDb;
            return ClampDb(20.0 * Math.Log10(gain));
        }

        /// <summary>
        /// Converts a legacy 0..100% slider value (previously mapped via quadratic perceptual curve)
        /// into its equivalent decibel attenuation.
        /// </summary>
        public static double LegacyPercentToDb(int percent)
        {
            if (percent <= 0)
                return MinDb;
            if (percent >= 100)
                return MaxDb;
            var linear = percent / 100.0;
            return GainToDb(linear * linear);
        }

        public static int DbToLegacyPercent(double db)
        {
            if (IsMuted(db))
                return 0;
            if (db >= MaxDb)
                return 100;
            return Math.Clamp((int)Math.Round(Math.Sqrt(DbToGain(db)) * 100.0), 0, 100);
        }

        public static string FormatDb(double db)
        {
            if (IsMuted(db))
                return "Muted";
            var clamped = ClampDb(db);
            if (clamped == 0.0)
                return "0 dB";
            return $"{clamped.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)} dB";
        }
    }
}
