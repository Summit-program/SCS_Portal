using Microsoft.EntityFrameworkCore;
using SCS_Portal.Models.RPA_CS;

namespace SCS_Portal.Data
{
    public partial class S1DigitalizeDBContext
    {
        public DbSet<TrnRpaSoModel> TrnRpaSO { get; set; }
        public DbSet<MasRpaCSPromptModel> MasRpaCSPrompt { get; set; }
    }
}
