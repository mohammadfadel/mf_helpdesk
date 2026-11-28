using HelpDesk.Api.Contracts;
using HelpDesk.Api.Data;
using HelpDesk.Api.Domain;
using HelpDesk.Api.Models;
using HelpDesk.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Api.Services;

public class AccountService(AppDbContext db, ActorContextFactory actors, PasswordService passwords, AuditService audit, SettingsService settings)
{
    public async Task<UserAccount> LoginAsync(string email, string password, CancellationToken ct)
    {
        var normalized = (email ?? "").Trim().ToLowerInvariant();
        var user = await db.Users.Include(u => u.Organization).FirstOrDefaultAsync(u => u.Email == normalized, ct);
        if (user == null)
        {
            audit.Add((long?)null, "LoginFailed", "User", null, null, new { email = normalized });
            await db.SaveChangesAsync(ct);
            throw AppException.Unauthorized("Invalid email or password.");
        }

        if (user.LockoutEnd != null && user.LockoutEnd > DateTimeOffset.UtcNow)
            throw AppException.Unauthorized("Too many sign-in attempts. Try again in a few minutes.");
        if (!user.IsActive || user.Organization is { IsActive: false })
            throw AppException.Forbidden("This account is inactive.");
        if (!passwords.Verify(user, password))
        {
            user.FailedLoginCount++;
            if (user.FailedLoginCount >= 5)
            {
                user.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(15);
                user.FailedLoginCount = 0;
            }
            audit.Add((long?)null, "LoginFailed", "User", user.Id.ToString(), user.OrganizationId);
            await db.SaveChangesAsync(ct);
            throw AppException.Unauthorized("Invalid email or password.");
        }

        user.FailedLoginCount = 0;
        user.LockoutEnd = null;
        user.LastLoginAt = DateTimeOffset.UtcNow;
        audit.Add(user.Id, "LoginSucceeded", "User", user.Id.ToString(), user.OrganizationId);
        await db.SaveChangesAsync(ct);
        return user;
    }

    public async Task<MeDto> MeAsync(CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        return await DescribeAsync(actor.User, actor.Permissions, ct);
    }

    public async Task<MeDto> DescribeAsync(UserAccount user, IReadOnlyCollection<string>? permissions, CancellationToken ct)
    {
        permissions ??= await db.RolePermissions.AsNoTracking()
            .Where(x => x.RoleId == user.Role)
            .Select(x => x.Permission.Code)
            .ToListAsync(ct);
        if (user.Organization == null && user.OrganizationId != null)
            user.Organization = await db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == user.OrganizationId, ct);
        if (user.SupportTeam == null && user.SupportTeamId != null)
            user.SupportTeam = await db.SupportTeams.AsNoTracking().FirstOrDefaultAsync(t => t.Id == user.SupportTeamId, ct);

        var zone = user.Organization?.TimeZone ?? await settings.GetAsync(SettingKeys.DefaultTimeZone, "Asia/Riyadh", ct);
        var portal = await settings.GetAsync(SettingKeys.PortalName, "HIS Support", ct);
        return new MeDto
        {
            Id = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Phone = user.Phone,
            Role = user.Role.ToString(),
            PreferredLanguage = user.PreferredLanguage,
            OrganizationId = user.OrganizationId,
            OrganizationName = user.Organization?.Name,
            OrganizationCode = user.Organization?.Code,
            OrganizationType = user.Organization?.Type.ToString(),
            TicketVisibility = user.Organization?.TicketVisibility.ToString(),
            TeamId = user.SupportTeamId,
            TeamName = user.SupportTeam?.Name,
            TimeZone = zone,
            PortalName = portal,
            Permissions = permissions.OrderBy(p => p).ToList(),
            Environments = user.OrganizationId == null
                ? []
                : await db.OrganizationEnvironments.AsNoTracking()
                    .Where(e => e.OrganizationId == user.OrganizationId)
                    .Select(e => new EnvironmentDto
                    {
                        Id = e.Id,
                        Name = e.Name,
                        Environment = e.Environment.ToString(),
                        HisVersion = e.HisVersion,
                        IsPrimary = e.IsPrimary
                    }).ToListAsync(ct)
        };
    }

    public async Task<MeDto> UpdateProfileAsync(ProfileUpdateRequest request, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        var user = actor.User;
        user.FullName = TextRules.Clean(request.FullName, 200, true, "Name");
        user.Phone = TextRules.CleanOptional(request.Phone, 40, "Phone");
        var language = (request.PreferredLanguage ?? "en").Trim().ToLowerInvariant();
        if (language is not ("en" or "ar"))
            throw AppException.BadRequest("Language must be English or Arabic.");
        user.PreferredLanguage = language;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        audit.Add(actor, "ProfileUpdated", "User", user.Id.ToString(), user.OrganizationId);
        await db.SaveChangesAsync(ct);
        return await MeAsync(ct);
    }

    public async Task<UserAccount> ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        if (!passwords.Verify(actor.User, currentPassword))
            throw AppException.BadRequest("The current password is incorrect.");
        var error = PasswordRules.Validate(newPassword);
        if (error != null)
            throw AppException.BadRequest(error);
        actor.User.PasswordHash = passwords.Hash(actor.User, newPassword);
        actor.User.SecurityStamp = Guid.NewGuid().ToString("N");
        actor.User.UpdatedAt = DateTimeOffset.UtcNow;
        audit.Add(actor, "PasswordChanged", "User", actor.User.Id.ToString(), actor.User.OrganizationId);
        await db.SaveChangesAsync(ct);
        return actor.User;
    }
}

