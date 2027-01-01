using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SlackCalendarBot.Domain.Logging;

namespace SlackCalendarBot.Infrastructure.Persistence.Configurations;

public sealed class LogEntryConfiguration : IEntityTypeConfiguration<LogEntry>
{
    public void Configure(EntityTypeBuilder<LogEntry> builder)
    {
        builder.ToTable("LogEntries", "scb");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Level).IsRequired();

        builder.Property(e => e.Category)
            .IsRequired()
            .HasMaxLength(200);

        // No MaxLength on purpose: a diagnostic line must never be truncated.
        builder.Property(e => e.Message).IsRequired();

        // No MaxLength on purpose: an exception text must never be truncated.
        builder.Property(e => e.Details);

        builder.Property(e => e.RecordedAtUtc).IsRequired();
    }
}
