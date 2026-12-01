using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using SharpQuest.Contracts.Tests.Support;

namespace SharpQuest.Contracts.Tests.Lab12;

/// <summary>Shared by every Lab 12 test class.</summary>
public abstract class Lab12TestBase
{
    private ILab12Wiring? _wiringCache;

    protected ILab12Wiring Wiring => _wiringCache ??= StudentCode.Wiring<ILab12Wiring>();

    /// <summary>
    /// Calls the student's runner on a fixture, on another thread, with a time limit — a runner that
    /// deadlocks on a Task should fail this check with a message, not hang every test after it.
    /// </summary>
    protected IReadOnlyList<CheckResult> RunChecks(Type fixture, Type marker) =>
        WithinTimeLimit(() => Wiring.Run(fixture, marker), $"Run(typeof({fixture.Name}), typeof({marker.Name}))");

    protected IReadOnlyList<CheckResult> RunAllChecks(Assembly assembly, Type marker) =>
        WithinTimeLimit(() => Wiring.RunAll(assembly, marker), $"RunAll({assembly.GetName().Name}, typeof({marker.Name}))");

    private IReadOnlyList<CheckResult> WithinTimeLimit(Func<IReadOnlyList<CheckResult>> call, string what)
    {
        _ = Wiring;   // resolve the wiring here, so an unstarted lab skips instead of failing inside the task
        var task = Task.Run(call);
        try
        {
            if (!task.Wait(TimeSpan.FromSeconds(20)))
                Assert.Fail($"{what} didn't return within 20 seconds. The checks it runs take milliseconds, so something is " +
                            "waiting for itself: usually a Task waited on in a way that needs the thread it is blocking.");
        }
        catch (AggregateException ex) when (ex.InnerException is not null)
        {
            var inner = ex.InnerException;
            Assert.Fail($"{what} threw {inner.GetType().Name}: {inner.Message} — your runner itself must never throw because a " +
                        "check did (or couldn't be run). Catch around each check, record a Failed result, and carry on to the next.");
        }

        Assert.True(task.Result is not null, $"{what} returned null. Return an empty list when there is nothing to run.");
        return task.Result;
    }

    /// <summary>The one result for this check, or a failure that lists what came back instead.</summary>
    protected static CheckResult ResultFor(IReadOnlyList<CheckResult> results, string check)
    {
        var matching = results.Where(r => r.Check == check).ToList();
        Assert.True(matching.Count == 1,
            matching.Count == 0
                ? $"There is no result for the check '{check}'. Results came back for: {List(results)}. " +
                  "Check is the method's Name — just the name, no class, no brackets."
                : $"'{check}' was reported {matching.Count} times. Each check runs once.");
        return matching[0];
    }

    protected static string List(IEnumerable<CheckResult> results)
    {
        var shown = results.Select(r => $"{r.Fixture}.{r.Check} {r.Outcome}").ToList();
        return shown.Count == 0 ? "(nothing)" : string.Join(", ", shown);
    }

    /// <summary>Every public instance property of the type that carries the student's label attribute — inherited ones too.</summary>
    protected IReadOnlyList<PropertyInfo> Labelled(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.GetIndexParameters().Length == 0 && LabelOf(p, Wiring.LabelAttribute) is not null)
            .ToList();

    /// <summary>
    /// The label written on the property: the attribute's first constructor argument, read from metadata —
    /// the test never needs to know what your attribute calls its property. Follows an override back to the
    /// property it overrides, since that's where the attribute usually is.
    /// </summary>
    protected static string? LabelOf(PropertyInfo property, Type attribute)
    {
        for (var p = property; p is not null; p = BaseOf(p))
        {
            var data = p.GetCustomAttributesData().FirstOrDefault(d => attribute.IsAssignableFrom(d.AttributeType));
            if (data is not null)
                return data.ConstructorArguments.FirstOrDefault(a => a.ArgumentType == typeof(string)).Value as string ?? "";
        }
        return null;
    }

