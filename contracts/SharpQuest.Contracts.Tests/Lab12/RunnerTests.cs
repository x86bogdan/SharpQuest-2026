using SharpQuest.Contracts.Tests.Lab12.Fixtures;

namespace SharpQuest.Contracts.Tests.Lab12;

/// <summary>
/// Lab 12, part 2: your runner, run on classes it has never seen, looking for an attribute it has never heard of.
/// Every rule here is one xUnit follows — and one the course's own offline test harness once got wrong.
/// </summary>
public class RunnerTests : Lab12TestBase
{
    [Fact]
    public void Only_marked_methods_run()
    {
        OnlyMarked.UnmarkedCalls = 0;
        var results = RunChecks(typeof(OnlyMarked), typeof(ProbeAttribute));

        Assert.True(results.Count == 1 && results[0].Check == nameof(OnlyMarked.Marked),
            $"OnlyMarked has one method marked [Probe]; the runner reported: {List(results)}. " +
            "A check is a public method carrying the marker you were given — method.IsDefined(marker) — not every method, " +
            "and not ToString/GetHashCode/Equals, which every class has.");
        Assert.True(OnlyMarked.UnmarkedCalls == 0,
            "A method that isn't marked [Probe] was called. Find the checks first; call only those.");
    }

    [Fact]
    public void A_check_that_returns_passes()
    {
        var result = ResultFor(RunChecks(typeof(Passing), typeof(ProbeAttribute)), nameof(Passing.Returns));
        Assert.True(result.Outcome == CheckOutcome.Passed,
            $"A check that simply returns was reported {result.Outcome}{(result.Message is null ? "" : $": {result.Message}")}.");
        Assert.True(result.Message is null, $"A pass has no message; this one says \"{result.Message}\".");
    }

    [Fact]
    public void A_check_that_throws_fails()
    {
        var result = ResultFor(RunChecks(typeof(Throwing), typeof(ProbeAttribute)), nameof(Throwing.Throws));
        Assert.True(result.Outcome == CheckOutcome.Failed,
            $"A check that throws was reported {result.Outcome}. Throwing is how a check fails — it's all Assert.Equal ever does.");
    }

    [Fact]
    public void A_failure_reports_the_checks_own_exception()
    {
        var result = ResultFor(RunChecks(typeof(Throwing), typeof(ProbeAttribute)), nameof(Throwing.Throws));
        Assert.True(result.Message?.Contains(Throwing.Why, StringComparison.Ordinal) == true,
            $"The check threw InvalidOperationException(\"{Throwing.Why}\"); the result says \"{result.Message}\". " +
            (result.Message?.Contains("target of an invocation", StringComparison.OrdinalIgnoreCase) == true
                ? "That's TargetInvocationException: MethodInfo.Invoke wraps whatever the method threw. The real one is its InnerException."
                : "Report the exception the check threw — its message is the whole point of a failing test."));
    }

    [Fact]
    public void One_failure_does_not_stop_the_rest()
    {
        ThrowingFirst.Ran = 0;
        var results = RunChecks(typeof(ThrowingFirst), typeof(ProbeAttribute));

        Assert.True(ThrowingFirst.Ran == 4 && results.Count == 4,
            $"ThrowingFirst has four checks, two of which fail; {ThrowingFirst.Ran} ran and {results.Count} were reported ({List(results)}). " +
            "The try/catch goes around each check, inside the loop — not around the loop.");
        Assert.True(ResultFor(results, nameof(ThrowingFirst.B_passes)).Outcome == CheckOutcome.Passed
                    && ResultFor(results, nameof(ThrowingFirst.D_passes)).Outcome == CheckOutcome.Passed
                    && ResultFor(results, nameof(ThrowingFirst.A_fails)).Outcome == CheckOutcome.Failed
                    && ResultFor(results, nameof(ThrowingFirst.C_fails_too)).Outcome == CheckOutcome.Failed,
            $"Expected fail, pass, fail, pass; got {List(results)}.");
    }

