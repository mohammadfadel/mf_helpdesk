using HelpDesk.Api.Models;

namespace HelpDesk.Api.Contracts;

public class PagedResult<T>
{
    public List<T> Items { get; set; } = [];
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
}

public class MeDto
{
    public long Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Phone { get; set; }
    public string Role { get; set; } = "";
    public string PreferredLanguage { get; set; } = "en";
    public long? OrganizationId { get; set; }
    public string? OrganizationName { get; set; }
    public string? OrganizationCode { get; set; }
    public string? OrganizationType { get; set; }
    public string? TicketVisibility { get; set; }
    public long? TeamId { get; set; }
    public string? TeamName { get; set; }
    public string TimeZone { get; set; } = "Asia/Riyadh";
    public string PortalName { get; set; } = "HIS Support";
    public List<string> Permissions { get; set; } = [];
    public List<EnvironmentDto> Environments { get; set; } = [];
}

public class EnvironmentDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Environment { get; set; } = "";
    public string? HisVersion { get; set; }
    public bool IsPrimary { get; set; }
}

public class LoginRequest
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
}

public class ProfileUpdateRequest
{
    public string FullName { get; set; } = "";
    public string? Phone { get; set; }
    public string PreferredLanguage { get; set; } = "en";
}

public class PasswordChangeRequest
{
    public string CurrentPassword { get; set; } = "";
    public string NewPassword { get; set; } = "";
}

public class TicketListItemDto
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
    public bool NeedsCustomerAction { get; set; }
    public bool AwaitingChangeApproval { get; set; }
    public string ResponseSla { get; set; } = "None";
    public string ResolutionSla { get; set; } = "None";
    public DateTimeOffset? SlaResponseDueAt { get; set; }
    public DateTimeOffset? SlaResolutionDueAt { get; set; }
}

public class TicketDetailDto : TicketListItemDto
{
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
    public string? ResolutionSummary { get; set; }
    public string? RootCause { get; set; }
    public string? TroubleshootingSteps { get; set; }
    public int? Rating { get; set; }
    public string? RatingComment { get; set; }
    public DateTimeOffset? FirstResponseAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }
    public DateTimeOffset? ChangeApprovedAt { get; set; }
    public string? ChangeApprovedByName { get; set; }
    public bool ResponseSlaBreached { get; set; }
    public bool ResolutionSlaBreached { get; set; }
    public List<MessageDto> Messages { get; set; } = [];
    public List<EventDto> Events { get; set; } = [];
    public List<AttachmentDto> Attachments { get; set; } = [];
    public List<FollowerDto> Followers { get; set; } = [];
    public TicketActionDto Actions { get; set; } = new();
}

