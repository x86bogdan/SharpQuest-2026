using SharpQuest.Contracts.Tests.Support;

namespace SharpQuest.Contracts.Tests.Lab12;

/// <summary>Lab 12, part 2: your runner, running checks you wrote, marked with an attribute you wrote.</summary>
public class OwnCheckTests : Lab12TestBase
{
    [Fact]
    public void Your_check_attribute_is_yours_and_belongs_on_methods()
    {
        var attribute = Wiring.CheckAttribute;
        var why = WhyNotAnAttributeOfYours(attribute, "CheckAttribute");
        Assert.True(why is null, why);
        Assert.True(attribute != Wiring.LabelAttribute, "CheckAttribute and LabelAttribute are the same class. One marks checks, the other labels properties.");

        var usage = (AttributeUsageAttribute?)Attribute.GetCustomAttribute(attribute, typeof(AttributeUsageAttribute));
        Assert.True(usage is not null && usage.ValidOn.HasFlag(AttributeTargets.Method)
                    && (usage.ValidOn & (AttributeTargets.Class | AttributeTargets.Property)) == 0,
            $"{attribute.Name} should say it goes on methods, and only there: [AttributeUsage(AttributeTargets.Method)]. " +
            $"It says {(usage is null ? "nothing (so: anywhere)" : usage.ValidOn.ToString())}.");
    }

    private IReadOnlyList<CheckResult> OwnResults() => RunAllChecks(StudentCode.Assembly, Wiring.CheckAttribute);

    [Fact]
    public void Your_runner_finds_at_least_three_of_your_own_checks()
    {
        var results = OwnResults();
        Assert.True(results.Count >= 3,
            $"RunAll over {StudentCode.AssemblyName} with your [{NeverSeenBefore.Short(Wiring.CheckAttribute)}] found {results.Count} check(s): " +
            $"{List(results)}. Write at least three, about your own model, in a class of their own in {StudentCode.AssemblyName}.");
    }

    [Fact]
    public void Your_own_checks_all_pass()
    {
        var results = OwnResults();
        var bad = results.Where(r => r.Outcome == CheckOutcome.Failed).ToList();
        Assert.True(bad.Count == 0,
            $"Your own checks, run by your own runner: {string.Join("; ", bad.Select(r => $"{r.Fixture}.{r.Check} failed: {r.Message}"))}. " +
            "Either the check is wrong or the model is — which is the question every failing test asks.");
        Assert.True(results.Count(r => r.Outcome == CheckOutcome.Passed) >= 3,
            $"At least three of your own checks should pass (skipped ones don't count). Got: {List(results)}.");
    }

    [Fact]
    public void Your_own_checks_exercise_your_model()
    {
        var results = OwnResults();
        var fixtureNames = results.Select(r => r.Fixture).Distinct().ToList();
        var fixtures = StudentCode.Assembly.GetTypes().Where(t => fixtureNames.Contains(t.Name)).ToList();
        Assert.True(fixtures.Count > 0, $"None of your own checks were found (see the check above). Got: {List(results)}.");

        var model = StudentCode.ModelTypes()
            .Where(t => !typeof(Attribute).IsAssignableFrom(t) && !fixtures.Contains(t))
            .Select(t => t.FullName!)
            .ToHashSet();

        var reached = fixtures.SelectMany(f => OwnCalls.Student.From(f)).Where(model.Contains).Distinct().Order().ToList();
        Assert.True(reached.Count > 0,
            $"Your check fixture{(fixtures.Count > 1 ? "s" : "")} ({string.Join(", ", fixtures.Select(f => f.Name))}) never call" +
            $"{(fixtures.Count > 1 ? "" : "s")} anything else in {StudentCode.AssemblyName} — read from the compiled code. " +
            "A check that only checks itself proves nothing: make one of your items, put it in your store, search it, save it, " +
            "and throw if the answer is wrong.");
    }
}
