using System.Text.Json;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Capstone.Core.Json;
using Capstone.Core.Storage;
using Capstone.Core.ViewModels;

namespace Capstone.Ui;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Lab 08's file, read before the window opens. Nothing saved yet is an empty Pokédex,
            // which is exactly what you want the first time someone runs this.
            var path = Path.Combine(AppContext.BaseDirectory, "data", "saved-pokedex.json");
            var dex = new PokedexFile().LoadAsync(path).GetAwaiter().GetResult();

            desktop.MainWindow = new MainWindow { DataContext = new CatalogueViewModel(dex) };
        }

        base.OnFrameworkInitializationCompleted();
    }
}
