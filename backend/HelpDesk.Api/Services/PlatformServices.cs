using System.Net;
using System.Net.Mail;
using HelpDesk.Api.Data;
using HelpDesk.Api.Domain;
using HelpDesk.Api.Models;
using HelpDesk.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Api.Services;

public interface IEmailSender
{
    bool IsEnabled { get; }
    Task SendAsync(string to, string subject, string body, CancellationToken ct);
}

public class SmtpEmailSender(IConfiguration configuration, ILogger<SmtpEmailSender> logger) : IEmailSender
{
    public bool IsEnabled => !string.IsNullOrWhiteSpace(configuration["Smtp:Host"]) && !string.IsNullOrWhiteSpace(configuration["Smtp:From"]);

    public async Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        if (!IsEnabled || string.IsNullOrWhiteSpace(to))
            return;

        using var message = new MailMessage(configuration["Smtp:From"]!, to, subject, body);
        using var client = new SmtpClient(configuration["Smtp:Host"], configuration.GetValue("Smtp:Port", 587))
        {
            EnableSsl = configuration.GetValue("Smtp:EnableSsl", true)
        };
        var user = configuration["Smtp:User"];
        var password = configuration["Smtp:Password"];
        if (!string.IsNullOrEmpty(user))
            client.Credentials = new NetworkCredential(user, password);

        ct.ThrowIfCancellationRequested();
        try
        {
            await client.SendMailAsync(message);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "SMTP delivery failed.");
        }
    }
}

public class SettingsService(AppDbContext db)
{
    public async Task<string> GetAsync(string key, string fallback, CancellationToken ct = default)
    {
        var value = await db.AppSettings.AsNoTracking().Where(s => s.Key == key).Select(s => s.Value).FirstOrDefaultAsync(ct);
        return string.IsNullOrWhiteSpace(value) ? fallback : value;
    }

    public async Task<int> GetIntAsync(string key, int fallback, CancellationToken ct = default)
    {
        var value = await GetAsync(key, fallback.ToString(), ct);
        return int.TryParse(value, out var number) ? number : fallback;
    }

    public async Task<bool> GetBoolAsync(string key, bool fallback, CancellationToken ct = default)
    {
        var value = await GetAsync(key, fallback ? "true" : "false", ct);
        return bool.TryParse(value, out var flag) ? flag : fallback;
    }

    public async Task<Dictionary<string, string>> GetAllAsync(CancellationToken ct = default) =>
        await db.AppSettings.AsNoTracking().ToDictionaryAsync(s => s.Key, s => s.Value, ct);
}

public class NotificationService(AppDbContext db, IEmailSender email, ILogger<NotificationService> logger)
{
    public async Task<List<Notification>> QueueAsync(
        IEnumerable<long> userIds,
        long? excludeUserId,
        string type,
        Ticket ticket,
        string? actorName,
        string? extra,
        string? stableSuffix,
        CancellationToken ct)
    {
        var created = new List<Notification>();
        foreach (var userId in userIds.Where(id => id != excludeUserId).Distinct())
        {
            var key = stableSuffix == null
                ? $"{type}:{ticket.Id}:{userId}:{Guid.NewGuid():N}"
                : $"{type}:{ticket.Id}:{userId}:{stableSuffix}";
            if (stableSuffix != null && await db.Notifications.AnyAsync(n => n.DedupKey == key, ct))
                continue;

            var notification = new Notification
            {
                UserId = userId,
                TicketId = ticket.Id,
                Type = type,
                Title = type,
                Body = ticket.Reference,
                TicketReference = ticket.Reference,
                ActorName = actorName,
                Extra = extra,
                DedupKey = key,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.Notifications.Add(notification);
            created.Add(notification);
        }
        return created;
    }

    public async Task SendEmailsAsync(IEnumerable<Notification> notifications, CancellationToken ct)
    {
        if (!email.IsEnabled)
            return;

        var items = notifications.ToList();
        if (items.Count == 0)
            return;

        var ids = items.Select(n => n.UserId).Distinct().ToList();
        var users = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email, ct);
        foreach (var item in items)
        {
            if (!users.TryGetValue(item.UserId, out var address))
                continue;
            try
            {
                await email.SendAsync(
                    address,
                    $"HIS Support {item.TicketReference}",
                    $"There is a {item.Type} update for ticket {item.TicketReference}. Sign in to the portal to review it. Message contents are not included in email.",
                    ct);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Failed to send notification email.");
            }
        }
    }

    public async Task<List<long>> HospitalAudienceAsync(Ticket ticket, CancellationToken ct)
    {
        var org = await db.Organizations.AsNoTracking().FirstAsync(o => o.Id == ticket.OrganizationId, ct);
        if (org.TicketVisibility == TicketVisibilityMode.AllMembers)
        {
            return await db.Users.AsNoTracking()
                .Where(u => u.OrganizationId == org.Id && u.IsActive)
                .Select(u => u.Id)
                .ToListAsync(ct);
        }

        var followers = await db.TicketFollowers.AsNoTracking()
            .Where(f => f.TicketId == ticket.Id)
            .Select(f => f.UserId)
            .ToListAsync(ct);
        var admins = await db.Users.AsNoTracking()
            .Where(u => u.OrganizationId == org.Id && u.IsActive && u.Role == UserRole.HospitalAdmin)
            .Select(u => u.Id)
            .ToListAsync(ct);
        followers.Add(ticket.RequesterId);
        followers.AddRange(admins);
        return followers.Distinct().ToList();
    }

