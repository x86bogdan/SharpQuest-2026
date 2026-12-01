namespace SharpQuest.Contracts.Tests.Lab11;

/// <summary>
/// Lab 11: one-to-many. A group has many items; an item is in one group or none. In the database, two
/// tables and a foreign key — and the rule for what happens to the children when the parent goes.
/// </summary>
public class RelationshipTests : Lab11TestBase
{
    /// <summary>A fresh database holding these samples, already reopened once, with groups made on it.</summary>
    private IItemDatabase WithGroups(string path, int[] seeds, params string[] groups)
    {
        Seed(path, seeds);
        var db = Open(path);
        foreach (var group in groups) db.AddGroup(group);
        return db;
    }

    [Fact]
    public void A_new_group_has_nothing_in_it()
    {
        using var db = WithGroups(NewPath(), [1, 2], "Team Rocket");

        Assert.Empty(db.ItemsIn("Team Rocket"));
        Assert.Contains("Team Rocket", db.Groups());
    }

    [Fact]
    public void An_assigned_item_is_in_its_group()
    {
        var path = NewPath();
        using var db = WithGroups(path, [1, 2, 3], "Misty");
        var id = db.All()[1].Id;

        db.Assign(id, "Misty");

        Assert.True(Ids(db.ItemsIn("Misty")) == id, $"'{id}' was assigned to Misty, and Misty's items are [{Ids(db.ItemsIn("Misty"))}].");
        Assert.Equal("Misty", db.GroupOf(id));
    }

    [Fact]
    public void A_group_lists_its_items_in_store_order()
    {
        using var db = WithGroups(NewPath(), [5, 1, 9, 3], "Brock");
        var all = db.All();

        foreach (var item in all.Reverse()) db.Assign(item.Id, "Brock");

        Assert.True(Ids(db.ItemsIn("Brock")) == Ids(all),
            $"All four were assigned (last first), and the group lists {Ids(db.ItemsIn("Brock"))}. Store order is {Ids(all)} — " +
            "sort by the same column All() does.");
    }

    [Fact]
    public void An_item_is_in_one_group_at_a_time()
    {
        using var db = WithGroups(NewPath(), [1, 2], "Misty", "Brock");
        var id = db.All()[0].Id;

        db.Assign(id, "Misty");
        db.Assign(id, "Brock");

        Assert.True(db.ItemsIn("Misty").Count == 0 && Ids(db.ItemsIn("Brock")) == id,
            $"'{id}' was assigned to Misty and then to Brock, and now Misty has [{Ids(db.ItemsIn("Misty"))}] and Brock " +
            $"[{Ids(db.ItemsIn("Brock"))}]. That's the *many* side of one-to-many: the item holds one foreign key, so it can " +
            "only point at one group. A link table would make it many-to-many — a different relationship.");
    }

    [Fact]
    public void An_ungrouped_item_has_no_group()
    {
        using var db = WithGroups(NewPath(), [1], "Misty");

        Assert.Null(db.GroupOf(db.All()[0].Id));
        Assert.Null(db.GroupOf("no-such-thing"));
    }

    [Fact]
    public void The_relationship_survives_reopening()
    {
        var path = NewPath();
        string first, second;
        using (var db = WithGroups(path, [1, 2, 3], "Misty", "Brock"))
        {
            first = db.All()[0].Id;
            second = db.All()[2].Id;
            db.Assign(first, "Misty");
            db.Assign(second, "Brock");
        }
        Forget();

        using var again = Open(path);

        Assert.True(again.GroupOf(first) == "Misty" && again.GroupOf(second) == "Brock",
            $"After reopening, '{first}' is in {again.GroupOf(first) ?? "no group"} (was Misty) and '{second}' in " +
            $"{again.GroupOf(second) ?? "no group"} (was Brock).");
        Assert.True(Ids(again.ItemsIn("Misty")) == first, $"After reopening, Misty's items are [{Ids(again.ItemsIn("Misty"))}].");
    }

    [Fact]
    public void Removing_an_item_takes_it_out_of_its_group()
    {
        using var db = WithGroups(NewPath(), [1, 2], "Misty");
        var all = db.All();
        foreach (var item in all) db.Assign(item.Id, "Misty");

        db.Remove(all[0].Id);

        Assert.True(Ids(db.ItemsIn("Misty")) == all[1].Id,
            $"'{all[0].Id}' was removed from the store and Misty still lists [{Ids(db.ItemsIn("Misty"))}].");
    }

