using System.Text.Json;
using System.Text.Json.Serialization;
using Capstone.Core.Json;
using Capstone.Core.Model;
using SharpQuest.Contracts;

namespace Capstone.Core.Storage;

/// <summary>
/// A Pokédex on disk, and back again.
///
/// <para><b>The thing this class exists to not do.</b> The obvious move is
/// <c>JsonSerializer.Serialize(pokedex)</c> — the Pokédex is an <c>IEnumerable&lt;IItem&gt;</c>, so it
/// compiles, it runs, and it writes a perfectly good file containing an Id and a display name per entry
/// and <i>nothing else</i>, because System.Text.Json writes the declared element type. Reading it back
/// then throws <c>NotSupportedException</c> twice over: the Pokédex isn't a collection it can fill, and
/// <c>Pokemon</c> is abstract. A list of DTOs says what we actually mean, and the mapper already knows
/// which kind each row is.</para>
/// </summary>
public sealed class PokedexFile
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };

    /// <summary>Writes the whole store, replacing whatever was there.</summary>
    public async Task SaveAsync(IItemStore store, string path)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        // Saving into a folder that doesn't exist yet is normal; making the user create it is not.
        if (Path.GetDirectoryName(Path.GetFullPath(path)) is { Length: > 0 } folder)
            Directory.CreateDirectory(folder);

        var rows = store.All().Select(ToRow).ToList();

        // `await using`: the handle is closed when this scope ends, even if the write throws.
        // That's IDisposable doing its job — we'll come back to it.
        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, rows, Options);
    }

    /// <summary>
    /// The store as it was saved. Nothing saved yet is an empty Pokédex;
    /// a file that isn't a Pokédex is an error, because losing data quietly is worse than stopping.
    /// </summary>
    public async Task<Pokedex> LoadAsync(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var dex = new Pokedex();
        if (!File.Exists(path))
            return dex;                      // the first run of every program ever written

        List<PokemonDto>? rows;
        try
        {
            await using var stream = File.OpenRead(path);
            rows = await JsonSerializer.DeserializeAsync<List<PokemonDto>>(stream, Options);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException($"{Path.GetFileName(path)} isn't a Pokédex file.", ex);
        }

        foreach (var row in rows ?? [])
        {
            var pokemon = PokemonMapper.FromDto(row)
                ?? throw new InvalidDataException(
                    $"{Path.GetFileName(path)} has an entry that isn't a Pokémon: {row.Id ?? "(no id)"}.");
            dex.Add(pokemon);
        }

        return dex;
    }

    private static PokemonDto ToRow(IItem item) => item is Pokemon p
        ? PokemonMapper.ToDto(p)
        : throw new ArgumentException($"The Pokédex file only knows Pokémon, not {item.GetType().Name}.", nameof(item));
}
