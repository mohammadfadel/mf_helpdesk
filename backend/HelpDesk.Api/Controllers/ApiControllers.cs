using System.Text.Json;
using HelpDesk.Api.Contracts;
using HelpDesk.Api.Domain;
using HelpDesk.Api.Models;
using HelpDesk.Api.Security;
using HelpDesk.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HelpDesk.Api.Controllers;

[ApiController]
[Authorize]
public class AuthController(AccountService accounts, TokenService tokens, IConfiguration configuration) : ControllerBase
{
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    [HttpPost("api/auth/login")]
    public async Task<ActionResult<MeDto>> Login(LoginRequest request, CancellationToken ct)
    {
        var user = await accounts.LoginAsync(request.Email, request.Password, ct);
        WriteCookie(user);
        return await accounts.DescribeAsync(user, null, ct);
    }

    [HttpPost("api/auth/logout")]
    public IActionResult Logout()
    {
        Response.Cookies.Delete(TokenService.CookieName, new CookieOptions
        {
            Path = "/",
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax
        });
        return NoContent();
    }

    [HttpGet("api/auth/me")]
    public async Task<ActionResult<MeDto>> Me(CancellationToken ct) => await accounts.MeAsync(ct);

    [HttpPut("api/auth/me")]
    public async Task<ActionResult<MeDto>> Update(ProfileUpdateRequest request, CancellationToken ct) =>
        await accounts.UpdateProfileAsync(request, ct);

    [HttpPost("api/auth/password")]
    public async Task<IActionResult> Password(PasswordChangeRequest request, CancellationToken ct)
    {
        var user = await accounts.ChangePasswordAsync(request.CurrentPassword, request.NewPassword, ct);
        WriteCookie(user);
        return NoContent();
    }

    private void WriteCookie(Models.UserAccount user)
    {
        Response.Cookies.Append(TokenService.CookieName, tokens.Create(user), new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            IsEssential = true,
            Expires = DateTimeOffset.UtcNow.AddMinutes(configuration.GetValue("Jwt:ExpiresMinutes", 480))
        });
    }
}

