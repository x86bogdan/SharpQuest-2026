using SharpQuest.Contracts.Tests.Lab12.Fixtures;

namespace SharpQuest.Contracts.Tests.Lab12;

/// <summary>Lab 12, part 1: the feature the attribute drives. Describe reads the labels; it never names your types.</summary>
public class DescribeTests : Lab12TestBase
{
    private List<(IItem Item, IReadOnlyList<DetailRow> Rows)> DescribeEachKind()
    {
        var described = new List<(IItem, IReadOnlyList<DetailRow>)>();
        for (var i = 0; i < Wiring.KindTypes.Count; i++)
        {
            var item = Wiring.CreateOfKind(i, 40 + i);
            Assert.True(item is not null, $"CreateOfKind({i}, …) returned null.");
            var rows = Wiring.Describe(item!);
            Assert.True(rows is not null, $"Describe returned null for a {item!.GetType().Name}. Return an empty list when nothing is labelled.");
            described.Add((item!, rows!));
        }
        return described;
    }

    [Fact]
    public void Describe_gives_one_row_per_labelled_property()
    {
        foreach (var (item, rows) in DescribeEachKind())
        {
            var expected = Labelled(item.GetType());
            Assert.True(rows.Count == expected.Count,
                $"A {item.GetType().Name} has {expected.Count} labelled properties ({string.Join(", ", expected.Select(p => p.Name))}), " +
                $"and Describe gave {rows.Count} rows ({string.Join(", ", rows.Select(r => r.Label))}). " +
                (rows.Count < expected.Count
                    ? "Inherited properties count: GetProperties() on the item's own type returns them, and GetCustomAttribute finds the label on them."
                    : "Only properties carrying your attribute appear — the rest of the object stays out."));
        }
    }

    [Fact]
    public void Describe_uses_the_labels_from_the_attribute()
    {
        foreach (var (item, rows) in DescribeEachKind())
        {
            var expected = Labelled(item.GetType()).Select(p => LabelOf(p, Wiring.LabelAttribute)!).Order().ToList();
            var actual = rows.Select(r => r.Label).Order().ToList();
            Assert.True(expected.SequenceEqual(actual),
                $"A {item.GetType().Name}'s labels, as written on its properties, are [{string.Join(", ", expected)}]; " +
                $"Describe gave [{string.Join(", ", actual)}]. The label is the attribute's — not the property's name.");
        }
    }

    [Fact]
    public void Describe_shows_each_value_as_text()
    {
        foreach (var (item, rows) in DescribeEachKind())
            foreach (var property in Labelled(item.GetType()))
            {
                var label = LabelOf(property, Wiring.LabelAttribute);
                var row = rows.FirstOrDefault(r => r.Label == label);
                if (row is null) continue;   // the label test says so already
                var value = property.GetValue(item);
                Assert.True(ShowsAs(value, row.Value),
                    $"{item.GetType().Name}.{property.Name} is {(value is null ? "null" : $"\"{value}\"")}, and Describe shows it as " +
                    $"\"{row.Value}\". Read it with property.GetValue(item), then ToString() — or \"\" for null. " +
                    (row.Value.Contains('.') && value is not null && row.Value == value.GetType().FullName
                        ? $"(That's the type's name: {value.GetType().Name} has no ToString() of its own. Give it one.)"
                        : ""));
            }
    }

    [Fact]
    public void An_object_with_nothing_labelled_describes_as_nothing()
    {
        var rows = Wiring.Describe(new Passing());
        Assert.True(rows is { Count: 0 },
            $"An object with no labelled properties got {rows?.Count.ToString() ?? "null"} rows. Nothing labelled, nothing shown — an empty list.");
    }

    [Fact]
    public void Describe_refuses_null()
    {
        var ex = Record.Exception(() => Wiring.Describe(null!));
        Assert.True(ex is ArgumentNullException,
            $"Describe(null) {(ex is null ? "returned normally" : $"threw {ex.GetType().Name}")}. It should be ArgumentNullException: " +
            "ArgumentNullException.ThrowIfNull(item) — before item.GetType() throws a NullReferenceException for you.");
    }

    [Fact]
    public void Describe_works_on_a_class_it_has_never_seen()
    {
        var stranger = NeverSeenBefore.Create(Wiring.LabelAttribute);
        var rows = Wiring.Describe(stranger);
        var labels = rows.Select(r => r.Label).Order().ToList();

        Assert.True(labels.SequenceEqual([NeverSeenBefore.AlphaLabel, NeverSeenBefore.BetaLabel]),
            $"The tests built a class while running — it didn't exist when your code was compiled — with your attribute on two of its " +
            $"three properties. Describe gave [{string.Join(", ", labels)}] instead of [{NeverSeenBefore.AlphaLabel}, {NeverSeenBefore.BetaLabel}]. " +
            "Describe has to work from reflection alone: item.GetType().GetProperties(), and the attribute on each one. " +
            "A switch over your own types can't know this one.");
    }

    [Fact]
    public void Describe_reads_the_values_of_a_class_it_has_never_seen()
    {
        var stranger = NeverSeenBefore.Create(Wiring.LabelAttribute);
        var rows = Wiring.Describe(stranger);

        Assert.DoesNotContain(rows, r => r.Value == NeverSeenBefore.HiddenValue);
        var alpha = rows.FirstOrDefault(r => r.Label == NeverSeenBefore.AlphaLabel);
        var beta = rows.FirstOrDefault(r => r.Label == NeverSeenBefore.BetaLabel);
        Assert.True(alpha?.Value == NeverSeenBefore.AlphaValue && beta?.Value == NeverSeenBefore.BetaValue.ToString(),
            $"The class built at run time has Alpha = \"{NeverSeenBefore.AlphaValue}\" and Beta = {NeverSeenBefore.BetaValue}; " +
            $"Describe showed {(alpha is null ? "no Alpha" : $"\"{alpha.Value}\"")} and {(beta is null ? "no Beta" : $"\"{beta.Value}\"")}. " +
            "The value comes from property.GetValue(item).");
    }
}
