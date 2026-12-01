using System.Net;

namespace SharpQuest.Contracts.Tests.Lab10;

/// <summary>Lab 10: POST and DELETE — the two endpoints that change things, and every way they can be asked badly.</summary>
public class WriteTests : Lab10TestBase
{
    private async Task<(IItemStore Store, RunningApi Api, IItem Item, Reply Reply)> PostOne(int seed = 42)
    {
        var store = StoreWith(1, 2);
        var api = await StartWith(store);
        var item = Wiring.CreateSample(seed);
        var reply = await api.Post(ApiConventions.ItemsRoute, JsonOf(item), Key);
        return (store, api, item, reply);
    }

    private static string WhyNot201(Reply reply) => reply.Code switch
    {
        400 => " It was exactly what your own mapper writes — so the API and the mapper disagree about the JSON. " +
               "Enums are the usual suspect: the mapper writes \"Fire\" and ASP.NET expects a number unless you add a " +
               "JsonStringEnumConverter with ConfigureHttpJsonOptions.",
        401 => $" The request carried the configured key in {ApiConventions.ApiKeyHeader}. Is the endpoint reading the key " +
               $"from configuration (\"{ApiConventions.ApiKeySetting}\") — or comparing with one written in the code?",
        200 => " 200 means \"here you are\"; 201 means \"I made it, and here's where it lives\". Results.Created(location, item).",
        _ => "",
    };

    [Fact]
    public async Task Posting_an_item_adds_it_to_the_store()
    {
        var (store, api, item, reply) = await PostOne();
        await using var _ = api;

        Assert.True(reply.Status == HttpStatusCode.Created, $"{reply.What} answered {reply}.{WhyNot201(reply)}");
        Assert.True(store.FindById(item.Id) is not null,
            $"{reply.What} answered {reply.Code}, but '{item.Id}' isn't in the store the app was given. The endpoint has to add " +
            "to the store it got from the container — not to one it made, and not to a static list of its own.");
        Assert.Equal(3, store.Count);
    }

    [Fact]
    public async Task Created_says_where_the_new_item_lives()
    {
        var (_, api, item, reply) = await PostOne();
        await using var _ = api;

        Assert.True(reply.Status == HttpStatusCode.Created, $"{reply.What} answered {reply}.{WhyNot201(reply)}");
        Assert.True(reply.Location is not null,
            "201 Created came back with no Location header. Saying *where* the new thing lives is half of what 201 means — " +
            $"Results.Created($\"/items/{{id}}\", item).");
        var path = reply.Location!.IsAbsoluteUri ? reply.Location.AbsolutePath : reply.Location.OriginalString;
        Assert.True(Uri.UnescapeDataString(path).TrimEnd('/').EndsWith($"{ApiConventions.ItemsRoute}/{item.Id}", StringComparison.Ordinal),
            $"Location says {reply.Location}; the item lives at {ItemPath(item.Id)}.");
    }

    [Fact]
    public async Task The_location_leads_to_the_item()
    {
        var (_, api, item, reply) = await PostOne();
        await using var _ = api;
        Assert.True(reply.Location is not null, $"{reply.What} answered {reply} with no Location header.");

        var path = reply.Location!.IsAbsoluteUri ? reply.Location.PathAndQuery : reply.Location.OriginalString;
        var followed = await api.Get(path);

        Assert.True(followed.Status == HttpStatusCode.OK,
            $"Location said {reply.Location}, and following it answered {followed}. A client will do exactly that.");
        AssertSameItem(item, ItemIn(followed), "in by POST");
    }

    [Fact]
    public async Task The_answer_to_a_post_is_the_item()
    {
        var (_, api, item, reply) = await PostOne();
        await using var _ = api;

        Assert.True(reply.Status == HttpStatusCode.Created, $"{reply.What} answered {reply}.{WhyNot201(reply)}");
        AssertSameItem(item, ItemIn(reply), "in by POST");
    }

    [Fact]
    public async Task Every_kind_can_be_posted_and_read_back()
    {
        await using var api = await StartWith(Wiring.CreateStore());

        foreach (var item in OneOfEachKind())
        {
            var posted = await api.Post(ApiConventions.ItemsRoute, JsonOf(item), Key);
            Assert.True(posted.Status == HttpStatusCode.Created,
                $"POST of a {item.GetType().Name} answered {posted}.{WhyNot201(posted)}");

            var reply = await api.Get(ItemPath(item.Id));
            AssertSameItem(item, ItemIn(reply), "in by POST");
        }
    }

    [Fact]
    public async Task A_posted_item_shows_up_in_the_list_last()
    {
        var (_, api, item, reply) = await PostOne();
        await using var _ = api;
        Assert.True(reply.Status == HttpStatusCode.Created, $"{reply.What} answered {reply}.{WhyNot201(reply)}");

        var list = await api.Get(ApiConventions.ItemsRoute);

        var listed = Listed(list);
        Assert.True(listed.Count == 3 && listed[^1].Id == item.Id,
            $"After POSTing '{item.Id}' to a store of two, {list.What} listed {Ids(listed)}.");
    }

