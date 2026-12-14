using System.Security.Cryptography;
using System.Text;
using SharpQuest.Contracts;

namespace Capstone.Api;

/// <summary>
/// The key check. The key the server expects comes from configuration — user secrets on your machine,
/// an environment variable on a server — and never from a string in this repository.
/// </summary>
public static class ApiKey
{
    /// <summary>
    /// Does the presented key match the configured one?
    /// <para><b>No configured key means no.</b> The obvious one-liner, <c>presented == configured</c>, is
    /// <c>true</c> when both are missing — so a server that has lost its key would let everyone in.
    /// A lock with no key should stay shut.</para>
    /// </summary>
    public static bool Matches(string? configured, string? presented)
    {
        if (string.IsNullOrEmpty(configured) || presented is null) return false;

        // Compares every byte however early they differ, so the time taken says nothing about how close a guess was.
        // Overkill for a lab; the habit is the point.
        return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(configured), Encoding.UTF8.GetBytes(presented));
    }

    /// <summary>An endpoint filter: runs before the endpoint, and answers 401 instead of calling it.</summary>
    public static async ValueTask<object?> Require(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var configured = http.RequestServices.GetRequiredService<IConfiguration>()[ApiConventions.ApiKeySetting];
        var presented = http.Request.Headers[ApiConventions.ApiKeyHeader].ToString();

        return Matches(configured, presented)
            ? await next(context)
            : TypedResults.Unauthorized();
    }
}
