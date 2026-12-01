// Lab 11 — A database
// The same store, kept in SQLite instead of in memory or in a JSON file — with a table for the
// "parent" side of your model and a real relationship between the two.
//
// Nothing from Labs 02–10 may break. Those checks run every time, as usual.

namespace SharpQuest.Contracts;

/// <summary>
/// Your store, kept in a SQLite database file. Everything <see cref="IItemStore"/> promised still holds —
/// insertion order, a duplicate Id refused, null refused, <c>All()</c> a snapshot — and now it also
/// survives closing the program: dispose it, open the same file again, and everything is still there.
///
/// <para><b>The relationship.</b> Your capstone has a natural "parent and children": a trainer and the
/// Pokémon they caught, a playlist and its songs, a team and its drivers. The contract calls the parent a
/// <b>group</b>, because that is the only thing all of them have in common. A group has a unique, non-blank
/// name. An item is in <b>at most one</b> group at a time — which is exactly what makes it one-to-many:
/// one group, many items; one item, one group or none. In the database that is two tables and a
/// foreign key, and the tests look at the file to check the foreign key is really there.</para>
///
/// <para><b>Groups your model creates by itself count too.</b> If adding an item already says who it
/// belongs to (a caught Pokémon knows its trainer), the store records that — creating the group if it
/// has to.</para>
/// </summary>
public interface IItemDatabase : IItemStore, IDisposable
{
    /// <summary>Every group's name, in the order the groups were created.</summary>
    IReadOnlyList<string> Groups();

    /// <summary>
    /// Creates an empty group. A blank name, or one that is already taken (exactly, case-sensitive),
    /// is an <see cref="ArgumentException"/>.
    /// </summary>
    void AddGroup(string name);

    /// <summary>
    /// Removes the group. <b>Its items stay in the store</b>, in no group at all — deleting a playlist
    /// doesn't delete the songs. True if there was such a group.
    /// </summary>
    bool RemoveGroup(string name);

    /// <summary>
    /// Puts the item in the group, taking it out of whichever group it was in before.
    /// An Id or a group that doesn't exist is an <see cref="ArgumentException"/>.
    /// </summary>
    void Assign(string itemId, string group);

    /// <summary>The name of the item's group, or null if it is in none (or doesn't exist).</summary>
    string? GroupOf(string itemId);

    /// <summary>The group's items, in store order. Empty for a group with nothing in it, or no such group.</summary>
    IReadOnlyList<IItem> ItemsIn(string group);
}

/// <summary>
/// Tells the Lab 11 tests how to open your database. Implement once, in src/Capstone.Core/Wiring/.
///
/// <para><b>The schema is built by migrations.</b> <see cref="Open"/> brings the database up to date with
/// <c>Database.Migrate()</c> — never <c>EnsureCreated()</c>, which can build a database but never change
/// one. The tests check the file for EF Core's migration history, and check that every migration in your
/// code has been applied.</para>
/// </summary>
public interface ILab11Wiring
{
    /// <summary>A valid item; same contract as <see cref="ILab02Wiring.CreateSample"/>.</summary>
    IItem CreateSample(int seed);

    /// <summary>Your kinds, from Lab 04. Same meaning as <see cref="ILab04Wiring.KindTypes"/>.</summary>
    IReadOnlyList<Type> KindTypes { get; }

    /// <summary>One item of that kind. Same meaning as <see cref="ILab04Wiring.CreateOfKind"/>.</summary>
    IItem CreateOfKind(int kindIndex, int seed);

    /// <summary>
    /// Opens the database in the file at <paramref name="path"/>, creating it — and any folder on the way —
    /// if it isn't there yet, and applying any migration it hasn't had. Disposing the result closes it.
    /// <list type="bullet">
    /// <item>A file that exists but isn't a SQLite database is an <see cref="InvalidDataException"/>
    ///       (the same rule as Lab 08: corrupt is not the same as missing).</item>
    /// <item>A null or blank path is a programming error.</item>
    /// </list>
    /// </summary>
    IItemDatabase Open(string path);
}
