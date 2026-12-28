import { Link } from 'react-router-dom'
import { Plate } from '../../bits'
import { hm, Load, None, Page, Panel, Tag, useGet, useSession, short, when } from '../ui'
import { tl } from '../../i18n'

export const jobStatus: Record<string, string> = { Received: tl('Mới nhận'), Quoted: tl('Chờ khách duyệt'), Working: tl('Đang sửa'), Checking: tl('Chờ kiểm tra cuối'), Ready: tl('Chờ giao'), Delivered: tl('Đã giao'), Cancelled: tl('Đã hủy') }
export const riskText: Record<string, string> = { Late: tl('Trễ hẹn'), Risk: tl('Dễ trễ') }

export default function Today() {
  const s = useSession(), x = useGet<any>('/dashboard', 30_000), open = s.can('jobs.view')
  return <Load q={x}>{t => {
    const w = t.waiting, chips = ([[w.quotes, tl('xe chờ báo giá, chờ duyệt'), '/lenh?tab=quote', 'jobs.edit'], [t.unassigned, tl('công đoạn chưa phân thợ'), '/xuong?tab=free', 'shop.assign'], [w.checks, tl('mục chờ kiểm tra'), '/kiem-tra', 'shop.check'], [w.asks, tl('yêu cầu của thợ'), '/yeu-cau', 'asks.reply'], [w.issue, tl('phụ tùng chờ xuất'), '/xuat', 'issue.do'], [w.purchases, tl('đơn mua chờ duyệt'), '/mua-hang', 'purchases.approve'], [w.lowStock, tl('mặt hàng dưới mức tối thiểu'), '/kho', 'stock.edit'], [w.feedbacks, tl('đánh giá thấp chưa trả lời'), '/danh-gia', 'feedbacks.reply', true]] as [number, string, string, string, boolean?][]).filter(c => c[0] > 0 && s.can(c[3]))
    return <Page title={tl('Hôm nay')}>
      <div className="flow">{(['Received', 'Quoted', 'Working', 'Checking', 'Ready'] as const).map(k => <Link key={k} to={open ? `/lenh?tab=${{ Received: 'quote', Quoted: 'quote', Working: 'working', Checking: 'working', Ready: 'ready' }[k]}` : '/xuong'}><b>{t.count[k]}</b>{jobStatus[k]}</Link>)}</div>
      {chips.length > 0 && <div className="todo">{chips.map(([n, text, to, , bad]) => <Link key={text} to={to} className={bad ? 'bad' : ''}>{n} {text}</Link>)}</div>}
      <div className="stats"><div><b className={t.late ? 'red' : ''}>{t.late}</b>{tl('xe trễ hẹn')}</div><div><b>{t.risk}</b>{tl('xe dễ trễ')}</div><div><b>{t.running}</b>{tl('công đoạn đang chạy')}</div><div><b>{t.received} / {t.delivered}</b>{tl('nhận / giao trong ngày')}</div>{t.revenue !== null && <><div><b>{short(t.revenue)}</b>{tl('doanh thu hôm nay')}</div><div><b>{short(t.collected)}</b>{tl('đã thu hôm nay')}</div></>}</div>
      <div className="cols2 even"><Panel title={tl('Xe hẹn giao hôm nay và xe trễ')}>{t.due.length ? <div className="rows">{t.due.map((j: any) => <Link key={j.id} to={`/lenh/${j.id}`}><Plate v={j.plate} kind={j.kind} /><span><b>{j.vehicle}</b><small>{open ? `${j.customer}, ${j.phone}` : j.customer}</small></span><span style={{ textAlign: 'right' }}><span className={`clock ${j.risk === 'Late' ? 'red' : ''}`}>{when(j.promisedAt)}</span><br /><Tag v={j.status} m={jobStatus} /></span></Link>)}</div> : <None text={tl('Không có xe nào hẹn giao hôm nay')} />}</Panel>
        <Panel title={tl('Lịch hẹn hôm nay')} extra={open && <Link to="/lich-hen">{tl('Xem lịch')}</Link>}>{t.appointments.length ? <div className="rows">{t.appointments.map((a: any) => <Link key={a.id} to={s.can('jobs.add') ? `/lenh/moi?plate=${a.plate}` : '/lich-hen'}><span className="clock">{hm(a.at)}</span><span><b>{a.name}</b><small>{a.want || a.vehicle}</small></span><Plate v={a.plate} kind={a.kind} size="small" /></Link>)}</div> : <None text={tl('Hôm nay chưa có lịch hẹn')} />}</Panel></div></Page>
  }}</Load>
}
