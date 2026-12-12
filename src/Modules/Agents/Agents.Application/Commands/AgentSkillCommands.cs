using AgentMemoryService.Agents.Core.Entities;
using AgentMemoryService.Shared.Core;
using AgentMemoryService.Shared.Infrastructure;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AgentMemoryService.Agents.Application.Commands;

// ─────────────────────────────────────────────────────────────
// DTOs
// ─────────────────────────────────────────────────────────────
public sealed record AgentSkillResponse(
    Guid Id,
    Guid AgentId,
    string Name,
    string? Description,
    string Content,
    string? Category,
    DateTime CreatedAt,
    DateTime? UpdatedAt);

public static class AgentSkillMappings
{
    public static AgentSkillResponse ToResponse(this AgentSkill s) =>
        new(s.Id, s.AgentId, s.Name, s.Description, s.Content, s.Category, s.CreatedAt, s.UpdatedAt);
}

// ─────────────────────────────────────────────────────────────
// Add Skill to Agent
// ─────────────────────────────────────────────────────────────
public sealed record AddAgentSkillCommand(
    Guid AgentId,
    string Name,
    string Content,
    string? Description,
    string? Category,
    Guid RequesterId) : IRequest<Result<AgentSkillResponse>>;

public sealed class AddAgentSkillValidator : AbstractValidator<AddAgentSkillCommand>
{
    public AddAgentSkillValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Content).NotEmpty().MaximumLength(50000);
        RuleFor(x => x.Description).MaximumLength(500).When(x => x.Description is not null);
        RuleFor(x => x.Category).MaximumLength(100).When(x => x.Category is not null);
    }
}

public sealed class AddAgentSkillHandler : IRequestHandler<AddAgentSkillCommand, Result<AgentSkillResponse>>
{
    private readonly AppDbContext _db;

    public AddAgentSkillHandler(AppDbContext db) => _db = db;

    public async Task<Result<AgentSkillResponse>> Handle(AddAgentSkillCommand command, CancellationToken ct)
    {
        var agent = await _db.Agents
            .Include(a => a.Namespaces)
            .FirstOrDefaultAsync(a => a.Id == command.AgentId, ct);

        if (agent is null)
            return Result<AgentSkillResponse>.Failure(Error.NotFound("Agent.NotFound", "Agent not found"));

        if (!await HasWriteAccessAsync(command.AgentId, command.RequesterId, ct))
            return Result<AgentSkillResponse>.Failure(Error.Forbidden("Skill.Forbidden", "Writer access required"));

        var skill = AgentSkill.Create(command.AgentId, command.Name, command.Content, command.Description, command.Category);
        _db.AgentSkills.Add(skill);
        await _db.SaveChangesAsync(ct);

        return Result<AgentSkillResponse>.Success(skill.ToResponse());
    }

    private async Task<bool> HasWriteAccessAsync(Guid agentId, Guid userId, CancellationToken ct)
    {
        var namespaceIds = await _db.AgentNamespaces
            .Where(m => m.AgentId == agentId)
            .Select(m => m.NamespaceId)
            .ToListAsync(ct);

        return await _db.Namespaces
            .Include(n => n.Members)
            .Where(n => namespaceIds.Contains(n.Id))
            .AnyAsync(n => n.OwnerId == userId ||
                n.Members.Any(m => m.UserId == userId &&
                    m.Role >= AgentMemoryService.Namespaces.Core.Entities.NamespaceRole.Writer), ct);
    }
}

// ─────────────────────────────────────────────────────────────
// Update Skill
// ─────────────────────────────────────────────────────────────
public sealed record UpdateAgentSkillCommand(
    Guid AgentId,
    Guid SkillId,
    string Name,
    string Content,
    string? Description,
    string? Category,
    Guid RequesterId) : IRequest<Result<AgentSkillResponse>>;