    [Fact]
    public async Task A_taken_id_is_409_and_changes_nothing()
    {
        var store = StoreWith(1, 2);
        var taken = store.All()[0];
        await using var api = await StartWith(store);

        var reply = await api.Post(ApiConventions.ItemsRoute, JsonOf(Wiring.CreateSample(1)), Key);

        Assert.True(reply.Status == HttpStatusCode.Conflict,
            $"POSTing a second '{taken.Id}' answered {reply}. The request was fine; it clashes with what's there — that's 409 Conflict. " +
            (reply.Code == 500
                ? "A 500 means the store's ArgumentException escaped the endpoint: the server is telling the client it broke, " +
                  "when really the client asked for something impossible. Check first, or catch it, and answer 409."
                : ""));
        Assert.Equal(2, store.Count);
    }

    [Fact]
    public async Task Text_that_is_not_json_is_400()
    {
        await using var api = await StartWith(StoreWith(1));

        var reply = await api.Post(ApiConventions.ItemsRoute, "this is not json", Key);

        Assert.True(reply.Status == HttpStatusCode.BadRequest,
            $"POSTing text that isn't JSON answered {reply}. That's the client's mistake, so it's a 4xx — 400 Bad Request — never a 500.");
    }

    [Fact]
    public async Task An_object_with_nothing_in_it_is_400()
    {
        var store = StoreWith(1);
        await using var api = await StartWith(store);

        var reply = await api.Post(ApiConventions.ItemsRoute, "{}", Key);

        Assert.True(reply.Status == HttpStatusCode.BadRequest,
            $"POSTing {{}} answered {reply}. It's valid JSON but not a valid item — your mapper already knows how to say so " +
            "(FromDto / FromJson returns null). Say it to the client as 400.");
        Assert.Equal(1, store.Count);
    }

    [Fact]
    public async Task An_empty_body_is_400()
    {
        await using var api = await StartWith(StoreWith(1));

        var reply = await api.Post(ApiConventions.ItemsRoute, "", Key);

        Assert.True(reply.Status == HttpStatusCode.BadRequest, $"POSTing an empty body answered {reply}. Nothing to add is a 400.");
    }

    [Fact]
    public async Task Nothing_a_client_sends_is_ever_a_500()
    {
        var store = StoreWith(1, 2);
        await using var api = await StartWith(store);

        var attempts = new List<Reply>
        {
            await api.Post(ApiConventions.ItemsRoute, "[1, 2, 3]", Key),
            await api.Post(ApiConventions.ItemsRoute, "{\"id\": 12}", Key),
            await api.Post(ApiConventions.ItemsRoute, "null", Key),
            await api.Post(ApiConventions.ItemsRoute, JsonOf(Wiring.CreateSample(2)), Key),
            await api.Post(ApiConventions.ItemsRoute, JsonOf(Wiring.CreateSample(77)), Key, "text/plain"),
            await api.Get(ItemPath("%20")),
            await api.Delete(ItemPath("nobody"), Key),
        };

        var broken = attempts.Where(r => r.Code >= 500).ToList();
        Assert.True(broken.Count == 0,
            "These requests made the server fail instead of answering: " +
            string.Join("; ", broken.Select(r => $"{r.What} → {r.Code}")) + ". " +
            "A 5xx says \"the server is broken\". Every one of these is the client asking badly, and the answer to that is a 4xx.");
    }

    [Fact]
    public async Task Deleting_answers_204_and_removes_it()
    {
        var store = StoreWith(1, 2, 3);
        var doomed = store.All()[1];
        await using var api = await StartWith(store);

        var reply = await api.Delete(ItemPath(doomed.Id), Key);

        Assert.True(reply.Status == HttpStatusCode.NoContent,
            $"{reply.What} answered {reply}. Removed, and nothing more to say: 204 No Content.");
        Assert.True(store.FindById(doomed.Id) is null, $"{reply.What} answered {reply.Code} and '{doomed.Id}' is still in the store.");
        Assert.Equal(2, store.Count);
    }

    [Fact]
    public async Task After_deleting_it_is_404()
    {
        var store = StoreWith(1, 2);
        var doomed = store.All()[0];
        await using var api = await StartWith(store);

        await api.Delete(ItemPath(doomed.Id), Key);
        var reply = await api.Get(ItemPath(doomed.Id));

        Assert.True(reply.Status == HttpStatusCode.NotFound, $"After deleting '{doomed.Id}', {reply.What} answered {reply}.");
    }

    [Fact]
    public async Task Deleting_what_isnt_there_is_404()
    {
        var store = StoreWith(1, 2);
        await using var api = await StartWith(store);

        var reply = await api.Delete(ItemPath("no-such-thing"), Key);

        Assert.True(reply.Status == HttpStatusCode.NotFound,
            $"{reply.What} answered {reply}. There was nothing to remove — the store's Remove already told you so by returning false. Pass it on: 404.");
        Assert.Equal(2, store.Count);
    }

    [Fact]
    public async Task Deleting_twice_is_404_the_second_time()
    {
        var store = StoreWith(1, 2);
        var doomed = store.All()[0];
        await using var api = await StartWith(store);

        var first = await api.Delete(ItemPath(doomed.Id), Key);
        var second = await api.Delete(ItemPath(doomed.Id), Key);

        Assert.True(first.Status == HttpStatusCode.NoContent, $"The first {first.What} answered {first}.");
        Assert.True(second.Status == HttpStatusCode.NotFound, $"The second {second.What} answered {second}; there was nothing left to delete.");
    }
}
