using System.Windows.Input;

namespace Capstone.Core.ViewModels;

/// <summary>
/// A button, as an object. Every MVVM framework ships one of these and they are all this class:
/// something to run, an optional question about whether it can run, and an event that tells the
/// button to ask the question again.
/// <para>
/// <c>ICommand</c> lives in <c>System.ObjectModel</c>, not in WPF or Avalonia — which is why this
/// file, and the view model that uses it, compile and run with no UI framework anywhere in sight.
/// </para>
/// </summary>
public sealed class RelayCommand(Action<object?> run, Func<object?, bool>? can = null) : ICommand
{
    private readonly Action<object?> _run = run ?? throw new ArgumentNullException(nameof(run));

    /// <summary>Raised when the answer to <see cref="CanExecute"/> might have changed.</summary>
    public event EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter) => can?.Invoke(parameter) ?? true;

    public void Execute(object? parameter)
    {
        if (CanExecute(parameter)) _run(parameter);
    }

    /// <summary>Tell the button to ask again. Nothing else notices on its own.</summary>
    public void RaiseCanExecuteChanged() => CanExecuteChanged?.Invoke(this, EventArgs.Empty);
}