public class DirectoryService(AppDbContext db, ActorContextFactory actors, PasswordService passwords, AuditService audit, SettingsService settings)
{
    public async Task<List<OrganizationDto>> OrganizationsAsync(CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        IQueryable<Organization> query = db.Organizations.AsNoTracking().Include(o => o.AssignedTeam).Include(o => o.Environments).Include(o => o.ChangeApprovers).ThenInclude(a => a.User);
        if (actor.Has(Permissions.OrgsView) || actor.Has(Permissions.OrgsManage))
        {
            // company-wide
        }
        else if (actor.User.OrganizationId != null)
            query = query.Where(o => o.Id == actor.User.OrganizationId);
        else
            throw AppException.Forbidden();

        var orgs = await query.OrderBy(o => o.Name).ToListAsync(ct);
        var ids = orgs.Select(o => o.Id).ToList();
        var users = await db.Users.AsNoTracking().Where(u => u.OrganizationId != null && ids.Contains(u.OrganizationId.Value)).GroupBy(u => u.OrganizationId).Select(g => new { Id = g.Key, Count = g.Count() }).ToListAsync(ct);
        var open = await db.Tickets.AsNoTracking().Where(t => ids.Contains(t.OrganizationId) && t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed).GroupBy(t => t.OrganizationId).Select(g => new { Id = g.Key, Count = g.Count() }).ToListAsync(ct);
        return orgs.Select(o => MapOrg(o, users.FirstOrDefault(u => u.Id == o.Id)?.Count ?? 0, open.FirstOrDefault(t => t.Id == o.Id)?.Count ?? 0)).ToList();
    }

    public async Task<OrganizationDto> GetOrganizationAsync(long id, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        if (!actor.Has(Permissions.OrgsView) && !actor.Has(Permissions.OrgsManage) && actor.User.OrganizationId != id)
            throw AppException.NotFound();
        var org = await db.Organizations.AsNoTracking().Include(o => o.AssignedTeam).Include(o => o.Environments).Include(o => o.ChangeApprovers).ThenInclude(a => a.User).FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw AppException.NotFound();
        if (!actor.Has(Permissions.OrgsView) && !actor.Has(Permissions.OrgsManage) && actor.User.OrganizationId != org.Id)
            throw AppException.NotFound();
        var users = await db.Users.CountAsync(u => u.OrganizationId == org.Id, ct);
        var open = await db.Tickets.CountAsync(t => t.OrganizationId == org.Id && t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed, ct);
        return MapOrg(org, users, open);
    }

