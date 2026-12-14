using Capstone.Core.Model;

namespace Capstone.Core.Json;

/// <summary>
/// The shape of a Pokémon on disk. Everything is nullable on purpose: JSON from outside
/// can be missing anything, and the mapper decides what is acceptable.
/// <para>
/// Lab 08 added <see cref="Habitat"/> and <see cref="Owner"/>. It had to: a wild Pokémon carries a
/// habitat, any Pokémon can have been caught by a trainer, and the round-trip check compares every
/// field — so a Pokémon that went in on route 1 and came back in the tall grass, or one Ash caught
/// that came back ownerless, is a failure with a name. Every field a kind carries needs a place in
/// this row or it is lost, quietly, which is the worst way to lose anything.
/// <para>
/// <see cref="Trainer"/> and <see cref="Owner"/> are not the same question: the first says
/// "this is a <c>CaughtPokemon</c>, and here is its keeper", the second says "whoever this is,
/// a trainer has caught it". The model allows both, so the file has to carry both.
/// </para>
/// </para>
/// </summary>
public sealed record PokemonDto(
    string? Id,
    string? Species,
    PokemonType? PrimaryType,
    PokemonType? SecondaryType,
    int? Level,
    string? Nickname,
    string? Trainer = null,
    string? Habitat = null,
    string? Owner = null);
