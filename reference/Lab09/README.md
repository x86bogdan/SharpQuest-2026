# Lab 09 — reference solution

Lay this folder's `src/` (and `tests/`) over your own only if it's your theme. Otherwise read it, don't copy it.

| File | Shows |
|---|---|
| `src/Capstone.Core/ViewModels/CatalogueViewModel.cs` | the whole lab: one `ObservableCollection` for the life of the window, a subscription to Lab 06's `ItemAdded`, a filter that hides rather than deletes, `Details` announced when `Selected` moves, and two commands built once |
| `src/Capstone.Core/ViewModels/RelayCommand.cs` | the ten lines every MVVM framework ships. `ICommand` is in `System.ObjectModel` — no UI framework anywhere |
| `src/Capstone.Ui/` | the window: `MainWindow.axaml` is all bindings, `MainWindow.axaml.cs` is four lines, and `App.axaml.cs` loads the Lab 08 file before the window opens |
| `tests/Capstone.Tests/CatalogueViewModelTests.cs` | eleven own-code tests over the view model, including one asserting the collection announces an Add and not a Reset |
