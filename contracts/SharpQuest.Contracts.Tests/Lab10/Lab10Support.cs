using System.Net;
using System.Net.Http.Headers;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SharpQuest.Contracts.Tests.Support;

namespace SharpQuest.Contracts.Tests.Lab10;

/// <summary>
/// Shared by every Lab 10 test class.
/// <para>
/// Each test starts a real web server around the student's two wiring methods — Kestrel, on a free
/// port on this machine — and talks to it with an <see cref="HttpClient"/>. No test host package, no
/// fakes: the same requests any client would send, and the same answers it would get.
/// </para>
/// </summary>
public abstract class Lab10TestBase : IAsyncDisposable
{
    private ILab10Wiring? _wiringCache;
    private readonly List<RunningApi> _running = [];
    private readonly List<string> _scratch = [];

    protected ILab10Wiring Wiring => _wiringCache ??= StudentCode.ApiWiring<ILab10Wiring>();

    /// <summary>A fresh key per test, so nothing can pass by remembering one.</summary>
    protected string Key { get; } = "sq-" + Guid.NewGuid().ToString("N");

    protected IItemStore StoreWith(params int[] seeds)
    {
        var store = Wiring.CreateStore();
        Assert.True(store is not null, "CreateStore() returned null.");
        foreach (var seed in seeds) store!.Add(Wiring.CreateSample(seed));
        return store!;
    }

    protected IItemMapper Mapper
    {
        get
        {
            var mapper = Wiring.CreateMapper();
            Assert.True(mapper is not null, "CreateMapper() returned null.");
            return mapper!;
        }
    }

    /// <summary>One of the student's items per kind they declared in Lab 04.</summary>
    protected IReadOnlyList<IItem> OneOfEachKind()
    {
        var kinds = Wiring.KindTypes;
        Assert.True(kinds is { Count: >= 2 },
            $"KindTypes lists {kinds?.Count ?? 0} kinds. Lab 04 asked for at least two — return the same list here.");

        var items = new List<IItem>();
        for (var i = 0; i < kinds!.Count; i++)
        {
            var item = Wiring.CreateOfKind(i, 60 + i);
            Assert.True(item is not null, $"CreateOfKind({i}, …) returned null.");
            items.Add(item!);
        }
        return items;
    }

    /// <summary>
    /// Starts the student's API around a store the test controls. The test's store is registered
    /// <i>after</i> the student's services — the last registration wins, so endpoints that asked the
    /// container for an <see cref="IItemStore"/> get this one.
    /// </summary>
    protected Task<RunningApi> StartWith(IItemStore store, bool withKey = true) =>
        Start(services => services.AddSingleton(store), withKey ? Key : null);

    /// <summary>Starts the student's API exactly as they registered it — their own store, their own lifetimes.</summary>
    protected Task<RunningApi> StartAsRegistered(bool withKey = true) => Start(null, withKey ? Key : null);

    protected async Task<RunningApi> Start(Action<IServiceCollection>? afterStudent, string? key)
    {
        var wiring = Wiring;   // resolved first, so an unstarted lab skips rather than failing below

        // An empty folder as the content root: the test decides the configuration, not an appsettings.json.
        var root = Path.Combine(Path.GetTempPath(), "sharpquest-lab10", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        _scratch.Add(root);

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Testing",
            ContentRootPath = root,
        });

        // Nothing from this machine leaks in: no environment variables, no user secrets, no files.
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(
            key is null ? [] : [new KeyValuePair<string, string?>(ApiConventions.ApiKeySetting, key)]);
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        try { wiring.AddServices(builder.Services); }
        catch (Exception ex) { Assert.Fail($"AddServices threw {ex.GetType().Name}: {ex.Message}"); }

        afterStudent?.Invoke(builder.Services);

        WebApplication app;
        try { app = builder.Build(); }
        catch (Exception ex)
        {
            Assert.Fail($"The container couldn't be built from what AddServices registered: {ex.GetType().Name}: {ex.Message}");
            throw;
        }

