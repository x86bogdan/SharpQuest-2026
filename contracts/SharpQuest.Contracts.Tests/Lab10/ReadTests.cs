using System.Net;

namespace SharpQuest.Contracts.Tests.Lab10;

/// <summary>Lab 10: GET — the two endpoints anyone can call, including a browser.</summary>
public class ReadTests : Lab10TestBase
{
    [Fact]
    public async Task Every_item_is_listed_in_store_order()
    {
        var store = StoreWith(7, 3, 9, 1);
        await using var api = await StartWith(store);

        var reply = await api.Get(ApiConventions.ItemsRoute);

        Assert.True(reply.Status == HttpStatusCode.OK, $"{reply.What} answered {reply}. The list is a plain 200.");
        var listed = Listed(reply);
        Assert.True(Ids(listed) == Ids(store.All()),
            $"The store holds {Ids(store.All())} and {reply.What} listed {Ids(listed)}. Every item, in the order the " +
            "store keeps them — if nothing you wrote reordered them, check the endpoint asked the container for the store " +
            "instead of making one.");
    }

    [Fact]
    public async Task An_empty_store_is_an_empty_array()
    {
        await using var api = await StartWith(Wiring.CreateStore());

        var reply = await api.Get(ApiConventions.ItemsRoute);

        Assert.True(reply.Status == HttpStatusCode.OK,
            $"{reply.What} on an empty store answered {reply}. Nothing stored is still a perfectly good answer: 200 and [] — " +
            "not 404, which would mean the list itself doesn't exist, and not 204, which a client has to special-case.");
        Assert.Empty(Listed(reply));
    }

    [Fact]
    public async Task The_answer_says_it_is_json()
    {
        await using var api = await StartWith(StoreWith(1));

        var reply = await api.Get(ApiConventions.ItemsRoute);

        Assert.True(reply.ContentType?.MediaType == "application/json",
            $"{reply.What} came back as {reply.ContentType?.MediaType ?? "no content type at all"}. A client decides how to read " +
            "a body from its Content-Type. Returning a string you serialized yourself sends text/plain — return the objects " +
            "and let ASP.NET write them, or use Results.Content(json, \"application/json\").");
    }

    [Fact]
    public async Task Every_field_survives_the_list()
    {
        var store = StoreWith(1, 2, 3);
        await using var api = await StartWith(store);

        var reply = await api.Get(ApiConventions.ItemsRoute);

        var listed = Listed(reply);
        Assert.True(listed.Count == 3, $"Three items stored, {listed.Count} listed.");
        foreach (var (sent, back) in store.All().Zip(listed))
            AssertSameItem(sent, back, "into the store");
    }

    [Fact]
    public async Task One_item_by_its_id()
    {
        var store = StoreWith(1, 2, 3);
        var wanted = store.All()[1];
        await using var api = await StartWith(store);

        var reply = await api.Get(ItemPath(wanted.Id));

        Assert.True(reply.Status == HttpStatusCode.OK, $"{reply.What} answered {reply}. The item is there: 200.");
        var back = ItemIn(reply);
        Assert.True(back.Id == wanted.Id, $"{reply.What} answered with '{back.Id}'.");
    }

    [Fact]
    public async Task Every_field_survives_one_item()
    {
        var store = StoreWith(4);
        var wanted = store.All()[0];
        await using var api = await StartWith(store);

        var reply = await api.Get(ItemPath(wanted.Id));

        AssertSameItem(wanted, ItemIn(reply), "into the store");
    }

    [Fact]
    public async Task An_unknown_id_is_404()
    {
        await using var api = await StartWith(StoreWith(1, 2));

        var reply = await api.Get(ItemPath("no-such-thing"));

        Assert.True(reply.Status == HttpStatusCode.NotFound,
            $"{reply.What} answered {reply}. There is no such item, and the status code is how HTTP says so: 404. " +
            (reply.Code == 200
                ? "A 200 with `null` in the body is what Results.Ok(store.FindById(id)) gives you — every client now has to " +
                  "open the body to find out that nothing was found. Check for null and return NotFound()."
                : ""));
    }

    [Fact]
    public async Task Every_kind_survives_the_wire()
    {
        var store = Wiring.CreateStore();
        var kinds = OneOfEachKind();
        foreach (var item in kinds) store.Add(item);
        await using var api = await StartWith(store);

        foreach (var item in kinds)
        {
            var reply = await api.Get(ItemPath(item.Id));
            Assert.True(reply.Status == HttpStatusCode.OK, $"{reply.What} answered {reply}.");
            AssertSameItem(item, ItemIn(reply), "into the store");
        }
    }
}
