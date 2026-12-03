using AgentMemoryService.Mcp.Core;
using AgentMemoryService.Mcp.Core.Tools;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

// ── Bootstrap config from environment ────────────────────────
// MINDVAULT_BOOTSTRAP_KEY  — low-privilege key used only to resolve the real API key at startup
// MINDVAULT_API_KEY        — optional: skip secret resolution and use this key directly (dev/legacy)
// MINDVAULT_NAMESPACE_ID   — the namespace this MCP server operates in
// MINDVAULT_SECRET_NAME    — name of the secret holding the real API key (default: MINDVAULT_MCP_API_KEY)
// MINDVAULT_URL            — base URL of the MindVault API

var namespaceId = Environment.GetEnvironmentVariable("MINDVAULT_NAMESPACE_ID")
    ?? throw new InvalidOperationException("MINDVAULT_NAMESPACE_ID environment variable is required");

var baseUrl = Environment.GetEnvironmentVariable("MINDVAULT_URL")
    ?? "http://3.129.106.237:5228";

var secretName = Environment.GetEnvironmentVariable("MINDVAULT_SECRET_NAME")
    ?? "MINDVAULT_MCP_API_KEY";

// ── Resolve the real API key ──────────────────────────────────
// If MINDVAULT_API_KEY is set directly, use it (dev/CI shortcut).
// Otherwise use MINDVAULT_BOOTSTRAP_KEY to fetch the real key from the vault.
string apiKey;

var directApiKey = Environment.GetEnvironmentVariable("MINDVAULT_API_KEY");
if (!string.IsNullOrWhiteSpace(directApiKey))
{
    apiKey = directApiKey;
    Console.Error.WriteLine("[MindVault MCP] Using MINDVAULT_API_KEY directly (bootstrap resolution skipped).");
}
else
{
    var bootstrapKey = Environment.GetEnvironmentVariable("MINDVAULT_BOOTSTRAP_KEY")
        ?? throw new InvalidOperationException(
            "Either MINDVAULT_API_KEY or MINDVAULT_BOOTSTRAP_KEY environment variable is required");

    Console.Error.WriteLine($"[MindVault MCP] Resolving API key from vault (secret: {secretName})...");

    using var bootstrapHttp = new HttpClient
    {
        BaseAddress = new Uri(baseUrl),
        Timeout = TimeSpan.FromSeconds(15),
    };
    bootstrapHttp.DefaultRequestHeaders.Add("X-Api-Key", bootstrapKey);
    bootstrapHttp.DefaultRequestHeaders.Add("X-Mcp-Namespace", namespaceId);
    bootstrapHttp.DefaultRequestHeaders.Add("Accept", "application/json");

    var bootstrapClient = new MindVaultClient(bootstrapHttp);

    try
    {
        var revealed = await bootstrapClient.RevealSecretByNameAsync(namespaceId, secretName);
        apiKey = revealed.Value;
        Console.Error.WriteLine("[MindVault MCP] API key resolved successfully.");
    }
    catch (Exception ex)
    {
        throw new InvalidOperationException(
            $"[MindVault MCP] Failed to resolve API key from vault secret '{secretName}': {ex.Message}", ex);
    }
}

// ── Host setup ────────────────────────────────────────────────
var builder = Host.CreateApplicationBuilder(args);

// MCP uses stdio — all logs must go to stderr so they don't corrupt the protocol stream
builder.Logging.AddConsole(opts =>
    opts.LogToStandardErrorThreshold = LogLevel.Warning);
builder.Logging.SetMinimumLevel(LogLevel.Warning);

// HTTP client for the MindVault API, keyed with the resolved API key
builder.Services.AddHttpClient<MindVaultClient>(client =>
{
    client.BaseAddress = new Uri(baseUrl);
    client.DefaultRequestHeaders.Add("X-Api-Key", apiKey);
    client.DefaultRequestHeaders.Add("Accept", "application/json");
    client.Timeout = TimeSpan.FromSeconds(30);
});

// Pass namespace ID and resolved key through DI
builder.Services.AddSingleton(new MindVaultConfig(namespaceId, apiKey));

// MCP server via stdio
builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly(typeof(MemoryTools).Assembly); // tools live in Mcp.Core

await builder.Build().RunAsync();
