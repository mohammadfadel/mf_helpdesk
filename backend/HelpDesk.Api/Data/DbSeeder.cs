using HelpDesk.Api.Domain;
using HelpDesk.Api.Models;
using HelpDesk.Api.Security;
using Microsoft.EntityFrameworkCore;

namespace HelpDesk.Api.Data;

public class DbSeeder(AppDbContext db, PasswordService passwords, IConfiguration configuration)
{
    public async Task SeedAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        if (!await db.Roles.AnyAsync(ct))
        {
            db.Roles.AddRange(
                new AppRole { Id = UserRole.HospitalUser, Name = "Hospital IT User", Description = "Submits and follows tickets for one organization." },
                new AppRole { Id = UserRole.HospitalAdmin, Name = "Hospital IT Administrator", Description = "Manages users and tickets for one organization." },
                new AppRole { Id = UserRole.SupportAgent, Name = "Support Agent", Description = "Works tickets for the software company." },
                new AppRole { Id = UserRole.SupportManager, Name = "Support Manager", Description = "Assigns work and monitors SLA performance." },
                new AppRole { Id = UserRole.SystemAdmin, Name = "System Administrator", Description = "Manages organizations, security, and portal settings." });
        }

        if (!await db.Permissions.AnyAsync(ct))
        {
            foreach (var code in Permissions.All)
                db.Permissions.Add(new Permission { Code = code, Description = Permissions.Descriptions[code] });
            await db.SaveChangesAsync(ct);
        }

        if (!await db.RolePermissions.AnyAsync(ct))
        {
            var permissionIds = await db.Permissions.ToDictionaryAsync(p => p.Code, p => p.Id, ct);
            foreach (var (role, codes) in Permissions.Defaults)
            {
                foreach (var code in codes)
                    db.RolePermissions.Add(new RolePermission { RoleId = role, PermissionId = permissionIds[code] });
            }
        }

        if (!await db.HisModules.AnyAsync(ct))
        {
            var modules = new (string Code, string En, string Ar)[]
            {
                ("REG", "Registration and Patient Administration", "التسجيل وإدارة المرضى"),
                ("APT", "Appointments and Scheduling", "المواعيد والجدولة"),
                ("OPD", "Outpatient Clinics", "العيادات الخارجية"),
                ("ER", "Emergency", "الطوارئ"),
                ("INP", "Inpatient and Nursing", "التنويم والتمريض"),
                ("LAB", "Laboratory", "المختبر"),
                ("RAD", "Radiology", "الأشعة"),
                ("PHR", "Pharmacy", "الصيدلية"),
                ("BIL", "Billing and Insurance", "الفوترة والتأمين"),
                ("CLM", "Claims and NPHIES", "المطالبات ونفيس"),
                ("HR", "HR and Payroll", "الموارد البشرية والرواتب"),
                ("INV", "Inventory and Purchasing", "المخزون والمشتريات"),
                ("RPT", "Reports and Dashboards", "التقارير ولوحات المعلومات"),
                ("INT", "Integrations and Interfaces", "التكامل والواجهات"),
                ("OTH", "Other", "أخرى")
            };
            for (var i = 0; i < modules.Length; i++)
            {
                db.HisModules.Add(new HisModule
                {
                    Code = modules[i].Code,
                    NameEn = modules[i].En,
                    NameAr = modules[i].Ar,
                    SortOrder = i + 1,
                    IsActive = true
                });
            }
        }

        if (!await db.BusinessHours.AnyAsync(ct))
        {
            foreach (var day in Enum.GetValues<DayOfWeek>())
            {
                var working = day is not (DayOfWeek.Friday or DayOfWeek.Saturday);
                db.BusinessHours.Add(new BusinessHour
                {
                    DayOfWeek = day,
                    StartTime = new TimeOnly(8, 0),
                    EndTime = new TimeOnly(17, 0),
                    IsWorkingDay = working
                });
            }
        }

