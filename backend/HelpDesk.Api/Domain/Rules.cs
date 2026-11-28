using HelpDesk.Api.Models;

namespace HelpDesk.Api.Domain;

public static class Permissions
{
    public const string TicketsCreate = "tickets.create";
    public const string TicketsViewOrg = "tickets.view.org";
    public const string TicketsViewAll = "tickets.view.all";
    public const string TicketsReply = "tickets.reply";
    public const string TicketsInternal = "tickets.internal";
    public const string TicketsAccept = "tickets.accept";
    public const string TicketsAssign = "tickets.assign";
    public const string TicketsStatus = "tickets.status";
    public const string TicketsPriority = "tickets.priority";
    public const string TicketsResolve = "tickets.resolve";
    public const string TicketsEscalate = "tickets.escalate";
    public const string TicketsReopen = "tickets.reopen";
    public const string TicketsClose = "tickets.close";
    public const string UsersManageOrg = "users.manage.org";
    public const string UsersManageAll = "users.manage.all";
    public const string OrgsManage = "orgs.manage";
    public const string OrgsView = "orgs.view";
    public const string ReportsOrg = "reports.org";
    public const string ReportsAll = "reports.all";
    public const string SlaManage = "sla.manage";
    public const string SlaView = "sla.view";
    public const string KbManage = "kb.manage";
    public const string KbView = "kb.view";
    public const string AuditView = "audit.view";
    public const string SettingsManage = "settings.manage";
    public const string TeamManage = "team.manage";
    public const string TeamView = "team.view";

    public static readonly string[] All =
    [
        TicketsCreate, TicketsViewOrg, TicketsViewAll, TicketsReply, TicketsInternal,
        TicketsAccept, TicketsAssign, TicketsStatus, TicketsPriority, TicketsResolve,
        TicketsEscalate, TicketsReopen, TicketsClose, UsersManageOrg, UsersManageAll,
        OrgsManage, OrgsView, ReportsOrg, ReportsAll, SlaManage, SlaView, KbManage,
        KbView, AuditView, SettingsManage, TeamManage, TeamView
    ];

    public static IReadOnlyDictionary<UserRole, string[]> Defaults { get; } = new Dictionary<UserRole, string[]>
    {
        [UserRole.HospitalUser] =
        [
            TicketsCreate, TicketsViewOrg, TicketsReply, TicketsReopen, TicketsClose, KbView
        ],
        [UserRole.HospitalAdmin] =
        [
            TicketsCreate, TicketsViewOrg, TicketsReply, TicketsReopen, TicketsClose, KbView,
            UsersManageOrg, ReportsOrg
        ],
        [UserRole.SupportAgent] =
        [
            TicketsViewAll, TicketsReply, TicketsInternal, TicketsAccept, TicketsStatus,
            TicketsPriority, TicketsResolve, TicketsEscalate, TicketsReopen, TicketsClose,
            KbView, OrgsView, TeamView, SlaView
        ],
        [UserRole.SupportManager] =
        [
            TicketsViewAll, TicketsReply, TicketsInternal, TicketsAccept, TicketsAssign,
            TicketsStatus, TicketsPriority, TicketsResolve, TicketsEscalate, TicketsReopen,
            TicketsClose, KbView, KbManage, OrgsView, TeamView, TeamManage, SlaView,
            SlaManage, ReportsAll, AuditView
        ],
        [UserRole.SystemAdmin] = All
    };

    public static readonly IReadOnlyDictionary<string, string> Descriptions = new Dictionary<string, string>
    {
        [TicketsCreate] = "Create incidents and service requests",
        [TicketsViewOrg] = "View tickets inside the user's organization",
        [TicketsViewAll] = "View tickets available to company support",
        [TicketsReply] = "Add a public reply",
        [TicketsInternal] = "Add an internal note",
        [TicketsAccept] = "Accept an unassigned ticket",
        [TicketsAssign] = "Assign or reassign tickets",
        [TicketsStatus] = "Change ticket status",
        [TicketsPriority] = "Change ticket priority",
        [TicketsResolve] = "Record a resolution",
        [TicketsEscalate] = "Escalate a ticket",
        [TicketsReopen] = "Reopen a resolved or closed ticket",
        [TicketsClose] = "Close a ticket",
        [UsersManageOrg] = "Manage users in the same organization",
        [UsersManageAll] = "Manage users in every organization",
        [OrgsManage] = "Create and update customer organizations",
        [OrgsView] = "View customer organizations",
        [ReportsOrg] = "View organization reports",
        [ReportsAll] = "View cross-organization reports",
        [SlaManage] = "Configure SLA policies and business hours",
        [SlaView] = "View SLA monitoring",
        [KbManage] = "Create and publish knowledge articles",
        [KbView] = "Read the knowledge base",
        [AuditView] = "View the security audit log",
        [SettingsManage] = "Manage portal settings and permissions",
        [TeamManage] = "Manage support teams",
        [TeamView] = "View support teams"
    };
}