        try { wiring.MapEndpoints(app); }
        catch (Exception ex) { Assert.Fail($"MapEndpoints threw {ex.GetType().Name}: {ex.Message}"); }

        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        var running = new RunningApi(app, new HttpClient { BaseAddress = new Uri(address), Timeout = TimeSpan.FromSeconds(15) });
        _running.Add(running);
        return running;
    }

    /// <summary>What went into the container, before the test adds anything.</summary>
    protected IServiceCollection StudentServices()
    {
        var wiring = Wiring;   // resolved outside the try, so an unstarted lab skips rather than failing
        var services = new ServiceCollection();
        try { wiring.AddServices(services); }
        catch (Exception ex) { Assert.Fail($"AddServices threw {ex.GetType().Name}: {ex.Message}"); }
        return services;
    }

    /// <summary>The item as JSON, the way the student's own mapper writes it.</summary>
    protected string JsonOf(IItem item)
    {
        var json = Mapper.ToJson(item);
        Assert.True(!string.IsNullOrWhiteSpace(json), $"Your mapper's ToJson gave nothing for '{item.DisplayName}'.");
        return json;
    }

    /// <summary>
    /// Reads one item off the wire with the student's mapper, with a message that says what to look at
    /// when the two disagree.
    /// </summary>
    protected IItem ReadItem(string json, string where)
    {
        var item = Mapper.FromJson(json);
        Assert.True(item is not null,
            $"{where} answered {Short(json)} and your own mapper can't read it back (FromJson returned null). " +
            "Your API and your mapper have to speak the same JSON. The usual causes: the endpoint returned your " +
            "domain object declared as IItem — so only Id and DisplayName were written, the same bug Lab 08 is about — " +
            "or the mapper reads case-sensitively while ASP.NET writes camelCase. Return your DTO, and give the " +
            "mapper JsonSerializerOptions(JsonSerializerDefaults.Web).");
        return item!;
    }

    /// <summary>The items a successful list answer holds, read with the student's mapper.</summary>
    protected IReadOnlyList<IItem> Listed(Reply reply)
    {
        Assert.True(reply.Code == 200, $"{reply.What} answered {reply}, where a list of items was expected (200).");
        return ReadArray(reply.Body, reply.What).Select(e => ReadItem(e, reply.What)).ToList();
    }

    /// <summary>The one item a successful answer holds, read with the student's mapper.</summary>
    protected IItem ItemIn(Reply reply)
    {
        Assert.True(reply.Code is >= 200 and < 300, $"{reply.What} answered {reply}, where an item was expected.");
        return ReadItem(reply.Body, reply.What);
    }

    /// <summary>A JSON array off the wire, as raw element texts.</summary>
    protected static IReadOnlyList<string> ReadArray(string json, string where)
    {
        JsonDocument doc;
        try { doc = JsonDocument.Parse(json); }
        catch (JsonException)
        {
            Assert.Fail($"{where} answered {Short(json)}, which isn't JSON.");
            throw;
        }

        using (doc)
        {
            Assert.True(doc.RootElement.ValueKind == JsonValueKind.Array,
                $"{where} answered a JSON {doc.RootElement.ValueKind.ToString().ToLowerInvariant()}, not an array. " +
                "A list of items is a JSON array — [ {…}, {…} ] — even when it has one item, or none.");
            return doc.RootElement.EnumerateArray().Select(e => e.GetRawText()).ToList();
        }
    }

    protected static string Ids(IEnumerable<IItem> items) => string.Join(",", items.Select(i => i.Id));

    protected static string Short(string text) =>
        text.Length == 0 ? "an empty body" : text.Length <= 160 ? $"`{text}`" : $"`{text[..160]}…`";

    protected static string ItemPath(string id) => $"{ApiConventions.ItemsRoute}/{Uri.EscapeDataString(id)}";

    /// <summary>
    /// The check Lab 08 was built around, now over HTTP: the item that came back is the same kind of thing,
    /// with the same values, as the one that went in.
    /// </summary>
    protected static void AssertSameItem(IItem sent, IItem back, string how)
    {
        Assert.True(back.GetType() == sent.GetType(),
            $"'{sent.DisplayName}' went {how} as a {sent.GetType().Name} and came back as a {back.GetType().Name}. " +
            "The JSON has to say which kind it is — your Lab 08 DTO already does, if the endpoint uses it.");

        foreach (var property in sent.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length > 0 || !property.CanRead) continue;

            object? before, after;
            try { before = property.GetValue(sent); after = property.GetValue(back); }
            catch { continue; }

            if (IsScalar(property.PropertyType))
                Assert.True(Equals(before, after),
                    $"'{sent.DisplayName}' went {how} with {property.Name} = {Show(before)} and came back with {Show(after)}. " +
                    "Everything an item carries has to survive the wire — the same rule as Lab 08's file, for the same reason.");
            else
                Assert.True((before is null) == (after is null),
                    $"'{sent.DisplayName}' went {how} with {property.Name} {(before is null ? "not set" : "set")} " +
                    $"and came back with it {(after is null ? "not set" : "set")}.");
        }
    }

    private static bool IsScalar(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal)
            || type == typeof(DateTime) || type == typeof(DateTimeOffset)
            || type == typeof(TimeSpan) || type == typeof(Guid);
    }

    private static string Show(object? value) => value switch
    {
        null => "nothing",
        string s => $"\"{s}\"",
        _ => value.ToString() ?? "nothing",
    };

    public async ValueTask DisposeAsync()
    {
        foreach (var api in _running) await api.DisposeAsync();
        foreach (var dir in _scratch)
            try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); } catch { /* scratch */ }
        GC.SuppressFinalize(this);
    }
}

