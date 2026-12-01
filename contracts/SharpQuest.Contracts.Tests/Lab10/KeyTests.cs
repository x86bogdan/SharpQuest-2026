using System.Net;
using System.Text.Json;
using SharpQuest.Contracts.Tests.Support;

namespace SharpQuest.Contracts.Tests.Lab10;

/// <summary>
/// Lab 10: the key. Reading is public, changing needs a key — and the key lives in configuration,
/// never in the source. These are the checks for "no secrets in source".
/// </summary>
public class KeyTests : Lab10TestBase
{
    private static string Explain401(Reply reply) =>
        $"{reply.What} answered {reply}. It has to be 401 Unauthorized, and the store must be untouched." + BodyFirst(reply);

    /// <summary>
    /// A 400 here isn't about the key at all: the body was a valid item, straight from your mapper, and the
    /// API refused it before it ever looked at the key. Fix the POST checks first and these follow.
    /// </summary>
    private static string BodyFirst(Reply reply) => reply.Code == 400
        ? " (Careful: that 400 isn't about the key. The body was a valid item, exactly what your own mapper writes, and your " +
          "API rejected it before looking at the key — so this check can't tell what the key did. Get the POST checks green first.)"
        : "";

    /// <summary>Got past the key: the request was acted on, or would have been.</summary>
    private static bool GotIn(Reply reply) => reply.Code is >= 200 and < 300 or 409;

    [Fact]
    public async Task Reading_needs_no_key()
    {
        var store = StoreWith(1);
        await using var api = await StartWith(store);

        var list = await api.Get(ApiConventions.ItemsRoute);
        var one = await api.Get(ItemPath(store.All()[0].Id));

        Assert.True(list.Status == HttpStatusCode.OK && one.Status == HttpStatusCode.OK,
            $"Without a key, {list.What} answered {list.Code} and {one.What} answered {one.Code}. Reading is public — " +
            "a browser can't send your header, and it shouldn't need to. Only POST and DELETE want the key.");
    }

    [Fact]
    public async Task Adding_without_a_key_is_401()
    {
        var store = StoreWith(1);
        await using var api = await StartWith(store);

        var reply = await api.Post(ApiConventions.ItemsRoute, JsonOf(Wiring.CreateSample(8)), key: null);

        Assert.True(reply.Status == HttpStatusCode.Unauthorized, Explain401(reply) +
            $" Anyone on the network can send a POST. Check {ApiConventions.ApiKeyHeader} before doing anything.");
        Assert.Equal(1, store.Count);
    }

    [Fact]
    public async Task Adding_with_the_wrong_key_is_401()
    {
        var store = StoreWith(1);
        await using var api = await StartWith(store);

        var reply = await api.Post(ApiConventions.ItemsRoute, JsonOf(Wiring.CreateSample(8)), "not-the-key");

        Assert.True(reply.Status == HttpStatusCode.Unauthorized, Explain401(reply) + " Having *a* key isn't enough; it has to be *the* key.");
        Assert.Equal(1, store.Count);
    }

    [Fact]
    public async Task The_key_comes_from_configuration()
    {
        var store = StoreWith(1);
        await using var api = await StartWith(store);

        var reply = await api.Post(ApiConventions.ItemsRoute, JsonOf(Wiring.CreateSample(8)), Key);

        Assert.True(reply.Status == HttpStatusCode.Created,
            $"The tests configured \"{ApiConventions.ApiKeySetting}\" with a key made up a moment ago, sent exactly that key, " +
            $"and {reply.What} answered {reply}." + (reply.Code == 401
                ? " So the key your API compares with isn't the configured one — if it's written in your code, it's in your " +
                  "repository, in its history, and in every copy anyone ever cloned. Read it from " +
                  $"IConfiguration[\"{ApiConventions.ApiKeySetting}\"] instead."
                : BodyFirst(reply)));
    }

    [Fact]
    public async Task Deleting_without_a_key_is_401_and_deletes_nothing()
    {
        var store = StoreWith(1, 2);
        await using var api = await StartWith(store);

        var reply = await api.Delete(ItemPath(store.All()[0].Id), key: null);

        Assert.True(reply.Status == HttpStatusCode.Unauthorized, Explain401(reply) + " DELETE changes things too.");
        Assert.Equal(2, store.Count);
    }

