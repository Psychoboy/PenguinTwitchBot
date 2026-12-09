namespace PenguinTwitchBot.Bot.Commands.TicketGames
{
    public interface IBonusTickets
    {
        Task<bool> DidUserRedeemBonus(string userId);
        Task<bool> RedeemBonus(string userId);
        Task Reset();
    }
}
