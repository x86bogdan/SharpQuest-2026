using System.Collections.Specialized;
using Capstone.Core.Model;
using Capstone.Core.Storage;
using Capstone.Core.ViewModels;

namespace Capstone.Tests;

/// <summary>My own tests for the window's brain. No window involved — that's the whole trick.</summary>
public class CatalogueViewModelTests
{
    private static Pokedex Dex()
    {
        var dex = new Pokedex();
        dex.Add(new WildPokemon { Id = "pkmn-001", Species = "Bulbasaur", PrimaryType = PokemonType.Grass });
        dex.Add(new WildPokemon { Id = "pkmn-004", Species = "Charmander", PrimaryType = PokemonType.Fire });
        dex.Add(new WildPokemon { Id = "pkmn-025", Species = "Pikachu", PrimaryType = PokemonType.Electric });
        return dex;
    }

    [Fact]
    public void A_new_entry_shows_up_without_anyone_refreshing()
    {
        var dex = Dex();
        var vm = new CatalogueViewModel(dex);

        dex.Add(new WildPokemon { Id = "pkmn-007", Species = "Squirtle", PrimaryType = PokemonType.Water });

        Assert.Equal(4, vm.Count);
    }

    [Fact]
    public void And_the_list_says_it_was_an_add_not_a_reset()
    {
        var dex = Dex();
        var vm = new CatalogueViewModel(dex);
        var actions = new List<NotifyCollectionChangedAction>();
        ((INotifyCollectionChanged)vm.Items).CollectionChanged += (_, e) => actions.Add(e.Action);

        dex.Add(new WildPokemon { Id = "pkmn-007", Species = "Squirtle", PrimaryType = PokemonType.Water });

        Assert.Equal([NotifyCollectionChangedAction.Add], actions);
    }

    [Theory]
    [InlineData("pika", 1)]
    [InlineData("PIKA", 1)]
    [InlineData("a", 3)]
    [InlineData("", 3)]
    [InlineData("nothing-like-this", 0)]
    public void The_filter_narrows_the_list(string filter, int expected)
    {
        var vm = new CatalogueViewModel(Dex()) { Filter = filter };

        Assert.Equal(expected, vm.Count);
    }

    [Fact]
    public void Filtering_never_deletes_anything()
    {
        var dex = Dex();
        var vm = new CatalogueViewModel(dex) { Filter = "nothing-like-this" };

        Assert.Equal(0, vm.Count);
        Assert.Equal(3, dex.Count);
    }

    [Fact]
    public void The_details_describe_whatever_is_selected()
    {
        var dex = Dex();
        var vm = new CatalogueViewModel(dex);

        vm.Selected = dex["pkmn-025"];

        Assert.Contains("Pikachu", vm.Details);
    }

    [Fact]
    public void Deleting_the_selected_one_leaves_nothing_selected()
    {
        var dex = Dex();
        var vm = new CatalogueViewModel(dex) { Selected = dex["pkmn-004"] };

        vm.RemoveCommand.Execute(null);

        Assert.Null(vm.Selected);
        Assert.Equal(2, dex.Count);
        Assert.Equal("Nothing selected.", vm.Details);
    }

    [Fact]
    public void The_delete_button_greys_itself_out()
    {
        var dex = Dex();
        var vm = new CatalogueViewModel(dex);
        var asked = 0;
        vm.RemoveCommand.CanExecuteChanged += (_, _) => asked++;

        Assert.False(vm.RemoveCommand.CanExecute(null));
        vm.Selected = dex["pkmn-001"];
        Assert.True(vm.RemoveCommand.CanExecute(null));
        Assert.True(asked > 0);
    }
}
