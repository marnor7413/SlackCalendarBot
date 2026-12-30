using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SlackCalendarBot.Domain.Announcements;

namespace SlackCalendarBot.Infrastructure.Persistence.Configurations;

public sealed class SentReminderConfiguration : IEntityTypeConfiguration<SentReminder>
{
    public void Configure(EntityTypeBuilder<SentReminder> builder)
    {
        builder.ToTable("SentReminders", "scb");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.EventId)
            .IsRequired()
            .HasMaxLength(100)
            .UseCollation("Latin1_General_100_BIN2");

        builder.Property(e => e.StartAsText)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(e => e.CreatedAtUtc)
            .IsRequired();

        builder.HasIndex(e => new { e.EventId, e.StartAsText, e.Type })
            .IsUnique();
    }
}
