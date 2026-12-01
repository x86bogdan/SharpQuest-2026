using Capstone.Core.Model;
using Capstone.Core.Storage;

namespace Capstone.Tests;

/// <summary>My own tests for saving and loading — the parts I'd be embarrassed to get wrong.</summary>
public class PokedexFileTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "pokedex-tests", Guid.NewGuid().ToString("N"));

    private string Path_(string name = "dex.json") => System.IO.Path.Combine(_folder, name);

    private static Pokedex Dex()
    {
        var dex = new Pokedex();
        dex.Add(new WildPokemon { Id = "pkmn-001", Species = "Bulbasaur", PrimaryType = PokemonType.Grass, Habitat = "route 1" });
        dex.Add(new CaughtPokemon
        {
            Id = "pkmn-025",
            Species = "Pikachu",
            PrimaryType = PokemonType.Electric,
            Level = 12,
            Nickname = "Sparky",
            Keeper = new Trainer { Name = "Ash" },
        });
        return dex;
    }

    [Fact]
    public async Task A_wild_pokemon_keeps_its_habitat()
    {
        var file = new PokedexFile();
        var path = Path_();

        await file.SaveAsync(Dex(), path);
        var back = await file.LoadAsync(path);

        Assert.Equal("route 1", Assert.IsType<WildPokemon>(back["pkmn-001"]).Habitat);
    }

    [Fact]
    public async Task A_caught_pokemon_comes_back_caught()
    {
        var file = new PokedexFile();
        var path = Path_();

        await file.SaveAsync(Dex(), path);
        var back = await file.LoadAsync(path);

        var pikachu = Assert.IsType<CaughtPokemon>(back["pkmn-025"]);
        Assert.Equal("Ash", pikachu.Keeper.Name);
        Assert.Equal("Sparky the Pikachu", pikachu.DisplayName);
        Assert.Equal(12, pikachu.Level);
    }

    [Fact]
    public async Task Nothing_saved_yet_is_an_empty_pokedex()
    {
        Assert.Equal(0, (await new PokedexFile().LoadAsync(Path_("nothing-here.json"))).Count);
    }

    [Fact]
    public async Task A_file_that_is_not_ours_is_an_error()
    {
        var path = Path_();
        Directory.CreateDirectory(_folder);
        await File.WriteAllTextAsync(path, "not json");

        await Assert.ThrowsAsync<InvalidDataException>(() => new PokedexFile().LoadAsync(path));
    }

    [Fact]
    public async Task Saving_twice_does_not_double_the_file()
    {
        var file = new PokedexFile();
        var path = Path_();

        await file.SaveAsync(Dex(), path);
        await file.SaveAsync(Dex(), path);

        Assert.Equal(2, (await file.LoadAsync(path)).Count);
    }

    [Fact]
    public async Task Saving_creates_the_folder()
    {
        var path = System.IO.Path.Combine(_folder, "deeper", "still", "dex.json");

        await new PokedexFile().SaveAsync(Dex(), path);

        Assert.True(File.Exists(path));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_blank_path_is_rejected(string path)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => new PokedexFile().LoadAsync(path));
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        GC.SuppressFinalize(this);
    }
}
