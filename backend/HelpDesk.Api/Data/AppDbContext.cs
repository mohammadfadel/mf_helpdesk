using HelpDesk.Api.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HelpDesk.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<OrganizationEnvironment> OrganizationEnvironments => Set<OrganizationEnvironment>();
    public DbSet<OrganizationChangeApprover> OrganizationChangeApprovers => Set<OrganizationChangeApprover>();
    public DbSet<SupportTeam> SupportTeams => Set<SupportTeam>();
    public DbSet<UserAccount> Users => Set<UserAccount>();
    public DbSet<AppRole> Roles => Set<AppRole>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<HisModule> HisModules => Set<HisModule>();
    public DbSet<ReferenceCounter> ReferenceCounters => Set<ReferenceCounter>();
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<TicketMessage> TicketMessages => Set<TicketMessage>();
    public DbSet<TicketAttachment> TicketAttachments => Set<TicketAttachment>();
    public DbSet<TicketEvent> TicketEvents => Set<TicketEvent>();
    public DbSet<TicketFollower> TicketFollowers => Set<TicketFollower>();
    public DbSet<SlaPolicy> SlaPolicies => Set<SlaPolicy>();
    public DbSet<BusinessHour> BusinessHours => Set<BusinessHour>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<KnowledgeArticle> KnowledgeArticles => Set<KnowledgeArticle>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var org = modelBuilder.Entity<Organization>();
        org.Property(x => x.Name).HasMaxLength(200).IsRequired();
        org.Property(x => x.Code).HasMaxLength(32).IsRequired();
        org.Property(x => x.ContactName).HasMaxLength(200);
        org.Property(x => x.ContactEmail).HasMaxLength(256);
        org.Property(x => x.ContactPhone).HasMaxLength(40);
        org.Property(x => x.Address).HasMaxLength(400);
        org.Property(x => x.City).HasMaxLength(120);
        org.Property(x => x.ContractName).HasMaxLength(200);
        org.Property(x => x.TimeZone).HasMaxLength(80);
        org.HasIndex(x => x.Code).IsUnique();
        org.HasOne(x => x.AssignedTeam).WithMany().HasForeignKey(x => x.AssignedTeamId).OnDelete(DeleteBehavior.Restrict);

        var env = modelBuilder.Entity<OrganizationEnvironment>();
        env.Property(x => x.Name).HasMaxLength(120);
        env.Property(x => x.HisVersion).HasMaxLength(80);
        env.Property(x => x.Notes).HasMaxLength(1000);
        env.HasIndex(x => x.OrganizationId);
        env.HasOne(x => x.Organization).WithMany(x => x.Environments).HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);

        var approver = modelBuilder.Entity<OrganizationChangeApprover>();
        approver.HasKey(x => new { x.OrganizationId, x.UserId });
        approver.HasOne(x => x.Organization).WithMany(x => x.ChangeApprovers).HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Cascade);
        approver.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);

        var team = modelBuilder.Entity<SupportTeam>();
        team.Property(x => x.Name).HasMaxLength(160);
        team.Property(x => x.Description).HasMaxLength(500);

        var user = modelBuilder.Entity<UserAccount>();
        user.Property(x => x.FullName).HasMaxLength(200);
        user.Property(x => x.Email).HasMaxLength(256);
        user.Property(x => x.PasswordHash).HasMaxLength(500);
        user.Property(x => x.SecurityStamp).HasMaxLength(64);
        user.Property(x => x.Phone).HasMaxLength(40);
        user.Property(x => x.PreferredLanguage).HasMaxLength(8);
        user.HasIndex(x => x.Email).IsUnique();
        user.HasIndex(x => x.OrganizationId);
        user.HasOne(x => x.Organization).WithMany(x => x.Users).HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        user.HasOne(x => x.SupportTeam).WithMany(x => x.Members).HasForeignKey(x => x.SupportTeamId).OnDelete(DeleteBehavior.Restrict);

        var role = modelBuilder.Entity<AppRole>();
        role.Property(x => x.Id).ValueGeneratedNever();
        role.Property(x => x.Name).HasMaxLength(80);
        role.Property(x => x.Description).HasMaxLength(400);

        var permission = modelBuilder.Entity<Permission>();
        permission.Property(x => x.Code).HasMaxLength(80);
        permission.Property(x => x.Description).HasMaxLength(300);
        permission.HasIndex(x => x.Code).IsUnique();

        var rolePermission = modelBuilder.Entity<RolePermission>();
        rolePermission.HasKey(x => new { x.RoleId, x.PermissionId });
        rolePermission.HasOne(x => x.Role).WithMany(x => x.Permissions).HasForeignKey(x => x.RoleId);
        rolePermission.HasOne(x => x.Permission).WithMany(x => x.Roles).HasForeignKey(x => x.PermissionId);

        var module = modelBuilder.Entity<HisModule>();
        module.Property(x => x.Code).HasMaxLength(16);
        module.Property(x => x.NameEn).HasMaxLength(160);
        module.Property(x => x.NameAr).HasMaxLength(160);
        module.HasIndex(x => x.Code).IsUnique();

        var counter = modelBuilder.Entity<ReferenceCounter>();
        counter.HasKey(x => x.Year);
        counter.Property(x => x.Year).ValueGeneratedNever();

        var ticket = modelBuilder.Entity<Ticket>();
        ticket.Property(x => x.Reference).HasMaxLength(32);
        ticket.Property(x => x.Subject).HasMaxLength(200);
        ticket.Property(x => x.Description).HasColumnType("nvarchar(max)");
        ticket.Property(x => x.BusinessImpact).HasColumnType("nvarchar(max)");
        ticket.Property(x => x.AffectedDepartments).HasMaxLength(300);
        ticket.Property(x => x.HisVersion).HasMaxLength(80);
        ticket.Property(x => x.StepsToReproduce).HasColumnType("nvarchar(max)");
        ticket.Property(x => x.ExpectedResult).HasColumnType("nvarchar(max)");
        ticket.Property(x => x.ActualResult).HasColumnType("nvarchar(max)");
        ticket.Property(x => x.ErrorMessage).HasColumnType("nvarchar(max)");
        ticket.Property(x => x.ResolutionSummary).HasColumnType("nvarchar(max)");
        ticket.Property(x => x.RootCause).HasColumnType("nvarchar(max)");
        ticket.Property(x => x.TroubleshootingSteps).HasColumnType("nvarchar(max)");
        ticket.Property(x => x.RatingComment).HasMaxLength(1000);
        ticket.HasIndex(x => x.Reference).IsUnique();
        ticket.HasIndex(x => x.OrganizationId);
        ticket.HasIndex(x => x.Status);
        ticket.HasIndex(x => x.Priority);
        ticket.HasIndex(x => x.AssignedAgentId);
        ticket.HasIndex(x => x.AssignedTeamId);
        ticket.HasIndex(x => x.CreatedAt);
        ticket.HasIndex(x => new { x.OrganizationId, x.Status });
        ticket.ToTable(t => t.HasCheckConstraint("CK_Ticket_Rating", "[Rating] IS NULL OR ([Rating] BETWEEN 1 AND 5)"));
        ticket.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        ticket.HasOne(x => x.Requester).WithMany().HasForeignKey(x => x.RequesterId).OnDelete(DeleteBehavior.Restrict);
        ticket.HasOne(x => x.AssignedAgent).WithMany().HasForeignKey(x => x.AssignedAgentId).OnDelete(DeleteBehavior.Restrict);
        ticket.HasOne(x => x.ChangeApprovedBy).WithMany().HasForeignKey(x => x.ChangeApprovedById).OnDelete(DeleteBehavior.Restrict);
        ticket.HasOne(x => x.AssignedTeam).WithMany().HasForeignKey(x => x.AssignedTeamId).OnDelete(DeleteBehavior.Restrict);
        ticket.HasOne(x => x.Module).WithMany().HasForeignKey(x => x.ModuleId).OnDelete(DeleteBehavior.Restrict);

        var message = modelBuilder.Entity<TicketMessage>();
        message.Property(x => x.Body).HasColumnType("nvarchar(max)");
        message.HasIndex(x => x.TicketId);
        message.HasOne(x => x.Ticket).WithMany(x => x.Messages).HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
        message.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);

        var attachment = modelBuilder.Entity<TicketAttachment>();
        attachment.Property(x => x.FileName).HasMaxLength(260);
        attachment.Property(x => x.StoredPath).HasMaxLength(400);
        attachment.Property(x => x.ContentType).HasMaxLength(120);
        attachment.HasIndex(x => x.TicketId);
        attachment.HasOne(x => x.Ticket).WithMany(x => x.Attachments).HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
        attachment.HasOne(x => x.Message).WithMany().HasForeignKey(x => x.MessageId).OnDelete(DeleteBehavior.Restrict);
        attachment.HasOne(x => x.UploadedBy).WithMany().HasForeignKey(x => x.UploadedById).OnDelete(DeleteBehavior.Restrict);

        var ticketEvent = modelBuilder.Entity<TicketEvent>();
        ticketEvent.Property(x => x.EventType).HasMaxLength(40);
        ticketEvent.Property(x => x.OldValue).HasMaxLength(80);
        ticketEvent.Property(x => x.NewValue).HasMaxLength(80);
        ticketEvent.Property(x => x.Reason).HasMaxLength(1000);
        ticketEvent.HasIndex(x => x.TicketId);
        ticketEvent.HasOne(x => x.Ticket).WithMany(x => x.Events).HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
        ticketEvent.HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.Restrict);

        var follower = modelBuilder.Entity<TicketFollower>();
        follower.HasKey(x => new { x.TicketId, x.UserId });
        follower.HasOne(x => x.Ticket).WithMany(x => x.Followers).HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.Cascade);
        follower.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);

        var sla = modelBuilder.Entity<SlaPolicy>();
        sla.Property(x => x.Name).HasMaxLength(160);
        sla.HasIndex(x => new { x.Priority, x.TicketType, x.OrganizationId });
        sla.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId).OnDelete(DeleteBehavior.Restrict);

        var hours = modelBuilder.Entity<BusinessHour>();
        hours.HasIndex(x => x.DayOfWeek).IsUnique();

        var notification = modelBuilder.Entity<Notification>();
        notification.Property(x => x.Type).HasMaxLength(60);
        notification.Property(x => x.Title).HasMaxLength(160);
        notification.Property(x => x.Body).HasMaxLength(400);
        notification.Property(x => x.TicketReference).HasMaxLength(32);
        notification.Property(x => x.ActorName).HasMaxLength(200);
        notification.Property(x => x.Extra).HasMaxLength(80);
        notification.Property(x => x.DedupKey).HasMaxLength(220);
        notification.HasIndex(x => x.DedupKey).IsUnique();
        notification.HasIndex(x => new { x.UserId, x.IsRead });
        notification.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        notification.HasOne(x => x.Ticket).WithMany().HasForeignKey(x => x.TicketId).OnDelete(DeleteBehavior.SetNull);

        var article = modelBuilder.Entity<KnowledgeArticle>();
        article.Property(x => x.Title).HasMaxLength(220);
        article.Property(x => x.Category).HasMaxLength(120);
        article.Property(x => x.Language).HasMaxLength(8);
        article.Property(x => x.ProblemDescription).HasColumnType("nvarchar(max)");
        article.Property(x => x.ResolutionSteps).HasColumnType("nvarchar(max)");
        article.HasIndex(x => x.Status);
        article.HasIndex(x => x.ModuleId);
        article.HasOne(x => x.Module).WithMany().HasForeignKey(x => x.ModuleId).OnDelete(DeleteBehavior.Restrict);
        article.HasOne(x => x.Author).WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);

        var audit = modelBuilder.Entity<AuditLog>();
        audit.Property(x => x.Action).HasMaxLength(80);
        audit.Property(x => x.EntityType).HasMaxLength(80);
        audit.Property(x => x.EntityId).HasMaxLength(64);
        audit.Property(x => x.Details).HasMaxLength(4000);
        audit.Property(x => x.IpAddress).HasMaxLength(64);
        audit.HasIndex(x => x.CreatedAt);
        audit.HasIndex(x => x.ActorId);
        audit.HasIndex(x => x.OrganizationId);
        audit.HasOne(x => x.Actor).WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.SetNull);

        var setting = modelBuilder.Entity<AppSetting>();
        setting.HasKey(x => x.Key);
        setting.Property(x => x.Key).HasMaxLength(100);
        setting.Property(x => x.Value).HasMaxLength(2000);
    }
}

public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlServer("Server=localhost;Database=help_desk;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true")
            .Options;
        return new AppDbContext(options);
    }
}