        if (!await db.AppSettings.AnyAsync(ct))
        {
            foreach (var (key, value) in new Dictionary<string, string>
            {
                ["PortalName"] = "HIS Support",
                ["DefaultTimeZone"] = "Asia/Riyadh",
                ["ReopenWindowDays"] = "7",
                ["MaxAttachmentMb"] = "10",
                ["SlaWarningMinutes"] = "30",
                ["AttachmentRetentionDays"] = "365",
                ["AuditRetentionDays"] = "730",
                ["AllowHospitalReopen"] = "true"
            })
            {
                db.AppSettings.Add(new AppSetting { Key = key, Value = value, UpdatedAt = now });
            }
        }

        if (!await db.SlaPolicies.AnyAsync(ct))
        {
            db.SlaPolicies.AddRange(
                new SlaPolicy { Name = "Critical", Priority = TicketPriority.Critical, ResponseMinutes = 15, ResolutionMinutes = 240, UseBusinessHours = false, IsActive = true },
                new SlaPolicy { Name = "High", Priority = TicketPriority.High, ResponseMinutes = 60, ResolutionMinutes = 480, UseBusinessHours = true, IsActive = true },
                new SlaPolicy { Name = "Medium", Priority = TicketPriority.Medium, ResponseMinutes = 240, ResolutionMinutes = 1440, UseBusinessHours = true, IsActive = true },
                new SlaPolicy { Name = "Low", Priority = TicketPriority.Low, ResponseMinutes = 480, ResolutionMinutes = 2400, UseBusinessHours = true, IsActive = true });
        }

        await db.SaveChangesAsync(ct);

        if (!configuration.GetValue("Seed:DemoData", false))
            return;

        var password = configuration["Seed:Password"];
        if (string.IsNullOrWhiteSpace(password))
            password = "HelpDesk!2026";
        if (PasswordRules.Validate(password) != null)
            throw new InvalidOperationException("Seed:Password does not meet the password policy.");

        if (!await db.SupportTeams.AnyAsync(ct))
        {
            db.SupportTeams.Add(new SupportTeam
            {
                Name = "HIS Product Support",
                Description = "Primary support team for hospital information system incidents and requests.",
                IsActive = true,
                CreatedAt = now
            });
            await db.SaveChangesAsync(ct);
        }

        var team = await db.SupportTeams.FirstAsync(ct);
        if (!await db.Organizations.AnyAsync(ct))
        {
            db.Organizations.AddRange(
                Org("City General Hospital", "CGH", OrganizationType.Hospital, "Riyadh", "Faisal Al Harbi", "it@cityhospital.local", team.Id, now),
                Org("Al Khaleej Clinic", "AKC", OrganizationType.Clinic, "Jeddah", "Huda Saleh", "it@alkhaleej.local", team.Id, now),
                Org("Noor Medical Center", "NMC", OrganizationType.MedicalCenter, "Dammam", "Maha Ibrahim", "it@noor-med.local", team.Id, now),
                Org("Al Amal Dispensary", "AAD", OrganizationType.Dispensary, "Makkah", "Yousef Nasser", "it@alamal.local", team.Id, now));
            await db.SaveChangesAsync(ct);
        }