[ApiController]
[Authorize]
public class TicketsController(TicketService tickets) : ControllerBase
{
    [HttpGet("api/tickets")]
    public async Task<ActionResult<PagedResult<TicketListItemDto>>> List(
        [FromQuery] string? q, [FromQuery] string? scope, [FromQuery] long? organizationId, [FromQuery] long? agentId,
        [FromQuery] long? teamId, [FromQuery] TicketPriority? priority, [FromQuery] TicketStatus? status,
        [FromQuery] TicketType? type, [FromQuery] long? moduleId, [FromQuery] DateTimeOffset? createdFrom,
        [FromQuery] DateTimeOffset? createdTo, [FromQuery] DateTimeOffset? updatedFrom, [FromQuery] DateTimeOffset? updatedTo,
        [FromQuery] string? sla, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] string? sort = "updatedAt", [FromQuery] string? direction = "desc", CancellationToken ct = default) =>
        await tickets.ListAsync(q, scope, organizationId, agentId, teamId, priority, status, type, moduleId, createdFrom, createdTo, updatedFrom, updatedTo, sla, page, pageSize, sort, direction, ct);

    [HttpGet("api/tickets/{id:long}")]
    public async Task<ActionResult<TicketDetailDto>> Get(long id, CancellationToken ct) => await tickets.GetAsync(id, ct);

    [EnableRateLimiting("sensitive")]
    [RequestSizeLimit(30_000_000)]
    [HttpPost("api/tickets")]
    public async Task<ActionResult<TicketDetailDto>> Create(CancellationToken ct)
    {
        var (request, files) = await ReadTicketAsync(ct);
        var created = await tickets.CreateAsync(request, files, ct);
        return Created($"/api/tickets/{created.Id}", created);
    }

    [RequestSizeLimit(30_000_000)]
    [HttpPost("api/tickets/{id:long}/replies")]
    public async Task<ActionResult<TicketDetailDto>> Reply(long id, CancellationToken ct)
    {
        var (body, files) = await ReadMessageAsync(ct);
        return await tickets.ReplyAsync(id, body, files, ct);
    }

    [RequestSizeLimit(30_000_000)]
    [HttpPost("api/tickets/{id:long}/notes")]
    public async Task<ActionResult<TicketDetailDto>> Note(long id, CancellationToken ct)
    {
        var (body, files) = await ReadMessageAsync(ct);
        return await tickets.AddNoteAsync(id, body, files, ct);
    }

    [HttpPost("api/tickets/{id:long}/assign")]
    public async Task<ActionResult<TicketDetailDto>> Assign(long id, AssignRequest request, CancellationToken ct) =>
        await tickets.AssignAsync(id, request.AgentId, request.Reason, ct);

    [HttpPost("api/tickets/{id:long}/priority")]
    public async Task<ActionResult<TicketDetailDto>> Priority(long id, PriorityRequest request, CancellationToken ct) =>
        await tickets.ChangePriorityAsync(id, request.Priority, request.Reason, ct);

    [HttpPost("api/tickets/{id:long}/type")]
    public async Task<ActionResult<TicketDetailDto>> Type(long id, TypeRequest request, CancellationToken ct) =>
        await tickets.ChangeTypeAsync(id, request.Type, request.Reason, ct);

    [HttpPost("api/tickets/{id:long}/approve")]
    public async Task<ActionResult<TicketDetailDto>> Approve(long id, ReasonRequest request, CancellationToken ct) =>
        await tickets.ApproveChangeAsync(id, request.Reason, ct);

    [HttpPost("api/tickets/{id:long}/status")]
    public async Task<ActionResult<TicketDetailDto>> Status(long id, StatusRequest request, CancellationToken ct) =>
        await tickets.ChangeStatusAsync(id, request, ct);

    [HttpPost("api/tickets/{id:long}/request-info")]
    public async Task<ActionResult<TicketDetailDto>> RequestInfo(long id, MessageRequest request, CancellationToken ct) =>
        await tickets.RequestInfoAsync(id, request.Body, ct);

    [HttpPost("api/tickets/{id:long}/escalate")]
    public async Task<ActionResult<TicketDetailDto>> Escalate(long id, ReasonRequest request, CancellationToken ct) =>
        await tickets.EscalateAsync(id, request.Reason ?? "", ct);

    [HttpPost("api/tickets/{id:long}/resolve")]
    public async Task<ActionResult<TicketDetailDto>> Resolve(long id, ResolveRequest request, CancellationToken ct) =>
        await tickets.ResolveAsync(id, request, ct);

    [HttpPost("api/tickets/{id:long}/rate")]
    public async Task<ActionResult<TicketDetailDto>> Rate(long id, RateRequest request, CancellationToken ct) =>
        await tickets.RateAsync(id, request.Rating, request.Comment, ct);

    [HttpPut("api/tickets/{id:long}/followers")]
    public async Task<ActionResult<TicketDetailDto>> Followers(long id, FollowersRequest request, CancellationToken ct) =>
        await tickets.SetFollowersAsync(id, request.UserIds, ct);

    private async Task<(CreateTicketRequest Request, List<IncomingFile> Files)> ReadTicketAsync(CancellationToken ct)
    {
        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync(ct);
            var payload = form["data"].ToString();
            var request = JsonSerializer.Deserialize<CreateTicketRequest>(payload, ApiJson.Options) ?? throw AppException.BadRequest("Ticket details are required.");
            return (request, await ReadFilesAsync(form, ct));
        }

        var body = await JsonSerializer.DeserializeAsync<CreateTicketRequest>(Request.Body, ApiJson.Options, ct);
        return (body ?? throw AppException.BadRequest("Ticket details are required."), []);
    }

    private async Task<(string Body, List<IncomingFile> Files)> ReadMessageAsync(CancellationToken ct)
    {
        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync(ct);
            var body = form["body"].ToString();
            if (string.IsNullOrWhiteSpace(body) && form["data"].Count > 0)
            {
                var message = JsonSerializer.Deserialize<MessageRequest>(form["data"].ToString(), ApiJson.Options);
                body = message?.Body ?? body;
            }
            return (body, await ReadFilesAsync(form, ct));
        }

        var payload = await JsonSerializer.DeserializeAsync<MessageRequest>(Request.Body, ApiJson.Options, ct);
        return (payload?.Body ?? "", []);
    }

    private static async Task<List<IncomingFile>> ReadFilesAsync(IFormCollection form, CancellationToken ct)
    {
        var files = new List<IncomingFile>();
        foreach (var file in form.Files)
        {
            using var memory = new MemoryStream();
            await file.CopyToAsync(memory, ct);
            files.Add(new IncomingFile(file.FileName, memory.ToArray()));
        }
        return files;
    }
}

