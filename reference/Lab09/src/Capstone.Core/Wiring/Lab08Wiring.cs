using Capstone.Core.Storage;
using SharpQuest.Contracts;

namespace Capstone.Core.Wiring;

public sealed class Lab08Wiring : ILab08Wiring
{
    private readonly Lab02Wiring _lab02 = new();
    private readonly Lab04Wiring _lab04 = new();
    private readonly PokedexFile _file = new();

    public IItemStore CreateStore() => _lab02.CreateStore();

    public IItem CreateSample(int seed) => _lab02.CreateSample(seed);

    public IReadOnlyList<Type> KindTypes => _lab04.KindTypes;

    public IItem CreateOfKind(int kindIndex, int seed) => _lab04.CreateOfKind(kindIndex, seed);

    // The wiring points at the code; PokedexFile does the work, and is where the awaits live.
    public Task SaveAsync(IItemStore store, string path) => _file.SaveAsync(store, path);

    public async Task<IItemStore> LoadAsync(string path) => await _file.LoadAsync(path);
}
