import { Link } from 'react-router-dom'
import { Plate } from '../../bits'
import { hm, Load, None, Page, Panel, Tag, useGet, useSession, short, when } from '../ui'

export const jobStatus: Record<string, string> = { Received: 'Mới nhận', Quoted: 'Chờ khách duyệt', Working: 'Đang sửa', Checking: 'Chờ kiểm tra cuối', Ready: 'Chờ giao', Delivered: 'Đã giao', Cancelled: 'Đã hủy' }
export const riskText: Record<string, string> = { Late: 'Trễ hẹn', Risk: 'Dễ trễ' }

export default function Today() {
  const s = useSession(), x = useGet<any>('/dashboard', 30_000), open = s.is('Manager', 'Advisor', 'Foreman', 'Cashier', 'Accountant')
  return <Load q={x}>{t => {
    const w = t.waiting, chips = ([[w.quotes, 'xe chờ báo giá, chờ duyệt', '/lenh?tab=quote', ['Manager', 'Advisor', 'Foreman']], [t.unassigned, 'công đoạn chưa phân thợ', '/xuong?tab=free', ['Manager', 'Foreman']], [w.checks, 'mục chờ kiểm tra', '/kiem-tra', ['Manager', 'Foreman']], [w.asks, 'yêu cầu của thợ', '/yeu-cau', ['Manager', 'Advisor', 'Foreman', 'Storekeeper']], [w.issue, 'phụ tùng chờ xuất', '/xuat', ['Manager', 'Storekeeper']], [w.purchases, 'đơn mua chờ duyệt', '/mua-hang', ['Manager']], [w.lowStock, 'mặt hàng dưới mức tối thiểu', '/kho', ['Manager', 'Storekeeper']], [w.feedbacks, 'đánh giá thấp chưa trả lời', '/danh-gia', ['Manager', 'Advisor'], true]] as [number, string, string, any[], boolean?][]).filter(c => c[0] > 0 && s.is(...c[3]))
    return <Page title="Hôm nay">
      <div className="flow">{(['Received', 'Quoted', 'Working', 'Checking', 'Ready'] as const).map(k => <Link key={k} to={open ? `/lenh?tab=${{ Received: 'quote', Quoted: 'quote', Working: 'working', Checking: 'working', Ready: 'ready' }[k]}` : '/xuong'}><b>{t.count[k]}</b>{jobStatus[k]}</Link>)}</div>
      {chips.length > 0 && <div className="todo">{chips.map(([n, text, to, , bad]) => <Link key={text} to={to} className={bad ? 'bad' : ''}>{n} {text}</Link>)}</div>}
      <div className="stats"><div><b className={t.late ? 'red' : ''}>{t.late}</b>xe trễ hẹn</div><div><b>{t.risk}</b>xe dễ trễ</div><div><b>{t.running}</b>công đoạn đang chạy</div><div><b>{t.received} / {t.delivered}</b>nhận / giao trong ngày</div>{t.revenue !== null && <><div><b>{short(t.revenue)}</b>doanh thu hôm nay</div><div><b>{short(t.collected)}</b>đã thu hôm nay</div></>}</div>
      <div className="cols2 even"><Panel title="Xe hẹn giao hôm nay và xe trễ">{t.due.length ? <div className="rows">{t.due.map((j: any) => <Link key={j.id} to={`/lenh/${j.id}`}><Plate v={j.plate} kind={j.kind} /><span><b>{j.vehicle}</b><small>{open ? `${j.customer}, ${j.phone}` : j.customer}</small></span><span style={{ textAlign: 'right' }}><span className={`clock ${j.risk === 'Late' ? 'red' : ''}`}>{when(j.promisedAt)}</span><br /><Tag v={j.status} m={jobStatus} /></span></Link>)}</div> : <None text="Không có xe nào hẹn giao hôm nay" />}</Panel>
        <Panel title="Lịch hẹn hôm nay" extra={open && <Link to="/lich-hen">Xem lịch</Link>}>{t.appointments.length ? <div className="rows">{t.appointments.map((a: any) => <Link key={a.id} to={s.is('Manager', 'Advisor', 'Foreman') ? `/lenh/moi?plate=${a.plate}` : '/lich-hen'}><span className="clock">{hm(a.at)}</span><span><b>{a.name}</b><small>{a.want || a.vehicle}</small></span><Plate v={a.plate} kind={a.kind} size="small" /></Link>)}</div> : <None text="Hôm nay chưa có lịch hẹn" />}</Panel></div></Page>
  }}</Load>
}