public sealed class UpdateAgentSkillValidator : AbstractValidator<UpdateAgentSkillCommand>
{
    public UpdateAgentSkillValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Content).NotEmpty().MaximumLength(50000);
        RuleFor(x => x.Description).MaximumLength(500).When(x => x.Description is not null);
        RuleFor(x => x.Category).MaximumLength(100).When(x => x.Category is not null);
    }
}

public sealed class UpdateAgentSkillHandler : IRequestHandler<UpdateAgentSkillCommand, Result<AgentSkillResponse>>
{
    private readonly AppDbContext _db;

    public UpdateAgentSkillHandler(AppDbContext db) => _db = db;

    public async Task<Result<AgentSkillResponse>> Handle(UpdateAgentSkillCommand command, CancellationToken ct)
    {
        var skill = await _db.AgentSkills
            .FirstOrDefaultAsync(s => s.Id == command.SkillId && s.AgentId == command.AgentId, ct);

        if (skill is null)
            return Result<AgentSkillResponse>.Failure(Error.NotFound("Skill.NotFound", "Skill not found"));

        if (!await HasWriteAccessAsync(command.AgentId, command.RequesterId, ct))
            return Result<AgentSkillResponse>.Failure(Error.Forbidden("Skill.Forbidden", "Writer access required"));

        skill.Update(command.Name, command.Content, command.Description, command.Category);
        await _db.SaveChangesAsync(ct);

        return Result<AgentSkillResponse>.Success(skill.ToResponse());
    }

    private async Task<bool> HasWriteAccessAsync(Guid agentId, Guid userId, CancellationToken ct)
    {
        var namespaceIds = await _db.AgentNamespaces
            .Where(m => m.AgentId == agentId)
            .Select(m => m.NamespaceId)
            .ToListAsync(ct);

        return await _db.Namespaces
            .Include(n => n.Members)
            .Where(n => namespaceIds.Contains(n.Id))
            .AnyAsync(n => n.OwnerId == userId ||
                n.Members.Any(m => m.UserId == userId &&
                    m.Role >= AgentMemoryService.Namespaces.Core.Entities.NamespaceRole.Writer), ct);
    }
}

// ─────────────────────────────────────────────────────────────
// Delete Skill
// ─────────────────────────────────────────────────────────────
public sealed record DeleteAgentSkillCommand(Guid AgentId, Guid SkillId, Guid RequesterId) : IRequest<Result<bool>>;

public sealed class DeleteAgentSkillHandler : IRequestHandler<DeleteAgentSkillCommand, Result<bool>>
{
    private readonly AppDbContext _db;

    public DeleteAgentSkillHandler(AppDbContext db) => _db = db;

    public async Task<Result<bool>> Handle(DeleteAgentSkillCommand command, CancellationToken ct)
    {
        var skill = await _db.AgentSkills
            .FirstOrDefaultAsync(s => s.Id == command.SkillId && s.AgentId == command.AgentId, ct);

        if (skill is null)
            return Result<bool>.Failure(Error.NotFound("Skill.NotFound", "Skill not found"));

        if (!await HasWriteAccessAsync(command.AgentId, command.RequesterId, ct))
            return Result<bool>.Failure(Error.Forbidden("Skill.Forbidden", "Writer access required"));

        _db.AgentSkills.Remove(skill);
        await _db.SaveChangesAsync(ct);

        return Result<bool>.Success(true);
    }

    private async Task<bool> HasWriteAccessAsync(Guid agentId, Guid userId, CancellationToken ct)
    {
        var namespaceIds = await _db.AgentNamespaces
            .Where(m => m.AgentId == agentId)
            .Select(m => m.NamespaceId)
            .ToListAsync(ct);

        return await _db.Namespaces
            .Include(n => n.Members)
            .Where(n => namespaceIds.Contains(n.Id))
            .AnyAsync(n => n.OwnerId == userId ||
                n.Members.Any(m => m.UserId == userId &&
                    m.Role >= AgentMemoryService.Namespaces.Core.Entities.NamespaceRole.Writer), ct);
    }
}