public static class TicketWorkflow
{
    private static readonly Dictionary<(TicketStatus From, ActorKind Kind), TicketStatus[]> Map = new()
    {
        [(TicketStatus.New, ActorKind.Agent)] = [TicketStatus.Open, TicketStatus.InProgress, TicketStatus.WaitingForCustomer, TicketStatus.Escalated],
        [(TicketStatus.New, ActorKind.Manager)] = [TicketStatus.Open, TicketStatus.InProgress, TicketStatus.WaitingForCustomer, TicketStatus.Escalated, TicketStatus.Closed],
        [(TicketStatus.Open, ActorKind.Agent)] = [TicketStatus.InProgress, TicketStatus.WaitingForCustomer, TicketStatus.Escalated, TicketStatus.Resolved],
        [(TicketStatus.Open, ActorKind.Manager)] = [TicketStatus.InProgress, TicketStatus.WaitingForCustomer, TicketStatus.Escalated, TicketStatus.Resolved, TicketStatus.Closed],
        [(TicketStatus.InProgress, ActorKind.Agent)] = [TicketStatus.Open, TicketStatus.WaitingForCustomer, TicketStatus.Escalated, TicketStatus.Resolved],
        [(TicketStatus.InProgress, ActorKind.Manager)] = [TicketStatus.Open, TicketStatus.WaitingForCustomer, TicketStatus.Escalated, TicketStatus.Resolved, TicketStatus.Closed],
        [(TicketStatus.WaitingForCustomer, ActorKind.Customer)] = [TicketStatus.Open],
        [(TicketStatus.WaitingForCustomer, ActorKind.Agent)] = [TicketStatus.Open, TicketStatus.InProgress, TicketStatus.Escalated, TicketStatus.Resolved],
        [(TicketStatus.WaitingForCustomer, ActorKind.Manager)] = [TicketStatus.Open, TicketStatus.InProgress, TicketStatus.Escalated, TicketStatus.Resolved, TicketStatus.Closed],
        [(TicketStatus.Escalated, ActorKind.Agent)] = [TicketStatus.Open, TicketStatus.InProgress, TicketStatus.WaitingForCustomer, TicketStatus.Resolved],
        [(TicketStatus.Escalated, ActorKind.Manager)] = [TicketStatus.Open, TicketStatus.InProgress, TicketStatus.WaitingForCustomer, TicketStatus.Resolved, TicketStatus.Closed],
        [(TicketStatus.Resolved, ActorKind.Customer)] = [TicketStatus.Closed, TicketStatus.Reopened],
        [(TicketStatus.Resolved, ActorKind.Agent)] = [TicketStatus.Closed, TicketStatus.Reopened],
        [(TicketStatus.Resolved, ActorKind.Manager)] = [TicketStatus.Closed, TicketStatus.Reopened],
        [(TicketStatus.Closed, ActorKind.Customer)] = [TicketStatus.Reopened],
        [(TicketStatus.Closed, ActorKind.Manager)] = [TicketStatus.Reopened],
        [(TicketStatus.Reopened, ActorKind.Agent)] = [TicketStatus.Open, TicketStatus.InProgress, TicketStatus.WaitingForCustomer, TicketStatus.Escalated, TicketStatus.Resolved],
        [(TicketStatus.Reopened, ActorKind.Manager)] = [TicketStatus.Open, TicketStatus.InProgress, TicketStatus.WaitingForCustomer, TicketStatus.Escalated, TicketStatus.Resolved, TicketStatus.Closed]
    };

