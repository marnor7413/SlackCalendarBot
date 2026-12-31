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

        // ANN-014: no MaxLength on purpose (nvarchar(max)) — member-entered event
        // titles must never be truncated, unlike the fixed format of StartAsText.
        builder.Property(e => e.EventName)
            .IsRequired();

        builder.Property(e => e.StartAsText)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(e => e.CreatedAtUtc)
            .IsRequired();

        builder.HasIndex(e => new { e.EventId, e.StartAsText, e.Type })
            .IsUnique();
    }
}