        if (!await db.Users.AnyAsync(ct))
        {
            var orgs = await db.Organizations.ToDictionaryAsync(o => o.Code, ct);
            db.Users.AddRange(
                Person("System Administrator", "admin@hissupport.local", UserRole.SystemAdmin, null, null, "en", password, now),
                Person("Sara Al Qahtani", "manager@hissupport.local", UserRole.SupportManager, null, team.Id, "en", password, now),
                Person("Layla Hassan", "layla.hassan@hissupport.local", UserRole.SupportAgent, null, team.Id, "en", password, now),
                Person("Omar Saleh", "omar.saleh@hissupport.local", UserRole.SupportAgent, null, team.Id, "ar", password, now),
                Person("Faisal Al Harbi", "it.admin@cityhospital.local", UserRole.HospitalAdmin, orgs["CGH"].Id, null, "en", password, now),
                Person("Noura Ali", "noura.ali@cityhospital.local", UserRole.HospitalUser, orgs["CGH"].Id, null, "ar", password, now),
                Person("Huda Saleh", "it.admin@alkhaleej.local", UserRole.HospitalAdmin, orgs["AKC"].Id, null, "en", password, now),
                Person("Khaled Omar", "khaled.omar@alkhaleej.local", UserRole.HospitalUser, orgs["AKC"].Id, null, "ar", password, now),
                Person("Maha Ibrahim", "it.admin@noor-med.local", UserRole.HospitalAdmin, orgs["NMC"].Id, null, "en", password, now),
                Person("Yousef Nasser", "it.admin@alamal.local", UserRole.HospitalAdmin, orgs["AAD"].Id, null, "ar", password, now));
            await db.SaveChangesAsync(ct);
        }

        if (!await db.OrganizationEnvironments.AnyAsync(ct))
        {
            var orgs = await db.Organizations.ToDictionaryAsync(o => o.Code, ct);
            foreach (var org in orgs.Values)
            {
                db.OrganizationEnvironments.Add(new OrganizationEnvironment
                {
                    OrganizationId = org.Id,
                    Name = "Production",
                    Environment = TicketEnvironment.Production,
                    HisVersion = "HIS 12.4.3",
                    IsPrimary = true
                });
                db.OrganizationEnvironments.Add(new OrganizationEnvironment
                {
                    OrganizationId = org.Id,
                    Name = "Testing",
                    Environment = TicketEnvironment.Testing,
                    HisVersion = "HIS 12.5.0-rc",
                    IsPrimary = false
                });
            }
            await db.SaveChangesAsync(ct);
        }

        var author = await db.Users.FirstOrDefaultAsync(u => u.Email == "manager@hissupport.local", ct);
        if (author != null && !await db.KnowledgeArticles.AnyAsync(ct))
        {
            var modules = await db.HisModules.ToDictionaryAsync(m => m.Code, ct);
            db.KnowledgeArticles.AddRange(
                Article(author.Id, modules["LAB"].Id, "en", ArticleStatus.Published, "Laboratory result does not appear on the patient chart", "Laboratory",
                    "A verified result is visible in Laboratory but not on the inpatient chart.",
                    "1. Confirm the result is verified, not preliminary.\n2. Check the chart refresh time and the encounter number.\n3. Confirm the lab interface acknowledgment succeeded.\n4. If the acknowledgment failed, requeue the result from the interface monitor.", now),
                Article(author.Id, modules["CLM"].Id, "en", ArticleStatus.Published, "NPHIES claim rejected for a missing encounter diagnosis", "Claims",
                    "A claim batch returns a rejection that the principal diagnosis is missing.",
                    "1. Open the encounter coding screen.\n2. Confirm a principal diagnosis is saved before discharge.\n3. Rebuild the claim and submit it again.\n4. Do not include patient identifiers in support screenshots.", now),
                Article(author.Id, modules["PHR"].Id, "en", ArticleStatus.Published, "Pharmacy dispense queue stays in pending", "Pharmacy",
                    "Verified medication orders remain in the dispense queue.",
                    "1. Confirm the order is verified and the stock location is active.\n2. Check that the dispensing user has the pharmacy role.\n3. Retry the queue refresh.\n4. If the item is inactive, ask inventory to reactivate it.", now),
                Article(author.Id, modules["APT"].Id, "ar", ArticleStatus.Published, "تكرار حجز الموعد لنفس المريض", "المواعيد",
                    "يظهر موعدان لنفس المريض في نفس العيادة والوقت.",
                    "1. راجع رقم الملف ورقم الموعد.\n2. ألغِ الحجز المكرر مع سبب الإلغاء.\n3. تأكد أن قالب الجدول لا يسمح بالحجز المتوازي لنفس الطبيب.\n4. لا ترفق بيانات تعريفية للمريض في التذكرة.", now),
                Article(author.Id, modules["INT"].Id, "en", ArticleStatus.Draft, "Interface acknowledgment retry", "Integrations",
                    "Draft guidance for retrying a failed acknowledgment.",
                    "This article is not published.", now));
            await db.SaveChangesAsync(ct);
        }