/// <summary>One running copy of the student's API, and a client pointed at it.</summary>
public sealed class RunningApi(WebApplication app, HttpClient client) : IAsyncDisposable
{
    public WebApplication App { get; } = app;

    public async Task<Reply> Get(string path) => await Send(new HttpRequestMessage(HttpMethod.Get, path));

    public async Task<Reply> Post(string path, string? body, string? key, string mediaType = "application/json")
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path);
        if (body is not null) request.Content = new StringContent(body, Encoding.UTF8, mediaType);
        if (key is not null) request.Headers.TryAddWithoutValidation(ApiConventions.ApiKeyHeader, key);
        return await Send(request);
    }

    public async Task<Reply> Delete(string path, string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Delete, path);
        if (key is not null) request.Headers.TryAddWithoutValidation(ApiConventions.ApiKeyHeader, key);
        return await Send(request);
    }

    private async Task<Reply> Send(HttpRequestMessage request)
    {
        var what = $"{request.Method} {request.RequestUri}";
        HttpResponseMessage response;
        try { response = await client.SendAsync(request); }
        catch (TaskCanceledException)
        {
            Assert.Fail($"{what} got no answer within 15 seconds. Is something blocking — a .Result, a .Wait(), a lock?");
            throw;
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync();
            return new Reply(what, response.StatusCode, body, response.Headers.Location, response.Content.Headers.ContentType);
        }
    }

    public async ValueTask DisposeAsync()
    {
        client.Dispose();
        try { await App.StopAsync(); } catch { /* already stopping */ }
        await App.DisposeAsync();
    }
}

/// <summary>What came back from one request.</summary>
public sealed record Reply(string What, HttpStatusCode Status, string Body, Uri? Location, MediaTypeHeaderValue? ContentType)
{
    public int Code => (int)Status;

    public override string ToString() => $"{Code} {Status}" + (Body.Length > 0 ? $" with {(Body.Length <= 120 ? $"`{Body}`" : "a body")}" : "");
}