    [Fact]
    public async Task With_no_key_configured_nothing_can_be_changed()
    {
        var store = StoreWith(1);
        await using var api = await StartWith(store, withKey: false);

        var reply = await api.Post(ApiConventions.ItemsRoute, JsonOf(Wiring.CreateSample(8)), key: null);

        Assert.True(reply.Status == HttpStatusCode.Unauthorized,
            $"With no key configured at all, a POST with no key answered {reply}. That's the classic: the setting is null, the " +
            "header is missing, and null == null is true — so a server that has *lost* its key lets everyone in. " +
            "If there's no configured key, refuse every change." + BodyFirst(reply));
        Assert.Equal(1, store.Count);
    }

    [Fact]
    public async Task With_no_key_configured_an_empty_key_is_refused()
    {
        var store = StoreWith(1);
        await using var api = await StartWith(store, withKey: false);

        var reply = await api.Post(ApiConventions.ItemsRoute, JsonOf(Wiring.CreateSample(8)), key: "");

        Assert.True(reply.Status == HttpStatusCode.Unauthorized,
            $"With no key configured, a POST sending an *empty* {ApiConventions.ApiKeyHeader} answered {reply}. " +
            "Empty matched missing. If there's no configured key, refuse every change." + BodyFirst(reply));
        Assert.Equal(1, store.Count);
    }

    [Fact]
    public async Task No_string_in_your_code_works_as_a_key()
    {
        var store = StoreWith(1);
        await using var api = await StartWith(store, withKey: false);
        var literals = StringLiterals.In(StudentCode.ApiAssembly!)
            .Where(s => s.Length is > 0 and <= 256 && s.All(c => c is >= ' ' and <= '~'))   // what a header can carry
            .Take(400)
            .ToList();

        foreach (var literal in literals)
        {
            var reply = await api.Post(ApiConventions.ItemsRoute, JsonOf(Wiring.CreateSample(9)), literal);
            Assert.False(GotIn(reply),
                $"With no key configured, a POST using the string \"{literal}\" — which is written in your Capstone.Api code — " +
                $"as its {ApiConventions.ApiKeyHeader} answered {reply.Code}. That's a key in your source: a fallback " +
                "(`config[\"…\"] ?? \"…\"`) or a hard-coded comparison. Anyone who can read your repository can now change " +
                "your data. Delete it; configuration is the only place the key comes from.");
        }
    }

    [Fact]
    public void No_key_in_any_appsettings_file()
    {
        _ = Wiring;   // "not started" rather than a lone green check on an empty template

        var files = AppSettingsFiles();
        var offending = new List<string>();
        foreach (var file in files)
        {
            JsonDocument doc;
            try { doc = JsonDocument.Parse(File.ReadAllText(file), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }); }
            catch (JsonException) { continue; }   // a broken appsettings is the build's problem, not this check's
            using (doc)
            {
                var value = Setting(doc.RootElement, ApiConventions.ApiKeySetting.Split(':'));
                if (!string.IsNullOrEmpty(value)) offending.Add(Path.GetFileName(file));
            }
        }

        Assert.True(offending.Count == 0,
            $"{string.Join(", ", offending)} sets \"{ApiConventions.ApiKeySetting}\". appsettings.json is committed — it's " +
            "source, just in a different syntax. On your machine the key goes in user secrets " +
            $"(`dotnet user-secrets set \"{ApiConventions.ApiKeySetting}\" \"…\"`), which live outside the repository; on a server " +
            "it goes in an environment variable.");
    }

    /// <summary>
    /// The student's appsettings files: in src/Capstone.Api when the repository can be found from here,
    /// and the copies the build placed next to the tests either way.
    /// </summary>
    private static IReadOnlyList<string> AppSettingsFiles()
    {
        var found = new List<string>();
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (!File.Exists(Path.Combine(dir.FullName, "SharpQuest.slnx"))) continue;
            var api = Path.Combine(dir.FullName, "src", StudentCode.ApiAssemblyName);
            if (Directory.Exists(api)) found.AddRange(Directory.EnumerateFiles(api, "appsettings*.json"));
            break;
        }
        // No repository in sight (a copied build, say): the copies the build put next to the tests will do.
        if (found.Count == 0) found.AddRange(Directory.EnumerateFiles(AppContext.BaseDirectory, "appsettings*.json"));
        return found;
    }

    /// <summary>Follows "A:B" through nested objects, the way configuration does, ignoring case.</summary>
    private static string? Setting(JsonElement element, string[] path)
    {
        foreach (var part in path)
        {
            if (element.ValueKind != JsonValueKind.Object) return null;
            var next = element.EnumerateObject().FirstOrDefault(p => string.Equals(p.Name, part, StringComparison.OrdinalIgnoreCase));
            if (next.Value.ValueKind == JsonValueKind.Undefined) return null;
            element = next.Value;
        }
        return element.ValueKind == JsonValueKind.String ? element.GetString() : element.ToString();
    }
}
