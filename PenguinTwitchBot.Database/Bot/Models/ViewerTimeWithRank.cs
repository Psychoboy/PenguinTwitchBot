using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PenguinTwitchBot.Database.Bot.Models
{
    public class ViewerTimeWithRank
    {
        public Guid Id { get; set; }
        public string UserId { get; set; } = "";
        public string Username { get; set; } = "";
        public long Time { get; set; } = 0;
        public int Ranking { get; set; }
    }
}