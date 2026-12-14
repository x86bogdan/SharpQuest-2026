using Capstone.Core.Data;
using Capstone.Core.Model;

namespace Capstone.Tests;

/// <summary>
/// The database, tested the only way that means anything: write, close, open again, look.
/// Each test gets a file of its own in the temp folder.
/// </summary>
public sealed class PokedexDatabaseTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "capstone-tests", Guid.NewGuid().ToString("N"));
    private string DbPath => Path.Combine(_folder, "test.db");

    private static WildPokemon Wild(string id, string species) =>
        new() { Id = id, Species = species, PrimaryType = PokemonType.Normal, Level = 5 };

    [Fact]
    public void A_nickname_survives_a_reopen()
    {
        using (var db = PokedexDatabase.Open(DbPath))
            db.Add(new WildPokemon { Id = "p1", Species = "Eevee", PrimaryType = PokemonType.Normal, Nickname = "Sparky" });

        using var again = PokedexDatabase.Open(DbPath);
        Assert.Equal("Sparky the Eevee", again.FindById("p1")?.DisplayName);
    }

    [Fact]
    public void A_caught_pokemon_brings_its_trainer_with_it()
    {
        using var db = PokedexDatabase.Open(DbPath);
        db.Add(new CaughtPokemon { Id = "p1", Species = "Pikachu", PrimaryType = PokemonType.Electric, Keeper = new Trainer { Name = "Ash" } });

        Assert.Equal(["Ash"], db.Groups());
        Assert.Equal("Ash", db.GroupOf("p1"));
    }

    [Fact]
    public void Deleting_a_trainer_frees_their_pokemon()
    {
        using var db = PokedexDatabase.Open(DbPath);
        db.Add(Wild("p1", "Rattata"));
        db.AddGroup("Gary");
        db.Assign("p1", "Gary");

        db.RemoveGroup("Gary");

        Assert.Null(db.GroupOf("p1"));
        Assert.NotNull(db.FindById("p1"));
    }

    public void Dispose()
    {
        try { Directory.Delete(_folder, recursive: true); } catch { /* temp */ }
    }
}
