using System.Text.Json.Serialization;
using Capstone.Core.Data;
using Capstone.Core.Json;
using Capstone.Core.Model;
using Capstone.Core.Storage;
using Microsoft.AspNetCore.Http.HttpResults;
using SharpQuest.Contracts;

namespace Capstone.Api;

/// <summary>
/// The whole API, as two extension methods: what the endpoints need (<see cref="AddCatalogue"/>) and
/// the endpoints themselves (<see cref="MapCatalogue"/>). Program.cs calls both; so does the Lab 10 wiring,
/// which is how the tests start exactly the app you run.
/// </summary>
public static class CatalogueApi
{
    /// <summary>Registers the store and teaches the JSON writer about our enums.</summary>
    public static IServiceCollection AddCatalogue(this IServiceCollection services)
    {
        // One Pokédex for the life of the application, handed out as IItemStore.
        //   AddSingleton — one, for everyone, for as long as the app runs.  ← an in-memory store has to be this
        //   AddScoped    — one per request, thrown away at the end of it.   ← every request starts empty
        //   AddTransient — a new one for everyone who asks.                 ← even two handlers in one request disagree
        // Registered under the interface, so anything that asks for IItemStore gets it — including a test's
        // replacement, registered after this one. The endpoints never say `new Pokedex()`.
        //
        // Lab 11: the same registration, with a database behind it when one is configured. Nothing below this line —
        // no endpoint, no handler — changes, because they only ever asked for an IItemStore. That was the point of Lab 10.
        // (A factory registration: the container calls it once, the first time anyone asks, and keeps the result.)
        services.AddSingleton<IItemStore>(provider =>
        {
            var file = provider.GetRequiredService<IConfiguration>()["Capstone:Database"];
            return string.IsNullOrWhiteSpace(file)
                ? new Pokedex()
                : PokedexDatabase.Open(Path.Combine(provider.GetRequiredService<IHostEnvironment>().ContentRootPath, file));
        });

        // The same two settings as the mapper and the file (Lab 02, Lab 08): the wire, the disk and the
        // mapper all speak one JSON. Web defaults (camelCase, case-insensitive) come with ASP.NET already.
        services.ConfigureHttpJsonOptions(options =>
        {
            options.SerializerOptions.Converters.Add(new JsonStringEnumConverter());
            options.SerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
        });

        return services;
    }

    /// <summary>The four endpoints. Reading is public; changing needs the key.</summary>
    public static IEndpointRouteBuilder MapCatalogue(this IEndpointRouteBuilder app)
    {
        var items = app.MapGroup(ApiConventions.ItemsRoute);

        items.MapGet("", List);
        items.MapGet("/{id}", GetOne);

        // One group, one filter: every endpoint in here checks the key before it runs.
        var changes = items.MapGroup("").AddEndpointFilter(ApiKey.Require);
        changes.MapPost("", Add);
        changes.MapDelete("/{id}", Remove);

        return app;
    }

    // Each handler says what it needs in its parameters — the route value, the body, the store — and
    // ASP.NET supplies them: from the URL, from the JSON, from the container. That last one is
    // dependency injection, and it's the reason a test can hand these methods a store of its own.

    /// <summary>GET /items — every entry, in store order, as the DTO Lab 08 fixed.</summary>
    private static Ok<List<PokemonDto>> List(IItemStore store) =>
        TypedResults.Ok(store.All().OfType<Pokemon>().Select(PokemonMapper.ToDto).ToList());

    /// <summary>GET /items/{id} — the entry, or 404. Never 200 with null.</summary>
    private static Results<Ok<PokemonDto>, NotFound> GetOne(string id, IItemStore store) =>
        store.FindById(id) is Pokemon pokemon
            ? TypedResults.Ok(PokemonMapper.ToDto(pokemon))
            : TypedResults.NotFound();

    /// <summary>
    /// POST /items — 201 and where it lives; 400 if it isn't a Pokémon; 409 if the Id is taken.
    /// Text that isn't JSON never reaches this method: ASP.NET answers 400 for us when it can't read the body.
    /// </summary>
    private static Results<Created<PokemonDto>, BadRequest<string>, Conflict<string>> Add(PokemonDto dto, IItemStore store)
    {
        // The mapper's rules are the API's rules. One place decides what a valid Pokémon is.
        if (PokemonMapper.FromDto(dto) is not { } pokemon)
            return TypedResults.BadRequest("Not a valid Pokémon: it needs an id, a species, a primary type and a level from 1 to 100.");

        // The store would throw ArgumentException, and an escaped exception is a 500 — "the server broke".
        // It didn't; the client asked for something that clashes. Say so.
        if (store.FindById(pokemon.Id) is not null)
            return TypedResults.Conflict($"There is already an entry with id '{pokemon.Id}'.");

        store.Add(pokemon);
        return TypedResults.Created($"{ApiConventions.ItemsRoute}/{Uri.EscapeDataString(pokemon.Id)}", PokemonMapper.ToDto(pokemon));
    }

    /// <summary>DELETE /items/{id} — 204 when it went, 404 when it was never there.</summary>
    private static Results<NoContent, NotFound> Remove(string id, IItemStore store) =>
        store.Remove(id) ? TypedResults.NoContent() : TypedResults.NotFound();
}
