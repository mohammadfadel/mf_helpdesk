using HelpDesk.Api.Contracts;
using HelpDesk.Api.Data;
using HelpDesk.Api.Domain;
using HelpDesk.Api.Models;
using HelpDesk.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Api.Services;

public class InsightService(AppDbContext db, ActorContextFactory actors, SettingsService settings)
{
    public async Task<HospitalDashboardDto> HospitalAsync(CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        if (actor.IsCompany)
            throw AppException.Forbidden();
        var query = TicketQueries.Scope(db.Tickets.AsNoTracking(), actor.User);
        var warning = await settings.GetIntAsync(SettingKeys.SlaWarningMinutes, 30, ct);
        var now = DateTimeOffset.UtcNow;
        return new HospitalDashboardDto
        {
            Total = await query.CountAsync(ct),
            Open = await query.CountAsync(t => t.Status == TicketStatus.New || t.Status == TicketStatus.Open || t.Status == TicketStatus.Reopened, ct),
            InProgress = await query.CountAsync(t => t.Status == TicketStatus.InProgress || t.Status == TicketStatus.Escalated, ct),
            WaitingForCustomer = await query.CountAsync(t => t.Status == TicketStatus.WaitingForCustomer, ct),
            Resolved = await query.CountAsync(t => t.Status == TicketStatus.Resolved, ct),
            CriticalOrHigh = await query.CountAsync(t => (t.Priority == TicketPriority.Critical || t.Priority == TicketPriority.High) && t.Status != TicketStatus.Closed && t.Status != TicketStatus.Resolved, ct),
            Recent = await TakeAsync(query.OrderByDescending(t => t.UpdatedAt), now, warning, 8, ct),
            NeedsResponse = await TakeAsync(query.Where(t => t.Status == TicketStatus.WaitingForCustomer).OrderBy(t => t.UpdatedAt), now, warning, 8, ct)
        };
    }

