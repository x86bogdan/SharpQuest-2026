using Capstone.Core.Json;
using Capstone.Core.Model;

namespace Capstone.Core.Data;

/// <summary>
/// One row of the Pokemon table. The same fields as <see cref="PokemonDto"/> — the shape Lab 08 fixed so that
/// every kind and every field survives a trip to disk — plus the two things only a table needs: a position,
/// because a table has no order of its own, and a foreign key to the trainer who owns it.
/// <para>
/// A separate class rather than <see cref="Pokemon"/> itself, for the same reason as the DTO: the model
/// validates in its init accessors and is abstract, and a database row wants neither. The mapper stays the
/// one place that decides what a valid Pokémon is.
/// </para>
/// </summary>
public sealed class PokemonRow
{
    /// <summary>The primary key: an integer the database hands out in increasing order, so it doubles as store order.</summary>
    public int Position { get; set; }

    /// <summary>The Pokémon's own Id. Unique — there's an index on it that says so.</summary>
    public required string Id { get; set; }

    public required string Species { get; set; }

    public PokemonType PrimaryType { get; set; }

    public PokemonType? SecondaryType { get; set; }

    public int Level { get; set; }

    public string? Nickname { get; set; }

    /// <summary>Set for a caught Pokémon (its keeper's name); null for a wild one. The DTO's rule, unchanged.</summary>
    public string? Trainer { get; set; }

    public string? Habitat { get; set; }

    /// <summary>The foreign key. Nullable, because a Pokémon can belong to no trainer at all.</summary>
    public int? OwnerPosition { get; set; }

    /// <summary>The navigation property: EF Core fills it in from <see cref="OwnerPosition"/> when asked to (Include).</summary>
    public TrainerRow? Owner { get; set; }

    public static PokemonRow From(PokemonDto dto) => new()
    {
        Id = dto.Id!,
        Species = dto.Species!,
        PrimaryType = dto.PrimaryType!.Value,
        SecondaryType = dto.SecondaryType,
        Level = dto.Level ?? 1,
        Nickname = dto.Nickname,
        Trainer = dto.Trainer,
        Habitat = dto.Habitat,
    };

    public PokemonDto ToDto() =>
        new(Id, Species, PrimaryType, SecondaryType, Level, Nickname, Trainer, Habitat, Owner?.Name);
}

/// <summary>One row of the Trainers table: the "one" side of one-to-many.</summary>
public sealed class TrainerRow
{
    public int Position { get; set; }

    /// <summary>Unique, like the Pokémon's Id.</summary>
    public required string Name { get; set; }

    /// <summary>The other end of the relationship: every Pokémon whose foreign key points here.</summary>
    public List<PokemonRow> Pokemon { get; } = [];
}
