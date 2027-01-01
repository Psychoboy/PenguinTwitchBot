namespace PenguinTwitchBot.Bot.Commands.WheelSpin
{
    public sealed record WheelSpinSettings
    {
        public double SpinSeconds { get; init; } = 10;
        public bool SoundEnabled { get; init; } = true;
        public double Volume { get; init; } = 1;
        public bool AutoHide { get; init; }
        public double AutoHideSeconds { get; init; } = 5;
    }
}