/// <summary>
/// Every blocking call anywhere in an assembly, read from the compiled code. Nothing is executed.
/// Same walker as Lab 09's, pointed at the whole of <c>Capstone.Api</c> — handlers are lambdas, so
/// "every method in every type, including the compiler's" is the only honest scope.
/// </summary>
public sealed class ApiBlockingCalls
{
    private static readonly HashSet<string> Blocking = ["Wait", "WaitAll", "WaitAny", "get_Result", "GetResult"];

    private static readonly Dictionary<ushort, OpCode> OpCodesByValue =
        typeof(OpCodes).GetFields().Select(f => (OpCode)f.GetValue(null)!).ToDictionary(o => (ushort)o.Value);

    /// <summary>Where each blocking call was found: "Type.Method → .Result".</summary>
    public static IReadOnlyList<string> In(Assembly assembly)
    {
        using var stream = new FileStream(assembly.Location, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var pe = new PEReader(stream);
        var md = pe.GetMetadataReader();
        var found = new List<string>();

        foreach (var th in md.TypeDefinitions)
        {
            var td = md.GetTypeDefinition(th);
            foreach (var mh in td.GetMethods())
            {
                var method = md.GetMethodDefinition(mh);
                if (method.RelativeVirtualAddress == 0) continue;
                // Where `await` legitimately calls GetResult: inside a state machine, and in the <Main> the compiler
                // writes to run an async Program.cs — the one place a process has to wait for its own work.
                var isAwaitMachinery = md.GetString(method.Name) is "MoveNext" or "<Main>";
                foreach (var call in Scan(md, pe, method))
                    if (!(isAwaitMachinery && call.StartsWith("GetAwaiter", StringComparison.Ordinal)))
                        found.Add($"{Readable(md, td)}.{md.GetString(method.Name)} → {call}");
            }
        }
        return found.Distinct().ToList();
    }

    private static string Readable(MetadataReader md, TypeDefinition td)
    {
        var name = md.GetString(td.Name);
        var declaring = td.GetDeclaringType();
        return declaring.IsNil ? name : Readable(md, md.GetTypeDefinition(declaring)) + "+" + name;
    }

    private static IEnumerable<string> Scan(MetadataReader md, PEReader pe, MethodDefinition method)
    {
        var il = pe.GetMethodBody(method.RelativeVirtualAddress).GetILReader();
        while (il.RemainingBytes > 0)
        {
            int code = il.ReadByte();
            if (code == 0xFE) code = 0xFE00 | il.ReadByte();
            if (!OpCodesByValue.TryGetValue((ushort)code, out var op)) yield break;
            switch (op.OperandType)
            {
                case OperandType.InlineNone: break;
                case OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar: il.ReadByte(); break;
                case OperandType.InlineVar: il.ReadUInt16(); break;
                case OperandType.InlineI or OperandType.InlineBrTarget or OperandType.InlineSig or OperandType.InlineString: il.ReadInt32(); break;
                case OperandType.ShortInlineR: il.ReadSingle(); break;
                case OperandType.InlineR: il.ReadDouble(); break;
                case OperandType.InlineI8: il.ReadInt64(); break;
                case OperandType.InlineSwitch: var n = il.ReadInt32(); for (var i = 0; i < n; i++) il.ReadInt32(); break;
                default:
                    if (Member(md, MetadataTokens.EntityHandle(il.ReadInt32())) is { } hit) yield return hit;
                    break;
            }
        }
    }

    private static string? Member(MetadataReader md, EntityHandle h)
    {
        if (h.Kind == HandleKind.MethodSpecification)
            return Member(md, md.GetMethodSpecification((MethodSpecificationHandle)h).Method);
        if (h.Kind != HandleKind.MemberReference) return null;

        var mr = md.GetMemberReference((MemberReferenceHandle)h);
        var member = md.GetString(mr.Name);
        if (!Blocking.Contains(member)) return null;

        var owner = mr.Parent.Kind switch
        {
            HandleKind.TypeReference => Full(md, md.GetTypeReference((TypeReferenceHandle)mr.Parent)),
            HandleKind.TypeSpecification => md.GetTypeSpecification((TypeSpecificationHandle)mr.Parent).DecodeSignature(new BareNames(), null),
            _ => "",
        };

        // .GetAwaiter().GetResult() is the same block wearing a disguise; await compiles to it only
        // inside a state machine's MoveNext, which is where it is legitimate, so it is counted elsewhere only.
        if (member == "GetResult")
            return owner is "System.Runtime.CompilerServices.TaskAwaiter" or "System.Runtime.CompilerServices.TaskAwaiter`1"
                ? "GetAwaiter().GetResult()" : null;

        return owner is "System.Threading.Tasks.Task" or "System.Threading.Tasks.Task`1"
                     or "System.Threading.Tasks.ValueTask" or "System.Threading.Tasks.ValueTask`1"
            ? (member == "get_Result" ? ".Result" : $".{member}()")
            : null;
    }

    private static string Full(MetadataReader md, TypeReference tr)
    {
        var ns = md.GetString(tr.Namespace);
        var name = md.GetString(tr.Name);
        return ns.Length == 0 ? name : $"{ns}.{name}";
    }

    private sealed class BareNames : ISignatureTypeProvider<string, object?>
    {
        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => "System." + typeCode;
        public string GetTypeFromDefinition(MetadataReader r, TypeDefinitionHandle handle, byte rawTypeKind)
        {
            var t = r.GetTypeDefinition(handle);
            var ns = r.GetString(t.Namespace);
            return ns.Length == 0 ? r.GetString(t.Name) : $"{ns}.{r.GetString(t.Name)}";
        }
        public string GetTypeFromReference(MetadataReader r, TypeReferenceHandle handle, byte rawTypeKind)
        {
            var t = r.GetTypeReference(handle);
            var ns = r.GetString(t.Namespace);
            return ns.Length == 0 ? r.GetString(t.Name) : $"{ns}.{r.GetString(t.Name)}";
        }
        public string GetTypeFromSpecification(MetadataReader r, object? ctx, TypeSpecificationHandle handle, byte rawTypeKind) =>
            r.GetTypeSpecification(handle).DecodeSignature(this, ctx);
        public string GetGenericInstantiation(string genericType, System.Collections.Immutable.ImmutableArray<string> typeArguments) => genericType;
        public string GetSZArrayType(string elementType) => elementType;
        public string GetArrayType(string elementType, ArrayShape shape) => elementType;
        public string GetByReferenceType(string elementType) => elementType;
        public string GetPointerType(string elementType) => elementType;
        public string GetPinnedType(string elementType) => elementType;
        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
        public string GetGenericTypeParameter(object? ctx, int index) => "!T" + index;
        public string GetGenericMethodParameter(object? ctx, int index) => "!M" + index;
        public string GetFunctionPointerType(MethodSignature<string> signature) => "fnptr";
    }
}

/// <summary>Every string literal compiled into an assembly — the #US heap, read directly.</summary>
public static class StringLiterals
{
    public static IReadOnlyList<string> In(Assembly assembly)
    {
        using var stream = new FileStream(assembly.Location, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var pe = new PEReader(stream);
        var md = pe.GetMetadataReader();
        var found = new List<string>();

        var handle = MetadataTokens.UserStringHandle(1);
        var size = md.GetHeapSize(HeapIndex.UserString);
        while (!handle.IsNil && MetadataTokens.GetHeapOffset(handle) < size)
        {
            found.Add(md.GetUserString(handle));
            handle = md.GetNextHandle(handle);
        }

        // Constants declared as `const string` live in field defaults too, not only at their use sites.
        foreach (var fh in md.FieldDefinitions)
        {
            var field = md.GetFieldDefinition(fh);
            var constant = field.GetDefaultValue();
            if (constant.IsNil) continue;
            var c = md.GetConstant(constant);
            if (c.TypeCode == ConstantTypeCode.String)
                found.Add(md.GetBlobReader(c.Value).ReadUTF16(md.GetBlobReader(c.Value).Length));
        }
        return found.Distinct().ToList();
    }
}
