import { useNavigate } from 'react-router-dom'
import { useTranslation } from 'react-i18next'
import { formatWhen, moduleLabel } from '../api/client'
import type { TicketItem } from '../api/types'
import { Badge } from './ui'

export function TicketTable({ items, timeZone }: { items: TicketItem[]; timeZone: string }) {
  const { t, i18n } = useTranslation()
  const navigate = useNavigate()
  return (
    <div className="overflow-x-auto">
      <table className="min-w-[860px] w-full text-start text-sm">
        <thead className="text-xs uppercase tracking-wide text-slate-500">
          <tr className="border-b border-slate-200">
            <th className="px-3 py-3 font-medium">{t('common.reference')}</th>
            <th className="px-3 py-3 font-medium">{t('common.subject')}</th>
            <th className="px-3 py-3 font-medium">{t('common.type')}</th>
            <th className="px-3 py-3 font-medium">{t('common.module')}</th>
            <th className="px-3 py-3 font-medium">{t('common.priority')}</th>
            <th className="px-3 py-3 font-medium">{t('common.status')}</th>
            <th className="px-3 py-3 font-medium">{t('common.agent')}</th>
            <th className="px-3 py-3 font-medium">{t('common.updated')}</th>
            <th className="px-3 py-3 font-medium">{t('tickets.sla')}</th>
          </tr>
        </thead>
        <tbody>
          {items.map((item) => (
            <tr
              key={item.id}
              className={`cursor-pointer border-b border-slate-100 hover:bg-teal-50/50 ${item.needsCustomerAction ? 'bg-amber-50' : ''}`}
              onClick={() => navigate(`/app/tickets/${item.id}`)}
            >
              <td className="px-3 py-3 font-medium text-teal-800">{item.reference}</td>
              <td className="max-w-xs px-3 py-3">
                <span className="line-clamp-2">{item.subject}</span>
                {item.needsCustomerAction ? <span className="mt-1 block text-xs font-medium text-amber-800">{t('tickets.customerAction')}</span> : null}
              </td>
              <td className="px-3 py-3">{t(`ticketType.${item.type}`)}{item.awaitingChangeApproval ? <span className="mt-1 block text-xs text-amber-800">{t('ticket.awaitingApprovalShort')}</span> : null}</td>
              <td className="px-3 py-3">{moduleLabel(item, i18n.language)}</td>
              <td className="px-3 py-3"><Badge value={item.priority} label={t(`priority.${item.priority}`)} /></td>
              <td className="px-3 py-3"><Badge value={item.status} label={t(`status.${item.status}`)} /></td>
              <td className="px-3 py-3">{item.assignedAgentName || t('ticket.noAgent')}</td>
              <td className="px-3 py-3 whitespace-nowrap text-slate-500">{formatWhen(item.updatedAt, i18n.language, timeZone)}</td>
              <td className="px-3 py-3">
                <div className="flex flex-col gap-1">
                  <Badge value={item.responseSla} label={`${t('slaState.response')}: ${t(`slaState.${item.responseSla}`)}`} />
                  <Badge value={item.resolutionSla} label={`${t('slaState.resolution')}: ${t(`slaState.${item.resolutionSla}`)}`} />
                </div>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
