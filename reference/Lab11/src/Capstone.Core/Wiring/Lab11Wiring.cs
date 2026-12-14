using Capstone.Core.Data;
using SharpQuest.Contracts;

namespace Capstone.Core.Wiring;

public sealed class Lab11Wiring : ILab11Wiring
{
    private readonly Lab02Wiring _lab02 = new();
    private readonly Lab04Wiring _lab04 = new();

    public IItem CreateSample(int seed) => _lab02.CreateSample(seed);

    public IReadOnlyList<Type> KindTypes => _lab04.KindTypes;

    public IItem CreateOfKind(int kindIndex, int seed) => _lab04.CreateOfKind(kindIndex, seed);

    public IItemDatabase Open(string path) => PokedexDatabase.Open(path);
}