    [Fact]
    public void Removing_a_group_keeps_its_items()
    {
        var path = NewPath();
        using (var db = WithGroups(path, [1, 2, 3], "Misty"))
        {
            foreach (var item in db.All()) db.Assign(item.Id, "Misty");

            Assert.True(db.RemoveGroup("Misty"), "RemoveGroup returned false for a group that exists.");
            Assert.False(db.RemoveGroup("Misty"), "RemoveGroup returned true the second time, for a group that's gone.");
        }
        Forget();

        using var again = Open(path);

        Assert.True(again.Count == 3,
            $"A group holding three items was removed, and the store now holds {again.Count}. Deleting a playlist doesn't delete " +
            "the songs. EF Core's default for a required foreign key is cascade delete, and for an optional one it only clears the " +
            "children it happens to have loaded. Make the key optional (nullable) and say OnDelete(DeleteBehavior.SetNull), so the " +
            "database itself does it.");
        Assert.True(again.All().All(i => again.GroupOf(i.Id) is null),
            "After the group was removed, some of its items still say they belong to it.");
        Assert.DoesNotContain("Misty", again.Groups());
    }

    [Fact]
    public void Group_names_are_unique_and_never_blank()
    {
        using var db = WithGroups(NewPath(), [1], "Misty");

        var taken = Record.Exception(() => db.AddGroup("Misty"));
        var blank = Record.Exception(() => db.AddGroup("  "));

        Assert.True(taken is ArgumentException,
            $"A second group called Misty {(taken is null ? "was accepted" : $"threw {taken.GetType().Name}")}. It's an ArgumentException — " +
            "and a unique index on the name makes the database agree.");
        Assert.True(blank is ArgumentException,
            $"A blank group name {(blank is null ? "was accepted" : $"threw {blank.GetType().Name}")}. It's an ArgumentException.");
        Assert.True(db.Groups().Count(g => g == "Misty") == 1, "There are now two groups called Misty.");
    }

    [Fact]
    public void Assigning_to_something_that_isnt_there_is_an_error()
    {
        using var db = WithGroups(NewPath(), [1], "Misty");
        var id = db.All()[0].Id;

        var noItem = Record.Exception(() => db.Assign("no-such-thing", "Misty"));
        var noGroup = Record.Exception(() => db.Assign(id, "Nobody"));

        Assert.True(noItem is ArgumentException,
            $"Assigning an Id that isn't in the store {(noItem is null ? "did nothing and said nothing" : $"threw {noItem.GetType().Name}")}. ArgumentException.");
        Assert.True(noGroup is ArgumentException,
            $"Assigning to a group that doesn't exist {(noGroup is null ? "was accepted" : $"threw {noGroup.GetType().Name}")}. " +
            "ArgumentException — quietly creating the group turns every typo into a new group.");
        Assert.Null(db.GroupOf(id));
    }

    [Fact]
    public void Groups_are_listed_in_the_order_they_were_made()
    {
        using var db = WithGroups(NewPath(), [1], "Misty", "Brock", "Ash K.", "Erika");

        var mine = db.Groups().Where(g => g is "Misty" or "Brock" or "Ash K." or "Erika").ToList();

        Assert.True(string.Join(",", mine) == "Misty,Brock,Ash K.,Erika",
            $"Groups were made as Misty, Brock, Ash K., Erika and are listed as {string.Join(", ", mine)}.");
    }

    [Fact]
    public void The_database_declares_a_foreign_key()
    {
        var path = NewPath();
        using (Open(path)) { }
        Forget();

        var keys = DatabaseFile.ForeignKeys(path);

        Assert.True(keys.Count > 0,
            $"The database has tables ({string.Join(", ", DatabaseFile.Tables(path))}) but no foreign key between them. A group name " +
            "kept in a text column is a label, not a relationship: nothing stops it pointing at a group that doesn't exist. Give the " +
            "item a navigation property to its group (and the group a list of items), and EF Core writes the foreign key.");
    }
}