    public async Task<OrganizationDto> SaveOrganizationAsync(long? id, OrganizationWriteRequest request, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.OrgsManage);
        var name = TextRules.Clean(request.Name, 200, true, "Organization name");
        var code = TextRules.Clean(request.Code, 32, true, "Organization code").ToUpperInvariant();
        if (!System.Text.RegularExpressions.Regex.IsMatch(code, "^[A-Z0-9-]{2,12}$"))
            throw AppException.BadRequest("Organization code must be 2-12 letters, numbers, or hyphens.");
        if (!Enum.IsDefined(request.Type))
            throw AppException.BadRequest("Organization type is required.");
        try
        {
            _ = TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(request.TimeZone) ? "Asia/Riyadh" : request.TimeZone);
        }
        catch (Exception)
        {
            throw AppException.BadRequest("Time zone is not recognized.");
        }

        var duplicate = await db.Organizations.AnyAsync(o => o.Code == code && o.Id != (id ?? 0), ct);
        if (duplicate)
            throw AppException.Conflict("An organization with this code already exists.");

        var approverIds = request.ChangeApproverIds.Distinct().ToList();
        var validApprovers = await db.Users.Where(u => approverIds.Contains(u.Id) && u.IsActive && u.OrganizationId == null && (u.Role == UserRole.SupportAgent || u.Role == UserRole.SupportManager || u.Role == UserRole.SystemAdmin)).Select(u => u.Id).ToListAsync(ct);
        if (validApprovers.Count != approverIds.Count)
            throw AppException.BadRequest("Change approvers must be active HIS support users.");

        Organization org;
        if (id == null)
        {
            org = new Organization { CreatedAt = DateTimeOffset.UtcNow };
            db.Organizations.Add(org);
            foreach (var userId in validApprovers)
                org.ChangeApprovers.Add(new OrganizationChangeApprover { UserId = userId });
        }
        else
        {
            org = await db.Organizations.Include(o => o.Environments).Include(o => o.ChangeApprovers).FirstOrDefaultAsync(o => o.Id == id, ct) ?? throw AppException.NotFound();
            db.OrganizationEnvironments.RemoveRange(org.Environments);
            var remove = org.ChangeApprovers.Where(a => !validApprovers.Contains(a.UserId)).ToList();
            db.OrganizationChangeApprovers.RemoveRange(remove);
            foreach (var userId in validApprovers.Where(userId => org.ChangeApprovers.All(a => a.UserId != userId)))
                org.ChangeApprovers.Add(new OrganizationChangeApprover { UserId = userId });
        }

        org.Name = name;
        org.Code = code;
        org.Type = request.Type;
        org.ContactName = TextRules.CleanOptional(request.ContactName, 200, "Contact name");
        org.ContactEmail = TextRules.CleanOptional(request.ContactEmail, 256, "Contact email");
        org.ContactPhone = TextRules.CleanOptional(request.ContactPhone, 40, "Contact phone");
        org.Address = TextRules.CleanOptional(request.Address, 400, "Address");
        org.City = TextRules.CleanOptional(request.City, 120, "City");
        org.IsActive = request.IsActive;
        org.AssignedTeamId = request.AssignedTeamId;
        org.TicketVisibility = request.TicketVisibility;
        org.ContractName = TextRules.CleanOptional(request.ContractName, 200, "Contract");
        org.TimeZone = string.IsNullOrWhiteSpace(request.TimeZone) ? "Asia/Riyadh" : request.TimeZone;
        org.UpdatedAt = DateTimeOffset.UtcNow;
        foreach (var environment in request.Environments)
        {
            org.Environments.Add(new OrganizationEnvironment
            {
                Name = TextRules.Clean(environment.Name, 120, true, "Environment name"),
                Environment = environment.Environment,
                HisVersion = TextRules.CleanOptional(environment.HisVersion, 80, "HIS version"),
                Notes = TextRules.CleanOptional(environment.Notes, 1000, "Notes"),
                IsPrimary = environment.IsPrimary
            });
        }

        audit.Add(actor, id == null ? "OrganizationCreated" : "OrganizationUpdated", "Organization", code, org.Id == 0 ? null : org.Id);
        await db.SaveChangesAsync(ct);
        return await GetOrganizationAsync(org.Id, ct);
    }

    public async Task<List<UserDto>> UsersAsync(long? organizationId, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        IQueryable<UserAccount> query = db.Users.AsNoTracking().Include(u => u.Organization).Include(u => u.SupportTeam);
        if (actor.Has(Permissions.UsersManageAll))
        {
            if (organizationId != null)
                query = query.Where(u => u.OrganizationId == organizationId);
        }
        else if (actor.Has(Permissions.UsersManageOrg))
            query = query.Where(u => u.OrganizationId == actor.User.OrganizationId);
        else if (actor.Has(Permissions.TicketsAssign) || actor.Has(Permissions.TicketsAccept))
            query = query.Where(u => u.Role == UserRole.SupportAgent || u.Role == UserRole.SupportManager);
        else
            throw AppException.Forbidden();

        var users = await query.OrderBy(u => u.FullName).ToListAsync(ct);
        return users.Select(MapUser).ToList();
    }

    public async Task<UserDto> SaveUserAsync(long? id, UserWriteRequest request, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        var hospitalScoped = !actor.Has(Permissions.UsersManageAll);
        if (hospitalScoped)
            actor.Require(Permissions.UsersManageOrg);
        if (!Enum.IsDefined(request.Role))
            throw AppException.BadRequest("Role is required.");
        if (hospitalScoped && request.Role is not (UserRole.HospitalUser or UserRole.HospitalAdmin))
            throw AppException.Forbidden("You can only manage hospital users in your organization.");

        var email = TextRules.Clean(request.Email, 256, true, "Email").ToLowerInvariant();
        if (!email.Contains('@') || email.StartsWith('@') || email.EndsWith('@'))
            throw AppException.BadRequest("Enter a valid email address.");
        var duplicate = await db.Users.AnyAsync(u => u.Email == email && u.Id != (id ?? 0), ct);
        if (duplicate)
            throw AppException.Conflict("A user with this email already exists.");

        UserAccount user;
        if (id == null)
        {
            var passwordError = PasswordRules.Validate(request.Password);
            if (passwordError != null)
                throw AppException.BadRequest(passwordError);
            user = new UserAccount
            {
                CreatedAt = DateTimeOffset.UtcNow,
                SecurityStamp = Guid.NewGuid().ToString("N")
            };
            user.PasswordHash = passwords.Hash(user, request.Password!);
            db.Users.Add(user);
        }
        else
        {
            user = await db.Users.FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw AppException.NotFound();
            if (hospitalScoped && user.OrganizationId != actor.User.OrganizationId)
                throw AppException.NotFound();
            if (user.Id == actor.User.Id && request.Role != user.Role)
                throw AppException.BadRequest("You cannot change your own role.");
            if (!string.IsNullOrWhiteSpace(request.Password))
            {
                var passwordError = PasswordRules.Validate(request.Password);
                if (passwordError != null)
                    throw AppException.BadRequest(passwordError);
                user.PasswordHash = passwords.Hash(user, request.Password);
                user.SecurityStamp = Guid.NewGuid().ToString("N");
                user.FailedLoginCount = 0;
                user.LockoutEnd = null;
            }
        }

        var passwordReset = id != null && !string.IsNullOrWhiteSpace(request.Password);

        if (user.Id == actor.User.Id && !request.IsActive)
            throw AppException.BadRequest("You cannot deactivate your own account.");

        user.FullName = TextRules.Clean(request.FullName, 200, true, "Name");
        user.Email = email;
        user.Phone = TextRules.CleanOptional(request.Phone, 40, "Phone");
        user.Role = request.Role;
        user.PreferredLanguage = request.PreferredLanguage?.ToLowerInvariant() is "ar" ? "ar" : "en";
        user.IsActive = request.IsActive;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        if (request.Role is UserRole.HospitalUser or UserRole.HospitalAdmin)
        {
            var orgId = hospitalScoped ? actor.User.OrganizationId : request.OrganizationId;
            if (orgId == null || !await db.Organizations.AnyAsync(o => o.Id == orgId, ct))
                throw AppException.BadRequest("Select the user's organization.");
            user.OrganizationId = orgId;
            user.SupportTeamId = null;
        }
        else
        {
            user.OrganizationId = null;
            user.SupportTeamId = request.SupportTeamId;
        }

        if (id != null && (!user.IsActive || user.OrganizationId != null || user.Role is not (UserRole.SupportAgent or UserRole.SupportManager or UserRole.SystemAdmin)))
        {
            var links = await db.OrganizationChangeApprovers.Where(a => a.UserId == user.Id).ToListAsync(ct);
            db.OrganizationChangeApprovers.RemoveRange(links);
        }

        audit.Add(actor, id == null ? "UserCreated" : "UserUpdated", "User", email, user.OrganizationId, new { user.Role, user.IsActive });
        if (passwordReset)
            audit.Add(actor, "PasswordReset", "User", email, user.OrganizationId);
        await db.SaveChangesAsync(ct);
        return MapUser(await db.Users.Include(u => u.Organization).Include(u => u.SupportTeam).FirstAsync(u => u.Id == user.Id, ct));
    }

    public async Task<List<TeamDto>> TeamsAsync(CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        if (!actor.Has(Permissions.TeamView) && !actor.Has(Permissions.TeamManage))
            throw AppException.Forbidden();
        var teams = await db.SupportTeams.AsNoTracking().Include(t => t.Members).OrderBy(t => t.Name).ToListAsync(ct);
        return teams.Select(MapTeam).ToList();
    }

    public async Task<TeamDto> SaveTeamAsync(long? id, TeamWriteRequest request, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.TeamManage);
        SupportTeam team;
        if (id == null)
        {
            team = new SupportTeam { CreatedAt = DateTimeOffset.UtcNow };
            db.SupportTeams.Add(team);
        }
        else
        {
            team = await db.SupportTeams.FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw AppException.NotFound();
        }

        team.Name = TextRules.Clean(request.Name, 160, true, "Team name");
        team.Description = TextRules.CleanOptional(request.Description, 500, "Description");
        team.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);

        var members = await db.Users.Where(u => request.MemberIds.Contains(u.Id) && u.OrganizationId == null && u.Role != UserRole.SystemAdmin).ToListAsync(ct);
        var previous = await db.Users.Where(u => u.SupportTeamId == team.Id).ToListAsync(ct);
        foreach (var user in previous.Where(u => members.All(m => m.Id != u.Id)))
            user.SupportTeamId = null;
        foreach (var user in members)
            user.SupportTeamId = team.Id;
        audit.Add(actor, id == null ? "TeamCreated" : "TeamUpdated", "SupportTeam", team.Id.ToString(), null, new { team.Name });
        await db.SaveChangesAsync(ct);
        return MapTeam(await db.SupportTeams.Include(t => t.Members).FirstAsync(t => t.Id == team.Id, ct));
    }

    public async Task<List<SlaPolicyDto>> SlaPoliciesAsync(CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        if (!actor.Has(Permissions.SlaView) && !actor.Has(Permissions.SlaManage))
            throw AppException.Forbidden();
        return await db.SlaPolicies.AsNoTracking().Include(p => p.Organization).OrderByDescending(p => p.Priority).Select(p => new SlaPolicyDto
        {
            Id = p.Id,
            Name = p.Name,
            Priority = p.Priority,
            TicketType = p.TicketType,
            OrganizationId = p.OrganizationId,
            OrganizationName = p.Organization != null ? p.Organization.Name : null,
            ResponseMinutes = p.ResponseMinutes,
            ResolutionMinutes = p.ResolutionMinutes,
            UseBusinessHours = p.UseBusinessHours,
            IsActive = p.IsActive
        }).ToListAsync(ct);
    }

    public async Task<SlaPolicyDto> SaveSlaAsync(long? id, SlaPolicyWriteRequest request, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.SlaManage);
        if (request.ResponseMinutes < 1 || request.ResolutionMinutes < 1)
            throw AppException.BadRequest("Response and resolution targets must be at least one minute.");
        SlaPolicy policy;
        if (id == null)
        {
            policy = new SlaPolicy();
            db.SlaPolicies.Add(policy);
        }
        else
            policy = await db.SlaPolicies.FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw AppException.NotFound();

        policy.Name = TextRules.Clean(request.Name, 160, true, "Name");
        policy.Priority = request.Priority;
        policy.TicketType = request.TicketType;
        policy.OrganizationId = request.OrganizationId;
        policy.ResponseMinutes = request.ResponseMinutes;
        policy.ResolutionMinutes = request.ResolutionMinutes;
        policy.UseBusinessHours = request.UseBusinessHours;
        policy.IsActive = request.IsActive;
        audit.Add(actor, "SlaPolicySaved", "SlaPolicy", policy.Name, policy.OrganizationId);
        await db.SaveChangesAsync(ct);
        return (await SlaPoliciesAsync(ct)).First(p => p.Id == policy.Id);
    }

    public async Task<List<BusinessHourDto>> BusinessHoursAsync(CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        if (!actor.Has(Permissions.SlaView) && !actor.Has(Permissions.SlaManage))
            throw AppException.Forbidden();
        return await db.BusinessHours.AsNoTracking().OrderBy(h => h.DayOfWeek).Select(h => new BusinessHourDto
        {
            DayOfWeek = h.DayOfWeek,
            StartTime = h.StartTime.ToString("HH:mm"),
            EndTime = h.EndTime.ToString("HH:mm"),
            IsWorkingDay = h.IsWorkingDay
        }).ToListAsync(ct);
    }

    public async Task<List<BusinessHourDto>> SaveBusinessHoursAsync(List<BusinessHourDto> hours, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.SlaManage);
        if (hours.Count != 7 || hours.Select(h => h.DayOfWeek).Distinct().Count() != 7)
            throw AppException.BadRequest("Provide all seven days.");
        var existing = await db.BusinessHours.ToListAsync(ct);
        db.BusinessHours.RemoveRange(existing);
        foreach (var hour in hours)
        {
            if (!TimeOnly.TryParse(hour.StartTime, out var start) || !TimeOnly.TryParse(hour.EndTime, out var end))
                throw AppException.BadRequest("Use HH:mm for business hours.");
            if (hour.IsWorkingDay && end <= start)
                throw AppException.BadRequest("Working days need an end time after the start time.");
            db.BusinessHours.Add(new BusinessHour { DayOfWeek = hour.DayOfWeek, StartTime = start, EndTime = end, IsWorkingDay = hour.IsWorkingDay });
        }
        audit.Add(actor, "BusinessHoursUpdated", "BusinessHour", null, null);
        await db.SaveChangesAsync(ct);
        return await BusinessHoursAsync(ct);
    }

    public async Task<SlaMonitorDto> SlaMonitorAsync(CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        if (!actor.Has(Permissions.SlaView) && !actor.Has(Permissions.SlaManage))
            throw AppException.Forbidden();
        var now = DateTimeOffset.UtcNow;
        var warning = await settings.GetIntAsync(SettingKeys.SlaWarningMinutes, 30, ct);
        var query = TicketQueries.Scope(db.Tickets.AsNoTracking().Include(t => t.Module).Include(t => t.Organization).Include(t => t.Requester).Include(t => t.AssignedAgent).Include(t => t.AssignedTeam), actor.User);
        var breached = await query.Overdue(now).OrderBy(t => t.SlaResolutionDueAt).Take(50).ToListAsync(ct);
        var warnings = await query.Approaching(now, now.AddMinutes(warning)).OrderBy(t => t.SlaResponseDueAt).Take(50).ToListAsync(ct);
        var paused = await query.Where(t => t.SlaPausedAt != null && t.Status != TicketStatus.Resolved && t.Status != TicketStatus.Closed).OrderBy(t => t.SlaPausedAt).Take(50).ToListAsync(ct);
        return new SlaMonitorDto
        {
            Breached = breached.Select(t => TicketService.ToListItem(t, now, warning)).ToList(),
            Warning = warnings.Select(t => TicketService.ToListItem(t, now, warning)).ToList(),
            Paused = paused.Select(t => TicketService.ToListItem(t, now, warning)).ToList()
        };
    }

    public async Task<List<ArticleDto>> ArticlesAsync(string? q, long? moduleId, string? language, bool manage, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        var canManage = actor.Has(Permissions.KbManage);
        if (!canManage && !actor.Has(Permissions.KbView))
            throw AppException.Forbidden();
        var query = db.KnowledgeArticles.AsNoTracking().Include(a => a.Module).Include(a => a.Author).AsQueryable();
        if (!canManage || !manage)
            query = query.Where(a => a.Status == ArticleStatus.Published);
        if (moduleId != null)
            query = query.Where(a => a.ModuleId == moduleId);
        if (!string.IsNullOrWhiteSpace(language))
            query = query.Where(a => a.Language == language);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(a => a.Title.Contains(term) || a.ProblemDescription.Contains(term) || (a.Category != null && a.Category.Contains(term)));
        }
        var articles = await query.OrderByDescending(a => a.UpdatedAt).Take(100).ToListAsync(ct);
        return articles.Select(MapArticle).ToList();
    }

    public async Task<ArticleDto> GetArticleAsync(long id, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        var article = await db.KnowledgeArticles.AsNoTracking().Include(a => a.Module).Include(a => a.Author).FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw AppException.NotFound();
        if (article.Status != ArticleStatus.Published && !actor.Has(Permissions.KbManage))
            throw AppException.NotFound();
        if (!actor.Has(Permissions.KbView) && !actor.Has(Permissions.KbManage))
            throw AppException.Forbidden();
        return MapArticle(article);
    }

    public async Task<ArticleDto> SaveArticleAsync(long? id, ArticleWriteRequest request, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.KbManage);
        KnowledgeArticle article;
        if (id == null)
        {
            article = new KnowledgeArticle { AuthorId = actor.User.Id, CreatedAt = DateTimeOffset.UtcNow };
            db.KnowledgeArticles.Add(article);
        }
        else
            article = await db.KnowledgeArticles.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw AppException.NotFound();

        article.Title = TextRules.Clean(request.Title, 220, true, "Title");
        article.Category = TextRules.CleanOptional(request.Category, 120, "Category");
        article.ModuleId = request.ModuleId;
        article.ProblemDescription = TextRules.Clean(request.ProblemDescription, 8000, true, "Problem");
        article.ResolutionSteps = TextRules.Clean(request.ResolutionSteps, 8000, true, "Resolution");
        article.Language = request.Language?.ToLowerInvariant() == "ar" ? "ar" : "en";
        article.Status = request.Status;
        article.UpdatedAt = DateTimeOffset.UtcNow;
        article.PublishedAt = request.Status == ArticleStatus.Published ? article.PublishedAt ?? DateTimeOffset.UtcNow : null;
        audit.Add(actor, id == null ? "ArticleCreated" : "ArticleUpdated", "KnowledgeArticle", article.Title, null, new { article.Status });
        await db.SaveChangesAsync(ct);
        return await GetArticleAsync(article.Id, ct);
    }

    public async Task<PagedResult<AuditDto>> AuditAsync(string? q, int page, int pageSize, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.AuditView);
        page = page < 1 ? 1 : page;
        pageSize = pageSize is < 1 or > 100 ? 30 : pageSize;
        var query = db.AuditLogs.AsNoTracking().Include(a => a.Actor).AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(a => a.Action.Contains(term) || a.EntityType.Contains(term) || (a.Actor != null && a.Actor.FullName.Contains(term)) || (a.EntityId != null && a.EntityId.Contains(term)));
        }
        var total = await query.CountAsync(ct);
        var items = await query.OrderByDescending(a => a.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return new PagedResult<AuditDto>
        {
            Page = page,
            PageSize = pageSize,
            TotalCount = total,
            Items = items.Select(a => new AuditDto
            {
                Id = a.Id,
                ActorName = a.Actor?.FullName,
                Action = a.Action,
                EntityType = a.EntityType,
                EntityId = a.EntityId,
                OrganizationId = a.OrganizationId,
                Details = a.Details,
                IpAddress = a.IpAddress,
                CreatedAt = a.CreatedAt
            }).ToList()
        };
    }

    public async Task<Dictionary<string, string>> SettingsAsync(CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.SettingsManage);
        return await settings.GetAllAsync(ct);
    }

    public async Task<Dictionary<string, string>> SaveSettingsAsync(Dictionary<string, string> values, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.SettingsManage);
        var allowed = new HashSet<string>
        {
            SettingKeys.PortalName, SettingKeys.DefaultTimeZone, SettingKeys.ReopenWindowDays,
            SettingKeys.MaxAttachmentMb, SettingKeys.SlaWarningMinutes, SettingKeys.AttachmentRetentionDays,
            SettingKeys.AuditRetentionDays, SettingKeys.AllowHospitalReopen
        };
        foreach (var pair in values)
        {
            if (!allowed.Contains(pair.Key))
                continue;
            var current = await db.AppSettings.FirstOrDefaultAsync(s => s.Key == pair.Key, ct);
            if (current == null)
            {
                current = new AppSetting { Key = pair.Key };
                db.AppSettings.Add(current);
            }
            current.Value = TextRules.Clean(pair.Value, 200, true, pair.Key);
            current.UpdatedAt = DateTimeOffset.UtcNow;
            current.UpdatedById = actor.User.Id;
        }
        audit.Add(actor, "SettingsUpdated", "AppSetting", null, null, new { keys = values.Keys.Where(allowed.Contains).ToArray() });
        await db.SaveChangesAsync(ct);
        return await settings.GetAllAsync(ct);
    }

    public async Task<PermissionMatrixDto> PermissionsAsync(CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.SettingsManage);
        var rows = await db.Permissions.AsNoTracking().Include(p => p.Roles).OrderBy(p => p.Code).ToListAsync(ct);
        return new PermissionMatrixDto
        {
            Roles = Enum.GetNames<UserRole>().ToList(),
            Permissions = rows.Select(p => new PermissionRowDto
            {
                Code = p.Code,
                Description = p.Description,
                Roles = p.Roles.Select(r => r.RoleId.ToString()).ToList()
            }).ToList()
        };
    }

    public async Task<PermissionMatrixDto> SavePermissionsAsync(List<PermissionRowDto> rows, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        actor.Require(Permissions.SettingsManage);
        var keepsSettings = rows.Any(r => r.Code == Permissions.SettingsManage && r.Roles.Contains(UserRole.SystemAdmin.ToString()));
        if (!keepsSettings)
            throw AppException.BadRequest("System administrators must keep settings access.");

        var permissions = await db.Permissions.ToListAsync(ct);
        var links = await db.RolePermissions.ToListAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.RolePermissions.RemoveRange(links);
        await db.SaveChangesAsync(ct);
        foreach (var row in rows)
        {
            var permission = permissions.FirstOrDefault(p => p.Code == row.Code);
            if (permission == null)
                continue;
            foreach (var roleName in row.Roles.Distinct())
            {
                if (!Enum.TryParse<UserRole>(roleName, out var role))
                    continue;
                db.RolePermissions.Add(new RolePermission { RoleId = role, PermissionId = permission.Id });
            }
        }
        audit.Add(actor, "PermissionsUpdated", "RolePermission", null, null);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await PermissionsAsync(ct);
    }

    public async Task<List<ModuleDto>> ModulesAsync(CancellationToken ct) =>
        await db.HisModules.AsNoTracking().Where(m => m.IsActive).OrderBy(m => m.SortOrder).Select(m => new ModuleDto
        {
            Id = m.Id,
            Code = m.Code,
            NameEn = m.NameEn,
            NameAr = m.NameAr
        }).ToListAsync(ct);

    public async Task<NotificationList> NotificationsAsync(CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        var items = await db.Notifications.AsNoTracking()
            .Where(n => n.UserId == actor.User.Id)
            .OrderByDescending(n => n.CreatedAt)
            .Take(40)
            .Select(n => new NotificationDto
            {
                Id = n.Id,
                Type = n.Type,
                TicketId = n.TicketId,
                TicketReference = n.TicketReference,
                ActorName = n.ActorName,
                Extra = n.Extra,
                IsRead = n.IsRead,
                CreatedAt = n.CreatedAt
            }).ToListAsync(ct);
        var unread = await db.Notifications.CountAsync(n => n.UserId == actor.User.Id && !n.IsRead, ct);
        return new NotificationList(items, unread);
    }

    public async Task MarkReadAsync(long? id, CancellationToken ct)
    {
        var actor = await actors.GetAsync(ct);
        var query = db.Notifications.Where(n => n.UserId == actor.User.Id && !n.IsRead);
        if (id != null)
            query = query.Where(n => n.Id == id);
        await query.ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);
    }

    private static OrganizationDto MapOrg(Organization org, int users, int open) => new()
    {
        Id = org.Id,
        Name = org.Name,
        Code = org.Code,
        Type = org.Type,
        ContactName = org.ContactName,
        ContactEmail = org.ContactEmail,
        ContactPhone = org.ContactPhone,
        Address = org.Address,
        City = org.City,
        IsActive = org.IsActive,
        AssignedTeamId = org.AssignedTeamId,
        AssignedTeamName = org.AssignedTeam?.Name,
        TicketVisibility = org.TicketVisibility,
        ContractName = org.ContractName,
        TimeZone = org.TimeZone,
        UserCount = users,
        OpenTickets = open,
        Environments = org.Environments.Select(e => new EnvironmentDto
        {
            Id = e.Id,
            Name = e.Name,
            Environment = e.Environment.ToString(),
            HisVersion = e.HisVersion,
            IsPrimary = e.IsPrimary
        }).ToList(),
        ChangeApprovers = org.ChangeApprovers.Select(a => new ChangeApproverDto
        {
            Id = a.UserId,
            FullName = a.User.FullName,
            Email = a.User.Email
        }).OrderBy(a => a.FullName).ToList()
    };

    private static UserDto MapUser(UserAccount user) => new()
    {
        Id = user.Id,
        FullName = user.FullName,
        Email = user.Email,
        Phone = user.Phone,
        Role = user.Role,
        OrganizationId = user.OrganizationId,
        OrganizationName = user.Organization?.Name,
        SupportTeamId = user.SupportTeamId,
        SupportTeamName = user.SupportTeam?.Name,
        PreferredLanguage = user.PreferredLanguage,
        IsActive = user.IsActive,
        LastLoginAt = user.LastLoginAt
    };

    private static TeamDto MapTeam(SupportTeam team) => new()
    {
        Id = team.Id,
        Name = team.Name,
        Description = team.Description,
        IsActive = team.IsActive,
        Members = team.Members.OrderBy(m => m.FullName).Select(MapUser).ToList()
    };

    private static ArticleDto MapArticle(KnowledgeArticle article) => new()
    {
        Id = article.Id,
        Title = article.Title,
        Category = article.Category,
        ModuleId = article.ModuleId,
        ModuleNameEn = article.Module?.NameEn,
        ModuleNameAr = article.Module?.NameAr,
        ProblemDescription = article.ProblemDescription,
        ResolutionSteps = article.ResolutionSteps,
        Status = article.Status,
        Language = article.Language,
        AuthorName = article.Author.FullName,
        CreatedAt = article.CreatedAt,
        UpdatedAt = article.UpdatedAt,
        PublishedAt = article.PublishedAt
    };
}

public record NotificationList(List<NotificationDto> Items, int Unread);
