using HelpDesk.Api.Contracts;
using HelpDesk.Api.Data;
using HelpDesk.Api.Domain;
using HelpDesk.Api.Models;
using HelpDesk.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Api.Services;

public static class TicketQueries
{
    public static IQueryable<Ticket> Scope(IQueryable<Ticket> query, UserAccount user)
    {
        if (user.Role is UserRole.SystemAdmin or UserRole.SupportManager)
            return query;

        if (user.Role == UserRole.SupportAgent)
        {
            var teamId = user.SupportTeamId;
            var userId = user.Id;
            return query.Where(t =>
                t.AssignedAgentId == userId ||
                (teamId != null && t.AssignedTeamId == teamId) ||
                (t.AssignedAgentId == null && t.AssignedTeamId == null) ||
                (t.Type == TicketType.ChangeRequest && t.Organization.ChangeApprovers.Any(a => a.UserId == userId)));
        }

        var orgId = user.OrganizationId;
        query = query.Where(t => t.OrganizationId == orgId);
        if (user.Role == UserRole.HospitalAdmin)
            return query;

        var seeAll = user.Organization != null && user.Organization.TicketVisibility == TicketVisibilityMode.AllMembers;
        if (seeAll)
            return query;

        var hospitalUserId = user.Id;
        return query.Where(t => t.RequesterId == hospitalUserId || t.Followers.Any(f => f.UserId == hospitalUserId));
    }

    public static IQueryable<Ticket> Active(this IQueryable<Ticket> query) =>
        query.Where(t => t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed);

    public static IQueryable<Ticket> Overdue(this IQueryable<Ticket> query, DateTimeOffset now) =>
        query.Active().Where(t => t.SlaPausedAt == null && (
            (t.FirstResponseAt == null && t.SlaResponseDueAt != null && t.SlaResponseDueAt < now) ||
            (t.ResolvedAt == null && t.SlaResolutionDueAt != null && t.SlaResolutionDueAt < now)));

    public static IQueryable<Ticket> Approaching(this IQueryable<Ticket> query, DateTimeOffset now, DateTimeOffset horizon) =>
        query.Active().Where(t => t.SlaPausedAt == null && (
            (t.FirstResponseAt == null && t.SlaResponseDueAt != null && t.SlaResponseDueAt >= now && t.SlaResponseDueAt <= horizon) ||
            (t.ResolvedAt == null && t.SlaResolutionDueAt != null && t.SlaResolutionDueAt >= now && t.SlaResolutionDueAt <= horizon)));
}