    public static bool CanTransition(TicketStatus from, TicketStatus to, ActorKind kind) =>
        from != to && Map.TryGetValue((from, kind), out var allowed) && allowed.Contains(to);

    public static IReadOnlyList<TicketStatus> Allowed(TicketStatus from, ActorKind kind) =>
        Map.TryGetValue((from, kind), out var allowed) ? allowed : [];
}

public static class TicketAccess
{
    public static bool CanView(
        UserRole role,
        long userId,
        long? userOrgId,
        long? userTeamId,
        TicketVisibilityMode visibility,
        long ticketOrgId,
        long requesterId,
        long? assignedAgentId,
        long? assignedTeamId,
        bool isFollower)
    {
        if (role is UserRole.SystemAdmin or UserRole.SupportManager)
            return true;

        if (role == UserRole.SupportAgent)
        {
            return assignedAgentId == userId
                || (userTeamId != null && assignedTeamId == userTeamId)
                || (assignedAgentId == null && assignedTeamId == null);
        }

        if (userOrgId == null || ticketOrgId != userOrgId)
            return false;
        if (role == UserRole.HospitalAdmin)
            return true;
        if (visibility == TicketVisibilityMode.AllMembers)
            return true;
        return requesterId == userId || isFollower;
    }

    public static bool CanWork(UserRole role, long userId, long? teamId, long? assignedAgentId, long? assignedTeamId)
    {
        if (role is UserRole.SystemAdmin or UserRole.SupportManager)
            return true;
        if (role != UserRole.SupportAgent)
            return false;
        if (assignedAgentId == userId)
            return true;
        if (assignedAgentId != null)
            return false;
        return assignedTeamId == null || assignedTeamId == teamId;
    }
}

public static class ReferenceFormatter
{
    public static string Format(int year, int number) => $"HIS-{year}-{number:D6}";
}

public sealed class BusinessCalendar
{
    public required string TimeZoneId { get; init; }
    public required IReadOnlyList<BusinessWindow> Windows { get; init; }
}

public sealed class BusinessWindow
{
    public DayOfWeek DayOfWeek { get; init; }
    public TimeOnly Start { get; init; }
    public TimeOnly End { get; init; }
    public bool IsWorkingDay { get; init; }
}

public static class SlaCalculator
{
    public static DateTimeOffset AddMinutes(DateTimeOffset startUtc, int minutes, BusinessCalendar calendar, bool useBusinessHours)
    {
        if (minutes < 0)
            throw new ArgumentOutOfRangeException(nameof(minutes));
        if (!useBusinessHours)
            return startUtc.AddMinutes(minutes);

        var tz = ResolveTimeZone(calendar.TimeZoneId);
        var local = TimeZoneInfo.ConvertTimeFromUtc(startUtc.UtcDateTime, tz);
        var remaining = minutes;
        var guard = 0;
        while (remaining > 0 && guard++ < 8000)
        {
            var window = calendar.Windows.FirstOrDefault(h => h.DayOfWeek == local.DayOfWeek && h.IsWorkingDay);
            if (window == null || window.End <= window.Start)
            {
                local = local.Date.AddDays(1);
                continue;
            }

            var start = local.Date.Add(window.Start.ToTimeSpan());
            var end = local.Date.Add(window.End.ToTimeSpan());
            if (local < start)
                local = start;
            if (local >= end)
            {
                local = local.Date.AddDays(1);
                continue;
            }

            var available = (int)Math.Floor((end - local).TotalMinutes);
            if (available <= 0)
            {
                local = local.Date.AddDays(1);
                continue;
            }

            var take = Math.Min(available, remaining);
            local = local.AddMinutes(take);
            remaining -= take;
            if (remaining > 0)
                local = local.Date.AddDays(1);
        }

        if (remaining > 0)
            return startUtc.AddMinutes(minutes);

        var unspecified = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        var utc = TimeZoneInfo.ConvertTimeToUtc(unspecified, tz);
        return new DateTimeOffset(utc, TimeSpan.Zero);
    }

    public static TimeZoneInfo ResolveTimeZone(string timeZoneId)
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.Utc;
        }
        catch (InvalidTimeZoneException)
        {
            return TimeZoneInfo.Utc;
        }
    }
}

