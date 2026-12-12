using AgentMemoryService.Shared.Core;

namespace AgentMemoryService.Agents.Core.Entities;

public sealed class AgentSkill : AuditableEntity
{
    public Guid Id { get; private set; }
    public Guid AgentId { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }

    /// <summary>
    /// The skill content — instructions, tool config, persona text, etc.
    /// </summary>
    public string Content { get; private set; } = string.Empty;

    /// <summary>
    /// Optional category tag (e.g. "persona", "tools", "instructions", "knowledge").
    /// </summary>
    public string? Category { get; private set; }

    public bool IsActive { get; private set; } = true;

    private AgentSkill() { }

    public static AgentSkill Create(Guid agentId, string name, string content, string? description = null, string? category = null) =>
        new()
        {
            Id = Guid.NewGuid(),
            AgentId = agentId,
            Name = name,
            Content = content,
            Description = description,
            Category = category,
            IsActive = true,
        };

    public void Update(string name, string content, string? description, string? category)
    {
        Name = name;
        Content = content;
        Description = description;
        Category = category;
    }

    public void Deactivate() => IsActive = false;
}
