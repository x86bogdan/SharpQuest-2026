using Avalonia.Controls;
using Avalonia.Markup.Xaml;

namespace Capstone.Ui;

public partial class MainWindow : Window
{
    public MainWindow() => AvaloniaXamlLoader.Load(this);

    // Deliberately empty. Anything that would go here belongs on the view model,
    // where it can be tested — which is the whole argument of this lab.
}