    private static PropertyInfo? BaseOf(PropertyInfo property)
    {
        var getter = property.GetMethod;
        if (getter is null) return null;
        var baseGetter = getter.GetBaseDefinition();
        if (baseGetter == getter || baseGetter.DeclaringType is null) return null;
        return baseGetter.DeclaringType.GetProperty(property.Name,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
    }

    /// <summary>The value as Describe should show it. Either culture is fine: a Romanian machine writes 2,5.</summary>
    protected static bool ShowsAs(object? value, string shown) =>
        value is null
            ? shown.Length == 0
            : shown == (Convert.ToString(value, CultureInfo.CurrentCulture) ?? "")
              || shown == (Convert.ToString(value, CultureInfo.InvariantCulture) ?? "")
              || shown == (value.ToString() ?? "");

    /// <summary>Is this type a class the student wrote in Capstone.Core, deriving from Attribute?</summary>
    protected static string? WhyNotAnAttributeOfYours(Type? type, string role)
    {
        if (type is null) return $"{role} is null. Return typeof(YourAttribute).";
        if (!typeof(Attribute).IsAssignableFrom(type))
            return $"{role} is {type.Name}, which isn't an attribute. An attribute is a class deriving from System.Attribute.";
        if (type.Assembly != StudentCode.Assembly)
            return $"{role} is {type.FullName}, from {type.Assembly.GetName().Name}. Using someone else's attribute is what you've " +
                   $"done all semester ([Fact], [JsonPropertyName]); today you write one. Declare it in {StudentCode.AssemblyName}.";
        if (StudentCode.IsCatchUp(type))
            return $"{role} is in the catch-up kit. Write your own.";
        return null;
    }
}

/// <summary>
/// Builds, while the tests run, a class that did not exist when your code was compiled — with your label
/// attribute on two of its properties. If Describe answers for it, the answer came from reflection.
/// This is System.Reflection.Emit: reflection that writes types instead of reading them.
/// </summary>
public static class NeverSeenBefore
{
    public const string AlphaLabel = "Emitted alpha";
    public const string BetaLabel = "Emitted beta";
    public const string AlphaValue = "a-value";
    public const int BetaValue = 42;
    public const string HiddenValue = "not labelled, never shown";

    /// <summary>An instance of a fresh class with: [Label(AlphaLabel)] string Alpha, [Label(BetaLabel)] int Beta, and an unlabelled string Gamma.</summary>
    public static object Create(Type labelAttribute)
    {
        var constructor = labelAttribute.GetConstructors()
            .Where(c => c.GetParameters() is { Length: > 0 } ps && ps[0].ParameterType == typeof(string)
                        && ps.Skip(1).All(p => DefaultFor(p.ParameterType, out _)))
            .OrderBy(c => c.GetParameters().Length)
            .FirstOrDefault();
        Assert.True(constructor is not null,
            $"{labelAttribute.Name} has no public constructor whose first parameter is the label (a string). " +
            $"The contract asks for [{Short(labelAttribute)}(\"Trainer\")]: the label comes first.");

        var name = "NeverSeenBefore_" + Guid.NewGuid().ToString("N");
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName(name), AssemblyBuilderAccess.RunAndCollect);
        var type = assembly.DefineDynamicModule(name).DefineType("Emitted." + name, TypeAttributes.Public | TypeAttributes.Class | TypeAttributes.Sealed);

        Property(type, "Alpha", typeof(string), il => il.Emit(OpCodes.Ldstr, AlphaValue), Label(constructor!, AlphaLabel));
        Property(type, "Beta", typeof(int), il => il.Emit(OpCodes.Ldc_I4, BetaValue), Label(constructor!, BetaLabel));
        Property(type, "Gamma", typeof(string), il => il.Emit(OpCodes.Ldstr, HiddenValue), null);

        return Activator.CreateInstance(type.CreateType())!;
    }

    private static CustomAttributeBuilder Label(ConstructorInfo constructor, string label)
    {
        var args = constructor.GetParameters().Select((p, i) =>
        {
            if (i == 0) return label;
            DefaultFor(p.ParameterType, out var value);
            return value;
        }).ToArray();
        return new CustomAttributeBuilder(constructor, args);
    }

    private static void Property(TypeBuilder type, string name, Type propertyType, Action<ILGenerator> loadValue, CustomAttributeBuilder? attribute)
    {
        var property = type.DefineProperty(name, PropertyAttributes.None, propertyType, null);
        var getter = type.DefineMethod("get_" + name,
            MethodAttributes.Public | MethodAttributes.SpecialName | MethodAttributes.HideBySig, propertyType, Type.EmptyTypes);
        var il = getter.GetILGenerator();
        loadValue(il);
        il.Emit(OpCodes.Ret);
        property.SetGetMethod(getter);
        if (attribute is not null) property.SetCustomAttribute(attribute);
    }

