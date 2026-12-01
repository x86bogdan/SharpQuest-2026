using SharpQuest.Contracts.Tests.Lab12.Fixtures;

namespace SharpQuest.Contracts.Tests.Lab12;

/// <summary>Lab 12, part 2: finding the fixtures — assembly.GetTypes(), the first line of every test you've been graded by.</summary>
public class RunAllTests : Lab12TestBase
{
    [Fact]
    public void RunAll_finds_every_fixture_in_an_assembly()
    {
        var results = RunAllChecks(typeof(SweepFirst).Assembly, typeof(SweepAttribute));
        var fixtures = results.Select(r => r.Fixture).Distinct().Order().ToList();

        Assert.True(fixtures.Contains(nameof(SweepFirst)) && fixtures.Contains(nameof(SweepSecond)),
            $"This assembly has classes with [Sweep] checks: SweepFirst, SweepSecond and SweepDerived. RunAll found: " +
            $"[{string.Join(", ", fixtures)}]. assembly.GetTypes(), then keep the ones with at least one marked method.");
        Assert.True(!fixtures.Contains(nameof(SweepNothingHere)),
            "SweepNothingHere has no [Sweep] method, so it has no checks to report, and shouldn't appear.");
        Assert.True(results.Count(r => r.Fixture is nameof(SweepFirst) or nameof(SweepSecond)) == 3
                    && results.Where(r => r.Fixture is nameof(SweepFirst) or nameof(SweepSecond)).All(r => r.Outcome == CheckOutcome.Passed),
            $"SweepFirst and SweepSecond hold three passing checks between them. Got: {List(results)}.");
    }

    [Fact]
    public void RunAll_skips_abstract_classes_but_runs_what_they_pass_down()
    {
        var results = RunAllChecks(typeof(SweepFirst).Assembly, typeof(SweepAttribute));

        Assert.True(results.All(r => r.Fixture != nameof(SweepBase)),
            $"SweepBase is abstract: it can't be created, so it isn't run by itself. Got: {List(results)}. type.IsAbstract.");
        var derived = results.Where(r => r.Fixture == nameof(SweepDerived)).Select(r => r.Check).Order().ToList();
        Assert.True(derived.SequenceEqual(["Inherited", "Own"]) && results.Where(r => r.Fixture == nameof(SweepDerived)).All(r => r.Outcome == CheckOutcome.Passed),
            $"SweepDerived has its own check and one it inherits from SweepBase, and both should run and pass; got [{string.Join(", ", derived)}]. " +
            "GetMethods() includes inherited public methods — unless you asked for DeclaredOnly.");
    }
}