    [Fact]
    public void Every_check_gets_a_fresh_instance()
    {
        var results = RunChecks(typeof(NeedsFreshInstances), typeof(ProbeAttribute));
        var failed = results.Where(r => r.Outcome != CheckOutcome.Passed).ToList();

        Assert.True(results.Count == 3 && failed.Count == 0,
            $"Each of NeedsFreshInstances' checks passes only on an instance nobody has used yet. Got: {List(results)}" +
            (failed.FirstOrDefault()?.Message is { } m ? $" — \"{m}\"" : "") + ". " +
            "Create the instance inside the loop, once per check, as xUnit does: that's why an xUnit test class's constructor " +
            "runs before every test, and why one test can never leave a mess for the next.");
    }

    [Fact]
    public void An_async_check_that_fails_after_an_await_fails()
    {
        var result = ResultFor(RunChecks(typeof(AsyncFailing), typeof(ProbeAttribute)), nameof(AsyncFailing.FailsLater));

        Assert.True(result.Outcome == CheckOutcome.Failed,
            $"An async check that throws after an await was reported {result.Outcome}. Invoke returned a Task and nobody looked at it: " +
            "an async method doesn't throw when you call it — it hands back a Task that fails later. " +
            "If what Invoke returns is a Task, wait for it and look at how it ended. " +
            "(This exact bug hid in this course's own offline test harness for seven labs.)");
        Assert.True(result.Message?.Contains(AsyncFailing.Why, StringComparison.Ordinal) == true,
            $"The async check threw \"{AsyncFailing.Why}\"; the result says \"{result.Message}\". A faulted Task wraps its exception " +
            "in an AggregateException if you ask .Wait() or .Result; GetAwaiter().GetResult() gives you the original.");
    }

    [Fact]
    public void An_async_check_counts_only_once_it_has_finished()
    {
        AsyncPassing.Finished = false;
        var result = ResultFor(RunChecks(typeof(AsyncPassing), typeof(ProbeAttribute)), nameof(AsyncPassing.FinishesLater));

        Assert.True(result.Outcome == CheckOutcome.Passed, $"An async check that completes was reported {result.Outcome}: {result.Message}");
        Assert.True(AsyncPassing.Finished,
            "The runner reported the async check as passed before it had finished: it was still waiting on its Task.Delay. " +
            "A Task that's still running hasn't passed anything yet. Wait for it.");
    }

    [Fact]
    public void A_check_with_a_skip_reason_is_skipped_and_never_runs()
    {
        Skipping.Ran = 0;
        var results = RunChecks(typeof(Skipping), typeof(ProbeAttribute));
        var skipped = ResultFor(results, nameof(Skipping.Skipped));

        Assert.True(skipped.Outcome == CheckOutcome.Skipped && Skipping.Ran == 0,
            $"[Probe(Skip = \"{Skipping.Reason}\")] was reported {skipped.Outcome}{(Skipping.Ran > 0 ? ", and it ran" : "")}. " +
            "Read the marker on the method — method.GetCustomAttribute(marker) — and look for a public string property called Skip: " +
            "marker.GetProperty(\"Skip\")?.GetValue(attribute). If it's set, don't run the check. You don't know this attribute's " +
            "type at compile time, so you can't write attribute.Skip: you ask for the property by name, like xUnit does.");
        Assert.True(skipped.Message == Skipping.Reason,
            $"A skipped check's message is the reason given; expected \"{Skipping.Reason}\", got \"{skipped.Message}\".");
        Assert.True(ResultFor(results, nameof(Skipping.Runs)).Outcome == CheckOutcome.Passed,
            "The other check in Skipping has no Skip and should have run and passed.");
    }

