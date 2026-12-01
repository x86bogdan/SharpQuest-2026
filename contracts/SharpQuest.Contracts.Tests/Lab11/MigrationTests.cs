using System.Reflection;
using SharpQuest.Contracts.Tests.Support;

namespace SharpQuest.Contracts.Tests.Lab11;

/// <summary>
/// Lab 11: the schema comes from migrations — files in your repository that say how the database changes,
/// one step at a time — and never from EnsureCreated(), which can build a database but never change one.
/// Checked by reading the file itself.
/// </summary>
public class MigrationTests : Lab11TestBase
{
    private const string MigrationBase = "Microsoft.EntityFrameworkCore.Migrations.Migration";
    private const string MigrationAttribute = "Microsoft.EntityFrameworkCore.Migrations.MigrationAttribute";

    /// <summary>The migrations compiled into Capstone.Core, by the Id EF Core gives them.</summary>
    private static IReadOnlyList<string> MigrationsInYourCode()
    {
        var ids = new List<string>();
        foreach (var type in StudentCode.Assembly.GetTypes())
        {
            if (type.IsAbstract || !InheritsFrom(type, MigrationBase)) continue;
            var attribute = type.CustomAttributes.FirstOrDefault(a => a.AttributeType.FullName == MigrationAttribute);
            if (attribute?.ConstructorArguments.FirstOrDefault().Value is string id) ids.Add(id);
        }
        return ids.OrderBy(id => id, StringComparer.Ordinal).ToList();
    }

    private static bool InheritsFrom(Type type, string fullName)
    {
        for (var t = type.BaseType; t is not null; t = t.BaseType)
            if (t.FullName == fullName) return true;
        return false;
    }

    [Fact]
    public void The_database_was_built_by_migrations()
    {
        var path = NewPath();
        using (var db = Open(path)) db.Add(Wiring.CreateSample(1));
        Forget();

        Assert.True(DatabaseFile.HasMigrationHistory(path) && DatabaseFile.AppliedMigrations(path).Count > 0,
            "The database file has no migration history (__EFMigrationsHistory). That's what EnsureCreated() leaves behind: " +
            "a database built once from the model, which can never be changed without being thrown away. Use Database.Migrate().");
    }

    [Fact]
    public void Your_migrations_are_in_your_code()
    {
        _ = Wiring;   // "not started" rather than a lone check on an empty template

        var mine = MigrationsInYourCode();

        Assert.True(mine.Count > 0,
            $"{StudentCode.AssemblyName} contains no migrations. `dotnet ef migrations add InitialCreate --project src/Capstone.Core` " +
            "writes them — and they are source code: commit them, like everything else.");
    }

    [Fact]
    public void Every_migration_in_your_code_has_been_applied()
    {
        var path = NewPath();
        using (Open(path)) { }
        Forget();

        var mine = MigrationsInYourCode();
        var applied = DatabaseFile.AppliedMigrations(path);
        var missing = mine.Except(applied, StringComparer.Ordinal).ToList();

        Assert.True(mine.Count > 0 && missing.Count == 0,
            mine.Count == 0
                ? "There are no migrations in your code to apply."
                : $"Open left these migrations unapplied: {string.Join(", ", missing)}. Database.Migrate() applies every one " +
                  "the file hasn't had yet; if it isn't called on every Open, a database made last week never gets this week's columns.");
    }

    [Fact]
    public void The_parents_and_the_children_have_tables_of_their_own()
    {
        var path = NewPath();
        using (Open(path)) { }
        Forget();

        var tables = DatabaseFile.Tables(path);

        Assert.True(tables.Count >= 2,
            $"The database has {(tables.Count == 0 ? "no tables" : "one table, " + tables[0])}. A one-to-many relationship is two " +
            "tables — one for the groups, one for the items — joined by a foreign key.");
    }
}
