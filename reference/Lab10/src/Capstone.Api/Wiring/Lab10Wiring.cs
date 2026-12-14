using Capstone.Core.Wiring;
using SharpQuest.Contracts;

namespace Capstone.Api.Wiring;

/// <summary>
/// Points the Lab 10 tests at the same two methods Program.cs calls. Nothing here but pointing:
/// the tests start the app you run, not a second one written for them.
/// </summary>
public sealed class Lab10Wiring : ILab10Wiring
{
    private readonly Lab02Wiring _lab02 = new();
    private readonly Lab04Wiring _lab04 = new();

    public IItemStore CreateStore() => _lab02.CreateStore();

    public IItem CreateSample(int seed) => _lab02.CreateSample(seed);

    public IItemMapper CreateMapper() => _lab02.CreateMapper();

    public IReadOnlyList<Type> KindTypes => _lab04.KindTypes;

    public IItem CreateOfKind(int kindIndex, int seed) => _lab04.CreateOfKind(kindIndex, seed);

    public void AddServices(IServiceCollection services) => services.AddCatalogue();

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => endpoints.MapCatalogue();
}
