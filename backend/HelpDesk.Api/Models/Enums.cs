namespace HelpDesk.Api.Models;

public enum OrganizationType
{
    Hospital = 1,
    Clinic = 2,
    MedicalCenter = 3,
    Dispensary = 4
}

public enum UserRole
{
    HospitalUser = 1,
    HospitalAdmin = 2,
    SupportAgent = 3,
    SupportManager = 4,
    SystemAdmin = 5
}

public enum TicketType
{
    Incident = 1,
    ServiceRequest = 2,
    ChangeRequest = 3,
    AccessRequest = 4,
    IntegrationIssue = 5,
    DataReportingIssue = 6
}

public enum TicketPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public enum TicketStatus
{
    New = 1,
    Open = 2,
    InProgress = 3,
    WaitingForCustomer = 4,
    Escalated = 5,
    Resolved = 6,
    Closed = 7,
    Reopened = 8
}

public enum TicketEnvironment
{
    Production = 1,
    Testing = 2,
    Development = 3
}

public enum MessageVisibility
{
    Public = 1,
    Internal = 2
}

public enum ArticleStatus
{
    Draft = 1,
    Published = 2,
    Archived = 3
}

public enum TicketVisibilityMode
{
    OwnAndShared = 1,
    AllMembers = 2
}

public enum ActorKind
{
    Customer = 1,
    Agent = 2,
    Manager = 3
}
