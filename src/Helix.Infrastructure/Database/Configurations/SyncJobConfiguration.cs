using Helix.Domain.SyncJobs;
using Helix.Domain.Users;
using Helix.Infrastructure.Database.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Helix.Infrastructure.Database.Configurations;

internal sealed class SyncJobConfiguration : IEntityTypeConfiguration<SyncJob>
{
    public void Configure(EntityTypeBuilder<SyncJob> builder)
    {
        builder.ToTable(TableNames.SyncJobs);

        builder.HasKey(j => j.Id);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(j => j.UserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(j => j.Name).HasMaxLength(SyncJob.MaximumNameLength).IsRequired();

        builder.Property(j => j.SourcePath).IsRequired();

        builder.Property(j => j.DestinationPath).IsRequired();

        builder.Property(j => j.Mode).HasConversion<int>();

        builder.Property(j => j.Comparison).HasConversion<int>();

        builder.Ignore(j => j.Mirrors);

        builder.HasIndex(j => j.UserId);
    }
}