    public async Task<SupportDashboardDto> SupportAsync(long? organizationId, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        if (!actor.IsCompany)
            throw AppException.Forbidden();
        if (organizationId != null && !await db.Organizations.AnyAsync(o => o.Id == organizationId, ct))
            throw AppException.BadRequest("Select a valid organization.");
        var now = DateTimeOffset.UtcNow;
        var warningMinutes = await settings.GetIntAsync(SettingKeys.SlaWarningMinutes, 30, ct);
        var horizon = now.AddMinutes(warningMinutes);
        var query = TicketQueries.Scope(db.Tickets.AsNoTracking(), actor.User);
        if (organizationId != null)
            query = query.Where(t => t.OrganizationId == organizationId);
        var resolvedMarks = await query.Where(t => t.Status == TicketStatus.Resolved || t.Status == TicketStatus.Closed)
            .Select(t => new { t.ResponseSlaBreached, t.ResolutionSlaBreached, t.CreatedAt, t.ResolvedAt, t.AccumulatedPauseMinutes, t.AssignedAgentId })
            .ToListAsync(ct);
        var compliant = resolvedMarks.Count(t => !t.ResponseSlaBreached && !t.ResolutionSlaBreached);
        var resolutionSamples = resolvedMarks.Where(t => t.ResolvedAt != null).ToList();
        var volumeStart = now.AddDays(-13);
        var created = await query.Where(t => t.CreatedAt >= volumeStart).Select(t => t.CreatedAt).ToListAsync(ct);
        var statuses = await query.GroupBy(t => t.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var priorities = await query.GroupBy(t => t.Priority).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var agents = await db.Users.AsNoTracking()
            .Where(u => u.IsActive && (u.Role == UserRole.SupportAgent || u.Role == UserRole.SupportManager))
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.FullName })
            .ToListAsync(ct);
        var openByAgent = await query.Active().Where(t => t.AssignedAgentId != null)
            .GroupBy(t => t.AssignedAgentId!.Value)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return new SupportDashboardDto
        {
            Unassigned = await query.Active().CountAsync(t => t.AssignedAgentId == null, ct),
            MyAssigned = await query.Active().CountAsync(t => t.AssignedAgentId == actor.User.Id, ct),
            Critical = await query.Active().CountAsync(t => t.Priority == TicketPriority.Critical, ct),
            Overdue = await query.Overdue(now).CountAsync(ct),
            WaitingForCustomer = await query.CountAsync(t => t.Status == TicketStatus.WaitingForCustomer, ct),
            ApproachingSla = await query.Approaching(now, horizon).CountAsync(ct),
            RecentlyResolved = await query.CountAsync(t => t.ResolvedAt != null && t.ResolvedAt >= now.AddDays(-7), ct),
            ResolvedSample = resolvedMarks.Count,
            CompliantSample = compliant,
            SlaComplianceRate = resolvedMarks.Count == 0 ? 0 : Math.Round(compliant * 100d / resolvedMarks.Count, 1),
            AverageResolutionHours = resolutionSamples.Count == 0 ? 0 : Math.Round(resolutionSamples.Average(t => Math.Max(0, (t.ResolvedAt!.Value - t.CreatedAt).TotalHours - t.AccumulatedPauseMinutes / 60d)), 1),
            Volume = Enumerable.Range(0, 14).Select(offset =>
            {
                var day = DateOnly.FromDateTime(now.UtcDateTime.Date.AddDays(-13 + offset));
                return new DayCountDto { Date = day, Count = created.Count(c => DateOnly.FromDateTime(c.UtcDateTime.Date) == day) };
            }).ToList(),
            StatusDistribution = statuses.Select(s => new NamedCountDto { Name = s.Key.ToString(), Count = s.Count }).ToList(),
            PriorityDistribution = priorities.Select(s => new NamedCountDto { Name = s.Key.ToString(), Count = s.Count }).ToList(),
            Workload = agents.Select(agent =>
            {
                var mine = resolutionSamples.Where(t => t.AssignedAgentId == agent.Id).ToList();
                return new AgentLoadDto
                {
                    UserId = agent.Id,
                    Name = agent.FullName,
                    OpenTickets = openByAgent.FirstOrDefault(x => x.Id == agent.Id)?.Count ?? 0,
                    ResolvedTickets = mine.Count,
                    AverageResolutionHours = mine.Count == 0 ? 0 : Math.Round(mine.Average(t => Math.Max(0, (t.ResolvedAt!.Value - t.CreatedAt).TotalHours - t.AccumulatedPauseMinutes / 60d)), 1)
                };
            }).ToList()
        };
    }

    public async Task<ReportDto> ReportAsync(DateTimeOffset? from, DateTimeOffset? to, long? organizationId, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        var allowAll = actor.Has(Permissions.ReportsAll);
        var allowOrg = actor.Has(Permissions.ReportsOrg);
        if (!allowAll && !allowOrg)
            throw AppException.Forbidden();

        var end = to ?? DateTimeOffset.UtcNow;
        var start = from ?? end.AddDays(-30);
        if (start > end)
            throw AppException.BadRequest("The start date must be before the end date.");

        var query = TicketQueries.Scope(db.Tickets.AsNoTracking(), actor.User).Where(t => t.CreatedAt >= start && t.CreatedAt <= end);
        if (!allowAll)
            organizationId = actor.User.OrganizationId;
        if (organizationId != null && !await db.Organizations.AnyAsync(o => o.Id == organizationId, ct))
            throw AppException.BadRequest("Select a valid organization.");
        if (organizationId != null)
            query = query.Where(t => t.OrganizationId == organizationId);

        var rows = await query.Select(t => new
        {
            t.Id,
            Org = t.Organization.Name,
            Module = t.Module.NameEn,
            t.Priority,
            t.Status,
            t.Type,
            t.CreatedAt,
            t.FirstResponseAt,
            t.ResolvedAt,
            t.AccumulatedPauseMinutes,
            t.ResponseSlaBreached,
            t.ResolutionSlaBreached,
            t.AssignedAgentId,
            Agent = t.AssignedAgent != null ? t.AssignedAgent.FullName : null
        }).ToListAsync(ct);

        var ids = rows.Select(r => r.Id).ToList();
        var reopened = ids.Count == 0
            ? 0
            : await db.TicketEvents.Where(e => e.EventType == "Reopened" && ids.Contains(e.TicketId)).Select(e => e.TicketId).Distinct().CountAsync(ct);
        var resolved = rows.Where(r => r.Status is TicketStatus.Resolved or TicketStatus.Closed).ToList();
        var compliant = resolved.Count(r => !r.ResponseSlaBreached && !r.ResolutionSlaBreached);
        var responseSamples = rows.Where(r => r.FirstResponseAt != null).ToList();
        var resolutionSamples = rows.Where(r => r.ResolvedAt != null).ToList();

        return new ReportDto
        {
            From = start,
            To = end,
            Total = rows.Count,
            AverageFirstResponseHours = responseSamples.Count == 0 ? 0 : Math.Round(responseSamples.Average(r => (r.FirstResponseAt!.Value - r.CreatedAt).TotalHours), 1),
            AverageResolutionHours = resolutionSamples.Count == 0 ? 0 : Math.Round(resolutionSamples.Average(r => Math.Max(0, (r.ResolvedAt!.Value - r.CreatedAt).TotalHours - r.AccumulatedPauseMinutes / 60d)), 1),
            SlaComplianceRate = resolved.Count == 0 ? 0 : Math.Round(compliant * 100d / resolved.Count, 1),
            ReopenRate = rows.Count == 0 ? 0 : Math.Round(reopened * 100d / rows.Count, 1),
            ResolvedSample = resolved.Count,
            ByOrganization = rows.GroupBy(r => r.Org).Select(g => new NamedCountDto { Name = g.Key, Count = g.Count() }).OrderByDescending(x => x.Count).ToList(),
            ByModule = rows.GroupBy(r => r.Module).Select(g => new NamedCountDto { Name = g.Key, Count = g.Count() }).OrderByDescending(x => x.Count).ToList(),
            ByPriority = rows.GroupBy(r => r.Priority.ToString()).Select(g => new NamedCountDto { Name = g.Key, Count = g.Count() }).ToList(),
            ByStatus = rows.GroupBy(r => r.Status.ToString()).Select(g => new NamedCountDto { Name = g.Key, Count = g.Count() }).ToList(),
            ByType = rows.GroupBy(r => r.Type.ToString()).Select(g => new NamedCountDto { Name = g.Key, Count = g.Count() }).ToList(),
            Volume = rows.GroupBy(r => DateOnly.FromDateTime(r.CreatedAt.UtcDateTime.Date)).OrderBy(g => g.Key).Select(g => new DayCountDto { Date = g.Key, Count = g.Count() }).ToList(),
            Agents = rows.Where(r => r.AssignedAgentId != null).GroupBy(r => new { r.AssignedAgentId, r.Agent }).Select(g =>
            {
                var done = g.Where(x => x.ResolvedAt != null).ToList();
                return new AgentLoadDto
                {
                    UserId = g.Key.AssignedAgentId!.Value,
                    Name = g.Key.Agent ?? "",
                    OpenTickets = g.Count(x => x.Status != TicketStatus.Resolved && x.Status != TicketStatus.Closed),
                    ResolvedTickets = done.Count,
                    AverageResolutionHours = done.Count == 0 ? 0 : Math.Round(done.Average(x => Math.Max(0, (x.ResolvedAt!.Value - x.CreatedAt).TotalHours - x.AccumulatedPauseMinutes / 60d)), 1)
                };
            }).OrderByDescending(a => a.OpenTickets).ToList()
        };
    }

    public async Task<string> ExportCsvAsync(DateTimeOffset? from, DateTimeOffset? to, long? organizationId, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        if (!actor.Has(Permissions.ReportsAll) && !actor.Has(Permissions.ReportsOrg))
            throw AppException.Forbidden();
        var end = to ?? DateTimeOffset.UtcNow;
        var start = from ?? end.AddDays(-30);
        var query = TicketQueries.Scope(db.Tickets.AsNoTracking(), actor.User).Where(t => t.CreatedAt >= start && t.CreatedAt <= end);
        if (!actor.Has(Permissions.ReportsAll))
            organizationId = actor.User.OrganizationId;
        if (organizationId != null)
            query = query.Where(t => t.OrganizationId == organizationId);

        var rows = await query.OrderByDescending(t => t.CreatedAt).Select(t => new
        {
            t.Reference,
            t.Subject,
            Org = t.Organization.Name,
            t.Type,
            Module = t.Module.NameEn,
            t.Priority,
            t.Status,
            Requester = t.Requester.FullName,
            Agent = t.AssignedAgent != null ? t.AssignedAgent.FullName : "",
            t.CreatedAt,
            t.UpdatedAt,
            t.FirstResponseAt,
            t.ResolvedAt,
            t.ResponseSlaBreached,
            t.ResolutionSlaBreached
        }).ToListAsync(ct);

        var builder = new System.Text.StringBuilder();
        builder.AppendLine("Reference,Subject,Organization,Type,Module,Priority,Status,Requester,Agent,CreatedAt,UpdatedAt,FirstResponseAt,ResolvedAt,ResponseBreached,ResolutionBreached");
        foreach (var row in rows)
        {
            builder.Append(Csv(row.Reference)).Append(',')
                .Append(Csv(row.Subject)).Append(',')
                .Append(Csv(row.Org)).Append(',')
                .Append(Csv(row.Type.ToString())).Append(',')
                .Append(Csv(row.Module)).Append(',')
                .Append(Csv(row.Priority.ToString())).Append(',')
                .Append(Csv(row.Status.ToString())).Append(',')
                .Append(Csv(row.Requester)).Append(',')
                .Append(Csv(row.Agent)).Append(',')
                .Append(Csv(row.CreatedAt.ToString("O"))).Append(',')
                .Append(Csv(row.UpdatedAt.ToString("O"))).Append(',')
                .Append(Csv(row.FirstResponseAt?.ToString("O"))).Append(',')
                .Append(Csv(row.ResolvedAt?.ToString("O"))).Append(',')
                .Append(row.ResponseSlaBreached ? "Yes" : "No").Append(',')
                .Append(row.ResolutionSlaBreached ? "Yes" : "No").AppendLine();
        }
        return builder.ToString();
    }

    private async Task<List<TicketListItemDto>> TakeAsync(IQueryable<Ticket> query, DateTimeOffset now, int warning, int count, CancellationToken ct)
    {
        var rows = await query.Take(count).Select(t => new
        {
            t.Id,
            t.Reference,
            t.Subject,
            t.Type,
            t.ModuleId,
            ModuleNameEn = t.Module.NameEn,
            ModuleNameAr = t.Module.NameAr,
            t.Priority,
            t.Status,
            t.OrganizationId,
            OrganizationName = t.Organization.Name,
            RequesterName = t.Requester.FullName,
            t.AssignedAgentId,
            AssignedAgentName = t.AssignedAgent != null ? t.AssignedAgent.FullName : null,
            AssignedTeamName = t.AssignedTeam != null ? t.AssignedTeam.Name : null,
            t.CreatedAt,
            t.UpdatedAt,
            t.FirstResponseAt,
            t.ResolvedAt,
            t.SlaResponseDueAt,
            t.SlaResolutionDueAt,
            t.SlaPausedAt,
            t.ResponseSlaBreached,
            t.ResolutionSlaBreached,
            t.ChangeApprovedAt
        }).ToListAsync(ct);

        return rows.Select(t => new TicketListItemDto
        {
            Id = t.Id,
            Reference = t.Reference,
            Subject = t.Subject,
            Type = t.Type,
            ModuleId = t.ModuleId,
            ModuleNameEn = t.ModuleNameEn,
            ModuleNameAr = t.ModuleNameAr,
            Priority = t.Priority,
            Status = t.Status,
            OrganizationId = t.OrganizationId,
            OrganizationName = t.OrganizationName,
            RequesterName = t.RequesterName,
            AssignedAgentId = t.AssignedAgentId,
            AssignedAgentName = t.AssignedAgentName,
            AssignedTeamName = t.AssignedTeamName,
            CreatedAt = t.CreatedAt,
            UpdatedAt = t.UpdatedAt,
            NeedsCustomerAction = t.Status == TicketStatus.WaitingForCustomer,
            AwaitingChangeApproval = t.Type == TicketType.ChangeRequest && t.ChangeApprovedAt == null,
            ResponseSla = SlaState.Describe(t.SlaResponseDueAt, t.FirstResponseAt, t.ResponseSlaBreached, t.SlaPausedAt, now, warning),
            ResolutionSla = SlaState.Describe(t.SlaResolutionDueAt, t.ResolvedAt, t.ResolutionSlaBreached, t.SlaPausedAt, now, warning),
            SlaResponseDueAt = t.SlaResponseDueAt,
            SlaResolutionDueAt = t.SlaResolutionDueAt
        }).ToList();
    }

    private static string Csv(string? value)
    {
        var text = value ?? "";
        return $"\"{text.Replace("\"", "\"\"")}\"";
    }
}