    [Fact]
    public void A_check_that_needs_arguments_fails_without_stopping_the_run()
    {
        var results = RunChecks(typeof(WantsArguments), typeof(ProbeAttribute));
        var needs = ResultFor(results, nameof(WantsArguments.NeedsANumber));

        Assert.True(needs.Outcome == CheckOutcome.Failed && !string.IsNullOrWhiteSpace(needs.Message),
            $"A check with a parameter can't be run by a runner that has nothing to pass it; it was reported {needs.Outcome} " +
            $"(\"{needs.Message}\"). Report it as Failed with a message that says why — method.GetParameters().Length > 0.");
        Assert.True(ResultFor(results, nameof(WantsArguments.Fine)).Outcome == CheckOutcome.Passed,
            "The check next to it takes no arguments and should still have run and passed.");
    }

    [Fact]
    public void A_fixture_whose_constructor_throws_fails_its_checks()
    {
        var results = RunChecks(typeof(BrokenConstructor), typeof(ProbeAttribute));

        Assert.True(results.Count == 2 && results.All(r => r.Outcome == CheckOutcome.Failed),
            $"BrokenConstructor's constructor throws, so neither of its two checks can run: both fail. Got: {List(results)}.");
        Assert.True(results.All(r => r.Message?.Contains(BrokenConstructor.Why, StringComparison.Ordinal) == true),
            $"The failures should say why: the constructor threw \"{BrokenConstructor.Why}\". Got: " +
            $"{string.Join(" | ", results.Select(r => r.Message))}. Activator.CreateInstance wraps it, like Invoke does.");
    }

    [Fact]
    public void Static_checks_run_and_private_ones_are_ignored()
    {
        StaticAndPrivate.StaticRan = 0;
        StaticAndPrivate.PrivateRan = 0;
        var results = RunChecks(typeof(StaticAndPrivate), typeof(ProbeAttribute));

        Assert.True(StaticAndPrivate.StaticRan == 1 && ResultFor(results, nameof(StaticAndPrivate.StaticCheck)).Outcome == CheckOutcome.Passed,
            $"A public static check should run — Invoke(null, …) — and pass. Got: {List(results)}.");
        Assert.True(StaticAndPrivate.PrivateRan == 0 && results.All(r => r.Check != "PrivateCheck"),
            "A private method marked [Probe] was run. A check is a public method: GetMethods() without BindingFlags.NonPublic.");
        Assert.True(ResultFor(results, nameof(StaticAndPrivate.InstanceCheck)).Outcome == CheckOutcome.Passed,
            "The public instance check should run and pass too.");
    }

    [Fact]
    public void Results_name_the_fixture_and_the_check()
    {
        var results = RunChecks(typeof(Passing), typeof(ProbeAttribute));
        Assert.True(results.Count == 1 && results[0].Fixture == nameof(Passing) && results[0].Check == nameof(Passing.Returns),
            $"Expected one result named Passing / Returns; got {string.Join(", ", results.Select(r => $"'{r.Fixture}' / '{r.Check}'"))}. " +
            "Fixture is type.Name; Check is method.Name.");
    }

    [Fact]
    public void Bad_arguments_are_refused()
    {
        _ = Wiring;
        var noFixture = Record.Exception(() => Wiring.Run(null!, typeof(ProbeAttribute)));
        var noMarker = Record.Exception(() => Wiring.Run(typeof(Passing), null!));
        var notAnAttribute = Record.Exception(() => Wiring.Run(typeof(Passing), typeof(string)));

        Assert.True(noFixture is ArgumentNullException && noMarker is ArgumentNullException,
            $"Run(null, marker) {Said(noFixture)}; Run(fixture, null) {Said(noMarker)}. Both are ArgumentNullException.");
        Assert.True(notAnAttribute is ArgumentException and not ArgumentNullException,
            $"Run(fixture, typeof(string)) {Said(notAnAttribute)}. string isn't an attribute, so no method can carry it: that's a " +
            "mistake by the caller, an ArgumentException — typeof(Attribute).IsAssignableFrom(marker).");
    }

    private static string Said(Exception? ex) => ex is null ? "returned normally" : $"threw {ex.GetType().Name}";
}
