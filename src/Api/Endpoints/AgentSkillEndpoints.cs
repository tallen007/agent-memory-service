using AgentMemoryService.Agents.Application.Commands;
using AgentMemoryService.Agents.Application.Queries;
using AgentMemoryService.Shared.Core;
using AgentMemoryService.Shared.Infrastructure;
using MediatR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace AgentMemoryService.Api.Endpoints;

public sealed record AddAgentSkillRequest(string Name, string Content, string? Description, string? Category);
public sealed record UpdateAgentSkillRequest(string Name, string Content, string? Description, string? Category);

public static class AgentSkillEndpoints
{
    public static void MapAgentSkillEndpoints(this IEndpointRouteBuilder app)
    {
        var skills = app.MapGroup("/api/agents/{agentId:guid}/skills")
            .WithTags("Agent Skills")
            .RequireAuthorization();

        // GET /api/agents/{agentId}/skills?category=tools
        skills.MapGet("/", async (
            Guid agentId,
            string? category,
            ISender mediator,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var requesterId = await ResolveRequesterIdAsync(user, db, ct);
            if (requesterId is null) return Results.Unauthorized();

            var result = await mediator.Send(new GetAgentSkillsQuery(agentId, requesterId.Value, category), ct);
            return result.ToHttpResult();
        });

        // GET /api/agents/{agentId}/skills/{skillId}
        skills.MapGet("/{skillId:guid}", async (
            Guid agentId,
            Guid skillId,
            ISender mediator,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var requesterId = await ResolveRequesterIdAsync(user, db, ct);
            if (requesterId is null) return Results.Unauthorized();

            var result = await mediator.Send(new GetAgentSkillByIdQuery(agentId, skillId, requesterId.Value), ct);
            return result.ToHttpResult();
        });

        // POST /api/agents/{agentId}/skills
        skills.MapPost("/", async (
            Guid agentId,
            AddAgentSkillRequest req,
            ISender mediator,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var requesterId = await ResolveRequesterIdAsync(user, db, ct);
            if (requesterId is null) return Results.Unauthorized();

            var command = new AddAgentSkillCommand(agentId, req.Name, req.Content, req.Description, req.Category, requesterId.Value);
            var result = await mediator.Send(command, ct);
            return result.ToHttpResult(s => Results.Created($"/api/agents/{agentId}/skills/{s.Id}", s));
        });

        // PUT /api/agents/{agentId}/skills/{skillId}
        skills.MapPut("/{skillId:guid}", async (
            Guid agentId,
            Guid skillId,
            UpdateAgentSkillRequest req,
            ISender mediator,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var requesterId = await ResolveRequesterIdAsync(user, db, ct);
            if (requesterId is null) return Results.Unauthorized();

            var command = new UpdateAgentSkillCommand(agentId, skillId, req.Name, req.Content, req.Description, req.Category, requesterId.Value);
            var result = await mediator.Send(command, ct);
            return result.ToHttpResult();
        });

        // DELETE /api/agents/{agentId}/skills/{skillId}
        skills.MapDelete("/{skillId:guid}", async (
            Guid agentId,
            Guid skillId,
            ISender mediator,
            ClaimsPrincipal user,
            AppDbContext db,
            CancellationToken ct) =>
        {
            var requesterId = await ResolveRequesterIdAsync(user, db, ct);
            if (requesterId is null) return Results.Unauthorized();

            var result = await mediator.Send(new DeleteAgentSkillCommand(agentId, skillId, requesterId.Value), ct);
            return result.ToHttpResult(_ => Results.NoContent());
        });
    }

    /// <summary>
    /// Resolves the requesting user/agent to a stable Guid.
    /// For JWT users → ClaimTypes.NameIdentifier.
    /// For API-key agents → looks up the agent's owner namespace to get a UserId proxy,
    /// OR if the agent is accessing its own skills, returns the agentId's sentinel user GUID.
    /// We use a convention: agents authenticated via ApiKey get a synthetic userId = agent.Id
    /// (the access check is by namespace ownership, not user identity for agents).
    /// </summary>
    private static async Task<Guid?> ResolveRequesterIdAsync(ClaimsPrincipal user, AppDbContext db, CancellationToken ct)
    {
        // JWT user
        var userIdClaim = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userIdClaim is not null && Guid.TryParse(userIdClaim, out var userId))
            return userId;

        // API-key agent — agentId is stored in the "sub" claim by ApiKeyAuthenticationHandler
        var agentIdClaim = user.FindFirstValue("agent_id");
        if (agentIdClaim is not null && Guid.TryParse(agentIdClaim, out var agentId))
        {
            // For agents reading their own skills, we need to resolve to the namespace owner
            // Find the namespace owner for this agent
            var namespaceId = await db.AgentNamespaces
                .Where(m => m.AgentId == agentId)
                .Select(m => m.NamespaceId)
                .FirstOrDefaultAsync(ct);

            if (namespaceId == default) return null;

            var ns = await db.Namespaces
                .AsNoTracking()
                .FirstOrDefaultAsync(n => n.Id == namespaceId, ct);

            return ns?.OwnerId;
        }

        return null;
    }
}
