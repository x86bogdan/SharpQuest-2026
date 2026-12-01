using System.Net;
using Microsoft.Extensions.DependencyInjection;
using SharpQuest.Contracts.Tests.Support;

namespace SharpQuest.Contracts.Tests.Lab10;

/// <summary>
/// Lab 10: dependency injection. Your endpoints say what they need; the container decides what they get.
/// These checks are how you know it's really the container deciding — because the tests swap the store
/// and your endpoints never notice.
/// </summary>
public class InjectionTests : Lab10TestBase
{
    [Fact]
    public void The_store_is_registered_as_IItemStore()
    {
        var services = StudentServices();

        Assert.True(services.Any(d => d.ServiceType == typeof(IItemStore)),
            "AddServices didn't register anything as IItemStore. Register the store under the interface — " +
            "services.AddSingleton<IItemStore, YourStore>() — and have your endpoints ask for IItemStore. " +
            "Registered only as your concrete class, nothing can ever hand your endpoints a different one.");
    }

    [Fact]
    public void The_store_lives_as_long_as_the_app()
    {
        var registration = StudentServices().LastOrDefault(d => d.ServiceType == typeof(IItemStore));
        Assert.True(registration is not null, "AddServices didn't register anything as IItemStore.");

        Assert.True(registration!.Lifetime == ServiceLifetime.Singleton,
            $"The store is registered as {registration.Lifetime}. " + (registration.Lifetime == ServiceLifetime.Transient
                ? "Transient means a brand-new store for everyone who asks — so every request gets its own empty one, " +
                  "and whatever the last request added is gone before the next one arrives."
                : "Scoped means one store per request — each request starts with an empty one, and throws it away at the end.") +
            " An in-memory store has to outlive the requests that use it: AddSingleton.");
    }

    [Fact]
    public async Task Your_endpoints_use_the_store_they_are_given()
    {
        var mine = StoreWith(91, 92, 93);
        await using var api = await StartWith(mine);

        var reply = await api.Get(ApiConventions.ItemsRoute);

        var listed = Listed(reply);
        Assert.True(Ids(listed) == Ids(mine.All()),
            $"The tests registered a store holding {Ids(mine.All())}, and {reply.What} listed " +
            $"{(listed.Count == 0 ? "nothing" : Ids(listed))}. Your endpoints are using some other store: one they made " +
            "with `new`, a static field, or one registered as your concrete type instead of IItemStore. Ask for IItemStore " +
            "in the endpoint's parameters and the container hands over whichever one is registered — which is the entire point.");
    }

    [Fact]
    public async Task What_one_request_adds_the_next_one_sees()
    {
        await using var api = await StartAsRegistered();
        var item = Wiring.CreateSample(55);

        var posted = await api.Post(ApiConventions.ItemsRoute, JsonOf(item), Key);
        var read = await api.Get(ItemPath(item.Id));

        Assert.True(posted.Status == HttpStatusCode.Created, $"{posted.What} answered {posted}.");
        Assert.True(read.Status == HttpStatusCode.OK,
            $"With your own registrations: POST answered {posted.Code}, and then {read.What} answered {read.Code}. " +
            "The item was added to a store that no longer exists by the next request — the registration's lifetime is too short.");
    }

    [Fact]
    public async Task Two_apps_share_nothing()
    {
        await using var first = await StartAsRegistered();
        await using var second = await StartAsRegistered();
        var item = Wiring.CreateSample(66);

        var posted = await first.Post(ApiConventions.ItemsRoute, JsonOf(item), Key);
        Assert.True(posted.Status == HttpStatusCode.Created, $"{posted.What} answered {posted}, so there was nothing to compare.");
        var elsewhere = await second.Get(ApiConventions.ItemsRoute);

        var listed = Listed(elsewhere);
        Assert.True(listed.All(i => i.Id != item.Id),
            $"An item POSTed to one copy of your app appeared in a second, separate copy ({elsewhere.What} listed {Ids(listed)}). " +
            "They share a static field somewhere. Singleton means one per *application*, and the container already guarantees " +
            "that — a static on top turns it into one per *process*, shared by every test and every app.");
    }

    [Fact]
    public async Task The_store_comes_from_your_domain_library()
    {
        await using var api = await StartAsRegistered();

        var store = api.App.Services.GetService<IItemStore>();
        Assert.True(store is not null, "Nothing is registered as IItemStore, so nothing can be asked for it.");

        Assert.True(store!.GetType().Assembly == StudentCode.Assembly,
            $"The container hands out a {store.GetType().Name}, from {store.GetType().Assembly.GetName().Name}. The API is a " +
            $"front end over the store you already have in {StudentCode.AssemblyName} — the same one the console app and the " +
            "window use. Register that one; don't write a second.");
    }
}
