namespace PenguinTwitchBot.Bot.Commands.TicketGames
{
    public interface IBonusTickets
    {
        Task<bool> DidUserRedeemBonus(string userId);
        Task RedeemBonus(string userId);
        Task Reset();
    }
}
