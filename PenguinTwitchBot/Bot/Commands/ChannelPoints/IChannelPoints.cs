using PenguinTwitchBot.TwitchApi.Models.ChannelPoints;

namespace PenguinTwitchBot.Bot.Commands.ChannelPoints
{
    public interface IChannelPoints
    {
        Task CreateChannelPointReward(CreateChannelPointRewardRequest request);
        Task<bool> DeleteChannelPointReward(string channelPointRewardId);
        Task<IEnumerable<ChannelPointReward>> GetAllChannelPoints();
        Task<IEnumerable<ChannelPointReward>> GetOwnedChannelPoints();
        Task<bool> UpdateChannelPointReward(string rewardId, UpdateCustomRewardRequest request);
    }
}