using HelpDesk.Api.Domain;
using HelpDesk.Api.Models;

namespace HelpDesk.Api.Tests;

public class WorkflowAndAccessTests
{
    [Theory]
    [InlineData(TicketStatus.Resolved, TicketStatus.Closed, ActorKind.Customer, true)]
    [InlineData(TicketStatus.Resolved, TicketStatus.Reopened, ActorKind.Customer, true)]
    [InlineData(TicketStatus.WaitingForCustomer, TicketStatus.Open, ActorKind.Customer, true)]
    [InlineData(TicketStatus.New, TicketStatus.InProgress, ActorKind.Customer, false)]
    [InlineData(TicketStatus.Closed, TicketStatus.Open, ActorKind.Agent, false)]
    [InlineData(TicketStatus.Closed, TicketStatus.Reopened, ActorKind.Manager, true)]
    [InlineData(TicketStatus.Open, TicketStatus.Resolved, ActorKind.Agent, true)]
    [InlineData(TicketStatus.New, TicketStatus.WaitingForCustomer, ActorKind.Agent, true)]
    public void StatusChangesFollowTheWorkflow(TicketStatus from, TicketStatus to, ActorKind kind, bool allowed)
    {
        Assert.Equal(allowed, TicketWorkflow.CanTransition(from, to, kind));
    }

    [Fact]
    public void HospitalUserCannotSeeAnotherOrganization()
    {
        var visible = TicketAccess.CanView(UserRole.HospitalUser, 10, 1, null, TicketVisibilityMode.AllMembers, 2, 20, null, null, false);
        Assert.False(visible);
    }

    [Fact]
    public void HospitalUserCanSeeOwnOrganizationWhenVisibilityIsSharedWithEveryone()
    {
        var visible = TicketAccess.CanView(UserRole.HospitalUser, 10, 1, null, TicketVisibilityMode.AllMembers, 1, 20, null, null, false);
        Assert.True(visible);
    }

    [Fact]
    public void HospitalUserCannotSeeAColleagueTicketWhenVisibilityIsOwnAndShared()
    {
        var visible = TicketAccess.CanView(UserRole.HospitalUser, 10, 1, null, TicketVisibilityMode.OwnAndShared, 1, 20, null, null, false);
        Assert.False(visible);
    }

    [Fact]
    public void FollowerCanSeeASharedTicket()
    {
        var visible = TicketAccess.CanView(UserRole.HospitalUser, 10, 1, null, TicketVisibilityMode.OwnAndShared, 1, 20, null, null, true);
        Assert.True(visible);
    }

    [Fact]
    public void HospitalAdministratorCanSeeEveryTicketInTheOrganization()
    {
        var visible = TicketAccess.CanView(UserRole.HospitalAdmin, 3, 1, null, TicketVisibilityMode.OwnAndShared, 1, 20, null, null, false);
        Assert.True(visible);
    }

    [Fact]
    public void AgentSeesTeamQueueButNotAnotherTeamsAssignment()
    {
        Assert.True(TicketAccess.CanView(UserRole.SupportAgent, 7, null, 4, TicketVisibilityMode.AllMembers, 1, 20, null, 4, false));
        Assert.True(TicketAccess.CanView(UserRole.SupportAgent, 7, null, 4, TicketVisibilityMode.AllMembers, 1, 20, null, null, false));
        Assert.False(TicketAccess.CanView(UserRole.SupportAgent, 7, null, 4, TicketVisibilityMode.AllMembers, 1, 20, 8, 9, false));
    }

    [Fact]
    public void AgentCannotWorkATicketAssignedToSomeoneElse()
    {
        Assert.False(TicketAccess.CanWork(UserRole.SupportAgent, 7, 4, 8, 4));
        Assert.True(TicketAccess.CanWork(UserRole.SupportAgent, 7, 4, 7, 4));
        Assert.True(TicketAccess.CanWork(UserRole.SupportManager, 2, 4, 8, 9));
    }

    [Fact]
    public void ReferenceUsesYearAndSixDigits()
    {
        Assert.Equal("HIS-2026-000123", ReferenceFormatter.Format(2026, 123));
    }

    [Fact]
    public void CriticalResponseUsesCalendarMinutes()
    {
        var start = new DateTimeOffset(2026, 10, 29, 13, 30, 0, TimeSpan.Zero);
        var due = SlaCalculator.AddMinutes(start, 15, Calendar(), false);
        Assert.Equal(start.AddMinutes(15), due);
    }

    [Fact]
    public void BusinessHoursSkipTheSaudiWeekend()
    {
        var start = new DateTimeOffset(2026, 10, 29, 13, 30, 0, TimeSpan.Zero);
        var due = SlaCalculator.AddMinutes(start, 60, Calendar(), true);
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 5, 30, 0, TimeSpan.Zero), due);
    }

    [Fact]
    public void PausedClockIsNotDescribedAsBreached()
    {
        var now = DateTimeOffset.UtcNow;
        var state = SlaState.Describe(now.AddMinutes(-5), null, false, now.AddMinutes(-1), now, 30);
        Assert.Equal("Paused", state);
    }

    [Fact]
    public void PasswordPolicyRejectsShortValues()
    {
        Assert.NotNull(PasswordRules.Validate("short"));
        Assert.Null(PasswordRules.Validate("HelpDesk!2026"));
    }

    [Theory]
    [InlineData(".png", true)]
    [InlineData(".exe", false)]
    [InlineData(".html", false)]
    public void AttachmentExtensionsAreRestricted(string extension, bool allowed)
    {
        Assert.Equal(allowed, AttachmentRules.IsAllowedExtension(extension));
    }

    [Fact]
    public void PngSignatureIsRequired()
    {
        Assert.True(AttachmentRules.MatchesSignature(".png", [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A]));
        Assert.False(AttachmentRules.MatchesSignature(".png", [0x4D, 0x5A, 0x00, 0x00]));
    }

    private static BusinessCalendar Calendar() => new()
    {
        TimeZoneId = "Asia/Riyadh",
        Windows = Enum.GetValues<DayOfWeek>().Select(day => new BusinessWindow
        {
            DayOfWeek = day,
            Start = new TimeOnly(8, 0),
            End = new TimeOnly(17, 0),
            IsWorkingDay = day is not (DayOfWeek.Friday or DayOfWeek.Saturday)
        }).ToList()
    };
}
