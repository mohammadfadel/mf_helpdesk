namespace HelpDesk.Api.Models;

public class Organization
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
    public OrganizationType Type { get; set; }
    public string? ContactName { get; set; }
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public bool IsActive { get; set; } = true;
    public long? AssignedTeamId { get; set; }
    public TicketVisibilityMode TicketVisibility { get; set; } = TicketVisibilityMode.AllMembers;
    public string? ContractName { get; set; }
    public string TimeZone { get; set; } = "Asia/Riyadh";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public SupportTeam? AssignedTeam { get; set; }
    public ICollection<UserAccount> Users { get; set; } = new List<UserAccount>();
    public ICollection<OrganizationEnvironment> Environments { get; set; } = new List<OrganizationEnvironment>();
    public ICollection<OrganizationChangeApprover> ChangeApprovers { get; set; } = new List<OrganizationChangeApprover>();
}

public class OrganizationChangeApprover
{
    public long OrganizationId { get; set; }
    public long UserId { get; set; }
    public Organization Organization { get; set; } = null!;
    public UserAccount User { get; set; } = null!;
}

public class OrganizationEnvironment
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public string Name { get; set; } = "";
    public TicketEnvironment Environment { get; set; }
    public string? HisVersion { get; set; }
    public string? Notes { get; set; }
    public bool IsPrimary { get; set; }
    public Organization Organization { get; set; } = null!;
}

public class SupportTeam
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public ICollection<UserAccount> Members { get; set; } = new List<UserAccount>();
}

public class UserAccount
{
    public long Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string SecurityStamp { get; set; } = "";
    public string? Phone { get; set; }
    public UserRole Role { get; set; }
    public long? OrganizationId { get; set; }
    public long? SupportTeamId { get; set; }
    public string PreferredLanguage { get; set; } = "en";
    public bool IsActive { get; set; } = true;
    public int FailedLoginCount { get; set; }
    public DateTimeOffset? LockoutEnd { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public Organization? Organization { get; set; }
    public SupportTeam? SupportTeam { get; set; }
}

public class AppRole
{
    public UserRole Id { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public ICollection<RolePermission> Permissions { get; set; } = new List<RolePermission>();
}

public class Permission
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
    public ICollection<RolePermission> Roles { get; set; } = new List<RolePermission>();
}

public class RolePermission
{
    public UserRole RoleId { get; set; }
    public int PermissionId { get; set; }
    public AppRole Role { get; set; } = null!;
    public Permission Permission { get; set; } = null!;
}

public class HisModule
{
    public long Id { get; set; }
    public string Code { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string NameAr { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}

public class ReferenceCounter
{
    public int Year { get; set; }
    public int LastNumber { get; set; }
}

public class Ticket
{
    public long Id { get; set; }
    public string Reference { get; set; } = "";
    public long OrganizationId { get; set; }
    public long RequesterId { get; set; }
    public string Subject { get; set; } = "";
    public TicketType Type { get; set; }
    public long ModuleId { get; set; }
    public string Description { get; set; } = "";
    public string BusinessImpact { get; set; } = "";
    public int AffectedUsers { get; set; }
    public string? AffectedDepartments { get; set; }
    public TicketEnvironment Environment { get; set; }
    public string? HisVersion { get; set; }
    public string? StepsToReproduce { get; set; }
    public string? ExpectedResult { get; set; }
    public string? ActualResult { get; set; }
    public string? ErrorMessage { get; set; }
    public TicketPriority Priority { get; set; }
    public TicketStatus Status { get; set; }
    public long? AssignedAgentId { get; set; }
    public long? AssignedTeamId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? FirstResponseAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public DateTimeOffset? SlaResponseDueAt { get; set; }
    public DateTimeOffset? SlaResolutionDueAt { get; set; }
    public DateTimeOffset? SlaPausedAt { get; set; }
    public int AccumulatedPauseMinutes { get; set; }
    public bool ResponseSlaBreached { get; set; }
    public bool ResolutionSlaBreached { get; set; }
    public string? ResolutionSummary { get; set; }
    public string? RootCause { get; set; }
    public string? TroubleshootingSteps { get; set; }
    public int? Rating { get; set; }
    public string? RatingComment { get; set; }
    public DateTimeOffset? RatedAt { get; set; }
    public DateTimeOffset? ChangeApprovedAt { get; set; }
    public long? ChangeApprovedById { get; set; }

    public Organization Organization { get; set; } = null!;
    public UserAccount Requester { get; set; } = null!;
    public UserAccount? AssignedAgent { get; set; }
    public UserAccount? ChangeApprovedBy { get; set; }
    public SupportTeam? AssignedTeam { get; set; }
    public HisModule Module { get; set; } = null!;
    public ICollection<TicketMessage> Messages { get; set; } = new List<TicketMessage>();
    public ICollection<TicketAttachment> Attachments { get; set; } = new List<TicketAttachment>();
    public ICollection<TicketEvent> Events { get; set; } = new List<TicketEvent>();
    public ICollection<TicketFollower> Followers { get; set; } = new List<TicketFollower>();
}

public class TicketMessage
{
    public long Id { get; set; }
    public long TicketId { get; set; }
    public long AuthorId { get; set; }
    public string Body { get; set; } = "";
    public MessageVisibility Visibility { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public UserAccount Author { get; set; } = null!;
}

public class TicketAttachment
{
    public long Id { get; set; }
    public long TicketId { get; set; }
    public long? MessageId { get; set; }
    public long UploadedById { get; set; }
    public string FileName { get; set; } = "";
    public string StoredPath { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public MessageVisibility Visibility { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public TicketMessage? Message { get; set; }
    public UserAccount UploadedBy { get; set; } = null!;
}

public class TicketEvent
{
    public long Id { get; set; }
    public long TicketId { get; set; }
    public long? ActorId { get; set; }
    public string EventType { get; set; } = "";
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? Reason { get; set; }
    public bool IsPublic { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public UserAccount? Actor { get; set; }
}

public class TicketFollower
{
    public long TicketId { get; set; }
    public long UserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public UserAccount User { get; set; } = null!;
}

public class SlaPolicy
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public TicketPriority Priority { get; set; }
    public TicketType? TicketType { get; set; }
    public long? OrganizationId { get; set; }
    public int ResponseMinutes { get; set; }
    public int ResolutionMinutes { get; set; }
    public bool UseBusinessHours { get; set; }
    public bool IsActive { get; set; } = true;
    public Organization? Organization { get; set; }
}

public class BusinessHour
{
    public int Id { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public bool IsWorkingDay { get; set; }
}

public class Notification
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public long? TicketId { get; set; }
    public string Type { get; set; } = "";
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string? TicketReference { get; set; }
    public string? ActorName { get; set; }
    public string? Extra { get; set; }
    public bool IsRead { get; set; }
    public string DedupKey { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public UserAccount User { get; set; } = null!;
    public Ticket? Ticket { get; set; }
}

public class KnowledgeArticle
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string? Category { get; set; }
    public long? ModuleId { get; set; }
    public string ProblemDescription { get; set; } = "";
    public string ResolutionSteps { get; set; } = "";
    public ArticleStatus Status { get; set; }
    public string Language { get; set; } = "en";
    public long AuthorId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
    public HisModule? Module { get; set; }
    public UserAccount Author { get; set; } = null!;
}

public class AuditLog
{
    public long Id { get; set; }
    public long? ActorId { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string? EntityId { get; set; }
    public long? OrganizationId { get; set; }
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public UserAccount? Actor { get; set; }
}

public class AppSetting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public DateTimeOffset UpdatedAt { get; set; }
    public long? UpdatedById { get; set; }
}
