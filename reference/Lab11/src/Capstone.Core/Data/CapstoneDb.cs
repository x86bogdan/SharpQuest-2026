using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Capstone.Core.Data;

/// <summary>
/// The database, as EF Core sees it: two tables, and how they relate. Everything EF Core knows about the
/// schema comes from here — and <c>dotnet ef migrations add</c> turns the difference between this and the
/// last migration into a new one.
/// </summary>
public sealed class CapstoneDb(DbContextOptions<CapstoneDb> options) : DbContext(options)
{
    public DbSet<PokemonRow> Pokemon => Set<PokemonRow>();

    public DbSet<TrainerRow> Trainers => Set<TrainerRow>();

    /// <summary>
    /// A SQLite file at this path. <c>Pooling = false</c>: without it the connection stays open after the
    /// store is disposed, and on Windows you then can't delete or move the file.
    /// </summary>
    public static DbContextOptions<CapstoneDb> OptionsFor(string path) =>
        new DbContextOptionsBuilder<CapstoneDb>()
            .UseSqlite(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString())
            .Options;

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<PokemonRow>(pokemon =>
        {
            pokemon.ToTable("Pokemon");
            pokemon.HasKey(p => p.Position);
            pokemon.HasIndex(p => p.Id).IsUnique();

            // Said out loud, not left to convention. The first migration EF Core generated for this model made the Id
            // column NULL-able, although the C# property is a non-nullable `required string`. One line fixes it — and the
            // lesson is the habit: read the migration EF writes before you trust it.
            pokemon.Property(p => p.Id).IsRequired();

            // Enums as their names, so the file reads "Fire" rather than 3 — and survives someone reordering the enum.
            pokemon.Property(p => p.PrimaryType).HasConversion<string>();
            pokemon.Property(p => p.SecondaryType).HasConversion<string>();

            // The relationship. One trainer, many Pokémon; a Pokémon points at one trainer or none.
            // SetNull: deleting a trainer leaves their Pokémon in the Pokédex, ownerless — and it is the database
            // that does it, so it happens whether or not EF Core has those rows loaded.
            pokemon.HasOne(p => p.Owner)
                   .WithMany(t => t.Pokemon)
                   .HasForeignKey(p => p.OwnerPosition)
                   .OnDelete(DeleteBehavior.SetNull);
        });

        model.Entity<TrainerRow>(trainer =>
        {
            trainer.ToTable("Trainers");
            trainer.HasKey(t => t.Position);
            trainer.HasIndex(t => t.Name).IsUnique();
        });
    }
}

/// <summary>
/// How <c>dotnet ef</c> makes a CapstoneDb when it builds a migration. It never opens this file;
/// it only needs to know which provider the model is for.
/// </summary>
public sealed class DesignTimeCapstoneDb : IDesignTimeDbContextFactory<CapstoneDb>
{
    public CapstoneDb CreateDbContext(string[] args) => new(CapstoneDb.OptionsFor("design-time.db"));
}