        if (await db.Tickets.AnyAsync(ct))
            return;

        var users = await db.Users.ToDictionaryAsync(u => u.Email, ct);
        var orgsByCode = await db.Organizations.ToDictionaryAsync(o => o.Code, ct);
        var moduleIds = await db.HisModules.ToDictionaryAsync(m => m.Code, m => m.Id, ct);
        if (!users.ContainsKey("noura.ali@cityhospital.local"))
            return;

        var year = now.Year;
        var tickets = new List<Ticket>
        {
            Ticket(1, orgsByCode["CGH"], users["noura.ali@cityhospital.local"], null, team, moduleIds["LAB"], TicketType.Incident, TicketPriority.Critical, TicketStatus.New,
                "Laboratory results are not reaching the inpatient chart", "Clinicians cannot see verified results during rounds.", 40, "Inpatient wards",
                "Open a verified CBC result, then open the same encounter chart. The result is absent.", "The verified result appears on the chart.", "The chart shows no new result.", "Interface acknowledgment timeout",
                now.AddHours(-2), now.AddMinutes(-105), now.AddHours(2), true, false),
            Ticket(2, orgsByCode["CGH"], users["it.admin@cityhospital.local"], users["layla.hassan@hissupport.local"], team, moduleIds["PHR"], TicketType.ServiceRequest, TicketPriority.High, TicketStatus.InProgress,
                "Add a ward stock location for the surgical pharmacy", "Medication administration is delayed for surgical inpatients.", 12, "Surgical ward",
                null, null, null, null,
                now.AddHours(-6), now.AddHours(6), now.AddHours(10), false, false, now.AddHours(-5).AddMinutes(-40)),
            Ticket(3, orgsByCode["CGH"], users["noura.ali@cityhospital.local"], users["omar.saleh@hissupport.local"], team, moduleIds["BIL"], TicketType.Incident, TicketPriority.Medium, TicketStatus.WaitingForCustomer,
                "Insurance eligibility check returns an empty response", "Billing cannot confirm coverage at registration.", 8, "Registration",
                "Search an eligible policy and run eligibility.", "The payer response is stored on the visit.", "The response panel stays empty.", "No payload returned",
                now.AddDays(-1), now.AddHours(8), now.AddDays(2), false, false, now.AddHours(-20), now.AddHours(-3)),
            Ticket(4, orgsByCode["AKC"], users["khaled.omar@alkhaleej.local"], users["layla.hassan@hissupport.local"], team, moduleIds["INT"], TicketType.IntegrationIssue, TicketPriority.High, TicketStatus.Resolved,
                "Appointment interface duplicates bookings", "Patients receive two SMS reminders for one visit.", 25, "Call center",
                "Book from the clinic schedule after the interface has already created the visit.", "One appointment is created.", "Two appointments are created.", "Duplicate message id",
                now.AddDays(-4), now.AddDays(-4).AddHours(2), now.AddDays(-3), false, false, now.AddDays(-4).AddMinutes(30), null, now.AddDays(-1)),
            Ticket(5, orgsByCode["NMC"], users["it.admin@noor-med.local"], null, team, moduleIds["RAD"], TicketType.Incident, TicketPriority.Low, TicketStatus.Open,
                "Radiology worklist is slow to refresh", "Technologists wait before the next study appears.", 6, "Radiology",
                "Complete a study and wait for the worklist.", "The worklist refreshes within a few seconds.", "The refresh takes several minutes.", null,
                now.AddDays(-2), now.AddDays(-1), now.AddDays(3), false, false, now.AddDays(-2).AddHours(2)),
            Ticket(6, orgsByCode["CGH"], users["it.admin@cityhospital.local"], users["layla.hassan@hissupport.local"], team, moduleIds["ER"], TicketType.Incident, TicketPriority.Critical, TicketStatus.Escalated,
                "Emergency tracking board does not update bed status", "The board shows occupied beds as available.", 18, "Emergency",
                "Discharge an ER patient and watch the tracking board.", "The bed returns to available.", "The bed stays occupied.", null,
                now.AddHours(-5), now.AddHours(-1), now.AddHours(3), false, false, now.AddHours(-4).AddMinutes(-30)),
            Ticket(7, orgsByCode["AAD"], users["it.admin@alamal.local"], users["omar.saleh@hissupport.local"], team, moduleIds["REG"], TicketType.ServiceRequest, TicketPriority.Low, TicketStatus.Closed,
                "Request a new registration counter printer profile", "The dispensary counter cannot print labels.", 2, "Registration",
                null, null, null, null,
                now.AddDays(-12), now.AddDays(-10), now.AddDays(-8), false, false, now.AddDays(-12).AddHours(3), null, now.AddDays(-9), now.AddDays(-8)),
            Ticket(8, orgsByCode["CGH"], users["noura.ali@cityhospital.local"], users["omar.saleh@hissupport.local"], team, moduleIds["HR"], TicketType.DataReportingIssue, TicketPriority.Medium, TicketStatus.Reopened,
                "Payroll attendance report omits night-shift nurses", "The monthly attendance total is short for night staff.", 30, "Nursing",
                "Run the attendance report for the previous month.", "Night shifts are included.", "Night shifts are missing.", null,
                now.AddDays(-9), now.AddDays(1), now.AddDays(2), true, true, now.AddDays(-8), null, now.AddDays(-2))
        };

