// Lab 12 — Reflection
// Two things that read your code while it runs: a feature driven by an attribute you wrote,
// and the thing that has graded you since week 3 — a test runner. Yours, this time.
//
// Nothing from Labs 02–11 may break. Those checks run every time, as usual.

using System.Reflection;

namespace SharpQuest.Contracts;

/// <summary>One line of an item's details: what to call the value, and the value as text.</summary>
public sealed record DetailRow(string Label, string Value);

/// <summary>What happened to one check.</summary>
public enum CheckOutcome
{
    /// <summary>It ran and returned (or its Task completed) without throwing.</summary>
    Passed,
    /// <summary>It threw, or it could not be run at all.</summary>
    Failed,
    /// <summary>Its marker gave a reason to skip it. It never ran.</summary>
    Skipped,
}

/// <summary>
/// One check's result. <paramref name="Fixture"/> is the class's <c>Name</c>, <paramref name="Check"/> the method's.
/// <paramref name="Message"/> says why it failed or was skipped — for a failure, the message of the exception
/// the check itself threw — and is null for a pass.
/// </summary>
public sealed record CheckResult(string Fixture, string Check, CheckOutcome Outcome, string? Message);

/// <summary>
/// Tells the Lab 12 tests where your attributes are and how to call your reflection code.
/// Implement once, in src/Capstone.Core/Wiring/. The attributes, <c>Describe</c> and the runner
/// all live in Capstone.Core too; the wiring only points at them.
/// </summary>
public interface ILab12Wiring
{
    // ───────── Part 1: an attribute of your own, and a feature it drives ─────────

    /// <summary>
    /// Your label attribute: a class you wrote, deriving from <see cref="Attribute"/>, that goes on
    /// <b>properties</b> (say so with <c>[AttributeUsage]</c>) and whose constructor takes the label as its
    /// <b>first argument, a string</b>: <c>[Show("Trainer")]</c>. Put it on the properties of your model
    /// that a person should see — at least two on every kind.
    /// </summary>
    Type LabelAttribute { get; }

    /// <summary>Your kinds, from Lab 04. Same meaning as <see cref="ILab04Wiring.KindTypes"/>.</summary>
    IReadOnlyList<Type> KindTypes { get; }

    /// <summary>One item of that kind. Same meaning as <see cref="ILab04Wiring.CreateOfKind"/>.</summary>
    IItem CreateOfKind(int kindIndex, int seed);

    /// <summary>
    /// One row per public instance property of <paramref name="item"/> that carries your label attribute
    /// (inherited properties included): the attribute's label, and the property's value as text —
    /// <c>ToString()</c>, or an empty string for null. Properties without the attribute don't appear.
    /// <list type="bullet">
    /// <item><b>Any object, not only your items.</b> The tests also hand it a class your code has never
    ///       seen — one they build while running — so the answer has to come from reflection, not from a
    ///       <c>switch</c> over your types.</item>
    /// <item>An object with nothing labelled gives an empty list. Null is an <see cref="ArgumentNullException"/>.</item>
    /// <item>Order is up to you (the stretch task is about order).</item>
    /// </list>
    /// </summary>
    IReadOnlyList<DetailRow> Describe(object item);

    // ───────── Part 2: a test runner of your own ─────────

    /// <summary>
    /// Your check attribute: a class you wrote, deriving from <see cref="Attribute"/>, that goes on
    /// <b>methods</b>. Mark at least three checks about your own model with it, in Capstone.Core, and your
    /// runner runs them (<see cref="RunAll"/>). They have to call your model's code, and they have to pass.
    /// </summary>
    Type CheckAttribute { get; }

    /// <summary>
    /// Runs every check in <paramref name="fixture"/>: each <b>public</b> method, instance or static, that
    /// carries the <paramref name="marker"/> attribute. This is what xUnit does with <c>[Fact]</c>, and
    /// it works for <b>any</b> marker — the tests hand you attributes of their own.
    /// <list type="bullet">
    /// <item><b>A fresh instance for every check</b> (public parameterless constructor), as xUnit does.
    ///       If the constructor throws, each of the fixture's instance checks fails with that exception's message.</item>
    /// <item>A check passes if it returns. It fails if it throws — and the message is the check's <i>own</i>
    ///       exception's, not "Exception has been thrown by the target of an invocation".</item>
    /// <item>A check that returns a <see cref="Task"/> is <b>awaited</b>: it passes or fails when the Task does.</item>
    /// <item>A check that needs arguments can't be run: it fails, with a message saying so.</item>
    /// <item>If the marker has a public <c>string Skip</c> property and it is set on a check — like
    ///       <c>[Fact(Skip = "…")]</c> — the check is <see cref="CheckOutcome.Skipped"/> with that reason, and never runs.</item>
    /// <item>One check failing never stops the others. <see cref="Run"/> itself only throws for bad arguments:
    ///       null is an <see cref="ArgumentNullException"/>; a marker that isn't an attribute is an <see cref="ArgumentException"/>.</item>
    /// </list>
    /// </summary>
    IReadOnlyList<CheckResult> Run(Type fixture, Type marker);

    /// <summary>
    /// Every check in <paramref name="assembly"/>: <see cref="Run"/> for each non-abstract class that has at
    /// least one public method carrying <paramref name="marker"/> — its own or inherited. Classes with none
    /// don't appear; an abstract class isn't run by itself (it can't be created), but the classes deriving from it are.
    /// </summary>
    IReadOnlyList<CheckResult> RunAll(Assembly assembly, Type marker);
}
