namespace PenguinTwitchBot.Database.Bot.Models.Wheel
{
    public class SpinWheel(int spinTo, int durationMs, bool soundEnabled, double volume) : WheelBase
    {
        public override string Wheel => "spin";
        public int SpinTo { get; } = spinTo;
        public int DurationMs { get; } = durationMs;
        public bool SoundEnabled { get; } = soundEnabled;
        public double Volume { get; } = volume;
    }
}
