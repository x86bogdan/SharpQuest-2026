using SharpQuest.Contracts.Tests.Support;

namespace SharpQuest.Contracts.Tests.Lab11;

/// <summary>Lab 11: where the work happens — in your domain library, and in the database.</summary>
public class ShapeTests : Lab11TestBase
{
    [Fact]
    public void The_database_store_lives_in_your_domain_library()
    {
        using var db = Open(NewPath());

        Assert.True(db.GetType().Assembly == StudentCode.Assembly,
            $"{db.GetType().Name} lives in {db.GetType().Assembly.GetName().Name}. Storage is part of the model, like Lab 08's " +
            $"file: it goes in {StudentCode.AssemblyName}, so the console app, the window and the API can all use it.");
    }

    [Fact]
    public void The_database_does_the_searching()
    {
        using var db = Open(NewPath());
        var type = db.GetType();

        var reached = CodeReach.Student.From(type);
        var queryable = reached.Where(m => m.StartsWith("System.Linq.Queryable.", StringComparison.Ordinal))
            .Select(m => m["System.Linq.Queryable.".Length..]).Distinct().OrderBy(m => m).ToList();

        Assert.True(queryable.Count > 0,
            $"{type.Name} never asks the database a question: nothing in it reaches a LINQ operator on IQueryable " +
            "(Where, OrderBy, FirstOrDefault… on a DbSet). So every lookup loads every row into memory and searches there — " +
            "fine for twenty Pokémon, not for twenty thousand. Write FindById as a query on the DbSet, and EF Core turns it into " +
            "SQL: `SELECT … WHERE Id = @id`. Your Lab 07 LINQ works here unchanged; only the source is different.");
    }
}
