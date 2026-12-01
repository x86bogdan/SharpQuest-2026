using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using Microsoft.Data.Sqlite;
using SharpQuest.Contracts.Tests.Support;

namespace SharpQuest.Contracts.Tests.Lab11;

/// <summary>Shared by every Lab 11 test class.</summary>
public abstract class Lab11TestBase : IDisposable
{
    private ILab11Wiring? _wiringCache;
    private readonly List<string> _scratch = [];
    private readonly List<IItemDatabase> _open = [];

    protected ILab11Wiring Wiring => _wiringCache ??= StudentCode.Wiring<ILab11Wiring>();

    /// <summary>A database path in a scratch folder of this test's own, cleaned up afterwards.</summary>
    protected string NewPath(string fileName = "capstone.db")
    {
        var dir = Path.Combine(Path.GetTempPath(), "sharpquest-lab11", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        _scratch.Add(dir);
        return Path.Combine(dir, fileName);
    }

    /// <summary>A path whose folder doesn't exist yet.</summary>
    protected string NewPathInMissingFolder()
    {
        var dir = Path.Combine(Path.GetTempPath(), "sharpquest-lab11", Guid.NewGuid().ToString("N"));
        _scratch.Add(dir);
        return Path.Combine(dir, "not-created-yet", "capstone.db");
    }

    /// <summary>
    /// Opens the student's database, with a message that says where to look when it doesn't open.
    /// The wiring is resolved before the try, so an unstarted lab skips instead of failing here.
    /// </summary>
    protected IItemDatabase Open(string path)
    {
        var wiring = Wiring;
        IItemDatabase? db;
        try { db = wiring.Open(path); }
        catch (Exception ex)
        {
            var inner = ex;
            while (inner.InnerException is not null) inner = inner.InnerException;
            Assert.Fail($"Open threw {ex.GetType().Name}: {ex.Message}" +
                        (inner != ex ? $" (underneath: {inner.GetType().Name}: {inner.Message})" : "") +
                        (Mentions(ex, "pending changes") || Mentions(ex, "PendingModelChanges")
                            ? " — Your model has changed since your last migration. Run `dotnet ef migrations add <Name>` " +
                              "and commit the files it writes. EF Core refuses to migrate a database to a model it has no migration for."
                            : Mentions(ex, "unable to open database file")
                                ? " — SQLite creates the file but not the folders on the way to it. Directory.CreateDirectory first."
                            : Mentions(ex, "no such table")
                                ? " — The database has no tables: the schema was never created. Open has to call Database.Migrate(), " +
                                  "and there have to be migrations to apply (`dotnet ef migrations add InitialCreate`)."
                                : ""));
            throw;
        }

        Assert.True(db is not null, "Open returned null.");
        _open.Add(db!);
        return db!;
    }

    private static bool Mentions(Exception ex, string text)
    {
        for (Exception? e = ex; e is not null; e = e.InnerException)
            if (e.Message.Contains(text, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    /// <summary>Opens a database, fills it with these samples, and closes it again. Returns the samples.</summary>
    protected List<IItem> Seed(string path, params int[] seeds)
    {
        var items = seeds.Select(s => Wiring.CreateSample(s)).ToList();
        using (var db = Open(path))
            foreach (var item in items) db.Add(item);
        Forget();
        return items;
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
            var item = Wiring.CreateOfKind(i, 70 + i);
            Assert.True(item is not null, $"CreateOfKind({i}, …) returned null.");
            items.Add(item!);
        }
        return items;
    }

    /// <summary>Lets go of every connection this process holds, so the file can be read — and deleted — cleanly.</summary>
    protected static void Forget() => SqliteConnection.ClearAllPools();

    protected static string Ids(IEnumerable<IItem> items) => string.Join(",", items.Select(i => i.Id));

    /// <summary>
    /// The check Lab 08 was built around, now through a database: the item that came back is the same kind
    /// of thing, with the same values, as the one that went in.
    /// </summary>
    protected static void AssertSameItem(IItem saved, IItem loaded)
    {
        Assert.True(loaded.GetType() == saved.GetType(),
            $"'{saved.DisplayName}' went into the database as a {saved.GetType().Name} and came back as a {loaded.GetType().Name}. " +
            "Each row has to say which kind it is — a column for it, or EF Core's own discriminator — or they all come back " +
            "as whichever kind your loader happens to build.");

        foreach (var property in saved.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetIndexParameters().Length > 0 || !property.CanRead) continue;

            object? before, after;
            try { before = property.GetValue(saved); after = property.GetValue(loaded); }
            catch { continue; }

            if (IsScalar(property.PropertyType))
                Assert.True(Equals(before, after),
                    $"'{saved.DisplayName}' went into the database with {property.Name} = {Show(before)} and came back with " +
                    $"{Show(after)}. Every field needs a column, or it is lost on the way in — quietly, which is the worst way.");
            else
                Assert.True((before is null) == (after is null),
                    $"'{saved.DisplayName}' went into the database with {property.Name} {(before is null ? "not set" : "set")} " +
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

    public void Dispose()
    {
        foreach (var db in _open)
            try { db.Dispose(); } catch { /* the test already failed, or the student's Dispose did */ }
        Forget();
        foreach (var dir in _scratch)
            try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); } catch { /* scratch */ }
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// Reads the database file directly, with plain SQL — not through the student's code. This is how the
/// tests know the relationship is a real foreign key and the schema came from migrations.
/// </summary>
public static class DatabaseFile
{
    private static SqliteConnection Connect(string path)
    {
        var connection = new SqliteConnection($"Data Source={path};Mode=ReadOnly;Pooling=False");
        connection.Open();
        return connection;
    }

    private static List<string[]> Query(string path, string sql)
    {
        using var connection = Connect(path);
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var rows = new List<string[]>();
        while (reader.Read())
        {
            var row = new string[reader.FieldCount];
            for (var i = 0; i < row.Length; i++) row[i] = reader.IsDBNull(i) ? "" : Convert.ToString(reader.GetValue(i)) ?? "";
            rows.Add(row);
        }
        return rows;
    }

    /// <summary>Every table the student made: not SQLite's own, and not EF Core's bookkeeping.</summary>
    public static IReadOnlyList<string> Tables(string path) =>
        Query(path, "SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name")
            .Select(r => r[0])
            .Where(n => !n.StartsWith("sqlite_", StringComparison.Ordinal) && !n.StartsWith("__EF", StringComparison.Ordinal))   // EF Core's own: history, and the migration lock
            .ToList();

    public static bool HasMigrationHistory(string path) =>
        Query(path, "SELECT name FROM sqlite_master WHERE type = 'table' AND name = '__EFMigrationsHistory'").Count > 0;

    /// <summary>The Ids of the migrations applied to this file, from EF Core's own history table.</summary>
    public static IReadOnlyList<string> AppliedMigrations(string path) =>
        HasMigrationHistory(path)
            ? Query(path, "SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId").Select(r => r[0]).ToList()
            : [];

    /// <summary>Every foreign key in the file, as "child table → parent table".</summary>
    public static IReadOnlyList<string> ForeignKeys(string path)
    {
        var keys = new List<string>();
        foreach (var table in Tables(path))
            foreach (var row in Query(path, $"SELECT \"table\" FROM pragma_foreign_key_list('{table.Replace("'", "''")}')"))
                keys.Add($"{table} → {row[0]}");
        return keys;
    }
}

/// <summary>
/// Which library methods a type's code reaches, read from the compiled <c>Capstone.Core</c>. Follows lambdas,
/// iterator and async state machines, and helper methods anywhere in the same assembly. Nothing is executed.
/// </summary>
public sealed class CodeReach
{
    private static readonly Dictionary<ushort, OpCode> OpCodesByValue =
        typeof(OpCodes).GetFields().Select(f => (OpCode)f.GetValue(null)!).ToDictionary(o => (ushort)o.Value);

    private readonly MetadataReader _md;
    private readonly PEReader _pe;

    private CodeReach(MetadataReader md, PEReader pe) { _md = md; _pe = pe; }

    private static CodeReach? _instance;

    public static CodeReach Student => _instance ??= Load(StudentCode.Assembly.Location);

    public static CodeReach Load(string path)
    {
        var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var pe = new PEReader(stream);
        return new CodeReach(pe.GetMetadataReader(), pe);
    }

    /// <summary>"Namespace.Type.Member" for every outside member the type's code reaches.</summary>
    public IReadOnlySet<string> From(Type type)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        var seen = new HashSet<MethodDefinitionHandle>();
        var work = new Stack<MethodDefinitionHandle>();

        foreach (var th in _md.TypeDefinitions)
        {
            if (!IsOrIsNestedIn(th, type)) continue;
            foreach (var mh in _md.GetTypeDefinition(th).GetMethods()) work.Push(mh);
        }

        while (work.Count > 0)
        {
            var mh = work.Pop();
            if (!seen.Add(mh)) continue;
            var method = _md.GetMethodDefinition(mh);
            if (method.RelativeVirtualAddress == 0) continue;

            var il = _pe.GetMethodBody(method.RelativeVirtualAddress).GetILReader();
            while (il.RemainingBytes > 0)
            {
                int code = il.ReadByte();
                if (code == 0xFE) code = 0xFE00 | il.ReadByte();
                if (!OpCodesByValue.TryGetValue((ushort)code, out var op)) break;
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
                        Visit(MetadataTokens.EntityHandle(il.ReadInt32()), found, work);
                        break;
                }
            }
        }
        return found;
    }

    private void Visit(EntityHandle h, HashSet<string> found, Stack<MethodDefinitionHandle> work)
    {
        switch (h.Kind)
        {
            case HandleKind.MethodDefinition:
            {
                // Their own code: follow it, and every method of the compiler-made types nested in its type
                // (that is where lambdas and state machines live).
                var mh = (MethodDefinitionHandle)h;
                work.Push(mh);
                var owner = _md.GetMethodDefinition(mh).GetDeclaringType();
                foreach (var nested in _md.GetTypeDefinition(owner).GetNestedTypes())
                    if (_md.GetString(_md.GetTypeDefinition(nested).Name).StartsWith('<'))
                        foreach (var m in _md.GetTypeDefinition(nested).GetMethods()) work.Push(m);
                break;
            }
            case HandleKind.MethodSpecification:
                Visit(_md.GetMethodSpecification((MethodSpecificationHandle)h).Method, found, work);
                break;
            case HandleKind.MemberReference:
            {
                var mr = _md.GetMemberReference((MemberReferenceHandle)h);
                var owner = mr.Parent.Kind == HandleKind.TypeReference
                    ? Full(_md.GetTypeReference((TypeReferenceHandle)mr.Parent))
                    : mr.Parent.Kind == HandleKind.TypeSpecification
                        ? _md.GetTypeSpecification((TypeSpecificationHandle)mr.Parent).DecodeSignature(new BareNames(), null)
                        : "";
                found.Add($"{owner}.{_md.GetString(mr.Name)}");
                break;
            }
        }
    }

    private bool IsOrIsNestedIn(TypeDefinitionHandle th, Type type)
    {
        for (var t = th; !t.IsNil; t = _md.GetTypeDefinition(t).GetDeclaringType())
        {
            var td = _md.GetTypeDefinition(t);
            if (_md.GetString(td.Name) == type.Name && _md.GetString(td.Namespace) == (type.Namespace ?? "")) return true;
        }
        return false;
    }

    private string Full(TypeReference tr)
    {
        var ns = _md.GetString(tr.Namespace);
        var name = _md.GetString(tr.Name);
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