[ApiController]
[Authorize]
public class AttachmentsController(TicketService tickets) : ControllerBase
{
    [HttpGet("api/attachments/{id:long}")]
    public async Task<IActionResult> Download(long id, CancellationToken ct)
    {
        var (attachment, path) = await tickets.OpenAttachmentAsync(id, ct);
        if (!System.IO.File.Exists(path))
            throw AppException.NotFound("The file is no longer available.");
        var stream = System.IO.File.OpenRead(path);
        var inline = attachment.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) || attachment.ContentType == "application/pdf";
        if (inline)
            Response.Headers.ContentDisposition = $"inline; filename=\"{attachment.FileName.Replace("\"", "")}\"";
        return File(stream, attachment.ContentType, inline ? null : attachment.FileName, enableRangeProcessing: true);
    }
}

[ApiController]
[Authorize]
public class DashboardController(InsightService insights) : ControllerBase
{
    [HttpGet("api/dashboard/hospital")]
    public async Task<ActionResult<HospitalDashboardDto>> Hospital(CancellationToken ct) => await insights.HospitalAsync(ct);

    [HttpGet("api/dashboard/support")]
    public async Task<ActionResult<SupportDashboardDto>> Support([FromQuery] long? organizationId, CancellationToken ct) => await insights.SupportAsync(organizationId, ct);
}

[ApiController]
[Authorize]
public class ReportsController(InsightService insights) : ControllerBase
{
    [HttpGet("api/reports")]
    public async Task<ActionResult<ReportDto>> Report([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, [FromQuery] long? organizationId, CancellationToken ct) =>
        await insights.ReportAsync(from, to, organizationId, ct);

    [HttpGet("api/reports/export")]
    public async Task<IActionResult> Export([FromQuery] DateTimeOffset? from, [FromQuery] DateTimeOffset? to, [FromQuery] long? organizationId, CancellationToken ct)
    {
        var csv = await insights.ExportCsvAsync(from, to, organizationId, ct);
        var bytes = System.Text.Encoding.UTF8.GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(csv)).ToArray();
        return File(bytes, "text/csv", $"help-desk-report-{DateTime.UtcNow:yyyy-MM-dd}.csv");
    }
}

[ApiController]
[Authorize]
public class PortalController(DirectoryService directory) : ControllerBase
{
    [HttpGet("api/lookups/modules")]
    public async Task<ActionResult<List<ModuleDto>>> Modules(CancellationToken ct) => await directory.ModulesAsync(ct);

    [HttpGet("api/notifications")]
    public async Task<ActionResult<NotificationList>> Notifications(CancellationToken ct) => await directory.NotificationsAsync(ct);

    [HttpPost("api/notifications/{id:long}/read")]
    public async Task<IActionResult> ReadOne(long id, CancellationToken ct)
    {
        await directory.MarkReadAsync(id, ct);
        return NoContent();
    }

    [HttpPost("api/notifications/read-all")]
    public async Task<IActionResult> ReadAll(CancellationToken ct)
    {
        await directory.MarkReadAsync(null, ct);
        return NoContent();
    }

    [HttpGet("api/organizations")]
    public async Task<ActionResult<List<OrganizationDto>>> Organizations(CancellationToken ct) => await directory.OrganizationsAsync(ct);

    [HttpGet("api/organizations/{id:long}")]
    public async Task<ActionResult<OrganizationDto>> Organization(long id, CancellationToken ct) => await directory.GetOrganizationAsync(id, ct);

    [HttpPost("api/organizations")]
    public async Task<ActionResult<OrganizationDto>> CreateOrganization(OrganizationWriteRequest request, CancellationToken ct) =>
        await directory.SaveOrganizationAsync(null, request, ct);

    [HttpPut("api/organizations/{id:long}")]
    public async Task<ActionResult<OrganizationDto>> UpdateOrganization(long id, OrganizationWriteRequest request, CancellationToken ct) =>
        await directory.SaveOrganizationAsync(id, request, ct);

    [HttpGet("api/users")]
    public async Task<ActionResult<List<UserDto>>> Users([FromQuery] long? organizationId, CancellationToken ct) =>
        await directory.UsersAsync(organizationId, ct);

    [HttpPost("api/users")]
    public async Task<ActionResult<UserDto>> CreateUser(UserWriteRequest request, CancellationToken ct) =>
        await directory.SaveUserAsync(null, request, ct);

    [HttpPut("api/users/{id:long}")]
    public async Task<ActionResult<UserDto>> UpdateUser(long id, UserWriteRequest request, CancellationToken ct) =>
        await directory.SaveUserAsync(id, request, ct);

