// The classes the tests hand to YOUR runner. None of them is an xUnit test — no [Fact] anywhere — so xUnit
// ignores them. Your runner is told to look for [Probe] (or [Sweep]) instead: an attribute it has never
// heard of, which is the point. A runner that only knows its own [Check] isn't a runner, it's a list.
//
// Each test uses fixtures of its own, because xUnit runs test classes in parallel and these keep counts.

namespace SharpQuest.Contracts.Tests.Lab12.Fixtures;

/// <summary>The tests' own marker. It has a Skip property, like [Fact(Skip = "…")].</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class ProbeAttribute : Attribute
{
    public string? Skip { get; set; }
}

/// <summary>A second marker, used only by the RunAll tests, so they find exactly the fixtures below that use it.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class SweepAttribute : Attribute;

/// <summary>A marker that has nothing to do with checks, to show that the marker decides.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class UnrelatedAttribute : Attribute;

public class OnlyMarked
{
    public static int UnmarkedCalls;
    [Probe] public void Marked() { }
    [Unrelated] public void MarkedWithSomethingElse() => Interlocked.Increment(ref UnmarkedCalls);
    public void NotMarked() => Interlocked.Increment(ref UnmarkedCalls);
}

public class Passing
{
    [Probe] public void Returns() { }
}

public class Throwing
{
    public const string Why = "the dragon ate the level";
    [Probe] public void Throws() => throw new InvalidOperationException(Why);
}

public class ThrowingFirst
{
    public static int Ran;
    [Probe] public void A_fails() { Interlocked.Increment(ref Ran); throw new InvalidOperationException("first"); }
    [Probe] public void B_passes() => Interlocked.Increment(ref Ran);
    [Probe] public void C_fails_too() { Interlocked.Increment(ref Ran); throw new ArgumentException("third"); }
    [Probe] public void D_passes() => Interlocked.Increment(ref Ran);
}

/// <summary>Every check here passes only if it is the first thing ever done to its instance.</summary>
public class NeedsFreshInstances
{
    private int _used;
    private void Use() { if (++_used != 1) throw new InvalidOperationException($"this instance was already used by {_used - 1} check(s) before"); }
    [Probe] public void First() => Use();
    [Probe] public void Second() => Use();
    [Probe] public void Third() => Use();
}

public class AsyncFailing
{
    public const string Why = "failed after an await";
    [Probe] public async Task FailsLater()
    {
        await Task.Delay(10);
        throw new InvalidOperationException(Why);
    }
}

public class AsyncPassing
{
    public static volatile bool Finished;
    [Probe] public async Task FinishesLater()
    {
        await Task.Delay(100);
        Finished = true;
    }
}

public class Skipping
{
    public const string Reason = "waiting for the next season";
    public static int Ran;
    [Probe(Skip = Reason)] public void Skipped() => Interlocked.Increment(ref Ran);
    [Probe] public void Runs() { }
}

public class WantsArguments
{
    [Probe] public void NeedsANumber(int n) { }
    [Probe] public void Fine() { }
}

public class BrokenConstructor
{
    public const string Why = "the constructor refused";
    public BrokenConstructor() => throw new InvalidOperationException(Why);
    [Probe] public void One() { }
    [Probe] public void Two() { }
}

public class StaticAndPrivate
{
    public static int StaticRan;
    public static int PrivateRan;
    [Probe] public static void StaticCheck() => Interlocked.Increment(ref StaticRan);
    [Probe] private void PrivateCheck() => Interlocked.Increment(ref PrivateRan);
    [Probe] public void InstanceCheck() { }
}

// ───────── For RunAll: an assembly-wide search ─────────

public class SweepFirst
{
    [Sweep] public void One() { }
    [Sweep] public void Two() { }
}

public class SweepSecond
{
    [Sweep] public void Three() { }
}

/// <summary>Has methods, but none marked with [Sweep]. Must not appear.</summary>
public class SweepNothingHere
{
    [Probe] public void NotASweep() { }
    public void Plain() { }
}

/// <summary>Can't be created, so it isn't run on its own…</summary>
public abstract class SweepBase
{
    [Sweep] public void Inherited() { }
}

/// <summary>…but a class deriving from it is, and runs what it inherited.</summary>
public class SweepDerived : SweepBase
{
    [Sweep] public void Own() { }
}
