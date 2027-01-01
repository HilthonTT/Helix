using Helix.Domain.NasSystems;
using Helix.Domain.Users;
using Helix.Infrastructure.Database.Constants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Helix.Infrastructure.Database.Configurations;

internal sealed class NasSystemConfiguration : IEntityTypeConfiguration<NasSystem>
{
    public void Configure(EntityTypeBuilder<NasSystem> builder)
    {
        builder.ToTable(TableNames.NasSystems);

        builder.HasKey(s => s.Id);

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(s => s.UserId)
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);

        builder.Property(s => s.Name).HasMaxLength(NasSystem.MaximumNameLength).IsRequired();

        builder.Property(s => s.Host).HasMaxLength(NasSystem.MaximumHostLength).IsRequired();

        builder.Property(s => s.Username).IsRequired();

        builder.Property(s => s.Password).IsRequired();

        builder.Property(s => s.TrustedCertificates).IsRequired().HasDefaultValue(string.Empty);

        builder.Property(s => s.AllowsPlainHttp).HasDefaultValue(false);

        builder.Property(s => s.Vendor).HasConversion<int>();

        builder.HasIndex(s => s.UserId);
    }
}
