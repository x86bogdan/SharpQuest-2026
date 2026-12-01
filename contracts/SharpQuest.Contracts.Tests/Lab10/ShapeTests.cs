using SharpQuest.Contracts.Tests.Support;

namespace SharpQuest.Contracts.Tests.Lab10;

/// <summary>
/// Lab 10: the split. HTTP is a front end, like the console and the window: it lives in its own project,
/// and your domain library never finds out it exists.
/// </summary>
public class ShapeTests : Lab10TestBase
{
    [Fact]
    public void Your_domain_library_has_never_heard_of_HTTP()
    {
        _ = Wiring;   // "not started" rather than a lone green check on an empty template

        var referenced = StudentCode.Assembly.GetReferencedAssemblies()
            .Select(a => a.Name ?? "")
            .Where(name => name.StartsWith("Microsoft.AspNetCore", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.True(referenced.Count == 0,
            $"{StudentCode.AssemblyName} uses {string.Join(", ", referenced)}. Status codes, routes and requests belong in " +
            $"{StudentCode.ApiAssemblyName}; your model shouldn't know it is being served over HTTP any more than it knew it " +
            "was being shown in a window. (ASP.NET Core is available to every project in this repository — that's how the " +
            "contracts can name it — which is exactly why this is checked rather than assumed.)");
    }

    [Fact]
    public void Your_API_never_blocks_on_a_task()
    {
        var api = StudentCode.ApiAssembly;
        _ = Wiring;

        var blocking = ApiBlockingCalls.In(api!);

        Assert.True(blocking.Count == 0,
            $"{StudentCode.ApiAssemblyName} blocks on a task: {string.Join("; ", blocking)}. On a server that is worse than in a " +
            "window: the thread you're holding is one another request needed, and under load they run out. Make the handler " +
            "async and await it.");
    }
}
