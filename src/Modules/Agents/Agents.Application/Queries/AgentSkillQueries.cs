using AgentMemoryService.Agents.Application.Commands;
using AgentMemoryService.Shared.Core;
using AgentMemoryService.Shared.Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AgentMemoryService.Agents.Application.Queries;

// ─────────────────────────────────────────────────────────────
// Get all skills for an agent
// ─────────────────────────────────────────────────────────────
public sealed record GetAgentSkillsQuery(Guid AgentId, Guid RequesterId, string? Category = null)
    : IRequest<Result<List<AgentSkillResponse>>>;

public sealed class GetAgentSkillsHandler : IRequestHandler<GetAgentSkillsQuery, Result<List<AgentSkillResponse>>>
{
    private readonly AppDbContext _db;

    public GetAgentSkillsHandler(AppDbContext db) => _db = db;

    public async Task<Result<List<AgentSkillResponse>>> Handle(GetAgentSkillsQuery request, CancellationToken ct)
    {
        var agent = await _db.Agents
            .Include(a => a.Namespaces)
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.AgentId, ct);

        if (agent is null)
            return Result<List<AgentSkillResponse>>.Failure(Error.NotFound("Agent.NotFound", "Agent not found"));

        if (!await HasReadAccessAsync(request.AgentId, request.RequesterId, ct))
            return Result<List<AgentSkillResponse>>.Failure(Error.Forbidden("Skill.Forbidden", "Read access required"));

        var query = _db.AgentSkills
            .AsNoTracking()
            .Where(s => s.AgentId == request.AgentId);

        if (!string.IsNullOrWhiteSpace(request.Category))
            query = query.Where(s => s.Category == request.Category);

        var skills = await query
            .OrderBy(s => s.Category)
            .ThenBy(s => s.Name)
            .ToListAsync(ct);

        return Result<List<AgentSkillResponse>>.Success(skills.Select(s => s.ToResponse()).ToList());
    }

    private async Task<bool> HasReadAccessAsync(Guid agentId, Guid userId, CancellationToken ct)
    {
        var namespaceIds = await _db.AgentNamespaces
            .Where(m => m.AgentId == agentId)
            .Select(m => m.NamespaceId)
            .ToListAsync(ct);

        return await _db.Namespaces
            .Include(n => n.Members)
            .Where(n => namespaceIds.Contains(n.Id))
            .AnyAsync(n => n.OwnerId == userId || n.Members.Any(m => m.UserId == userId), ct);
    }
}

// ─────────────────────────────────────────────────────────────
// Get a single skill by id
// ─────────────────────────────────────────────────────────────
public sealed record GetAgentSkillByIdQuery(Guid AgentId, Guid SkillId, Guid RequesterId)
    : IRequest<Result<AgentSkillResponse>>;

public sealed class GetAgentSkillByIdHandler : IRequestHandler<GetAgentSkillByIdQuery, Result<AgentSkillResponse>>
{
    private readonly AppDbContext _db;

    public GetAgentSkillByIdHandler(AppDbContext db) => _db = db;

    public async Task<Result<AgentSkillResponse>> Handle(GetAgentSkillByIdQuery request, CancellationToken ct)
    {
        var skill = await _db.AgentSkills
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == request.SkillId && s.AgentId == request.AgentId, ct);

        if (skill is null)
            return Result<AgentSkillResponse>.Failure(Error.NotFound("Skill.NotFound", "Skill not found"));

        if (!await HasReadAccessAsync(request.AgentId, request.RequesterId, ct))
            return Result<AgentSkillResponse>.Failure(Error.Forbidden("Skill.Forbidden", "Read access required"));

        return Result<AgentSkillResponse>.Success(skill.ToResponse());
    }

    private async Task<bool> HasReadAccessAsync(Guid agentId, Guid userId, CancellationToken ct)
    {
        var namespaceIds = await _db.AgentNamespaces
            .Where(m => m.AgentId == agentId)
            .Select(m => m.NamespaceId)
            .ToListAsync(ct);

        return await _db.Namespaces
            .Include(n => n.Members)
            .Where(n => namespaceIds.Contains(n.Id))
            .AnyAsync(n => n.OwnerId == userId || n.Members.Any(m => m.UserId == userId), ct);
    }
}
