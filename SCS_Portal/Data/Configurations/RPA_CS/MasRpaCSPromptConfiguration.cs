using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SCS_Portal.Models.RPA_CS;

namespace SCS_Portal.Data.Configurations.RPA_CS
{
    public class MasRpaCSPromptConfiguration : IEntityTypeConfiguration<MasRpaCSPromptModel>
    {
        public void Configure(EntityTypeBuilder<MasRpaCSPromptModel> builder)
        {
            builder.ToTable("MasRpaCSPrompt");
        }
    }
}