public static class SlaState
{
    public static string Describe(DateTimeOffset? dueAt, DateTimeOffset? completedAt, bool stickyBreach, DateTimeOffset? pausedAt, DateTimeOffset now, int warningMinutes)
    {
        if (completedAt != null)
            return stickyBreach || (dueAt != null && completedAt > dueAt) ? "Breached" : "Met";
        if (pausedAt != null)
            return "Paused";
        if (dueAt == null)
            return "None";
        if (dueAt < now)
            return "Breached";
        if (dueAt <= now.AddMinutes(warningMinutes))
            return "Warning";
        return "OnTrack";
    }
}

public static class TextRules
{
    public static string Clean(string? value, int max, bool required, string field)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            if (required)
                throw new AppException(400, $"{field} is required.");
            return "";
        }

        var trimmed = new string(value.Trim().Where(c => c == '\n' || c == '\r' || c == '\t' || !char.IsControl(c)).ToArray()).Trim();
        if (required && trimmed.Length == 0)
            throw new AppException(400, $"{field} is required.");
        if (trimmed.Length > max)
            throw new AppException(400, $"{field} must be {max} characters or fewer.");
        return trimmed;
    }

    public static string? CleanOptional(string? value, int max, string field)
    {
        var cleaned = Clean(value, max, false, field);
        return cleaned.Length == 0 ? null : cleaned;
    }
}

public static class PasswordRules
{
    public static string? Validate(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 10)
            return "Password must be at least 10 characters.";
        if (!password.Any(char.IsUpper) || !password.Any(char.IsLower) || !password.Any(char.IsDigit))
            return "Password must include uppercase, lowercase, and a digit.";
        return null;
    }
}

public sealed class AppException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public static AppException BadRequest(string message) => new(400, message);
    public static AppException Unauthorized(string message = "Sign in is required.") => new(401, message);
    public static AppException Forbidden(string message = "You do not have access to this resource.") => new(403, message);
    public static AppException NotFound(string message = "The requested record was not found.") => new(404, message);
    public static AppException Conflict(string message) => new(409, message);
}

public static class AttachmentRules
{
    public static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".gif", ".webp", ".pdf", ".txt", ".log", ".csv", ".json", ".xml", ".zip"
    };

    public static readonly Dictionary<string, string> ContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".gif"] = "image/gif",
        [".webp"] = "image/webp",
        [".pdf"] = "application/pdf",
        [".txt"] = "text/plain",
        [".log"] = "text/plain",
        [".csv"] = "text/csv",
        [".json"] = "application/json",
        [".xml"] = "application/xml",
        [".zip"] = "application/zip"
    };

    public static bool IsAllowedExtension(string extension) => AllowedExtensions.Contains(extension);

    private static bool HasPrefix(ReadOnlySpan<byte> content, ReadOnlySpan<byte> signature) =>
        content.Length >= signature.Length && content[..signature.Length].SequenceEqual(signature);

    public static bool MatchesSignature(string extension, ReadOnlySpan<byte> content)
    {
        if (content.Length == 0)
            return false;

        switch (extension.ToLowerInvariant())
        {
            case ".png":
                return HasPrefix(content, [0x89, 0x50, 0x4E, 0x47]);
            case ".jpg":
            case ".jpeg":
                return HasPrefix(content, [0xFF, 0xD8, 0xFF]);
            case ".gif":
                return HasPrefix(content, [0x47, 0x49, 0x46]);
            case ".pdf":
                return HasPrefix(content, [0x25, 0x50, 0x44, 0x46]);
            case ".zip":
                return HasPrefix(content, [0x50, 0x4B, 0x03, 0x04]) || HasPrefix(content, [0x50, 0x4B, 0x05, 0x06]);
            case ".webp":
                return content.Length >= 12 && HasPrefix(content, [0x52, 0x49, 0x46, 0x46]) && content.Slice(8, 4).SequenceEqual("WEBP"u8);
            default:
                if (HasPrefix(content, [0x4D, 0x5A]) || HasPrefix(content, [0x7F, 0x45, 0x4C, 0x46]))
                    return false;
                return !content[..Math.Min(content.Length, 8192)].Contains((byte)0);
        }
    }
}