        db.Tickets.AddRange(tickets);
        db.ReferenceCounters.Add(new ReferenceCounter { Year = year, LastNumber = tickets.Count });

        var lab = tickets[0];
        lab.Events.Add(Event(users["noura.ali@cityhospital.local"].Id, "Created", null, "New", null, lab.CreatedAt));
        lab.Followers.Add(new TicketFollower { UserId = users["noura.ali@cityhospital.local"].Id, CreatedAt = lab.CreatedAt });

        var pharmacy = tickets[1];
        pharmacy.Events.Add(Event(users["it.admin@cityhospital.local"].Id, "Created", null, "New", null, pharmacy.CreatedAt));
        pharmacy.Events.Add(Event(users["layla.hassan@hissupport.local"].Id, "Assigned", null, "Layla Hassan", null, pharmacy.FirstResponseAt!.Value));
        pharmacy.Messages.Add(Message(users["layla.hassan@hissupport.local"].Id, "I will prepare the ward stock location and confirm the dispensing rights with you.", MessageVisibility.Public, pharmacy.FirstResponseAt!.Value));
        pharmacy.Followers.Add(new TicketFollower { UserId = pharmacy.RequesterId, CreatedAt = pharmacy.CreatedAt });

        var billing = tickets[2];
        billing.Events.Add(Event(users["noura.ali@cityhospital.local"].Id, "Created", null, "New", null, billing.CreatedAt));
        billing.Events.Add(Event(users["omar.saleh@hissupport.local"].Id, "StatusChanged", "Open", "WaitingForCustomer", "Requested more information", billing.SlaPausedAt!.Value));
        billing.Messages.Add(Message(users["omar.saleh@hissupport.local"].Id, "Please send the eligibility transaction time and the payer code. Do not include the patient name or national ID.", MessageVisibility.Public, billing.SlaPausedAt!.Value));
        billing.Followers.Add(new TicketFollower { UserId = billing.RequesterId, CreatedAt = billing.CreatedAt });

