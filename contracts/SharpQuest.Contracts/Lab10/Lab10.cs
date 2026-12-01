// Lab 10 — A web API
// The same model, the same store, and a third front end — the first one that isn't you.
//
// Nothing from Labs 02–09 may break. Those checks run every time, as usual.

using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace SharpQuest.Contracts;

/// <summary>
/// The names both sides of the wire agree on. Use these rather than typing the strings again —
/// a header spelled one way on the server and another way in the client is a 401 nobody can explain.
/// </summary>
public static class ApiConventions
{
    /// <summary>The header a client puts its key in.</summary>
    public const string ApiKeyHeader = "X-Api-Key";

    /// <summary>
    /// Where the server finds the key it expects: a <b>configuration</b> setting, never a string in your code.
    /// On your machine: <c>dotnet user-secrets set "Capstone:ApiKey" "…"</c>.
    /// On a server: the environment variable <c>Capstone__ApiKey</c> (two underscores stand for the colon).
    /// </summary>
    public const string ApiKeySetting = "Capstone:ApiKey";

    /// <summary>The route everything lives under.</summary>
    public const string ItemsRoute = "/items";
}

/// <summary>
/// Tells the Lab 10 tests how to start your API. Implement once, in <b>src/Capstone.Api/</b> —
/// not in Capstone.Core. This is the first lab whose wiring lives outside your domain library,
/// because an HTTP endpoint is a front end, exactly like the console app and the window.
///
/// <para><b>How you are graded, and why it is fair.</b> The tests don't read your endpoints; they
/// <i>call</i> them. They build a real web server around your two methods below, start it on a free
/// port on the build machine, and talk to it over real HTTP — status codes, headers, JSON. The same
/// thing any client of your API will ever see, and nothing else.</para>
///
/// <para><b>The four endpoints</b> (the Lab 10 row of the required-features matrix):</para>
/// <list type="table">
/// <item><term><c>GET /items</c></term><description>200, a JSON array of every item, in store order.
///     Each element is a JSON object your own <see cref="IItemMapper"/> can read back.</description></item>
/// <item><term><c>GET /items/{id}</c></term><description>200 and that item — or 404 if there's no such
///     Id. Not 200 with <c>null</c> in the body.</description></item>
/// <item><term><c>POST /items</c></term><description>Body: an item as your mapper writes it.
///     201 Created, a <c>Location</c> header pointing at <c>/items/{id}</c>, and the item in the body.
///     400 when the body isn't a valid item; 409 when that Id is taken. Never a 500.</description></item>
/// <item><term><c>DELETE /items/{id}</c></term><description>204 when it was removed, 404 when there was
///     nothing to remove.</description></item>
/// </list>
///
/// <para><b>Reading is public; changing needs the key.</b> POST and DELETE answer 401 unless the request
/// carries <see cref="ApiConventions.ApiKeyHeader"/> with exactly the key configured under
/// <see cref="ApiConventions.ApiKeySetting"/>. <b>With no key configured, nothing can be changed at all</b>:
/// a server that has lost its key must lock up, not open up.</para>
/// </summary>
public interface ILab10Wiring
{
    /// <summary>Same contract as <see cref="ILab02Wiring.CreateStore"/>.</summary>
    IItemStore CreateStore();

    /// <summary>A valid item; same contract as <see cref="ILab02Wiring.CreateSample"/>.</summary>
    IItem CreateSample(int seed);

    /// <summary>
    /// Your Lab 02 mapper. <b>It is the wire format:</b> the tests POST what <c>ToJson</c> writes, and read
    /// every response with <c>FromJson</c>. If your API and your mapper disagree about the JSON, that shows up here.
    /// </summary>
    IItemMapper CreateMapper();

    /// <summary>Your kinds, from Lab 04. Same meaning as <see cref="ILab04Wiring.KindTypes"/>.</summary>
    IReadOnlyList<Type> KindTypes { get; }

    /// <summary>One item of that kind. Same meaning as <see cref="ILab04Wiring.CreateOfKind"/>.</summary>
    IItem CreateOfKind(int kindIndex, int seed);

    /// <summary>
    /// Registers what your endpoints need with the container — above all the store, <b>as
    /// <see cref="IItemStore"/></b>, and for the life of the application. Your <c>Program.cs</c> calls the
    /// same code, so the tests start the app you run.
    /// <para>The tests may register a store of their own <i>after</i> calling this. If your endpoints
    /// asked the container for an <see cref="IItemStore"/>, they get that one — which is precisely what
    /// dependency injection is for, and how the tests check you used it.</para>
    /// </summary>
    void AddServices(IServiceCollection services);

    /// <summary>Maps the four endpoints. Your <c>Program.cs</c> calls the same code.</summary>
    void MapEndpoints(IEndpointRouteBuilder endpoints);
}
