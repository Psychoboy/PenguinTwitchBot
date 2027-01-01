namespace PenguinTwitchBot.Database.Bot.Models.Wheel
{
    public class ShowWheel : WheelBase
    {
        public override string Wheel => "show";
        public List<WheelProperty> Items { get; set; } = new();
    }
}
