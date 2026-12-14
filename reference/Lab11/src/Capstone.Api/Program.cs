using Capstone.Api;
using Capstone.Core.Storage;
using SharpQuest.Contracts;

// A third front end over the same model. The console app prints the Pokédex, the window shows it,
// and this answers questions about it over HTTP — to a browser, to a .http file, to anyone.

var builder = WebApplication.CreateBuilder(args);
// CreateBuilder has already read, in this order, each one overriding the last:
//   appsettings.json → appsettings.{Environment}.json → user secrets (Development only) → environment variables → args
// That order is the whole story of where secrets go: the first two are committed, the rest are not.

builder.Services.AddCatalogue();

var app = builder.Build();

// Start with whatever the seed file holds — Lab 08's loader, reading Lab 08's format.
// Only into an empty store: with a database behind it (Lab 11), the second run already has them.
var store = app.Services.GetRequiredService<IItemStore>();       // the same singleton every request will get
if (store.Count == 0 && app.Configuration["Capstone:SeedFile"] is { Length: > 0 } seed)
{
    var loaded = await new PokedexFile().LoadAsync(Path.Combine(app.Environment.ContentRootPath, seed));
    foreach (var item in loaded.All())
        store.Add(item);
}

if (string.IsNullOrEmpty(app.Configuration[ApiConventions.ApiKeySetting]))
    app.Logger.LogWarning("No {Setting} is configured, so nothing can be added or deleted. " +
                          "Run: dotnet user-secrets set \"{Setting}\" \"<a long random string>\"",
                          ApiConventions.ApiKeySetting, ApiConventions.ApiKeySetting);

app.MapCatalogue();

app.Run();
