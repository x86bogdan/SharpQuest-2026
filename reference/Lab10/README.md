# Lab 10 — reference solution

Lay this folder's `src/` (and `tests/`) over your own only if it's your theme. Otherwise read it, don't copy it.

| File | Shows |
|---|---|
| `src/Capstone.Api/CatalogueApi.cs` | the whole lab: `AddCatalogue` (the singleton store as `IItemStore`, the enum converter) and `MapCatalogue` (four endpoints in a group, the two that change things in a sub-group behind the key filter). Every handler takes the store as a parameter; none says `new` |
| `src/Capstone.Api/ApiKey.cs` | `Matches`: no configured key means no, compared with `FixedTimeEquals`. `Require`: a ten-line endpoint filter |
| `src/Capstone.Api/Program.cs` | five lines of setup, the seed file read with Lab 08's `PokedexFile`, and a warning at startup when no key is configured |
| `src/Capstone.Api/Wiring/Lab10Wiring.cs` | points the tests at `AddCatalogue` / `MapCatalogue`, so they start the app `Program.cs` starts |
| `src/Capstone.Api/Capstone.Api.http` | every endpoint, with the answer to expect; the key comes from `.env` via `$dotenv` |
| `src/Capstone.Api/appsettings.json` | the seed file's path, and a comment where the key *isn't* |
| `tests/Capstone.Tests/ApiKeyTests.cs` | nine own-code tests over `ApiKey.Matches`, four of them for "nothing configured" |