    public async Task<List<long>> CompanyAudienceAsync(Ticket ticket, bool includeTeam, CancellationToken ct)
    {
        var ids = new List<long>();
        if (ticket.AssignedAgentId != null)
            ids.Add(ticket.AssignedAgentId.Value);

        ids.AddRange(await db.Users.AsNoTracking()
            .Where(u => u.IsActive && u.Role == UserRole.SupportManager)
            .Select(u => u.Id)
            .ToListAsync(ct));

        if (includeTeam && ticket.AssignedTeamId != null)
        {
            ids.AddRange(await db.Users.AsNoTracking()
                .Where(u => u.IsActive && u.SupportTeamId == ticket.AssignedTeamId && u.Role == UserRole.SupportAgent)
                .Select(u => u.Id)
                .ToListAsync(ct));
        }
        else if (includeTeam && ticket.AssignedTeamId == null)
        {
            ids.AddRange(await db.Users.AsNoTracking()
                .Where(u => u.IsActive && (u.Role == UserRole.SupportAgent || u.Role == UserRole.SupportManager))
                .Select(u => u.Id)
                .ToListAsync(ct));
        }

        return ids.Distinct().ToList();
    }
}

public class AttachmentStorage(IWebHostEnvironment environment, IConfiguration configuration)
{
    public string Root
    {
        get
        {
            var configured = configuration["Storage:AttachmentsPath"];
            var path = string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(environment.ContentRootPath, "storage", "attachments")
                : configured;
            Directory.CreateDirectory(path);
            return Path.GetFullPath(path);
        }
    }

    public async Task<string> SaveAsync(long ticketId, string extension, byte[] content, CancellationToken ct)
    {
        var folder = Path.Combine(Root, ticketId.ToString());
        Directory.CreateDirectory(folder);
        var stored = Path.Combine(ticketId.ToString(), $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}");
        var full = SafeFullPath(stored);
        await File.WriteAllBytesAsync(full, content, ct);
        return stored.Replace('\\', '/');
    }

    public void Delete(string storedPath)
    {
        var full = SafeFullPath(storedPath);
        if (File.Exists(full))
            File.Delete(full);
    }

    public string OpenPath(string storedPath) => SafeFullPath(storedPath);

    private string SafeFullPath(string storedPath)
    {
        var combined = Path.GetFullPath(Path.Combine(Root, storedPath.Replace('/', Path.DirectorySeparatorChar)));
        var root = Path.GetFullPath(Root);
        if (!combined.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Invalid attachment path.");
        return combined;
    }
}

public class SlaClock(AppDbContext db, SettingsService settings)
{
    public async Task<BusinessCalendar> GetCalendarAsync(CancellationToken ct)
    {
        var zone = await settings.GetAsync(SettingKeys.DefaultTimeZone, "Asia/Riyadh", ct);
        var hours = await db.BusinessHours.AsNoTracking().ToListAsync(ct);
        return new BusinessCalendar
        {
            TimeZoneId = zone,
            Windows = hours.Select(h => new BusinessWindow
            {
                DayOfWeek = h.DayOfWeek,
                Start = h.StartTime,
                End = h.EndTime,
                IsWorkingDay = h.IsWorkingDay
            }).ToList()
        };
    }

    public async Task<SlaPolicy?> ResolvePolicyAsync(TicketPriority priority, TicketType type, long organizationId, CancellationToken ct)
    {
        var policies = await db.SlaPolicies.AsNoTracking()
            .Where(p => p.IsActive && p.Priority == priority)
            .ToListAsync(ct);
        return policies.FirstOrDefault(p => p.OrganizationId == organizationId && p.TicketType == type)
            ?? policies.FirstOrDefault(p => p.OrganizationId == organizationId && p.TicketType == null)
            ?? policies.FirstOrDefault(p => p.OrganizationId == null && p.TicketType == type)
            ?? policies.FirstOrDefault(p => p.OrganizationId == null && p.TicketType == null);
    }

    public async Task ApplyDeadlinesAsync(Ticket ticket, DateTimeOffset from, CancellationToken ct)
    {
        var policy = await ResolvePolicyAsync(ticket.Priority, ticket.Type, ticket.OrganizationId, ct);
        if (policy == null)
            return;
        var calendar = await GetCalendarAsync(ct);
        if (ticket.FirstResponseAt == null)
            ticket.SlaResponseDueAt = SlaCalculator.AddMinutes(from, policy.ResponseMinutes, calendar, policy.UseBusinessHours);
        if (ticket.ResolvedAt == null && ticket.Status is not (TicketStatus.Resolved or TicketStatus.Closed))
            ticket.SlaResolutionDueAt = SlaCalculator.AddMinutes(from, policy.ResolutionMinutes, calendar, policy.UseBusinessHours);
    }
}

public static class SettingKeys
{
    public const string PortalName = "PortalName";
    public const string DefaultTimeZone = "DefaultTimeZone";
    public const string ReopenWindowDays = "ReopenWindowDays";
    public const string MaxAttachmentMb = "MaxAttachmentMb";
    public const string SlaWarningMinutes = "SlaWarningMinutes";
    public const string AttachmentRetentionDays = "AttachmentRetentionDays";
    public const string AuditRetentionDays = "AuditRetentionDays";
    public const string AllowHospitalReopen = "AllowHospitalReopen";
}
