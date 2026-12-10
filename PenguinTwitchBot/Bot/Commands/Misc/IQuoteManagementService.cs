using PenguinTwitchBot.Database.Bot.Models;

namespace PenguinTwitchBot.Bot.Commands.Misc;

public interface IQuoteManagementService
{
    Task<IEnumerable<FilteredQuoteType>> GetAllQuotesForManagement();
    Task<QuoteType> AddQuote(QuoteType quote);
    Task<bool> UpdateQuote(Guid id, string quoteText, string game);
    Task<bool> DeleteQuote(Guid id);
}