    [HttpGet("api/teams")]
    public async Task<ActionResult<List<TeamDto>>> Teams(CancellationToken ct) => await directory.TeamsAsync(ct);

    [HttpPost("api/teams")]
    public async Task<ActionResult<TeamDto>> CreateTeam(TeamWriteRequest request, CancellationToken ct) =>
        await directory.SaveTeamAsync(null, request, ct);

    [HttpPut("api/teams/{id:long}")]
    public async Task<ActionResult<TeamDto>> UpdateTeam(long id, TeamWriteRequest request, CancellationToken ct) =>
        await directory.SaveTeamAsync(id, request, ct);

    [HttpGet("api/sla/policies")]
    public async Task<ActionResult<List<SlaPolicyDto>>> Policies(CancellationToken ct) => await directory.SlaPoliciesAsync(ct);

    [HttpPost("api/sla/policies")]
    public async Task<ActionResult<SlaPolicyDto>> CreatePolicy(SlaPolicyWriteRequest request, CancellationToken ct) =>
        await directory.SaveSlaAsync(null, request, ct);

    [HttpPut("api/sla/policies/{id:long}")]
    public async Task<ActionResult<SlaPolicyDto>> UpdatePolicy(long id, SlaPolicyWriteRequest request, CancellationToken ct) =>
        await directory.SaveSlaAsync(id, request, ct);

    [HttpGet("api/sla/hours")]
    public async Task<ActionResult<List<BusinessHourDto>>> Hours(CancellationToken ct) => await directory.BusinessHoursAsync(ct);

    [HttpPut("api/sla/hours")]
    public async Task<ActionResult<List<BusinessHourDto>>> SaveHours(List<BusinessHourDto> hours, CancellationToken ct) =>
        await directory.SaveBusinessHoursAsync(hours, ct);

    [HttpGet("api/sla/monitor")]
    public async Task<ActionResult<SlaMonitorDto>> Monitor(CancellationToken ct) => await directory.SlaMonitorAsync(ct);

    [HttpGet("api/knowledge")]
    public async Task<ActionResult<List<ArticleDto>>> Articles([FromQuery] string? q, [FromQuery] long? moduleId, [FromQuery] string? language, [FromQuery] bool manage = false, CancellationToken ct = default) =>
        await directory.ArticlesAsync(q, moduleId, language, manage, ct);

    [HttpGet("api/knowledge/{id:long}")]
    public async Task<ActionResult<ArticleDto>> Article(long id, CancellationToken ct) => await directory.GetArticleAsync(id, ct);

    [HttpPost("api/knowledge")]
    public async Task<ActionResult<ArticleDto>> CreateArticle(ArticleWriteRequest request, CancellationToken ct) =>
        await directory.SaveArticleAsync(null, request, ct);

    [HttpPut("api/knowledge/{id:long}")]
    public async Task<ActionResult<ArticleDto>> UpdateArticle(long id, ArticleWriteRequest request, CancellationToken ct) =>
        await directory.SaveArticleAsync(id, request, ct);

    [HttpGet("api/audit")]
    public async Task<ActionResult<PagedResult<AuditDto>>> Audit([FromQuery] string? q, [FromQuery] int page = 1, [FromQuery] int pageSize = 30, CancellationToken ct = default) =>
        await directory.AuditAsync(q, page, pageSize, ct);

    [HttpGet("api/settings")]
    public async Task<ActionResult<Dictionary<string, string>>> Settings(CancellationToken ct) => await directory.SettingsAsync(ct);

    [HttpPut("api/settings")]
    public async Task<ActionResult<Dictionary<string, string>>> SaveSettings(Dictionary<string, string> values, CancellationToken ct) =>
        await directory.SaveSettingsAsync(values, ct);

    [HttpGet("api/permissions")]
    public async Task<ActionResult<PermissionMatrixDto>> Permissions(CancellationToken ct) => await directory.PermissionsAsync(ct);

    [HttpPut("api/permissions")]
    public async Task<ActionResult<PermissionMatrixDto>> SavePermissions(List<PermissionRowDto> rows, CancellationToken ct) =>
        await directory.SavePermissionsAsync(rows, ct);
}

[ApiController]
public class HealthController(Data.AppDbContext db) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("api/health")]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var ready = await db.Database.CanConnectAsync(ct);
        return ready ? Ok(new { status = "ok" }) : StatusCode(503, new { status = "unavailable" });
    }
}