public class TicketService(
    AppDbContext db,
    ActorContextFactory actors,
    SettingsService settings,
    SlaClock sla,
    NotificationService notifications,
    AttachmentStorage storage,
    AuditService audit)
{
    public async Task<PagedResult<TicketListItemDto>> ListAsync(
        string? q, string? scope, long? organizationId, long? agentId, long? teamId,
        TicketPriority? priority, TicketStatus? status, TicketType? type, long? moduleId,
        DateTimeOffset? createdFrom, DateTimeOffset? createdTo, DateTimeOffset? updatedFrom, DateTimeOffset? updatedTo,
        string? slaStatus, int page, int pageSize, string? sort, string? direction, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        RequireView(actor);
        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 20 : pageSize;
        var now = DateTimeOffset.UtcNow;
        var warning = await settings.GetIntAsync(SettingKeys.SlaWarningMinutes, 30, ct);
        var query = Filter(TicketQueries.Scope(db.Tickets.AsNoTracking(), actor.User), actor, q, scope, organizationId, agentId, teamId, priority, status, type, moduleId, createdFrom, createdTo, updatedFrom, updatedTo, slaStatus, now, warning);
        var total = await query.CountAsync(ct);
        var descending = !string.Equals(direction, "asc", StringComparison.OrdinalIgnoreCase);
        query = sort switch
        {
            "priority" => descending ? query.OrderByDescending(t => t.Priority).ThenByDescending(t => t.UpdatedAt) : query.OrderBy(t => t.Priority).ThenByDescending(t => t.UpdatedAt),
            "status" => descending ? query.OrderByDescending(t => t.Status).ThenByDescending(t => t.UpdatedAt) : query.OrderBy(t => t.Status).ThenByDescending(t => t.UpdatedAt),
            "createdAt" => descending ? query.OrderByDescending(t => t.CreatedAt) : query.OrderBy(t => t.CreatedAt),
            "reference" => descending ? query.OrderByDescending(t => t.Reference) : query.OrderBy(t => t.Reference),
            _ => descending ? query.OrderByDescending(t => t.UpdatedAt) : query.OrderBy(t => t.UpdatedAt)
        };

        var rows = await Project(query.Skip((page - 1) * pageSize).Take(pageSize)).ToListAsync(ct);
        return new PagedResult<TicketListItemDto>
        {
            Items = rows.Select(row => row.ToDto(now, warning)).ToList(),
            Page = page,
            PageSize = pageSize,
            TotalCount = total
        };
    }

    public async Task<TicketDetailDto> GetAsync(long id, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        RequireView(actor);
        return await MapDetailAsync(actor, id, ct);
    }

    public async Task<TicketDetailDto> CreateAsync(CreateTicketRequest input, IReadOnlyList<IncomingFile> files, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.TicketsCreate);
        if (actor.User.OrganizationId == null || actor.User.Organization == null)
            throw AppException.Forbidden("Only a hospital user can submit a ticket.");

        var subject = TextRules.Clean(input.Subject, 200, true, "Subject");
        var description = TextRules.Clean(input.Description, 8000, true, "Description");
        var impact = TextRules.Clean(input.BusinessImpact, 4000, true, "Business impact");
        if (!Enum.IsDefined(input.Type) || !Enum.IsDefined(input.Environment) || !Enum.IsDefined(input.Priority))
            throw AppException.BadRequest("Ticket type, environment, and priority are required.");
        if (input.AffectedUsers < 0 || input.AffectedUsers > 100000)
            throw AppException.BadRequest("Affected users must be between 0 and 100000.");
        var diagnostic = input.Type is TicketType.Incident or TicketType.IntegrationIssue or TicketType.DataReportingIssue;
        var steps = TextRules.CleanOptional(input.StepsToReproduce, 4000, "Steps to reproduce");
        var expected = TextRules.CleanOptional(input.ExpectedResult, 4000, "Expected result");
        var actual = TextRules.CleanOptional(input.ActualResult, 4000, "Actual result");
        if (diagnostic && (steps == null || expected == null || actual == null))
            throw AppException.BadRequest("Steps to reproduce, expected result, and actual result are required for incidents and integration or reporting issues.");

        var module = await db.HisModules.FirstOrDefaultAsync(m => m.Id == input.ModuleId && m.IsActive, ct)
            ?? throw AppException.BadRequest("Select a valid HIS module.");
        var prepared = await PrepareFilesAsync(files, ct);
        var now = DateTimeOffset.UtcNow;
        var savedPaths = new List<string>();

        await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);
        try
        {
            var ticket = new Ticket
            {
                Reference = await NextReferenceAsync(now.Year, ct),
                OrganizationId = actor.User.OrganizationId.Value,
                RequesterId = actor.User.Id,
                Subject = subject,
                Type = input.Type,
                ModuleId = module.Id,
                Description = description,
                BusinessImpact = impact,
                AffectedUsers = input.AffectedUsers,
                AffectedDepartments = TextRules.CleanOptional(input.AffectedDepartments, 300, "Affected departments"),
                Environment = input.Environment,
                HisVersion = TextRules.CleanOptional(input.HisVersion, 80, "HIS version"),
                StepsToReproduce = steps,
                ExpectedResult = expected,
                ActualResult = actual,
                ErrorMessage = TextRules.CleanOptional(input.ErrorMessage, 4000, "Error message"),
                Priority = input.Priority,
                Status = TicketStatus.New,
                AssignedTeamId = actor.User.Organization.AssignedTeamId,
                CreatedAt = now,
                UpdatedAt = now
            };
            if (ticket.Type == TicketType.ChangeRequest)
                HoldChangeApproval(ticket);
            else
                await sla.ApplyDeadlinesAsync(ticket, now, ct);
            db.Tickets.Add(ticket);
            await db.SaveChangesAsync(ct);

            db.TicketFollowers.Add(new TicketFollower { TicketId = ticket.Id, UserId = actor.User.Id, CreatedAt = now });
            AddEvent(ticket, actor, "Created", null, TicketStatus.New.ToString(), null, true, now);
            foreach (var file in prepared)
            {
                var stored = await storage.SaveAsync(ticket.Id, file.Extension, file.Content, ct);
                savedPaths.Add(stored);
                db.TicketAttachments.Add(new TicketAttachment
                {
                    TicketId = ticket.Id,
                    UploadedById = actor.User.Id,
                    FileName = file.FileName,
                    StoredPath = stored,
                    ContentType = file.ContentType,
                    SizeBytes = file.Content.Length,
                    Visibility = MessageVisibility.Public,
                    CreatedAt = now
                });
            }
            if (prepared.Count > 0)
                AddEvent(ticket, actor, "AttachmentAdded", null, prepared.Count.ToString(), null, true, now);

            audit.Add(actor, "TicketCreated", "Ticket", ticket.Reference, ticket.OrganizationId, new { ticket.Reference, ticket.Priority, ticket.Type });
            var audience = await notifications.CompanyAudienceAsync(ticket, true, ct);
            var queued = await notifications.QueueAsync(audience, actor.User.Id, "TicketCreated", ticket, actor.User.FullName, ticket.Priority.ToString(), null, ct);
            if (ticket.Type == TicketType.ChangeRequest)
            {
                var approvers = await ActiveApproverIdsAsync(ticket.OrganizationId, ct);
                queued.AddRange(await notifications.QueueAsync(approvers, actor.User.Id, "ChangeApprovalRequested", ticket, actor.User.FullName, null, null, ct));
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            await notifications.SendEmailsAsync(queued, ct);
            return await MapDetailAsync(actor, ticket.Id, ct);
        }
        catch
        {
            foreach (var path in savedPaths)
                storage.Delete(path);
            throw;
        }
    }

    public async Task<TicketDetailDto> ReplyAsync(long id, string body, IReadOnlyList<IncomingFile> files, CancellationToken ct) =>
        await AddMessageAsync(id, body, files, internalNote: false, ct);

    public async Task<TicketDetailDto> AddNoteAsync(long id, string body, IReadOnlyList<IncomingFile> files, CancellationToken ct) =>
        await AddMessageAsync(id, body, files, internalNote: true, ct);

    public async Task<TicketDetailDto> AssignAsync(long id, long agentId, string? reason, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        var ticket = await LoadTrackedAsync(actor, id, ct);
        var canAssignOthers = actor.Has(Permissions.TicketsAssign);
        var canAccept = actor.Has(Permissions.TicketsAccept) && agentId == actor.User.Id && TicketAccess.CanWork(actor.User.Role, actor.User.Id, actor.User.SupportTeamId, ticket.AssignedAgentId, ticket.AssignedTeamId);
        if (!canAssignOthers && !canAccept)
            throw AppException.Forbidden();
        if (canAssignOthers && !TicketAccess.CanWork(actor.User.Role, actor.User.Id, actor.User.SupportTeamId, ticket.AssignedAgentId, ticket.AssignedTeamId) && actor.Kind != ActorKind.Manager)
            throw AppException.Forbidden();

        var agent = await db.Users.FirstOrDefaultAsync(u => u.Id == agentId && u.IsActive && (u.Role == UserRole.SupportAgent || u.Role == UserRole.SupportManager), ct)
            ?? throw AppException.BadRequest("Select an active support agent.");
        var now = DateTimeOffset.UtcNow;
        var previous = ticket.AssignedAgentId?.ToString();
        ticket.AssignedAgentId = agent.Id;
        ticket.AssignedTeamId = agent.SupportTeamId ?? ticket.AssignedTeamId;
        ticket.UpdatedAt = now;
        if (ticket.Status == TicketStatus.New)
            MoveStatus(ticket, TicketStatus.Open, now);
        AddEvent(ticket, actor, "Assigned", previous, agent.FullName, TextRules.CleanOptional(reason, 1000, "Reason"), true, now);
        audit.Add(actor, "TicketAssigned", "Ticket", ticket.Reference, ticket.OrganizationId, new { agent = agent.Email });
        var audience = await notifications.HospitalAudienceAsync(ticket, ct);
        audience.Add(agent.Id);
        var queued = await notifications.QueueAsync(audience, actor.User.Id, "TicketAssigned", ticket, actor.User.FullName, agent.FullName, null, ct);
        await db.SaveChangesAsync(ct);
        await notifications.SendEmailsAsync(queued, ct);
        return await MapDetailAsync(actor, ticket.Id, ct);
    }

    public async Task<TicketDetailDto> ChangePriorityAsync(long id, TicketPriority priority, string reason, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.TicketsPriority);
        var ticket = await LoadTrackedAsync(actor, id, ct);
        EnsureWorkable(actor, ticket);
        EnsureAgentMayModify(actor, ticket);
        if (!Enum.IsDefined(priority))
            throw AppException.BadRequest("Priority is required.");
        var cleanReason = TextRules.Clean(reason, 1000, true, "Reason");
        if (ticket.Priority == priority)
            return await MapDetailAsync(actor, ticket.Id, ct);

        var now = DateTimeOffset.UtcNow;
        var previous = ticket.Priority.ToString();
        ticket.Priority = priority;
        ticket.UpdatedAt = now;
        await sla.ApplyDeadlinesAsync(ticket, ticket.CreatedAt, ct);
        ShiftForPause(ticket, now);
        AddEvent(ticket, actor, "PriorityChanged", previous, priority.ToString(), cleanReason, true, now);
        audit.Add(actor, "PriorityChanged", "Ticket", ticket.Reference, ticket.OrganizationId, new { from = previous, to = priority.ToString() });
        var queued = await notifications.QueueAsync(await notifications.HospitalAudienceAsync(ticket, ct), actor.User.Id, "PriorityChanged", ticket, actor.User.FullName, priority.ToString(), null, ct);
        await db.SaveChangesAsync(ct);
        await notifications.SendEmailsAsync(queued, ct);
        return await MapDetailAsync(actor, ticket.Id, ct);
    }

    public async Task<TicketDetailDto> ChangeTypeAsync(long id, TicketType type, string reason, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.TicketsPriority);
        var ticket = await LoadTrackedAsync(actor, id, ct);
        EnsureWorkable(actor, ticket);
        EnsureAgentMayModify(actor, ticket);
        if (!Enum.IsDefined(type))
            throw AppException.BadRequest("Ticket type is required.");
        var cleanReason = TextRules.Clean(reason, 1000, true, "Reason");
        if (ticket.Type == type)
            return await MapDetailAsync(actor, ticket.Id, ct);

        var now = DateTimeOffset.UtcNow;
        var previous = ticket.Type.ToString();
        ticket.Type = type;
        ticket.UpdatedAt = now;
        if (type == TicketType.ChangeRequest)
            HoldChangeApproval(ticket);
        else
        {
            if (previous == TicketType.ChangeRequest.ToString())
            {
                ticket.ChangeApprovedAt = null;
                ticket.ChangeApprovedById = null;
            }
            await sla.ApplyDeadlinesAsync(ticket, ticket.CreatedAt, ct);
            ShiftForPause(ticket, now);
        }
        AddEvent(ticket, actor, "TypeChanged", previous, type.ToString(), cleanReason, true, now);
        audit.Add(actor, "TypeChanged", "Ticket", ticket.Reference, ticket.OrganizationId, new { from = previous, to = type.ToString() });
        var queued = await notifications.QueueAsync(await notifications.HospitalAudienceAsync(ticket, ct), actor.User.Id, "TypeChanged", ticket, actor.User.FullName, type.ToString(), null, ct);
        if (type == TicketType.ChangeRequest)
            queued.AddRange(await notifications.QueueAsync(await ActiveApproverIdsAsync(ticket.OrganizationId, ct), actor.User.Id, "ChangeApprovalRequested", ticket, actor.User.FullName, null, null, ct));
        await db.SaveChangesAsync(ct);
        await notifications.SendEmailsAsync(queued, ct);
        return await MapDetailAsync(actor, ticket.Id, ct);
    }

    public async Task<TicketDetailDto> ApproveChangeAsync(long id, string? comment, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        var ticket = await LoadTrackedAsync(actor, id, ct);
        if (!AwaitingChangeApproval(ticket))
            throw AppException.BadRequest("This ticket is not waiting for change approval.");
        if (!await CanApproveChangeAsync(actor, ticket, ct))
            throw AppException.Forbidden("You are not authorized to approve change requests for this organization.");

        var now = DateTimeOffset.UtcNow;
        var note = TextRules.CleanOptional(comment, 1000, "Comment");
        ticket.ChangeApprovedAt = now;
        ticket.ChangeApprovedById = actor.User.Id;
        ticket.UpdatedAt = now;
        await sla.ApplyDeadlinesAsync(ticket, now, ct);
        AddEvent(ticket, actor, "ChangeApproved", null, actor.User.FullName, note, true, now);
        audit.Add(actor, "ChangeApproved", "Ticket", ticket.Reference, ticket.OrganizationId);
        var queued = await notifications.QueueAsync(await notifications.CompanyAudienceAsync(ticket, true, ct), actor.User.Id, "ChangeApproved", ticket, actor.User.FullName, null, null, ct);
        await db.SaveChangesAsync(ct);
        await notifications.SendEmailsAsync(queued, ct);
        return await MapDetailAsync(actor, ticket.Id, ct);
    }

    public async Task<TicketDetailDto> ChangeStatusAsync(long id, StatusRequest request, CancellationToken ct)
    {
        if (request.Status == TicketStatus.Resolved)
        {
            return await ResolveAsync(id, new ResolveRequest
            {
                ResolutionSummary = request.ResolutionSummary ?? "",
                RootCause = request.RootCause,
                TroubleshootingSteps = request.TroubleshootingSteps
            }, ct);
        }

        var actor = await actors.GetAsync(ct);
        var ticket = await LoadTrackedAsync(actor, id, ct);
        if (actor.IsCompany)
        {
            actor.Require(Permissions.TicketsStatus);
            EnsureWorkable(actor, ticket);
            EnsureAgentMayModify(actor, ticket);
        }
        else if (request.Status == TicketStatus.Closed)
            actor.Require(Permissions.TicketsClose);
        else if (request.Status == TicketStatus.Reopened)
            actor.Require(Permissions.TicketsReopen);
        else
            throw AppException.Forbidden();

        if (request.Status == TicketStatus.Reopened)
            await EnsureReopenAllowedAsync(actor, ticket, ct);
        if (request.Status == TicketStatus.Closed && ticket.Status != TicketStatus.Resolved && actor.Kind != ActorKind.Manager)
            throw AppException.BadRequest("Resolve the ticket before closing it.");
        if (!TicketWorkflow.CanTransition(ticket.Status, request.Status, actor.Kind))
            throw AppException.BadRequest($"Cannot change status from {ticket.Status} to {request.Status}.");

        var reason = TextRules.CleanOptional(request.Reason, 1000, "Reason");
        if (request.Status == TicketStatus.Closed && ticket.Status != TicketStatus.Resolved && string.IsNullOrEmpty(reason))
            throw AppException.BadRequest("A reason is required to close a ticket that is not resolved.");

        var now = DateTimeOffset.UtcNow;
        var previous = ticket.Status;
        if (request.Status == TicketStatus.Reopened)
            await ReopenAsync(ticket, now, ct);
        else
            MoveStatus(ticket, request.Status, now);
        var eventType = request.Status switch
        {
            TicketStatus.Closed => "Closed",
            TicketStatus.Reopened => "Reopened",
            TicketStatus.Escalated => "Escalated",
            _ => "StatusChanged"
        };
        AddEvent(ticket, actor, eventType, previous.ToString(), request.Status.ToString(), reason, true, now);
        audit.Add(actor, eventType, "Ticket", ticket.Reference, ticket.OrganizationId, new { from = previous.ToString(), to = request.Status.ToString() });
        var notifyType = request.Status switch
        {
            TicketStatus.Closed => "Closed",
            TicketStatus.Reopened => "Reopened",
            TicketStatus.Escalated => "Escalated",
            TicketStatus.WaitingForCustomer => "InformationRequested",
            _ => "StatusChanged"
        };
        var audience = actor.IsCompany
            ? await notifications.HospitalAudienceAsync(ticket, ct)
            : await notifications.CompanyAudienceAsync(ticket, false, ct);
        var queued = await notifications.QueueAsync(audience, actor.User.Id, notifyType, ticket, actor.User.FullName, request.Status.ToString(), null, ct);
        await db.SaveChangesAsync(ct);
        await notifications.SendEmailsAsync(queued, ct);
        return await MapDetailAsync(actor, ticket.Id, ct);
    }

    public async Task<TicketDetailDto> RequestInfoAsync(long id, string body, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.TicketsStatus);
        var ticket = await LoadTrackedAsync(actor, id, ct);
        EnsureWorkable(actor, ticket);
        EnsureAgentMayModify(actor, ticket);
        if (!TicketWorkflow.CanTransition(ticket.Status, TicketStatus.WaitingForCustomer, actor.Kind))
            throw AppException.BadRequest("Additional information cannot be requested in the current status.");
        var text = TextRules.Clean(body, 8000, true, "Message");
        var now = DateTimeOffset.UtcNow;
        MarkFirstResponse(ticket, now);
        var previous = ticket.Status;
        MoveStatus(ticket, TicketStatus.WaitingForCustomer, now);
        db.TicketMessages.Add(new TicketMessage
        {
            TicketId = ticket.Id,
            AuthorId = actor.User.Id,
            Body = text,
            Visibility = MessageVisibility.Public,
            CreatedAt = now
        });
        AddEvent(ticket, actor, "StatusChanged", previous.ToString(), TicketStatus.WaitingForCustomer.ToString(), "Requested more information", true, now);
        audit.Add(actor, "InformationRequested", "Ticket", ticket.Reference, ticket.OrganizationId);
        var queued = await notifications.QueueAsync(await notifications.HospitalAudienceAsync(ticket, ct), actor.User.Id, "InformationRequested", ticket, actor.User.FullName, null, null, ct);
        await db.SaveChangesAsync(ct);
        await notifications.SendEmailsAsync(queued, ct);
        return await MapDetailAsync(actor, ticket.Id, ct);
    }

    public async Task<TicketDetailDto> EscalateAsync(long id, string reason, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.TicketsEscalate);
        var ticket = await LoadTrackedAsync(actor, id, ct);
        EnsureWorkable(actor, ticket);
        EnsureAgentMayModify(actor, ticket);
        if (!TicketWorkflow.CanTransition(ticket.Status, TicketStatus.Escalated, actor.Kind))
            throw AppException.BadRequest("This ticket cannot be escalated from its current status.");
        var clean = TextRules.Clean(reason, 1000, true, "Reason");
        var now = DateTimeOffset.UtcNow;
        var previousStatus = ticket.Status;
        var previousPriority = ticket.Priority;
        if (ticket.Priority < TicketPriority.High)
        {
            ticket.Priority = TicketPriority.High;
            await sla.ApplyDeadlinesAsync(ticket, ticket.CreatedAt, ct);
            ShiftForPause(ticket, now);
            AddEvent(ticket, actor, "PriorityChanged", previousPriority.ToString(), ticket.Priority.ToString(), clean, true, now);
        }
        MoveStatus(ticket, TicketStatus.Escalated, now);
        AddEvent(ticket, actor, "Escalated", previousStatus.ToString(), TicketStatus.Escalated.ToString(), clean, true, now);
        audit.Add(actor, "Escalated", "Ticket", ticket.Reference, ticket.OrganizationId, new { reason = clean });
        var audience = await notifications.HospitalAudienceAsync(ticket, ct);
        audience.AddRange(await notifications.CompanyAudienceAsync(ticket, true, ct));
        var queued = await notifications.QueueAsync(audience, actor.User.Id, "Escalated", ticket, actor.User.FullName, ticket.Priority.ToString(), null, ct);
        await db.SaveChangesAsync(ct);
        await notifications.SendEmailsAsync(queued, ct);
        return await MapDetailAsync(actor, ticket.Id, ct);
    }

    public async Task<TicketDetailDto> ResolveAsync(long id, ResolveRequest request, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.TicketsResolve);
        var ticket = await LoadTrackedAsync(actor, id, ct);
        EnsureWorkable(actor, ticket);
        EnsureAgentMayModify(actor, ticket);
        if (!TicketWorkflow.CanTransition(ticket.Status, TicketStatus.Resolved, actor.Kind))
            throw AppException.BadRequest("This ticket cannot be resolved from its current status.");
        var summary = TextRules.Clean(request.ResolutionSummary, 8000, true, "Resolution summary");
        var now = DateTimeOffset.UtcNow;
        var previous = ticket.Status;
        ticket.ResolutionSummary = summary;
        ticket.RootCause = TextRules.CleanOptional(request.RootCause, 4000, "Root cause");
        ticket.TroubleshootingSteps = TextRules.CleanOptional(request.TroubleshootingSteps, 4000, "Troubleshooting steps");
        MoveStatus(ticket, TicketStatus.Resolved, now);
        AddEvent(ticket, actor, "Resolved", previous.ToString(), TicketStatus.Resolved.ToString(), null, true, now);
        audit.Add(actor, "Resolved", "Ticket", ticket.Reference, ticket.OrganizationId);
        var queued = await notifications.QueueAsync(await notifications.HospitalAudienceAsync(ticket, ct), actor.User.Id, "Resolved", ticket, actor.User.FullName, null, null, ct);
        await db.SaveChangesAsync(ct);
        await notifications.SendEmailsAsync(queued, ct);
        return await MapDetailAsync(actor, ticket.Id, ct);
    }

    public async Task<TicketDetailDto> RateAsync(long id, int rating, string? comment, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        var ticket = await LoadTrackedAsync(actor, id, ct);
        if (actor.IsCompany || (ticket.RequesterId != actor.User.Id && actor.User.Role != UserRole.HospitalAdmin))
            throw AppException.Forbidden();
        if (ticket.Status is not (TicketStatus.Resolved or TicketStatus.Closed))
            throw AppException.BadRequest("Rate the ticket after it is resolved.");
        if (rating is < 1 or > 5)
            throw AppException.BadRequest("Rating must be between 1 and 5.");
        ticket.Rating = rating;
        ticket.RatingComment = TextRules.CleanOptional(comment, 1000, "Comment");
        ticket.RatedAt = DateTimeOffset.UtcNow;
        ticket.UpdatedAt = ticket.RatedAt.Value;
        AddEvent(ticket, actor, "Rated", null, rating.ToString(), null, true, ticket.UpdatedAt);
        audit.Add(actor, "Rated", "Ticket", ticket.Reference, ticket.OrganizationId, new { rating });
        await db.SaveChangesAsync(ct);
        return await MapDetailAsync(actor, ticket.Id, ct);
    }

    public async Task<TicketDetailDto> SetFollowersAsync(long id, List<long> userIds, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        var ticket = await LoadTrackedAsync(actor, id, ct);
        if (actor.User.Role == UserRole.HospitalAdmin)
        {
            if (ticket.OrganizationId != actor.User.OrganizationId)
                throw AppException.NotFound();
        }
        else if (actor.User.Role != UserRole.SystemAdmin)
            throw AppException.Forbidden();

        var requested = userIds.Append(ticket.RequesterId).Distinct().ToList();
        var valid = await db.Users.Where(u => requested.Contains(u.Id) && u.IsActive && u.OrganizationId == ticket.OrganizationId).Select(u => u.Id).ToListAsync(ct);
        if (!valid.Contains(ticket.RequesterId))
            valid.Add(ticket.RequesterId);
        var existing = await db.TicketFollowers.Where(f => f.TicketId == ticket.Id).ToListAsync(ct);
        db.TicketFollowers.RemoveRange(existing.Where(f => !valid.Contains(f.UserId)));
        var now = DateTimeOffset.UtcNow;
        foreach (var userId in valid.Where(id2 => existing.All(f => f.UserId != id2)))
            db.TicketFollowers.Add(new TicketFollower { TicketId = ticket.Id, UserId = userId, CreatedAt = now });
        ticket.UpdatedAt = now;
        audit.Add(actor, "FollowersChanged", "Ticket", ticket.Reference, ticket.OrganizationId, new { users = valid.Count });
        await db.SaveChangesAsync(ct);
        return await MapDetailAsync(actor, ticket.Id, ct);
    }

    public async Task<(TicketAttachment Attachment, string FullPath)> OpenAttachmentAsync(long id, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        var attachment = await db.TicketAttachments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw AppException.NotFound();
        var visible = await TicketQueries.Scope(db.Tickets.AsNoTracking(), actor.User).AnyAsync(t => t.Id == attachment.TicketId, ct);
        if (!visible)
            throw AppException.NotFound();
        if (attachment.Visibility == MessageVisibility.Internal && !actor.IsCompany)
            throw AppException.NotFound();
        return (attachment, storage.OpenPath(attachment.StoredPath));
    }

    private async Task<TicketDetailDto> AddMessageAsync(long id, string body, IReadOnlyList<IncomingFile> files, bool internalNote, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        var ticket = await LoadTrackedAsync(actor, id, ct);
        if (internalNote)
        {
            actor.Require(Permissions.TicketsInternal);
            EnsureWorkable(actor, ticket);
            EnsureAgentMayModify(actor, ticket);
        }
        else
        {
            actor.Require(Permissions.TicketsReply);
            if (actor.IsCompany)
            {
                EnsureWorkable(actor, ticket);
                EnsureAgentMayModify(actor, ticket);
            }
            if (ticket.Status == TicketStatus.Closed)
                throw AppException.BadRequest("Reopen the ticket before replying.");
        }

        var text = TextRules.Clean(body, 8000, files.Count == 0, "Message");
        if (text.Length == 0 && files.Count == 0)
            throw AppException.BadRequest("Message is required.");
        var prepared = await PrepareFilesAsync(files, ct);
        var now = DateTimeOffset.UtcNow;
        var visibility = internalNote ? MessageVisibility.Internal : MessageVisibility.Public;
        TicketMessage? message = null;
        if (text.Length > 0)
        {
            message = new TicketMessage
            {
                TicketId = ticket.Id,
                AuthorId = actor.User.Id,
                Body = text,
                Visibility = visibility,
                CreatedAt = now
            };
            db.TicketMessages.Add(message);
            await db.SaveChangesAsync(ct);
        }

        var saved = new List<string>();
        try
        {
            foreach (var file in prepared)
            {
                var stored = await storage.SaveAsync(ticket.Id, file.Extension, file.Content, ct);
                saved.Add(stored);
                db.TicketAttachments.Add(new TicketAttachment
                {
                    TicketId = ticket.Id,
                    MessageId = message?.Id,
                    UploadedById = actor.User.Id,
                    FileName = file.FileName,
                    StoredPath = stored,
                    ContentType = file.ContentType,
                    SizeBytes = file.Content.Length,
                    Visibility = visibility,
                    CreatedAt = now
                });
            }
        }
        catch
        {
            foreach (var path in saved)
                storage.Delete(path);
            throw;
        }

        ticket.UpdatedAt = now;
        if (!internalNote && actor.IsCompany)
        {
            MarkFirstResponse(ticket, now);
            if (ticket.Status == TicketStatus.New && TicketWorkflow.CanTransition(ticket.Status, TicketStatus.Open, actor.Kind))
            {
                var previous = ticket.Status;
                MoveStatus(ticket, TicketStatus.Open, now);
                AddEvent(ticket, actor, "StatusChanged", previous.ToString(), TicketStatus.Open.ToString(), null, true, now);
            }
        }
        if (!internalNote && !actor.IsCompany && ticket.Status == TicketStatus.WaitingForCustomer)
        {
            var previous = ticket.Status;
            MoveStatus(ticket, TicketStatus.Open, now);
            AddEvent(ticket, actor, "StatusChanged", previous.ToString(), TicketStatus.Open.ToString(), "Customer replied", true, now);
        }

        var notifyType = internalNote ? null : actor.IsCompany ? "PublicReply" : "CustomerReply";
        List<Notification> queued = [];
        if (notifyType != null)
        {
            var audience = actor.IsCompany
                ? await notifications.HospitalAudienceAsync(ticket, ct)
                : await notifications.CompanyAudienceAsync(ticket, false, ct);
            queued = await notifications.QueueAsync(audience, actor.User.Id, notifyType, ticket, actor.User.FullName, null, null, ct);
        }
        audit.Add(actor, internalNote ? "InternalNote" : "PublicReply", "Ticket", ticket.Reference, ticket.OrganizationId);
        await db.SaveChangesAsync(ct);
        await notifications.SendEmailsAsync(queued, ct);
        return await MapDetailAsync(actor, ticket.Id, ct);
    }

    private async Task<TicketDetailDto> MapDetailAsync(ActorContext actor, long id, CancellationToken ct)
    {
        var ticket = await TicketQueries.Scope(db.Tickets.AsNoTracking(), actor.User)
            .Include(t => t.Organization)
            .Include(t => t.Requester)
            .Include(t => t.AssignedAgent)
            .Include(t => t.ChangeApprovedBy)
            .Include(t => t.AssignedTeam)
            .Include(t => t.Module)
            .Include(t => t.Messages).ThenInclude(m => m.Author)
            .Include(t => t.Attachments)
            .Include(t => t.Events).ThenInclude(e => e.Actor)
            .Include(t => t.Followers).ThenInclude(f => f.User)
            .AsSplitQuery()
            .FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw AppException.NotFound();

        var warning = await settings.GetIntAsync(SettingKeys.SlaWarningMinutes, 30, ct);
        var now = DateTimeOffset.UtcNow;
        var dto = ToListItem(ticket, now, warning);
        var detail = new TicketDetailDto
        {
            Id = dto.Id,
            Reference = dto.Reference,
            Subject = dto.Subject,
            Type = dto.Type,
            ModuleId = dto.ModuleId,
            ModuleNameEn = dto.ModuleNameEn,
            ModuleNameAr = dto.ModuleNameAr,
            Priority = dto.Priority,
            Status = dto.Status,
            OrganizationId = dto.OrganizationId,
            OrganizationName = dto.OrganizationName,
            RequesterName = dto.RequesterName,
            AssignedAgentId = dto.AssignedAgentId,
            AssignedAgentName = dto.AssignedAgentName,
            AssignedTeamName = dto.AssignedTeamName,
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt,
            NeedsCustomerAction = dto.NeedsCustomerAction,
            AwaitingChangeApproval = dto.AwaitingChangeApproval,
            ResponseSla = dto.ResponseSla,
            ResolutionSla = dto.ResolutionSla,
            SlaResponseDueAt = dto.SlaResponseDueAt,
            SlaResolutionDueAt = dto.SlaResolutionDueAt,
            Description = ticket.Description,
            BusinessImpact = ticket.BusinessImpact,
            AffectedUsers = ticket.AffectedUsers,
            AffectedDepartments = ticket.AffectedDepartments,
            Environment = ticket.Environment,
            HisVersion = ticket.HisVersion,
            StepsToReproduce = ticket.StepsToReproduce,
            ExpectedResult = ticket.ExpectedResult,
            ActualResult = ticket.ActualResult,
            ErrorMessage = ticket.ErrorMessage,
            ResolutionSummary = ticket.ResolutionSummary,
            RootCause = ticket.RootCause,
            TroubleshootingSteps = ticket.TroubleshootingSteps,
            Rating = ticket.Rating,
            RatingComment = ticket.RatingComment,
            FirstResponseAt = ticket.FirstResponseAt,
            ResolvedAt = ticket.ResolvedAt,
            ClosedAt = ticket.ClosedAt,
            ChangeApprovedAt = ticket.ChangeApprovedAt,
            ChangeApprovedByName = ticket.ChangeApprovedBy?.FullName,
            ResponseSlaBreached = ticket.ResponseSlaBreached || dto.ResponseSla == "Breached",
            ResolutionSlaBreached = ticket.ResolutionSlaBreached || dto.ResolutionSla == "Breached",
            Messages = ticket.Messages
                .Where(m => actor.IsCompany || m.Visibility == MessageVisibility.Public)
                .OrderBy(m => m.CreatedAt)
                .Select(m => new MessageDto
                {
                    Id = m.Id,
                    AuthorId = m.AuthorId,
                    AuthorName = m.Author.FullName,
                    AuthorRole = m.Author.Role.ToString(),
                    Body = m.Body,
                    Visibility = m.Visibility,
                    CreatedAt = m.CreatedAt
                }).ToList(),
            Events = ticket.Events
                .Where(e => actor.IsCompany || e.IsPublic)
                .OrderBy(e => e.CreatedAt)
                .Select(e => new EventDto
                {
                    Id = e.Id,
                    ActorName = e.Actor?.FullName,
                    EventType = e.EventType,
                    OldValue = e.OldValue,
                    NewValue = e.NewValue,
                    Reason = e.Reason,
                    CreatedAt = e.CreatedAt
                }).ToList(),
            Attachments = ticket.Attachments
                .Where(a => actor.IsCompany || a.Visibility == MessageVisibility.Public)
                .OrderBy(a => a.CreatedAt)
                .Select(a => new AttachmentDto
                {
                    Id = a.Id,
                    FileName = a.FileName,
                    ContentType = a.ContentType,
                    SizeBytes = a.SizeBytes,
                    Visibility = a.Visibility,
                    CreatedAt = a.CreatedAt
                }).ToList(),
            Followers = actor.IsCompany || actor.User.Role == UserRole.HospitalAdmin
                ? ticket.Followers.Select(f => new FollowerDto { UserId = f.UserId, FullName = f.User.FullName, Role = f.User.Role.ToString() }).ToList()
                : [],
            Actions = await BuildActionsAsync(actor, ticket, ct)
        };
        return detail;
    }

    private async Task<TicketActionDto> BuildActionsAsync(ActorContext actor, Ticket ticket, CancellationToken ct)
    {
        var workable = TicketAccess.CanWork(actor.User.Role, actor.User.Id, actor.User.SupportTeamId, ticket.AssignedAgentId, ticket.AssignedTeamId);
        var actions = new TicketActionDto();
        var allowed = TicketWorkflow.Allowed(ticket.Status, actor.Kind).Select(s => s.ToString()).ToList();
        if (!actor.IsCompany)
        {
            actions.Reply = actor.Has(Permissions.TicketsReply) && ticket.Status != TicketStatus.Closed;
            actions.Reopen = actor.Has(Permissions.TicketsReopen) && await CanCustomerReopenAsync(ticket, ct);
            actions.Close = actor.Has(Permissions.TicketsClose) && TicketWorkflow.CanTransition(ticket.Status, TicketStatus.Closed, actor.Kind);
            actions.Rate = ticket.Rating == null && ticket.Status is TicketStatus.Resolved or TicketStatus.Closed && (ticket.RequesterId == actor.User.Id || actor.User.Role == UserRole.HospitalAdmin);
            actions.ManageFollowers = actor.Has(Permissions.UsersManageOrg);
            actions.Statuses = actions.Close || actions.Reopen ? allowed : [];
            return actions;
        }

        if (AwaitingChangeApproval(ticket))
        {
            actions.Approve = await CanApproveChangeAsync(actor, ticket, ct);
            actions.ManageFollowers = workable && actor.User.Role == UserRole.SystemAdmin;
            return actions;
        }

        if (!workable)
            return actions;

        var open = ticket.Status != TicketStatus.Closed;
        actions.Reply = actor.Has(Permissions.TicketsReply) && open;
        actions.InternalNote = actor.Has(Permissions.TicketsInternal);
        actions.Assign = actor.Has(Permissions.TicketsAssign) || (actor.Has(Permissions.TicketsAccept) && (ticket.AssignedAgentId == null || ticket.AssignedAgentId == actor.User.Id));
        actions.ChangePriority = actor.Has(Permissions.TicketsPriority) && open;
        actions.ChangeType = actor.Has(Permissions.TicketsPriority) && open;
        actions.ChangeStatus = actor.Has(Permissions.TicketsStatus) && allowed.Count > 0;
        actions.RequestInfo = actor.Has(Permissions.TicketsStatus) && TicketWorkflow.CanTransition(ticket.Status, TicketStatus.WaitingForCustomer, actor.Kind);
        actions.Escalate = actor.Has(Permissions.TicketsEscalate) && TicketWorkflow.CanTransition(ticket.Status, TicketStatus.Escalated, actor.Kind);
        actions.Resolve = actor.Has(Permissions.TicketsResolve) && TicketWorkflow.CanTransition(ticket.Status, TicketStatus.Resolved, actor.Kind);
        actions.Reopen = actor.Has(Permissions.TicketsReopen) && TicketWorkflow.CanTransition(ticket.Status, TicketStatus.Reopened, actor.Kind);
        actions.Close = actor.Has(Permissions.TicketsClose) && TicketWorkflow.CanTransition(ticket.Status, TicketStatus.Closed, actor.Kind);
        actions.ManageFollowers = actor.User.Role == UserRole.SystemAdmin;
        actions.Statuses = actions.ChangeStatus ? allowed : [];
        return actions;
    }

    private async Task<bool> CanCustomerReopenAsync(Ticket ticket, CancellationToken ct)
    {
        if (!TicketWorkflow.CanTransition(ticket.Status, TicketStatus.Reopened, ActorKind.Customer))
            return false;
        if (!await settings.GetBoolAsync(SettingKeys.AllowHospitalReopen, true, ct))
            return false;
        var days = await settings.GetIntAsync(SettingKeys.ReopenWindowDays, 7, ct);
        var anchor = ticket.ResolvedAt ?? ticket.ClosedAt ?? ticket.UpdatedAt;
        return anchor.AddDays(days) >= DateTimeOffset.UtcNow;
    }

    private async Task EnsureReopenAllowedAsync(ActorContext actor, Ticket ticket, CancellationToken ct)
    {
        if (!actor.IsCompany && !await CanCustomerReopenAsync(ticket, ct))
            throw AppException.BadRequest("This ticket can no longer be reopened.");
    }

    private async Task ReopenAsync(Ticket ticket, DateTimeOffset now, CancellationToken ct)
    {
        ticket.ClosedAt = null;
        ticket.ResolvedAt = null;
        ticket.Status = TicketStatus.Reopened;
        ticket.UpdatedAt = now;
        if (ticket.SlaPausedAt != null)
        {
            var delta = now - ticket.SlaPausedAt.Value;
            ticket.AccumulatedPauseMinutes += (int)Math.Max(0, Math.Round(delta.TotalMinutes));
            ticket.SlaPausedAt = null;
        }
        await sla.ApplyDeadlinesAsync(ticket, now, ct);
    }

    private static void MoveStatus(Ticket ticket, TicketStatus to, DateTimeOffset now)
    {
        var from = ticket.Status;
        if (from == TicketStatus.WaitingForCustomer && to != TicketStatus.WaitingForCustomer && ticket.SlaPausedAt != null)
        {
            var delta = now - ticket.SlaPausedAt.Value;
            if (delta < TimeSpan.Zero)
                delta = TimeSpan.Zero;
            if (ticket.FirstResponseAt == null && ticket.SlaResponseDueAt != null)
                ticket.SlaResponseDueAt = ticket.SlaResponseDueAt.Value.Add(delta);
            if (ticket.ResolvedAt == null && ticket.SlaResolutionDueAt != null)
                ticket.SlaResolutionDueAt = ticket.SlaResolutionDueAt.Value.Add(delta);
            ticket.AccumulatedPauseMinutes += (int)Math.Round(delta.TotalMinutes);
            ticket.SlaPausedAt = null;
        }

        if (to == TicketStatus.WaitingForCustomer && ticket.SlaPausedAt == null)
            ticket.SlaPausedAt = now;
        if (to == TicketStatus.Resolved)
        {
            ticket.ResolvedAt ??= now;
            if (ticket.SlaResolutionDueAt != null && now > ticket.SlaResolutionDueAt)
                ticket.ResolutionSlaBreached = true;
        }
        if (to == TicketStatus.Closed)
            ticket.ClosedAt ??= now;
        ticket.Status = to;
        ticket.UpdatedAt = now;
    }

    private static void MarkFirstResponse(Ticket ticket, DateTimeOffset now)
    {
        if (ticket.FirstResponseAt != null)
            return;
        ticket.FirstResponseAt = now;
        if (ticket.SlaPausedAt == null && ticket.SlaResponseDueAt != null && now > ticket.SlaResponseDueAt)
            ticket.ResponseSlaBreached = true;
    }

    private static void ShiftForPause(Ticket ticket, DateTimeOffset now)
    {
        if (ticket.AccumulatedPauseMinutes > 0)
        {
            if (ticket.FirstResponseAt == null && ticket.SlaResponseDueAt != null)
                ticket.SlaResponseDueAt = ticket.SlaResponseDueAt.Value.AddMinutes(ticket.AccumulatedPauseMinutes);
            if (ticket.ResolvedAt == null && ticket.SlaResolutionDueAt != null)
                ticket.SlaResolutionDueAt = ticket.SlaResolutionDueAt.Value.AddMinutes(ticket.AccumulatedPauseMinutes);
        }
        if (ticket.SlaPausedAt != null)
        {
            var extra = now - ticket.SlaPausedAt.Value;
            if (extra < TimeSpan.Zero)
                return;
            if (ticket.FirstResponseAt == null && ticket.SlaResponseDueAt != null)
                ticket.SlaResponseDueAt = ticket.SlaResponseDueAt.Value.Add(extra);
            if (ticket.ResolvedAt == null && ticket.SlaResolutionDueAt != null)
                ticket.SlaResolutionDueAt = ticket.SlaResolutionDueAt.Value.Add(extra);
        }
    }

    private async Task<Ticket> LoadTrackedAsync(ActorContext actor, long id, CancellationToken ct)
    {
        var ticket = await TicketQueries.Scope(db.Tickets, actor.User).FirstOrDefaultAsync(t => t.Id == id, ct);
        return ticket ?? throw AppException.NotFound();
    }

    private static bool AwaitingChangeApproval(Ticket ticket) =>
        ticket.Type == TicketType.ChangeRequest && ticket.ChangeApprovedAt == null;

    private static void EnsureAgentMayModify(ActorContext actor, Ticket ticket)
    {
        if (actor.IsCompany && AwaitingChangeApproval(ticket))
            throw AppException.BadRequest("This change request must be approved before support can update it.");
    }

    private static void HoldChangeApproval(Ticket ticket)
    {
        ticket.ChangeApprovedAt = null;
        ticket.ChangeApprovedById = null;
        ticket.SlaResponseDueAt = null;
        ticket.SlaResolutionDueAt = null;
        ticket.SlaPausedAt = null;
        ticket.ResponseSlaBreached = false;
        ticket.ResolutionSlaBreached = false;
    }

    private async Task<bool> CanApproveChangeAsync(ActorContext actor, Ticket ticket, CancellationToken ct)
    {
        if (!actor.IsCompany || !actor.User.IsActive)
            return false;
        if (actor.User.Role == UserRole.SystemAdmin)
            return true;
        return await db.OrganizationChangeApprovers.AnyAsync(a =>
            a.OrganizationId == ticket.OrganizationId &&
            a.UserId == actor.User.Id &&
            a.User.IsActive &&
            a.User.OrganizationId == null &&
            (a.User.Role == UserRole.SupportAgent || a.User.Role == UserRole.SupportManager), ct);
    }

    private async Task<List<long>> ActiveApproverIdsAsync(long organizationId, CancellationToken ct)
    {
        var designated = await db.OrganizationChangeApprovers
            .Where(a => a.OrganizationId == organizationId && a.User.IsActive && a.User.OrganizationId == null && (a.User.Role == UserRole.SupportAgent || a.User.Role == UserRole.SupportManager || a.User.Role == UserRole.SystemAdmin))
            .Select(a => a.UserId)
            .ToListAsync(ct);
        var administrators = await db.Users.Where(u => u.IsActive && u.Role == UserRole.SystemAdmin).Select(u => u.Id).ToListAsync(ct);
        return designated.Union(administrators).ToList();
    }

    private static void EnsureWorkable(ActorContext actor, Ticket ticket)
    {
        if (!TicketAccess.CanWork(actor.User.Role, actor.User.Id, actor.User.SupportTeamId, ticket.AssignedAgentId, ticket.AssignedTeamId))
            throw AppException.Forbidden("This ticket is assigned to another agent.");
    }

    private static void RequireView(ActorContext actor)
    {
        if (!actor.Has(Permissions.TicketsViewOrg) && !actor.Has(Permissions.TicketsViewAll))
            throw AppException.Forbidden();
    }

    private async Task<string> NextReferenceAsync(int year, CancellationToken ct)
    {
        var counter = await db.ReferenceCounters.FirstOrDefaultAsync(c => c.Year == year, ct);
        if (counter == null)
        {
            counter = new ReferenceCounter { Year = year, LastNumber = 0 };
            db.ReferenceCounters.Add(counter);
        }
        counter.LastNumber++;
        return ReferenceFormatter.Format(year, counter.LastNumber);
    }

    private static void AddEvent(Ticket ticket, ActorContext actor, string type, string? oldValue, string? newValue, string? reason, bool isPublic, DateTimeOffset now)
    {
        ticket.Events.Add(new TicketEvent
        {
            TicketId = ticket.Id,
            ActorId = actor.User.Id,
            EventType = type,
            OldValue = oldValue,
            NewValue = newValue,
            Reason = reason,
            IsPublic = isPublic,
            CreatedAt = now
        });
    }

    private IQueryable<Ticket> Filter(
        IQueryable<Ticket> query, ActorContext actor, string? q, string? scope, long? organizationId, long? agentId, long? teamId,
        TicketPriority? priority, TicketStatus? status, TicketType? type, long? moduleId,
        DateTimeOffset? createdFrom, DateTimeOffset? createdTo, DateTimeOffset? updatedFrom, DateTimeOffset? updatedTo,
        string? slaStatus, DateTimeOffset now, int warning)
    {
        var horizon = now.AddMinutes(warning);
        query = (scope ?? "").ToLowerInvariant() switch
        {
            "mine" when !actor.IsCompany => query.Where(t => t.RequesterId == actor.User.Id),
            "mine" or "assigned" => query.Where(t => t.AssignedAgentId == actor.User.Id),
            "queue" => query.Where(t => t.AssignedAgentId == null).Active(),
            "waiting" => query.Where(t => t.Status == TicketStatus.WaitingForCustomer),
            "critical" => query.Where(t => t.Priority == TicketPriority.Critical || t.Priority == TicketPriority.High).Active(),
            "open" => query.Where(t => t.Status == TicketStatus.New || t.Status == TicketStatus.Open || t.Status == TicketStatus.Reopened),
            "progress" => query.Where(t => t.Status == TicketStatus.InProgress || t.Status == TicketStatus.Escalated),
            "resolved" => query.Where(t => t.Status == TicketStatus.Resolved),
            _ => query
        };
        if (actor.IsCompany && organizationId != null)
            query = query.Where(t => t.OrganizationId == organizationId);
        if (agentId != null)
            query = query.Where(t => t.AssignedAgentId == agentId);
        if (teamId != null)
            query = query.Where(t => t.AssignedTeamId == teamId);
        if (priority != null)
            query = query.Where(t => t.Priority == priority);
        if (status != null)
            query = query.Where(t => t.Status == status);
        if (type != null)
            query = query.Where(t => t.Type == type);
        if (moduleId != null)
            query = query.Where(t => t.ModuleId == moduleId);
        if (createdFrom != null)
            query = query.Where(t => t.CreatedAt >= createdFrom);
        if (createdTo != null)
            query = query.Where(t => t.CreatedAt <= createdTo);
        if (updatedFrom != null)
            query = query.Where(t => t.UpdatedAt >= updatedFrom);
        if (updatedTo != null)
            query = query.Where(t => t.UpdatedAt <= updatedTo);
        query = (slaStatus ?? "").ToLowerInvariant() switch
        {
            "breached" => query.Overdue(now),
            "warning" => query.Approaching(now, horizon),
            "paused" => query.Where(t => t.SlaPausedAt != null),
            _ => query
        };
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(t =>
                t.Reference.Contains(term) ||
                t.Subject.Contains(term) ||
                t.Organization.Name.Contains(term) ||
                t.Requester.FullName.Contains(term) ||
                (t.AssignedAgent != null && t.AssignedAgent.FullName.Contains(term)));
        }
        return query;
    }

    private async Task<List<PreparedFile>> PrepareFilesAsync(IReadOnlyList<IncomingFile> files, CancellationToken ct)
    {
        if (files.Count > 8)
            throw AppException.BadRequest("You can attach up to 8 files at a time.");
        var maxMb = await settings.GetIntAsync(SettingKeys.MaxAttachmentMb, 10, ct);
        var maxBytes = Math.Clamp(maxMb, 1, 25) * 1024L * 1024L;
        var prepared = new List<PreparedFile>();
        foreach (var file in files)
        {
            var name = Path.GetFileName(file.FileName);
            name = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
            if (string.IsNullOrWhiteSpace(name))
                throw AppException.BadRequest("A file name is required.");
            if (name.Length > 180)
                name = name[^180..];
            var extension = Path.GetExtension(name);
            if (!AttachmentRules.IsAllowedExtension(extension))
                throw AppException.BadRequest($"File type {extension} is not allowed. Use images, PDF, text, or zip.");
            if (file.Content.Length == 0 || file.Content.Length > maxBytes)
                throw AppException.BadRequest($"Each file must be between 1 byte and {maxMb} MB.");
            if (!AttachmentRules.MatchesSignature(extension, file.Content))
                throw AppException.BadRequest($"{name} does not match its file type.");
            prepared.Add(new PreparedFile(name, extension, AttachmentRules.ContentTypes[extension], file.Content));
        }
        return prepared;
    }

    private static IQueryable<TicketRow> Project(IQueryable<Ticket> query) =>
        query.Select(t => new TicketRow
        {
            Id = t.Id,
            Reference = t.Reference,
            Subject = t.Subject,
            Type = t.Type,
            ModuleId = t.ModuleId,
            ModuleNameEn = t.Module.NameEn,
            ModuleNameAr = t.Module.NameAr,
            Priority = t.Priority,
            Status = t.Status,
            OrganizationId = t.OrganizationId,
            OrganizationName = t.Organization.Name,
            RequesterName = t.Requester.FullName,
            AssignedAgentId = t.AssignedAgentId,
            AssignedAgentName = t.AssignedAgent != null ? t.AssignedAgent.FullName : null,
            AssignedTeamName = t.AssignedTeam != null ? t.AssignedTeam.Name : null,
            CreatedAt = t.CreatedAt,
            UpdatedAt = t.UpdatedAt,
            FirstResponseAt = t.FirstResponseAt,
            ResolvedAt = t.ResolvedAt,
            SlaResponseDueAt = t.SlaResponseDueAt,
            SlaResolutionDueAt = t.SlaResolutionDueAt,
            SlaPausedAt = t.SlaPausedAt,
            ResponseSlaBreached = t.ResponseSlaBreached,
            ResolutionSlaBreached = t.ResolutionSlaBreached,
            ChangeApprovedAt = t.ChangeApprovedAt
        });

    public static TicketListItemDto ToListItem(Ticket ticket, DateTimeOffset now, int warning) => new()
    {
        Id = ticket.Id,
        Reference = ticket.Reference,
        Subject = ticket.Subject,
        Type = ticket.Type,
        ModuleId = ticket.ModuleId,
        ModuleNameEn = ticket.Module.NameEn,
        ModuleNameAr = ticket.Module.NameAr,
        Priority = ticket.Priority,
        Status = ticket.Status,
        OrganizationId = ticket.OrganizationId,
        OrganizationName = ticket.Organization.Name,
        RequesterName = ticket.Requester.FullName,
        AssignedAgentId = ticket.AssignedAgentId,
        AssignedAgentName = ticket.AssignedAgent?.FullName,
        AssignedTeamName = ticket.AssignedTeam?.Name,
        CreatedAt = ticket.CreatedAt,
        UpdatedAt = ticket.UpdatedAt,
        NeedsCustomerAction = ticket.Status == TicketStatus.WaitingForCustomer,
        AwaitingChangeApproval = ticket.Type == TicketType.ChangeRequest && ticket.ChangeApprovedAt == null,
        ResponseSla = SlaState.Describe(ticket.SlaResponseDueAt, ticket.FirstResponseAt, ticket.ResponseSlaBreached, ticket.SlaPausedAt, now, warning),
        ResolutionSla = SlaState.Describe(ticket.SlaResolutionDueAt, ticket.ResolvedAt ?? (ticket.Status == TicketStatus.Closed ? ticket.ClosedAt : null), ticket.ResolutionSlaBreached, ticket.SlaPausedAt, now, warning),
        SlaResponseDueAt = ticket.SlaResponseDueAt,
        SlaResolutionDueAt = ticket.SlaResolutionDueAt
    };

    private sealed class TicketRow
    {
        public long Id { get; set; }
        public string Reference { get; set; } = "";
        public string Subject { get; set; } = "";
        public TicketType Type { get; set; }
        public long ModuleId { get; set; }
        public string ModuleNameEn { get; set; } = "";
        public string ModuleNameAr { get; set; } = "";
        public TicketPriority Priority { get; set; }
        public TicketStatus Status { get; set; }
        public long OrganizationId { get; set; }
        public string OrganizationName { get; set; } = "";
        public string RequesterName { get; set; } = "";
        public long? AssignedAgentId { get; set; }
        public string? AssignedAgentName { get; set; }
        public string? AssignedTeamName { get; set; }
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset UpdatedAt { get; set; }
        public DateTimeOffset? FirstResponseAt { get; set; }
        public DateTimeOffset? ResolvedAt { get; set; }
        public DateTimeOffset? SlaResponseDueAt { get; set; }
        public DateTimeOffset? SlaResolutionDueAt { get; set; }
        public DateTimeOffset? SlaPausedAt { get; set; }
        public bool ResponseSlaBreached { get; set; }
        public bool ResolutionSlaBreached { get; set; }
        public DateTimeOffset? ChangeApprovedAt { get; set; }

        public TicketListItemDto ToDto(DateTimeOffset now, int warning) => new()
        {
            Id = Id,
            Reference = Reference,
            Subject = Subject,
            Type = Type,
            ModuleId = ModuleId,
            ModuleNameEn = ModuleNameEn,
            ModuleNameAr = ModuleNameAr,
            Priority = Priority,
            Status = Status,
            OrganizationId = OrganizationId,
            OrganizationName = OrganizationName,
            RequesterName = RequesterName,
            AssignedAgentId = AssignedAgentId,
            AssignedAgentName = AssignedAgentName,
            AssignedTeamName = AssignedTeamName,
            CreatedAt = CreatedAt,
            UpdatedAt = UpdatedAt,
            NeedsCustomerAction = Status == TicketStatus.WaitingForCustomer,
            AwaitingChangeApproval = Type == TicketType.ChangeRequest && ChangeApprovedAt == null,
            ResponseSla = SlaState.Describe(SlaResponseDueAt, FirstResponseAt, ResponseSlaBreached, SlaPausedAt, now, warning),
            ResolutionSla = SlaState.Describe(SlaResolutionDueAt, ResolvedAt, ResolutionSlaBreached, SlaPausedAt, now, warning),
            SlaResponseDueAt = SlaResponseDueAt,
            SlaResolutionDueAt = SlaResolutionDueAt
        };
    }
}

public sealed record IncomingFile(string FileName, byte[] Content);
public sealed record PreparedFile(string FileName, string Extension, string ContentType, byte[] Content);
