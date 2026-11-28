using System.Collections.ObjectModel;
using System.Text.Json;
using GameBacklog.Models;
using SQLite;

namespace GameBacklog.Services;

public class GameRepository
{
    private readonly string databasePath = Path.Combine(FileSystem.AppDataDirectory, "gamebacklog.db3");
    private readonly string legacyJsonPath = Path.Combine(FileSystem.AppDataDirectory, "games.json");
    private readonly SemaphoreSlim gate = new(1, 1);
    private SQLiteAsyncConnection? database;
    private bool loaded;

    public ObservableCollection<Game> Games { get; } = new();

    public string? LoadError { get; set; }

    public async Task LoadAsync()
    {
        await gate.WaitAsync();
        try
        {
            if (loaded)
                return;

            var db = await GetDatabaseAsync();
            await ImportLegacyJsonAsync(db);

            var games = await db.Table<Game>().ToListAsync();
            var achievements = await db.Table<Achievement>().ToListAsync();

            foreach (var game in games)
            {
                foreach (var achievement in achievements.Where(a => a.GameId == game.Id))
                    game.Achievements.Add(achievement);

                Games.Add(game);
            }

            loaded = true;
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task SaveAsync()
    {
        await gate.WaitAsync();
        try
        {
            var db = await GetDatabaseAsync();
            var games = Games.ToList();

            await db.RunInTransactionAsync(connection =>
            {
                connection.DeleteAll<Achievement>();
                connection.DeleteAll<Game>();

                foreach (var game in games)
                {
                    connection.Insert(game);
                    foreach (var achievement in game.Achievements)
                    {
                        achievement.GameId = game.Id;
                        connection.Insert(achievement);
                    }
                }
            });
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task SaveAsync(Game? game)
    {
        if (game is null)
            return;

        await gate.WaitAsync();
        try
        {
            var db = await GetDatabaseAsync();
            await db.RunInTransactionAsync(connection =>
            {
                connection.InsertOrReplace(game);
                connection.Execute("DELETE FROM achievements WHERE GameId = ?", game.Id);
                foreach (var achievement in game.Achievements)
                {
                    achievement.GameId = game.Id;
                    connection.Insert(achievement);
                }
            });
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task ExportAsync(string path)
    {
        await LoadAsync();

        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, Games.ToList(), new JsonSerializerOptions { WriteIndented = true });
    }

    public async Task<int> ImportAsync(Stream stream)
    {
        await LoadAsync();

        var imported = await JsonSerializer.DeserializeAsync<List<Game>>(stream) ?? new List<Game>();
        var added = 0;

        foreach (var game in imported.Where(game => Find(game.Id) is null))
        {
            if (game.ImagePath is not null && !File.Exists(game.ImagePath))
                game.ImagePath = null;

            Games.Add(game);
            await SaveAsync(game);
            added++;
        }

        return added;
    }

    public Game? Find(Guid id) => Games.FirstOrDefault(game => game.Id == id);

    public async Task AddAsync(Game game)
    {
        Games.Add(game);
        await SaveAsync(game);
    }

    public async Task RemoveAsync(Game game)
    {
        Games.Remove(game);

        await gate.WaitAsync();
        try
        {
            var db = await GetDatabaseAsync();
            await db.RunInTransactionAsync(connection =>
            {
                connection.Execute("DELETE FROM achievements WHERE GameId = ?", game.Id);
                connection.Delete(game);
            });
        }
        finally
        {
            gate.Release();
        }

        CoverStorage.Delete(game.ImagePath);
    }

    private async Task ImportLegacyJsonAsync(SQLiteAsyncConnection db)
    {
        if (!File.Exists(legacyJsonPath))
            return;

        List<Game>? games;
        try
        {
            await using var stream = File.OpenRead(legacyJsonPath);
            games = await JsonSerializer.DeserializeAsync<List<Game>>(stream);
        }
        catch (JsonException)
        {
            var backupName = $"games.broken-{DateTime.Now:yyyyMMddHHmmss}.json";
            File.Move(legacyJsonPath, Path.Combine(FileSystem.AppDataDirectory, backupName), true);
            LoadError = $"Your old library file was damaged and could not be imported. It was saved as {backupName}.";
            return;
        }

        await db.RunInTransactionAsync(connection =>
        {
            foreach (var game in games ?? new List<Game>())
            {
                connection.InsertOrReplace(game);
                foreach (var achievement in game.Achievements)
                {
                    achievement.GameId = game.Id;
                    connection.InsertOrReplace(achievement);
                }
            }
        });

        File.Move(legacyJsonPath, legacyJsonPath + ".imported", true);
    }

    private async Task<SQLiteAsyncConnection> GetDatabaseAsync()
    {
        if (database is not null)
            return database;

        database = new SQLiteAsyncConnection(databasePath);
        await database.CreateTableAsync<Game>();
        await database.CreateTableAsync<Achievement>();
        return database;
    }
}
