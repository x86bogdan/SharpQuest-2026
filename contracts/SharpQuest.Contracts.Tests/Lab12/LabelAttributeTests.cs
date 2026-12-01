using SharpQuest.Contracts.Tests.Support;

namespace SharpQuest.Contracts.Tests.Lab12;

/// <summary>Lab 12, part 1: an attribute you wrote, on your own model.</summary>
public class LabelAttributeTests : Lab12TestBase
{
    [Fact]
    public void Your_label_attribute_is_an_attribute_you_wrote()
    {
        var why = WhyNotAnAttributeOfYours(Wiring.LabelAttribute, "LabelAttribute");
        Assert.True(why is null, why);
    }

    [Fact]
    public void It_says_it_belongs_on_properties()
    {
        var attribute = Wiring.LabelAttribute;
        var usage = (AttributeUsageAttribute?)Attribute.GetCustomAttribute(attribute, typeof(AttributeUsageAttribute));

        Assert.True(usage is not null,
            $"{attribute.Name} doesn't say where it may go, so the compiler allows it anywhere — on a class, a method, " +
            "an enum value. Put [AttributeUsage(AttributeTargets.Property)] on it, and a misplaced label becomes a compile error.");
        Assert.True(usage!.ValidOn.HasFlag(AttributeTargets.Property),
            $"{attribute.Name}'s [AttributeUsage] is {usage.ValidOn}, which doesn't include Property — the one place it is used.");
        Assert.True((usage.ValidOn & (AttributeTargets.Class | AttributeTargets.Method)) == 0,
            $"{attribute.Name}'s [AttributeUsage] is {usage.ValidOn}. A label belongs on properties; allow only what it's for.");
    }

    [Fact]
    public void Its_constructor_takes_the_label()
    {
        var attribute = Wiring.LabelAttribute;
        var takesLabel = attribute.GetConstructors()
            .Any(c => c.GetParameters() is { Length: > 0 } ps && ps[0].ParameterType == typeof(string));

        Assert.True(takesLabel,
            $"{attribute.Name} has no public constructor taking the label as its first argument. The contract asks for " +
            $"[{NeverSeenBefore.Short(attribute)}(\"Trainer\")]: a label is required, so it belongs in the constructor, " +
            "not in an optional named property.");
    }

    [Fact]
    public void Every_kind_has_at_least_two_labelled_properties()
    {
        var kinds = Wiring.KindTypes;
        Assert.True(kinds is { Count: >= 2 },
            $"KindTypes lists {kinds?.Count ?? 0} kinds. Lab 04 asked for at least two — return the same list here.");

        foreach (var kind in kinds!)
        {
            var labelled = Labelled(kind);
            Assert.True(labelled.Count >= 2,
                $"{kind.Name} has {labelled.Count} propert{(labelled.Count == 1 ? "y" : "ies")} labelled with " +
                $"[{NeverSeenBefore.Short(Wiring.LabelAttribute)}]. Put it on at least two things a person would want to see. " +
                "A label on the base class counts for every kind.");
        }
    }

    [Fact]
    public void Labels_are_never_blank()
    {
        foreach (var kind in Wiring.KindTypes)
            foreach (var property in Labelled(kind))
            {
                var label = LabelOf(property, Wiring.LabelAttribute);
                Assert.True(!string.IsNullOrWhiteSpace(label),
                    $"{kind.Name}.{property.Name} is labelled with a blank label. The label is what a person reads.");
            }
    }
}
