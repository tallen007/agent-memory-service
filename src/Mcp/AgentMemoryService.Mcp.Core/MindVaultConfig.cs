namespace AgentMemoryService.Mcp.Core;

/// <summary>Carries resolved runtime config through DI to tool classes.</summary>
public sealed record MindVaultConfig(string NamespaceId, string ApiKey);