public class MessageDto
{
    public long Id { get; set; }
    public long AuthorId { get; set; }
    public string AuthorName { get; set; } = "";
    public string AuthorRole { get; set; } = "";
    public string Body { get; set; } = "";
    public MessageVisibility Visibility { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class EventDto
{
    public long Id { get; set; }
    public string? ActorName { get; set; }
    public string EventType { get; set; } = "";
    public string? OldValue { get; set; }
    public string? NewValue { get; set; }
    public string? Reason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class AttachmentDto
{
    public long Id { get; set; }
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public MessageVisibility Visibility { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class FollowerDto
{
    public long UserId { get; set; }
    public string FullName { get; set; } = "";
    public string Role { get; set; } = "";
}

public class TicketActionDto
{
    public bool Reply { get; set; }
    public bool InternalNote { get; set; }
    public bool Assign { get; set; }
    public bool ChangePriority { get; set; }
    public bool ChangeType { get; set; }
    public bool ChangeStatus { get; set; }
    public bool RequestInfo { get; set; }
    public bool Escalate { get; set; }
    public bool Resolve { get; set; }
    public bool Reopen { get; set; }
    public bool Close { get; set; }
    public bool Rate { get; set; }
    public bool ManageFollowers { get; set; }
    public bool Approve { get; set; }
    public List<string> Statuses { get; set; } = [];
}

public class CreateTicketRequest
{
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
    public TicketPriority Priority { get; set; } = TicketPriority.Medium;
}

public class MessageRequest
{
    public string Body { get; set; } = "";
}

public class AssignRequest
{
    public long AgentId { get; set; }
    public string? Reason { get; set; }
}

public class PriorityRequest
{
    public TicketPriority Priority { get; set; }
    public string Reason { get; set; } = "";
}

public class TypeRequest
{
    public TicketType Type { get; set; }
    public string Reason { get; set; } = "";
}

public class StatusRequest
{
    public TicketStatus Status { get; set; }
    public string? Reason { get; set; }
    public string? ResolutionSummary { get; set; }
    public string? RootCause { get; set; }
    public string? TroubleshootingSteps { get; set; }
}

public class ResolveRequest
{
    public string ResolutionSummary { get; set; } = "";
    public string? RootCause { get; set; }
    public string? TroubleshootingSteps { get; set; }
}

public class ReasonRequest
{
    public string? Reason { get; set; }
}

public class RateRequest
{
    public int Rating { get; set; }
    public string? Comment { get; set; }
}

public class FollowersRequest
{
    public List<long> UserIds { get; set; } = [];
}

public class NamedCountDto
{
    public string Name { get; set; } = "";
    public int Count { get; set; }
}

public class DayCountDto
{
    public DateOnly Date { get; set; }
    public int Count { get; set; }
}

public class AgentLoadDto
{
    public long UserId { get; set; }
    public string Name { get; set; } = "";
    public int OpenTickets { get; set; }
    public int ResolvedTickets { get; set; }
    public double AverageResolutionHours { get; set; }
}

public class HospitalDashboardDto
{
    public int Total { get; set; }
    public int Open { get; set; }
    public int InProgress { get; set; }
    public int WaitingForCustomer { get; set; }
    public int Resolved { get; set; }
    public int CriticalOrHigh { get; set; }
    public List<TicketListItemDto> Recent { get; set; } = [];
    public List<TicketListItemDto> NeedsResponse { get; set; } = [];
}

public class SupportDashboardDto
{
    public int Unassigned { get; set; }
    public int MyAssigned { get; set; }
    public int Critical { get; set; }
    public int Overdue { get; set; }
    public int WaitingForCustomer { get; set; }
    public int ApproachingSla { get; set; }
    public int RecentlyResolved { get; set; }
    public int ResolvedSample { get; set; }
    public int CompliantSample { get; set; }
    public double SlaComplianceRate { get; set; }
    public double AverageResolutionHours { get; set; }
    public List<DayCountDto> Volume { get; set; } = [];
    public List<NamedCountDto> StatusDistribution { get; set; } = [];
    public List<NamedCountDto> PriorityDistribution { get; set; } = [];
    public List<AgentLoadDto> Workload { get; set; } = [];
}

public class ReportDto
{
    public DateTimeOffset From { get; set; }
    public DateTimeOffset To { get; set; }
    public int Total { get; set; }
    public double AverageFirstResponseHours { get; set; }
    public double AverageResolutionHours { get; set; }
    public double SlaComplianceRate { get; set; }
    public double ReopenRate { get; set; }
    public int ResolvedSample { get; set; }
    public List<NamedCountDto> ByOrganization { get; set; } = [];
    public List<NamedCountDto> ByModule { get; set; } = [];
    public List<NamedCountDto> ByPriority { get; set; } = [];
    public List<NamedCountDto> ByStatus { get; set; } = [];
    public List<NamedCountDto> ByType { get; set; } = [];
    public List<DayCountDto> Volume { get; set; } = [];
    public List<AgentLoadDto> Agents { get; set; } = [];
}

public class OrganizationDto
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
    public bool IsActive { get; set; }
    public long? AssignedTeamId { get; set; }
    public string? AssignedTeamName { get; set; }
    public TicketVisibilityMode TicketVisibility { get; set; }
    public string? ContractName { get; set; }
    public string TimeZone { get; set; } = "Asia/Riyadh";
    public int UserCount { get; set; }
    public int OpenTickets { get; set; }
    public List<EnvironmentDto> Environments { get; set; } = [];
    public List<ChangeApproverDto> ChangeApprovers { get; set; } = [];
}

public class ChangeApproverDto
{
    public long Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
}

public class OrganizationWriteRequest
{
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
    public List<EnvironmentWriteRequest> Environments { get; set; } = [];
    public List<long> ChangeApproverIds { get; set; } = [];
}

public class EnvironmentWriteRequest
{
    public string Name { get; set; } = "";
    public TicketEnvironment Environment { get; set; }
    public string? HisVersion { get; set; }
    public string? Notes { get; set; }
    public bool IsPrimary { get; set; }
}

public class UserDto
{
    public long Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Phone { get; set; }
    public UserRole Role { get; set; }
    public long? OrganizationId { get; set; }
    public string? OrganizationName { get; set; }
    public long? SupportTeamId { get; set; }
    public string? SupportTeamName { get; set; }
    public string PreferredLanguage { get; set; } = "en";
    public bool IsActive { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
}

public class UserWriteRequest
{
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string? Password { get; set; }
    public string? Phone { get; set; }
    public UserRole Role { get; set; }
    public long? OrganizationId { get; set; }
    public long? SupportTeamId { get; set; }
    public string PreferredLanguage { get; set; } = "en";
    public bool IsActive { get; set; } = true;
}

public class TeamDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; }
    public List<UserDto> Members { get; set; } = [];
}

public class TeamWriteRequest
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
    public List<long> MemberIds { get; set; } = [];
}

public class SlaPolicyDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public TicketPriority Priority { get; set; }
    public TicketType? TicketType { get; set; }
    public long? OrganizationId { get; set; }
    public string? OrganizationName { get; set; }
    public int ResponseMinutes { get; set; }
    public int ResolutionMinutes { get; set; }
    public bool UseBusinessHours { get; set; }
    public bool IsActive { get; set; }
}

public class SlaPolicyWriteRequest
{
    public string Name { get; set; } = "";
    public TicketPriority Priority { get; set; }
    public TicketType? TicketType { get; set; }
    public long? OrganizationId { get; set; }
    public int ResponseMinutes { get; set; }
    public int ResolutionMinutes { get; set; }
    public bool UseBusinessHours { get; set; }
    public bool IsActive { get; set; } = true;
}

public class BusinessHourDto
{
    public DayOfWeek DayOfWeek { get; set; }
    public string StartTime { get; set; } = "08:00";
    public string EndTime { get; set; } = "17:00";
    public bool IsWorkingDay { get; set; }
}

public class ArticleDto
{
    public long Id { get; set; }
    public string Title { get; set; } = "";
    public string? Category { get; set; }
    public long? ModuleId { get; set; }
    public string? ModuleNameEn { get; set; }
    public string? ModuleNameAr { get; set; }
    public string ProblemDescription { get; set; } = "";
    public string ResolutionSteps { get; set; } = "";
    public ArticleStatus Status { get; set; }
    public string Language { get; set; } = "en";
    public string AuthorName { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
}

public class ArticleWriteRequest
{
    public string Title { get; set; } = "";
    public string? Category { get; set; }
    public long? ModuleId { get; set; }
    public string ProblemDescription { get; set; } = "";
    public string ResolutionSteps { get; set; } = "";
    public ArticleStatus Status { get; set; }
    public string Language { get; set; } = "en";
}

public class AuditDto
{
    public long Id { get; set; }
    public string? ActorName { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string? EntityId { get; set; }
    public long? OrganizationId { get; set; }
    public string? Details { get; set; }
    public string? IpAddress { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class NotificationDto
{
    public long Id { get; set; }
    public string Type { get; set; } = "";
    public long? TicketId { get; set; }
    public string? TicketReference { get; set; }
    public string? ActorName { get; set; }
    public string? Extra { get; set; }
    public bool IsRead { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class ModuleDto
{
    public long Id { get; set; }
    public string Code { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string NameAr { get; set; } = "";
}

public class PermissionMatrixDto
{
    public List<string> Roles { get; set; } = [];
    public List<PermissionRowDto> Permissions { get; set; } = [];
}

public class PermissionRowDto
{
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
    public List<string> Roles { get; set; } = [];
}

public class SlaMonitorDto
{
    public List<TicketListItemDto> Breached { get; set; } = [];
    public List<TicketListItemDto> Warning { get; set; } = [];
    public List<TicketListItemDto> Paused { get; set; } = [];
}
