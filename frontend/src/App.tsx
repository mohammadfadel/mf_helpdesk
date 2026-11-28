import { Navigate, Route, Routes } from 'react-router-dom'
import { useAuth } from './auth/AuthContext'
import { AppShell } from './layouts/AppShell'
import { Spinner } from './components/ui'
import { DashboardPage } from './pages/DashboardPage'
import { LoginPage } from './pages/LoginPage'
import { AdminPage, AuditPage, KnowledgeArticlePage, KnowledgeEditorPage, KnowledgePage, NotificationsPage, OrganizationsPage, ProfilePage, ReportsPage, SlaPage, TeamPage } from './pages/MorePages'
import { TicketCreatePage, TicketDetailPage, TicketListPage } from './pages/TicketPages'

function RequireAuth() {
  const { user, loading } = useAuth()
  if (loading)
    return <div className="grid min-h-screen place-items-center"><Spinner /></div>
  if (!user)
    return <Navigate to="/login" replace />
  return <AppShell />
}

export default function App() {
  return (
    <Routes>
      <Route path="/login" element={<LoginPage />} />
      <Route element={<RequireAuth />}>
        <Route path="/app" element={<DashboardPage />} />
        <Route path="/app/tickets" element={<TicketListPage />} />
        <Route path="/app/tickets/new" element={<TicketCreatePage />} />
        <Route path="/app/tickets/:id" element={<TicketDetailPage />} />
        <Route path="/app/notifications" element={<NotificationsPage />} />
        <Route path="/app/knowledge" element={<KnowledgePage />} />
        <Route path="/app/knowledge/new" element={<KnowledgeEditorPage />} />
        <Route path="/app/knowledge/:id" element={<KnowledgeArticlePage />} />
        <Route path="/app/knowledge/:id/edit" element={<KnowledgeEditorPage />} />
        <Route path="/app/profile" element={<ProfilePage />} />
        <Route path="/app/organizations" element={<OrganizationsPage />} />
        <Route path="/app/organization" element={<OrganizationsPage />} />
        <Route path="/app/team" element={<TeamPage />} />
        <Route path="/app/sla" element={<SlaPage />} />
        <Route path="/app/reports" element={<ReportsPage />} />
        <Route path="/app/audit" element={<AuditPage />} />
        <Route path="/app/admin" element={<AdminPage />} />
      </Route>
      <Route path="*" element={<Navigate to="/app" replace />} />
    </Routes>
  )
}