    /// <summary>A value for any other constructor parameter an attribute may legally have.</summary>
    private static bool DefaultFor(Type t, out object? value)
    {
        value = null;
        if (t == typeof(string) || t == typeof(object) || t == typeof(Type)) { value = t == typeof(string) ? "" : null; return true; }
        if (t == typeof(bool)) { value = false; return true; }
        if (t.IsEnum) { value = Enum.ToObject(t, 0); return true; }
        if (t.IsPrimitive) { value = Convert.ChangeType(0, t, CultureInfo.InvariantCulture); return true; }
        if (t.IsArray && t.GetArrayRank() == 1) { value = Array.CreateInstance(t.GetElementType()!, 0); return true; }
        return false;
    }

    public static string Short(Type attribute) =>
        attribute.Name.EndsWith("Attribute", StringComparison.Ordinal) ? attribute.Name[..^"Attribute".Length] : attribute.Name;
}

/// <summary>
/// Which of the student's own types a class's code calls, read from the compiled Capstone.Core — the same
/// technique as Lab 07's and Lab 11's checks. Follows lambdas, async and iterator state machines, and local
/// functions (the compiler puts them in nested types). Nothing is executed.
/// </summary>
public sealed class OwnCalls
{
    private static readonly Dictionary<ushort, OpCode> OpCodesByValue =
        typeof(OpCodes).GetFields().Select(f => (OpCode)f.GetValue(null)!).ToDictionary(o => (ushort)o.Value);

    private readonly MetadataReader _md;
    private readonly PEReader _pe;

    private OwnCalls(PEReader pe) { _pe = pe; _md = pe.GetMetadataReader(); }

    private static OwnCalls? _instance;

    public static OwnCalls Student => _instance ??=
        new OwnCalls(new PEReader(new FileStream(StudentCode.Assembly.Location, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)));

    /// <summary>Full names of the types in this assembly whose methods or constructors <paramref name="type"/>'s code calls.</summary>
    public IReadOnlySet<string> From(Type type)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (var th in _md.TypeDefinitions)
        {
            if (!IsOrIsNestedIn(th, type)) continue;
            foreach (var mh in _md.GetTypeDefinition(th).GetMethods())
            {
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
                            if (OwnerOf(MetadataTokens.EntityHandle(il.ReadInt32())) is { } owner) found.Add(owner);
                            break;
                    }
                }
            }
        }
        return found;
    }

    private string? OwnerOf(EntityHandle h) => h.Kind switch
    {
        HandleKind.MethodDefinition => NameOf(_md.GetMethodDefinition((MethodDefinitionHandle)h).GetDeclaringType()),
        HandleKind.MethodSpecification => OwnerOf(_md.GetMethodSpecification((MethodSpecificationHandle)h).Method),
        HandleKind.FieldDefinition => NameOf(_md.GetFieldDefinition((FieldDefinitionHandle)h).GetDeclaringType()),
        HandleKind.MemberReference when _md.GetMemberReference((MemberReferenceHandle)h).Parent is { Kind: HandleKind.TypeSpecification } p
            => GenericOwner((TypeSpecificationHandle)p),
        _ => null,
    };

    /// <summary>A member of a generic type of their own (RecentlyUsed&lt;string&gt;) is referenced through a type specification.</summary>
    private string? GenericOwner(TypeSpecificationHandle h)
    {
        var reader = _md.GetBlobReader(_md.GetTypeSpecification(h).Signature);
        if (reader.ReadSignatureTypeCode() != SignatureTypeCode.GenericTypeInstance) return null;
        reader.ReadSignatureTypeCode();                       // class / valuetype
        var handle = reader.ReadTypeHandle();
        return handle.Kind == HandleKind.TypeDefinition ? NameOf((TypeDefinitionHandle)handle) : null;
    }

    /// <summary>The top-level type's full name, so a lambda's closure class counts as the class it was written in.</summary>
    private string NameOf(TypeDefinitionHandle th)
    {
        var td = _md.GetTypeDefinition(th);
        while (!td.GetDeclaringType().IsNil) td = _md.GetTypeDefinition(td.GetDeclaringType());
        var ns = _md.GetString(td.Namespace);
        var name = _md.GetString(td.Name);
        return ns.Length == 0 ? name : $"{ns}.{name}";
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
}
