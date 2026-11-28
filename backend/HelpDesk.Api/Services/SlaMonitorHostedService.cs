using HelpDesk.Api.Data;
using HelpDesk.Api.Domain;
using HelpDesk.Api.Models;
using HelpDesk.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Api.Services;

public class SlaMonitorHostedService(IServiceProvider services, ILogger<SlaMonitorHostedService> logger) : BackgroundService
{
    private DateTimeOffset _lastRetention = DateTimeOffset.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(8), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(60));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ScanAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "SLA monitor failed.");
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(stoppingToken))
                    break;
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task ScanAsync(CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var settings = scope.ServiceProvider.GetRequiredService<SettingsService>();
        var notifications = scope.ServiceProvider.GetRequiredService<NotificationService>();
        var audit = scope.ServiceProvider.GetRequiredService<AuditService>();
        var storage = scope.ServiceProvider.GetRequiredService<AttachmentStorage>();
        var now = DateTimeOffset.UtcNow;
        var warningMinutes = await settings.GetIntAsync(SettingKeys.SlaWarningMinutes, 30, ct);

        var tickets = await db.Tickets
            .Where(t => t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed && t.SlaPausedAt == null)
            .ToListAsync(ct);

        var queued = new List<Notification>();
        foreach (var ticket in tickets)
        {
            if (ticket.FirstResponseAt == null && ticket.SlaResponseDueAt != null && now > ticket.SlaResponseDueAt && !ticket.ResponseSlaBreached)
            {
                ticket.ResponseSlaBreached = true;
                db.TicketEvents.Add(new TicketEvent
                {
                    TicketId = ticket.Id,
                    EventType = "SlaBreached",
                    NewValue = "Response",
                    IsPublic = true,
                    CreatedAt = now
                });
                audit.Add((long?)null, "SlaBreached", "Ticket", ticket.Reference, ticket.OrganizationId, new { clock = "response" });
                queued.AddRange(await NotifyAsync(notifications, ticket, "SlaBreached", "response", ct));
            }
            else if (ticket.FirstResponseAt == null && ticket.SlaResponseDueAt != null && ticket.SlaResponseDueAt <= now.AddMinutes(warningMinutes) && ticket.SlaResponseDueAt >= now)
            {
                queued.AddRange(await NotifyAsync(notifications, ticket, "SlaWarning", "response", ct));
            }

            if (ticket.ResolvedAt == null && ticket.SlaResolutionDueAt != null && now > ticket.SlaResolutionDueAt && !ticket.ResolutionSlaBreached)
            {
                ticket.ResolutionSlaBreached = true;
                db.TicketEvents.Add(new TicketEvent
                {
                    TicketId = ticket.Id,
                    EventType = "SlaBreached",
                    NewValue = "Resolution",
                    IsPublic = true,
                    CreatedAt = now
                });
                audit.Add((long?)null, "SlaBreached", "Ticket", ticket.Reference, ticket.OrganizationId, new { clock = "resolution" });
                queued.AddRange(await NotifyAsync(notifications, ticket, "SlaBreached", "resolution", ct));
            }
            else if (ticket.ResolvedAt == null && ticket.SlaResolutionDueAt != null && ticket.SlaResolutionDueAt <= now.AddMinutes(warningMinutes) && ticket.SlaResolutionDueAt >= now)
            {
                queued.AddRange(await NotifyAsync(notifications, ticket, "SlaWarning", "resolution", ct));
            }
        }

        await db.SaveChangesAsync(ct);
        await notifications.SendEmailsAsync(queued, ct);

        if (now - _lastRetention > TimeSpan.FromHours(12))
        {
            await ApplyRetentionAsync(db, settings, storage, now, ct);
            _lastRetention = now;
        }
    }

    private static async Task<List<Notification>> NotifyAsync(NotificationService notifications, Ticket ticket, string type, string clock, CancellationToken ct)
    {
        var audience = await notifications.CompanyAudienceAsync(ticket, true, ct);
        return await notifications.QueueAsync(audience, null, type, ticket, null, clock, $"{type}:{clock}", ct);
    }

    private static async Task ApplyRetentionAsync(AppDbContext db, SettingsService settings, AttachmentStorage storage, DateTimeOffset now, CancellationToken ct)
    {
        var attachmentDays = await settings.GetIntAsync(SettingKeys.AttachmentRetentionDays, 365, ct);
        if (attachmentDays > 0)
        {
            var cutoff = now.AddDays(-attachmentDays);
            var oldFiles = await db.TicketAttachments.Where(a => a.CreatedAt < cutoff).ToListAsync(ct);
            foreach (var file in oldFiles)
            {
                storage.Delete(file.StoredPath);
                db.TicketAttachments.Remove(file);
            }
            if (oldFiles.Count > 0)
                await db.SaveChangesAsync(ct);
        }

        var auditDays = await settings.GetIntAsync(SettingKeys.AuditRetentionDays, 730, ct);
        if (auditDays > 0)
        {
            var cutoff = now.AddDays(-auditDays);
            await db.AuditLogs.Where(a => a.CreatedAt < cutoff).ExecuteDeleteAsync(ct);
        }
    }
}