        var integration = tickets[3];
        integration.Events.Add(Event(users["khaled.omar@alkhaleej.local"].Id, "Created", null, "New", null, integration.CreatedAt));
        integration.Events.Add(Event(users["layla.hassan@hissupport.local"].Id, "Resolved", "InProgress", "Resolved", null, integration.ResolvedAt!.Value));
        integration.Messages.Add(Message(users["layla.hassan@hissupport.local"].Id, "The duplicate booking came from a repeated appointment message. I added a duplicate check on the message id. Please confirm tomorrow's clinic schedule.", MessageVisibility.Public, integration.FirstResponseAt!.Value));
        integration.Messages.Add(Message(users["layla.hassan@hissupport.local"].Id, "Internal: the retry job was replaying messages after a timeout. No credentials are stored in this note.", MessageVisibility.Internal, integration.FirstResponseAt!.Value.AddMinutes(20)));
        integration.ResolutionSummary = "Duplicate interface messages are now ignored when the message id was already applied.";
        integration.RootCause = "The appointment interface retried a message that had already created the visit.";
        integration.TroubleshootingSteps = "Compared the two appointment numbers, confirmed the same external message id, and deployed the duplicate check.";
        integration.Followers.Add(new TicketFollower { UserId = integration.RequesterId, CreatedAt = integration.CreatedAt });

        var radiology = tickets[4];
        radiology.Events.Add(Event(users["it.admin@noor-med.local"].Id, "Created", null, "New", null, radiology.CreatedAt));
        radiology.Events.Add(Event(users["manager@hissupport.local"].Id, "StatusChanged", "New", "Open", null, radiology.CreatedAt.AddMinutes(30)));
        radiology.Followers.Add(new TicketFollower { UserId = radiology.RequesterId, CreatedAt = radiology.CreatedAt });

        var emergency = tickets[5];
        emergency.Events.Add(Event(users["it.admin@cityhospital.local"].Id, "Created", null, "New", null, emergency.CreatedAt));
        emergency.Events.Add(Event(users["manager@hissupport.local"].Id, "Escalated", "InProgress", "Escalated", "Bed board is affecting emergency flow.", emergency.CreatedAt.AddHours(1)));
        emergency.Messages.Add(Message(users["layla.hassan@hissupport.local"].Id, "I reproduced the stale bed status and escalated it to the emergency module owner.", MessageVisibility.Public, emergency.FirstResponseAt!.Value));
        emergency.Followers.Add(new TicketFollower { UserId = emergency.RequesterId, CreatedAt = emergency.CreatedAt });

        var printer = tickets[6];
        printer.Events.Add(Event(users["it.admin@alamal.local"].Id, "Created", null, "New", null, printer.CreatedAt));
        printer.Events.Add(Event(users["omar.saleh@hissupport.local"].Id, "Closed", "Resolved", "Closed", null, printer.ClosedAt!.Value));
        printer.ResolutionSummary = "A label printer profile was added for the dispensary registration counter.";
        printer.Rating = 5;
        printer.RatingComment = "The counter can print labels again.";
        printer.RatedAt = printer.ClosedAt;
        printer.Followers.Add(new TicketFollower { UserId = printer.RequesterId, CreatedAt = printer.CreatedAt });

        var payroll = tickets[7];
        payroll.Events.Add(Event(users["noura.ali@cityhospital.local"].Id, "Created", null, "New", null, payroll.CreatedAt));
        payroll.Events.Add(Event(users["noura.ali@cityhospital.local"].Id, "Reopened", "Resolved", "Reopened", "Night shift is still missing for one unit.", payroll.UpdatedAt));
        payroll.ResolutionSummary = "The first fix included night shifts for inpatient units only.";
        payroll.Followers.Add(new TicketFollower { UserId = payroll.RequesterId, CreatedAt = payroll.CreatedAt });

