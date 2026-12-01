namespace SharpQuest.Contracts.Tests.Lab11;

/// <summary>
/// Lab 11: the store, kept in a file that outlives the program. Every check closes the database and opens
/// it again — that is the only way to know something was really written.
/// </summary>
public class FileTests : Lab11TestBase
{
    [Fact]
    public void A_new_database_is_an_empty_store()
    {
        using var db = Open(NewPath());

        Assert.True(db.Count == 0 && db.All().Count == 0,
            $"A database that was just created holds {db.Count} items. A new file is an empty store.");
    }

    [Fact]
    public void What_was_added_is_there_after_reopening()
    {
        var path = NewPath();
        Seed(path, 1, 2, 3);

        using var again = Open(path);

        Assert.True(again.Count == 3,
            $"Three items were added, the database was closed and opened again, and it holds {again.Count}. " +
            "Is SaveChanges() being called? Without it, EF Core keeps the changes in memory and the file never hears of them.");
    }

    [Fact]
    public void The_order_survives_reopening()
    {
        var path = NewPath();
        var items = Seed(path, 7, 3, 9, 1);

        using var again = Open(path);

        Assert.True(Ids(again.All()) == Ids(items),
            $"Added {Ids(items)} and got back {Ids(again.All())}. A table has no order of its own — without ORDER BY, SQL " +
            "hands rows back however it likes. Keep a column that records the order they were added in, and sort by it.");
    }

    [Fact]
    public void Every_field_survives_reopening()
    {
        var path = NewPath();
        var items = Seed(path, 1, 2, 3);

        using var again = Open(path);

        foreach (var item in items)
        {
            var back = again.FindById(item.Id);
            Assert.True(back is not null, $"'{item.DisplayName}' was added, and after reopening FindById(\"{item.Id}\") found nothing.");
            AssertSameItem(item, back!);
        }
    }

    [Fact]
    public void Every_kind_survives_reopening()
    {
        var path = NewPath();
        var kinds = OneOfEachKind();
        using (var db = Open(path))
            foreach (var item in kinds) db.Add(item);
        Forget();

        using var again = Open(path);

        foreach (var item in kinds)
        {
            var back = again.FindById(item.Id);
            Assert.True(back is not null, $"A {item.GetType().Name} was added, and after reopening it wasn't there.");
            AssertSameItem(item, back!);
        }
    }

    [Fact]
    public void A_removal_survives_reopening()
    {
        var path = NewPath();
        var items = Seed(path, 1, 2, 3);
        using (var db = Open(path))
            Assert.True(db.Remove(items[1].Id), $"Remove(\"{items[1].Id}\") returned false for an item that is there.");
        Forget();

        using var again = Open(path);

        Assert.True(again.FindById(items[1].Id) is null && again.Count == 2,
            $"'{items[1].Id}' was removed, and after reopening the store holds {Ids(again.All())}.");
    }

    [Fact]
    public void Removing_what_isnt_there_is_false()
    {
        using var db = Open(NewPath());
        db.Add(Wiring.CreateSample(1));

        Assert.False(db.Remove("no-such-thing"), "Remove returned true for an Id that was never there.");
        Assert.Equal(1, db.Count);
    }

    [Fact]
    public void A_taken_id_is_refused_and_changes_nothing()
    {
        var path = NewPath();
        Seed(path, 1, 2);

        using (var db = Open(path))
        {
            var ex = Record.Exception(() => db.Add(Wiring.CreateSample(1)));
            Assert.True(ex is ArgumentException,
                ex is null
                    ? "A second item with a taken Id was accepted."
                    : $"A second item with a taken Id threw {ex.GetType().Name}: {ex.Message}. Lab 02's rule still holds: " +
                      "ArgumentException. A unique index makes the database refuse it too — but then the exception is EF Core's " +
                      "DbUpdateException, so check first, or catch it and throw the one the contract promises.");
        }
        Forget();

        using var again = Open(path);
        Assert.Equal(2, again.Count);
    }

    [Fact]
    public void Null_is_refused()
    {
        using var db = Open(NewPath());

        var ex = Record.Exception(() => db.Add(null!));

        Assert.IsAssignableFrom<ArgumentNullException>(ex);
    }

    [Fact]
    public void An_unknown_id_is_null()
    {
        var path = NewPath();
        Seed(path, 1, 2);

        using var again = Open(path);

        Assert.Null(again.FindById("no-such-thing"));
    }

    [Fact]
    public void All_is_a_snapshot()
    {
        using var db = Open(NewPath());
        db.Add(Wiring.CreateSample(1));

        var before = db.All();
        Assert.True(before.Count == 1,
            $"One item was added and All() returned {before.Count}. If it's 0: is SaveChanges() being called? Until it is, the " +
            "change exists only in the DbContext, which is thrown away at the end of the method.");
        db.Add(Wiring.CreateSample(2));

        Assert.True(before.Count == 1,
            $"A list returned by All() grew from 1 to {before.Count} when something was added afterwards. Lab 02's rule: All() is a snapshot.");
    }

    [Fact]
    public void Two_files_are_two_databases()
    {
        var first = NewPath();
        var second = NewPath();
        Seed(first, 1, 2, 3);

        using var other = Open(second);

        Assert.True(other.Count == 0,
            $"Three items went into one file, and a different file opened with {other.Count}. The path decides where the data " +
            "lives — a connection string written into the code, or a DbContext configured once and shared, ignores it.");
    }

    [Fact]
    public void A_missing_folder_is_created()
    {
        var path = NewPathInMissingFolder();

        using (var db = Open(path))
            db.Add(Wiring.CreateSample(1));
        Forget();

        Assert.True(File.Exists(path),
            "Open was given a path whose folder didn't exist yet, and no database file appeared there. SQLite creates the file, " +
            "but not the folders on the way to it — that part is yours (Directory.CreateDirectory).");
    }

    [Fact]
    public void A_file_that_isnt_a_database_is_an_error()
    {
        var path = NewPath();
        File.WriteAllText(path, "this is a shopping list, not a database");
        var wiring = Wiring;

        var ex = Record.Exception(() => { using var db = wiring.Open(path); _ = db.Count; });

        Assert.True(ex is InvalidDataException,
            ex is null
                ? "A text file was opened as a database without complaint. It isn't one — and quietly treating it as an empty " +
                  "store is how the next save destroys whatever it really was."
                : $"Opening a text file as a database threw {ex.GetType().Name}: {ex.Message}. That's the right instinct; the " +
                  "contract asks for InvalidDataException — catch what SQLite throws and say it in the contract's terms, as in Lab 08.");
    }
}
