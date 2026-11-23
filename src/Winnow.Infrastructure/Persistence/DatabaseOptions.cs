using Microsoft.Extensions.Options;

namespace Winnow.Infrastructure.Persistence;

/// <summary>Database settings (contracts/configuration.md, "Database"; FR-037a).</summary>
public sealed class DatabaseOptions
{
    public const string SectionName = "Database";

    /// <summary><c>sqlite</c> (default) or <c>postgres</c>.</summary>
    public string Provider { get; set; } = "sqlite";

    /// <summary><c>wal</c> for local disks; <c>delete</c> for network filesystems where WAL is unsafe.</summary>
    public string SqliteJournalMode { get; set; } = "wal";

    /// <summary>Secret: contains the database password.</summary>
    public string? ConnectionString { get; set; }

    public bool IsPostgres => string.Equals(Provider, "postgres", StringComparison.OrdinalIgnoreCase);

    public override string ToString() =>
        $"Provider={Provider}, SqliteJournalMode={SqliteJournalMode}, ConnectionString={(string.IsNullOrEmpty(ConnectionString) ? "(none)" : "***")}";
}

internal sealed class DatabaseOptionsValidator : IValidateOptions<DatabaseOptions>
{
    public ValidateOptionsResult Validate(string? name, DatabaseOptions options)
    {
        List<string> errors = [];
        if (!options.IsPostgres && !string.Equals(options.Provider, "sqlite", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add($"Database:Provider must be 'sqlite' or 'postgres', not '{options.Provider}'.");
        }

        if (!string.Equals(options.SqliteJournalMode, "wal", StringComparison.OrdinalIgnoreCase)
            && !string.Equals(options.SqliteJournalMode, "delete", StringComparison.OrdinalIgnoreCase))
        {
            errors.Add($"Database:SqliteJournalMode must be 'wal' or 'delete', not '{options.SqliteJournalMode}'.");
        }

        if (options.IsPostgres && string.IsNullOrWhiteSpace(options.ConnectionString))
        {
            errors.Add("Database:ConnectionString is required when Database:Provider is 'postgres' (supply it as a secret).");
        }

        return errors.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(errors);
    }
}
