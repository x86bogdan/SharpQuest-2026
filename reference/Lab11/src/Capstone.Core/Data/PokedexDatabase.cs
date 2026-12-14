using Capstone.Core.Json;
using Capstone.Core.Model;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SharpQuest.Contracts;

namespace Capstone.Core.Data;

/// <summary>
/// The Pokédex, kept in SQLite. Every method opens a short-lived <see cref="CapstoneDb"/>, does one thing, and
/// closes it: a DbContext is a unit of work, not a connection to keep. That also makes this class safe to
/// register as a singleton in the Lab 10 API, where many requests arrive at once — one shared DbContext
/// would not be.
/// </summary>
public sealed class PokedexDatabase : IItemDatabase
{
    private readonly DbContextOptions<CapstoneDb> _options;

    private PokedexDatabase(DbContextOptions<CapstoneDb> options) => _options = options;

    /// <summary>Opens the file, creating it — and its folder — if need be, and applies every migration it hasn't had.</summary>
    public static PokedexDatabase Open(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var full = Path.GetFullPath(path);
        if (Path.GetDirectoryName(full) is { Length: > 0 } folder)
            Directory.CreateDirectory(folder);   // SQLite makes the file, not the folders on the way to it

        var options = CapstoneDb.OptionsFor(full);
        try
        {
            using var db = new CapstoneDb(options);
            db.Database.Migrate();                // never EnsureCreated: that can build a schema but never change one
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode is 26 or 11)   // SQLITE_NOTADB, SQLITE_CORRUPT
        {
            throw new InvalidDataException($"{Path.GetFileName(full)} isn't a Pokédex database.", ex);
        }

        return new PokedexDatabase(options);
    }

    private CapstoneDb Connect() => new(_options);

    // ---- IItemStore: Lab 02's rules, against a table ----

    public int Count
    {
        get { using var db = Connect(); return db.Pokemon.Count(); }
    }

    public void Add(IItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item is not Pokemon pokemon)
            throw new ArgumentException($"The Pokédex only holds Pokémon, not {item.GetType().Name}.", nameof(item));

        using var db = Connect();

        // The unique index would refuse it too — but as a DbUpdateException, halfway through SaveChanges.
        // Asking first gives the exception the contract promises.
        if (db.Pokemon.Any(p => p.Id == pokemon.Id))
            throw new ArgumentException($"An entry with Id '{pokemon.Id}' is already in the Pokédex.", nameof(item));

        var dto = PokemonMapper.ToDto(pokemon);
        var row = PokemonRow.From(dto);

        // A Pokémon that already has an owner joins that trainer's group — making the trainer if need be.
        if (dto.Owner is { Length: > 0 } owner)
            row.Owner = db.Trainers.FirstOrDefault(t => t.Name == owner) ?? new TrainerRow { Name = owner };

        db.Pokemon.Add(row);
        db.SaveChanges();                        // nothing reaches the file until this line
    }

    public IItem? FindById(string id)
    {
        using var db = Connect();
        var row = db.Pokemon.Include(p => p.Owner).AsNoTracking().FirstOrDefault(p => p.Id == id);   // WHERE Id = @id
        return row is null ? null : ToItem(row);
    }

    public IReadOnlyList<IItem> All()
    {
        using var db = Connect();
        return db.Pokemon.Include(p => p.Owner).AsNoTracking()
                 .OrderBy(p => p.Position)       // a table has no order: this is the store's
                 .AsEnumerable()
                 .Select(ToItem)
                 .ToList();
    }

    public bool Remove(string id)
    {
        using var db = Connect();
        return db.Pokemon.Where(p => p.Id == id).ExecuteDelete() > 0;   // one DELETE, nothing loaded first
    }

    // ---- The relationship ----

    public IReadOnlyList<string> Groups()
    {
        using var db = Connect();
        return db.Trainers.OrderBy(t => t.Position).Select(t => t.Name).ToList();
    }

    public void AddGroup(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        using var db = Connect();
        if (db.Trainers.Any(t => t.Name == name))
            throw new ArgumentException($"There is already a trainer called '{name}'.", nameof(name));

        db.Trainers.Add(new TrainerRow { Name = name });
        db.SaveChanges();
    }

    public bool RemoveGroup(string name)
    {
        using var db = Connect();
        // The database's ON DELETE SET NULL frees the trainer's Pokémon; nothing here has to find them.
        return db.Trainers.Where(t => t.Name == name).ExecuteDelete() > 0;
    }

    public void Assign(string itemId, string group)
    {
        using var db = Connect();
        var pokemon = db.Pokemon.FirstOrDefault(p => p.Id == itemId)
            ?? throw new ArgumentException($"There is no Pokémon '{itemId}'.", nameof(itemId));
        var trainer = db.Trainers.FirstOrDefault(t => t.Name == group)
            ?? throw new ArgumentException($"There is no trainer called '{group}'.", nameof(group));

        pokemon.Owner = trainer;                 // one foreign key, so one trainer: the old one is simply replaced
        db.SaveChanges();
    }

    public string? GroupOf(string itemId)
    {
        using var db = Connect();
        return db.Pokemon.Where(p => p.Id == itemId)
                 .Select(p => p.Owner != null ? p.Owner.Name : null)   // a JOIN, written as a property access
                 .FirstOrDefault();
    }

    public IReadOnlyList<IItem> ItemsIn(string group)
    {
        using var db = Connect();
        return db.Pokemon.Include(p => p.Owner).AsNoTracking()
                 .Where(p => p.Owner != null && p.Owner.Name == group)
                 .OrderBy(p => p.Position)
                 .AsEnumerable()
                 .Select(ToItem)
                 .ToList();
    }

    /// <summary>Row → DTO → Pokémon: the mapper decides, as it has since Lab 02.</summary>
    private static IItem ToItem(PokemonRow row) =>
        PokemonMapper.FromDto(row.ToDto())
        ?? throw new InvalidDataException($"The database holds a row that isn't a valid Pokémon: {row.Id}.");

    /// <summary>Nothing to close: every method closed its own connection. It's here because the contract promises a store you can close.</summary>
    public void Dispose() { }
}
