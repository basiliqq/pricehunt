namespace PriceHunt.Infrastructure.Persistence.Configurations;

internal static class SqliteCollations
{
    /// <summary>
    /// SQLite's built-in case-insensitive collation (ASCII). Applied to text the user sorts and filters by,
    /// so "rotterdam" and "Rotterdam" sort together.
    /// </summary>
    public const string CaseInsensitive = "NOCASE";
}
