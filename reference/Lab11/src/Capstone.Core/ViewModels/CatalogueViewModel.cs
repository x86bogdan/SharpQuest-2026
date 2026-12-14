using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using Capstone.Core.Model;
using Capstone.Core.Storage;
using SharpQuest.Contracts;

namespace Capstone.Core.ViewModels;

/// <summary>
/// Everything the window shows, and nothing about how it shows it.
///
/// <para>There is no <c>using Avalonia</c> or <c>using System.Windows</c> anywhere in this file, and
/// that is the point: the window binds to this, the tests drive this, and neither one knows about
/// the other. It is also why the Lab 09 checks can run on a build server with no screen.</para>
///
/// <para>The live list is Lab 06 collecting its debt: the Pokédex announces new entries, this class
/// is subscribed, and the window updates because the collection it is bound to changed. Nobody
/// refreshes anything.</para>
/// </summary>
public sealed class CatalogueViewModel : ICatalogueViewModel
{
    private readonly Pokedex _dex;
    private readonly ObservableCollection<IItem> _shown = [];
    private string _filter = "";
    private IItem? _selected;

    public CatalogueViewModel(IItemStore store)
    {
        _dex = store as Pokedex
            ?? throw new ArgumentException($"The catalogue needs a Pokedex, not {store?.GetType().Name ?? "null"}.", nameof(store));

        // One collection, for the life of the window. The binding keeps this instance.
        _shown.CollectionChanged += (_, _) => Announce(nameof(Count));

        AddCommand = new RelayCommand(parameter => _dex.Add((IItem)parameter!), parameter => parameter is IItem);
        RemoveCommand = new RelayCommand(_ => RemoveSelected(), _ => Selected is not null);

        _dex.ItemAdded += OnItemAdded;      // Lab 06, doing the job it was written for
        Refill();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public IEnumerable<IItem> Items => _shown;

    public int Count => _shown.Count;

    public ICommand AddCommand { get; }

    public ICommand RemoveCommand { get; }

    public string Filter
    {
        get => _filter;
        set
        {
            var wanted = value ?? "";          // a binding hands you null the moment the box is cleared
            if (wanted == _filter) return;     // nothing changed, so nobody needs telling

            _filter = wanted;
            Announce();
            Refill();
        }
    }

    public IItem? Selected
    {
        get => _selected;
        set
        {
            if (ReferenceEquals(value, _selected)) return;

            _selected = value;
            Announce();
            Announce(nameof(Details));                      // Details is computed from it
            ((RelayCommand)RemoveCommand).RaiseCanExecuteChanged();   // and so is the Delete button
        }
    }

    public string Details => _selected switch
    {
        null => "Nothing selected.",
        IDescribable describable => describable.Describe(),
        var item => item.DisplayName,
    };

    /// <summary>A new entry arrived in the Pokédex. Show it if the search box says so.</summary>
    private void OnItemAdded(IItem item)
    {
        if (Matches(item)) _shown.Add(item);
    }

    private void RemoveSelected()
    {
        if (_selected is not { } doomed) return;

        _dex.Remove(doomed.Id);
        _shown.Remove(doomed);
        Selected = null;                // nothing to describe any more
    }

    /// <summary>
    /// Rebuild the visible list in place. Clearing and refilling announces a Reset, which is fine
    /// for a filter change — but never for a single arrival, which is why <see cref="OnItemAdded"/>
    /// adds one item instead of calling this.
    /// </summary>
    private void Refill()
    {
        _shown.Clear();
        foreach (var item in _dex.All())
            if (Matches(item))
                _shown.Add(item);
    }

    private bool Matches(IItem item) =>
        _filter.Length == 0 || item.DisplayName.Contains(_filter, StringComparison.OrdinalIgnoreCase);

    private void Announce([CallerMemberName] string? property = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