        await db.SaveChangesAsync(ct);
    }

    private UserAccount Person(string name, string email, UserRole role, long? orgId, long? teamId, string language, string password, DateTimeOffset now)
    {
        var user = new UserAccount
        {
            FullName = name,
            Email = email,
            Role = role,
            OrganizationId = orgId,
            SupportTeamId = teamId,
            PreferredLanguage = language,
            IsActive = true,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = now,
            UpdatedAt = now,
            PasswordHash = "pending"
        };
        user.PasswordHash = passwords.Hash(user, password);
        return user;
    }

    private static Organization Org(string name, string code, OrganizationType type, string city, string contact, string email, long teamId, DateTimeOffset now) => new()
    {
        Name = name,
        Code = code,
        Type = type,
        City = city,
        ContactName = contact,
        ContactEmail = email,
        ContactPhone = "+966500000000",
        IsActive = true,
        AssignedTeamId = teamId,
        TicketVisibility = TicketVisibilityMode.AllMembers,
        ContractName = "Standard HIS support",
        TimeZone = "Asia/Riyadh",
        CreatedAt = now,
        UpdatedAt = now
    };

    private static KnowledgeArticle Article(long authorId, long moduleId, string language, ArticleStatus status, string title, string category, string problem, string steps, DateTimeOffset now) => new()
    {
        AuthorId = authorId,
        ModuleId = moduleId,
        Language = language,
        Status = status,
        Title = title,
        Category = category,
        ProblemDescription = problem,
        ResolutionSteps = steps,
        CreatedAt = now,
        UpdatedAt = now,
        PublishedAt = status == ArticleStatus.Published ? now : null
    };

    private static Ticket Ticket(
        int number, Organization org, UserAccount requester, UserAccount? agent, SupportTeam team, long moduleId,
        TicketType type, TicketPriority priority, TicketStatus status, string subject, string impact, int affected, string departments,
        string? steps, string? expected, string? actual, string? error, DateTimeOffset created, DateTimeOffset responseDue, DateTimeOffset resolutionDue,
        bool responseBreached, bool resolutionBreached, DateTimeOffset? firstResponse = null, DateTimeOffset? paused = null, DateTimeOffset? resolved = null, DateTimeOffset? closed = null) => new()
    {
        Reference = ReferenceFormatter.Format(created.Year, number),
        OrganizationId = org.Id,
        RequesterId = requester.Id,
        AssignedAgentId = agent?.Id,
        AssignedTeamId = team.Id,
        ModuleId = moduleId,
        Type = type,
        Priority = priority,
        Status = status,
        Subject = subject,
        Description = impact,
        BusinessImpact = impact,
        AffectedUsers = affected,
        AffectedDepartments = departments,
        Environment = TicketEnvironment.Production,
        HisVersion = "HIS 12.4.3",
        StepsToReproduce = steps,
        ExpectedResult = expected,
        ActualResult = actual,
        ErrorMessage = error,
        CreatedAt = created,
        UpdatedAt = closed ?? resolved ?? paused ?? firstResponse ?? created,
        SlaResponseDueAt = responseDue,
        SlaResolutionDueAt = resolutionDue,
        ResponseSlaBreached = responseBreached,
        ResolutionSlaBreached = resolutionBreached,
        FirstResponseAt = firstResponse,
        SlaPausedAt = paused,
        ResolvedAt = resolved,
        ClosedAt = closed
    };

    private static TicketEvent Event(long actorId, string type, string? oldValue, string? newValue, string? reason, DateTimeOffset at) => new()
    {
        ActorId = actorId,
        EventType = type,
        OldValue = oldValue,
        NewValue = newValue,
        Reason = reason,
        IsPublic = true,
        CreatedAt = at
    };

    private static TicketMessage Message(long authorId, string body, MessageVisibility visibility, DateTimeOffset at) => new()
    {
        AuthorId = authorId,
        Body = body,
        Visibility = visibility,
        CreatedAt = at
    };
}
