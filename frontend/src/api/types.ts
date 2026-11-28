export type Role = 'HospitalUser' | 'HospitalAdmin' | 'SupportAgent' | 'SupportManager' | 'SystemAdmin'
export type TicketStatus = 'New' | 'Open' | 'InProgress' | 'WaitingForCustomer' | 'Escalated' | 'Resolved' | 'Closed' | 'Reopened'
export type TicketPriority = 'Low' | 'Medium' | 'High' | 'Critical'
export type TicketType = 'Incident' | 'ServiceRequest' | 'ChangeRequest' | 'AccessRequest' | 'IntegrationIssue' | 'DataReportingIssue'
export type EnvironmentName = 'Production' | 'Testing' | 'Development'
export type SlaState = 'Met' | 'Paused' | 'Breached' | 'Warning' | 'OnTrack' | 'None'

export interface Me {
  id: number
  fullName: string
  email: string
  phone?: string | null
  role: Role
  preferredLanguage: string
  organizationId?: number | null
  organizationName?: string | null
  organizationCode?: string | null
  organizationType?: string | null
  ticketVisibility?: string | null
  teamId?: number | null
  teamName?: string | null
  timeZone: string
  portalName: string
  permissions: string[]
  environments: EnvironmentInfo[]
}

export interface EnvironmentInfo {
  id: number
  name: string
  environment: EnvironmentName
  hisVersion?: string | null
  isPrimary: boolean
}

export interface ModuleInfo {
  id: number
  code: string
  nameEn: string
  nameAr: string
}

export interface TicketItem {
  id: number
  reference: string
  subject: string
  type: TicketType
  moduleId: number
  moduleNameEn: string
  moduleNameAr: string
  priority: TicketPriority
  status: TicketStatus
  organizationId: number
  organizationName: string
  requesterName: string
  assignedAgentId?: number | null
  assignedAgentName?: string | null
  assignedTeamName?: string | null
  createdAt: string
  updatedAt: string
  needsCustomerAction: boolean
  awaitingChangeApproval: boolean
  responseSla: SlaState
  resolutionSla: SlaState
  slaResponseDueAt?: string | null
  slaResolutionDueAt?: string | null
}

export interface Paged<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
}

export interface TicketDetail extends TicketItem {
  description: string
  businessImpact: string
  affectedUsers: number
  affectedDepartments?: string | null
  environment: EnvironmentName
  hisVersion?: string | null
  stepsToReproduce?: string | null
  expectedResult?: string | null
  actualResult?: string | null
  errorMessage?: string | null
  resolutionSummary?: string | null
  rootCause?: string | null
  troubleshootingSteps?: string | null
  rating?: number | null
  ratingComment?: string | null
  firstResponseAt?: string | null
  resolvedAt?: string | null
  closedAt?: string | null
  changeApprovedAt?: string | null
  changeApprovedByName?: string | null
  messages: Message[]
  events: TicketEvent[]
  attachments: Attachment[]
  followers: Follower[]
  actions: TicketActions
}

export interface Message {
  id: number
  authorId: number
  authorName: string
  authorRole: string
  body: string
  visibility: 'Public' | 'Internal'
  createdAt: string
}

export interface TicketEvent {
  id: number
  actorName?: string | null
  eventType: string
  oldValue?: string | null
  newValue?: string | null
  reason?: string | null
  createdAt: string
}

export interface Attachment {
  id: number
  fileName: string
  contentType: string
  sizeBytes: number
  visibility: 'Public' | 'Internal'
  createdAt: string
}

export interface Follower {
  userId: number
  fullName: string
  role: string
}

export interface TicketActions {
  reply: boolean
  internalNote: boolean
  assign: boolean
  changePriority: boolean
  changeType: boolean
  changeStatus: boolean
  requestInfo: boolean
  escalate: boolean
  resolve: boolean
  reopen: boolean
  close: boolean
  rate: boolean
  manageFollowers: boolean
  approve: boolean
  statuses: string[]
}

export interface HospitalDashboard {
  total: number
  open: number
  inProgress: number
  waitingForCustomer: number
  resolved: number
  criticalOrHigh: number
  recent: TicketItem[]
  needsResponse: TicketItem[]
}

export interface NamedCount {
  name: string
  count: number
}

export interface DayCount {
  date: string
  count: number
}

export interface AgentLoad {
  userId: number
  name: string
  openTickets: number
  resolvedTickets: number
  averageResolutionHours: number
}

export interface SupportDashboard {
  unassigned: number
  myAssigned: number
  critical: number
  overdue: number
  waitingForCustomer: number
  approachingSla: number
  recentlyResolved: number
  resolvedSample: number
  compliantSample: number
  slaComplianceRate: number
  averageResolutionHours: number
  volume: DayCount[]
  statusDistribution: NamedCount[]
  priorityDistribution: NamedCount[]
  workload: AgentLoad[]
}

export interface Report {
  from: string
  to: string
  total: number
  averageFirstResponseHours: number
  averageResolutionHours: number
  slaComplianceRate: number
  reopenRate: number
  resolvedSample: number
  byOrganization: NamedCount[]
  byModule: NamedCount[]
  byPriority: NamedCount[]
  byStatus: NamedCount[]
  byType: NamedCount[]
  volume: DayCount[]
  agents: AgentLoad[]
}

export interface AppNotification {
  id: number
  type: string
  ticketId?: number | null
  ticketReference?: string | null
  actorName?: string | null
  extra?: string | null
  isRead: boolean
  createdAt: string
}

export interface Organization {
  id: number
  name: string
  code: string
  type: string
  contactName?: string | null
  contactEmail?: string | null
  contactPhone?: string | null
  address?: string | null
  city?: string | null
  isActive: boolean
  assignedTeamId?: number | null
  assignedTeamName?: string | null
  ticketVisibility: string
  contractName?: string | null
  timeZone: string
  userCount: number
  openTickets: number
  environments: EnvironmentInfo[]
  changeApprovers: { id: number; fullName: string; email: string }[]
}

export interface AppUser {
  id: number
  fullName: string
  email: string
  phone?: string | null
  role: Role
  organizationId?: number | null
  organizationName?: string | null
  supportTeamId?: number | null
  supportTeamName?: string | null
  preferredLanguage: string
  isActive: boolean
  lastLoginAt?: string | null
}

export interface Team {
  id: number
  name: string
  description?: string | null
  isActive: boolean
  members: AppUser[]
}

export interface SlaPolicy {
  id: number
  name: string
  priority: TicketPriority
  ticketType?: TicketType | null
  organizationId?: number | null
  organizationName?: string | null
  responseMinutes: number
  resolutionMinutes: number
  useBusinessHours: boolean
  isActive: boolean
}

export interface BusinessHour {
  dayOfWeek: string
  startTime: string
  endTime: string
  isWorkingDay: boolean
}

export interface SlaMonitor {
  breached: TicketItem[]
  warning: TicketItem[]
  paused: TicketItem[]
}

export interface Article {
  id: number
  title: string
  category?: string | null
  moduleId?: number | null
  moduleNameEn?: string | null
  moduleNameAr?: string | null
  problemDescription: string
  resolutionSteps: string
  status: 'Draft' | 'Published' | 'Archived'
  language: string
  authorName: string
  createdAt: string
  updatedAt: string
  publishedAt?: string | null
}

export interface AuditRow {
  id: number
  actorName?: string | null
  action: string
  entityType: string
  entityId?: string | null
  organizationId?: number | null
  details?: string | null
  ipAddress?: string | null
  createdAt: string
}

export interface PermissionMatrix {
  roles: string[]
  permissions: { code: string; description: string; roles: string[] }[]
}
