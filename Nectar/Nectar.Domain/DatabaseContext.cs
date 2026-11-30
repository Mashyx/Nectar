using Microsoft.Data.Sqlite;

namespace Nectar.Domain;

public class DatabaseContext
{
    private readonly string _connectionString;

    public DatabaseContext(string databasePath)
    {
        _connectionString =
            $"Data Source={databasePath};Default Timeout=10";

        InitializeDatabase();
    }

    public SqliteConnection CreateConnection()
    {
        return new SqliteConnection(_connectionString);
    }

    private void InitializeDatabase()
    {
        using SqliteConnection connection = CreateConnection();
        connection.Open();

        using SqliteCommand command = connection.CreateCommand();

        command.CommandText = """
                              PRAGMA journal_mode=WAL;

                              CREATE TABLE IF NOT EXISTS CacheEntries (
                                  CacheKey TEXT PRIMARY KEY,
                                  Endpoint TEXT NOT NULL,
                                  Data TEXT NOT NULL,
                                  CreatedAt TEXT NOT NULL,
                                  ExpiresAt TEXT NOT NULL
                              );

                              CREATE INDEX IF NOT EXISTS IX_CacheEntries_ExpiresAt
                              ON CacheEntries(ExpiresAt);

                              CREATE TABLE IF NOT EXISTS OwnedGames (
                                  AppId INTEGER PRIMARY KEY,
                                  Name TEXT NOT NULL,
                                  PlaytimeForever INTEGER NOT NULL,
                                  Playtime2Weeks INTEGER NOT NULL,
                                  LastUpdated TEXT NOT NULL
                              );
                              """;

        command.ExecuteNonQuery();
    }
}