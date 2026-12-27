import { useEffect, useState, type ReactNode } from 'react'
import { Link } from 'react-router-dom'
import { Alert, Button, Checkbox, Drawer, Empty, Input, InputNumber, Modal, Popconfirm, Segmented, Select, Space, Tabs, Tooltip } from 'antd'
import { CompressOutlined, DeleteOutlined, EditOutlined, ExpandOutlined, HolderOutlined, PlusOutlined, SettingOutlined } from '@ant-design/icons'
import { Plate } from '../../bits'
import { hm, Load, None, Page, short, Tag, useGet, useSend, useSession, when } from '../ui'
import { DataChart } from '../chart'
import { jobStatus } from './Today'
import { defaults, ResultGrid, useRun, type Dataset } from './Dynamic'

type Widget = { id: string; type: string; title?: string; w: number; h: number; config?: any }
type Board = { id: number; name: string; shared: boolean; widgets: Widget[]; editable: boolean }

/** Chỉ số lấy từ trang Hôm nay. */
const stats: Record<string, [string, (t: any) => number | null, string?]> = {
  late: ['Xe trễ hẹn', t => t.late, 'bad'], risk: ['Xe dễ trễ', t => t.risk], running: ['Công đoạn đang chạy', t => t.running],
  received: ['Xe nhận hôm nay', t => t.received], delivered: ['Xe giao hôm nay', t => t.delivered], unassigned: ['Công đoạn chưa phân thợ', t => t.unassigned],
  revenue: ['Doanh thu hôm nay', t => t.revenue], collected: ['Đã thu hôm nay', t => t.collected],
  quotes: ['Xe chờ báo giá, chờ duyệt', t => t.waiting?.quotes], checks: ['Mục chờ kiểm tra', t => t.waiting?.checks], asks: ['Yêu cầu của thợ', t => t.waiting?.asks],
  issue: ['Phụ tùng chờ xuất', t => t.waiting?.issue], purchases: ['Đơn mua chờ duyệt', t => t.waiting?.purchases], lowStock: ['Mặt hàng dưới tối thiểu', t => t.waiting?.lowStock],
}
const money = new Set(['revenue', 'collected'])
/** Danh mục widget: tên, mô tả, kích thước đầu, quyền cần. */
const kinds: Record<string, { name: string; note: string; w: number; h: number; need?: string[] }> = {
  stat: { name: 'Một chỉ số', note: 'Số xe trễ, đang chạy, doanh thu hôm nay, việc đang chờ', w: 1, h: 1, need: ['dashboard.view'] },
  flow: { name: 'Dòng xe trong xưởng', note: 'Số xe ở từng chặng: mới nhận đến chờ giao', w: 4, h: 1, need: ['dashboard.view'] },
  due: { name: 'Xe hẹn giao hôm nay', note: 'Kèm xe đã trễ, màu theo mức trễ', w: 2, h: 3, need: ['dashboard.view'] },
  appts: { name: 'Lịch hẹn hôm nay', note: 'Khách hẹn mang xe tới', w: 2, h: 3, need: ['dashboard.view'] },
  report: { name: 'Báo cáo động', note: 'Biểu đồ, bảng hoặc con số từ một báo cáo động', w: 2, h: 2, need: ['reports.dynamic', 'reports.design'] },
  service: { name: 'Chỉ số dịch vụ', note: 'Xe giao, đúng hẹn, điểm khách chấm trong N ngày', w: 2, h: 1, need: ['reports.view'] },
  note: { name: 'Ghi chú', note: 'Một đoạn chữ: thông báo, mục tiêu tháng', w: 1, h: 1 },
}
const plain: Widget[] = [
  { id: 'a', type: 'flow', w: 4, h: 1 }, { id: 'b', type: 'stat', w: 1, h: 1, config: { metric: 'late' } }, { id: 'c', type: 'stat', w: 1, h: 1, config: { metric: 'risk' } },
  { id: 'd', type: 'stat', w: 1, h: 1, config: { metric: 'running' } }, { id: 'e', type: 'stat', w: 1, h: 1, config: { metric: 'delivered' } },
  { id: 'f', type: 'due', w: 2, h: 3 }, { id: 'g', type: 'appts', w: 2, h: 3 },
]
const uid = () => Math.random().toString(36).slice(2, 9)
const titleOf = (w: Widget, sets?: Dataset[]) => w.title || (w.type === 'stat' ? stats[w.config?.metric]?.[0] : w.type === 'report' ? sets?.find(d => d.id === w.config?.dataset)?.name : undefined) || kinds[w.type]?.name || 'Widget'

function Today({ children }: { children: (t: any) => ReactNode }) { return <Load q={useGet<any>('/dashboard', 30_000)}>{children}</Load> }
function Report({ c }: { c: any }) {
  const sets = useGet<Dataset[]>('/datasets'), ds = sets.data?.find(d => d.id === c?.dataset)
  const run = useRun(ds?.id, ds ? defaults(ds.params.map(p => c?.defs?.[p.name] ? { ...p, def: c.defs[p.name] } : p)) : null, (c?.every ?? 0) * 60_000 || undefined)
  if (!c?.dataset) return <None text="Chọn báo cáo ở nút cài đặt" />
  if (sets.data && !ds) return <None text="Báo cáo đã xóa hoặc không được chia sẻ cho bạn" />
  if (run.error) return <Alert type="error" title={(run.error as Error).message} />
  if (!run.data || !ds) return null
  const view = c.view ?? (ds.chart.type && ds.chart.type !== 'none' ? 'chart' : 'table')
  return view === 'table' ? <ResultGrid data={run.data} cols={ds.columns} id={`w:${ds.id}`} /> : <DataChart spec={c.chart?.type ? c.chart : ds.chart} data={run.data} cols={ds.columns} height={Math.max(140, (c.h ?? 2) * 130 - 90)} />
}
function Service({ days }: { days: number }) {
  const to = new Date(), from = new Date(to.getTime() - (days - 1) * 864e5), iso = (d: Date) => d.toISOString().slice(0, 10)
  return <Load q={useGet<any>(`/reports/service?from=${iso(from)}&to=${iso(to)}`)}>{x => <div className="wstats"><div><b>{x.delivered}</b>xe đã giao</div><div><b>{x.onTimePercent.toLocaleString('vi-VN')}%</b>xong đúng hẹn</div><div><b>{x.reviews ? `${x.score.toLocaleString('vi-VN')}/5` : 'chưa có'}</b>điểm khách chấm</div></div>}</Load>
}

function Body({ w }: { w: Widget }) {
  const s = useSession(), k = kinds[w.type]
  if (k?.need && !s.can(...k.need)) return <None text="Bạn chưa có quyền xem nội dung này" />
  switch (w.type) {
    case 'stat': { const m = stats[w.config?.metric] ?? stats.late; return <Today>{t => { const v = m[1](t); return <div className="wnum">{v == null ? <span className="soft">Không có quyền</span> : <b className={m[2] === 'bad' && v > 0 ? 'red' : ''}>{money.has(w.config?.metric) ? short(v) : v.toLocaleString('vi-VN')}</b>}</div> }}</Today> }
    case 'flow': return <Today>{t => <div className="flow">{(['Received', 'Quoted', 'Working', 'Checking', 'Ready'] as const).map(k => <Link key={k} to="/lenh"><b>{t.count[k]}</b>{jobStatus[k]}</Link>)}</div>}</Today>
    case 'due': return <Today>{t => t.due.length ? <div className="rows">{t.due.map((j: any) => <Link key={j.id} to={`/lenh/${j.id}`}><Plate v={j.plate} kind={j.kind} size="small" /><span><b>{j.vehicle}</b><small>{j.customer}</small></span><span style={{ textAlign: 'right' }}><span className={`clock ${j.risk === 'Late' ? 'red' : ''}`}>{when(j.promisedAt)}</span><br /><Tag v={j.status} m={jobStatus} /></span></Link>)}</div> : <None text="Không có xe hẹn giao hôm nay" />}</Today>
    case 'appts': return <Today>{t => t.appointments.length ? <div className="rows">{t.appointments.map((a: any) => <Link key={a.id} to="/lich-hen"><span className="clock">{hm(a.at)}</span><span><b>{a.name}</b><small>{a.want || a.vehicle}</small></span><Plate v={a.plate} kind={a.kind} size="small" /></Link>)}</div> : <None text="Hôm nay chưa có lịch hẹn" />}</Today>
    case 'report': return <Report c={{ ...w.config, h: w.h }} />
    case 'service': return <Service days={w.config?.days ?? 30} />
    case 'note': return <div className="wnote">{w.config?.text || <span className="soft">Bấm cài đặt để viết ghi chú.</span>}</div>
    default: return <None text="Widget không còn hỗ trợ" />
  }
}

/** Ngăn cài đặt một widget. */
function Setting({ w, onChange, onClose }: { w: Widget | null; onChange: (w: Widget) => void; onClose: () => void }) {
  const sets = useGet<Dataset[]>(w?.type === 'report' ? '/datasets' : null), [x, setX] = useState<Widget | null>(w)
  useEffect(() => setX(w), [w])
  if (!x) return null
  const c = x.config ?? {}, set = (v: any) => setX({ ...x, config: { ...c, ...v } }), ds = sets.data?.find(d => d.id === c.dataset)
  return <Drawer open={!!w} title={`Cài đặt: ${kinds[x.type]?.name}`} size={420} onClose={onClose} footer={<Space><Button type="primary" onClick={() => { onChange(x); onClose() }}>Áp dụng</Button><Button onClick={onClose}>Đóng</Button></Space>}>
    <div className="look">
      <section><h3>Tiêu đề</h3><Input value={x.title} placeholder={titleOf(x, sets.data)} onChange={e => setX({ ...x, title: e.target.value })} /></section>
      <section><h3>Kích thước</h3><Space><span>Rộng</span><Segmented value={x.w} onChange={v => setX({ ...x, w: v as number })} options={[1, 2, 3, 4].map(v => ({ value: v, label: `${v}/4` }))} /></Space><div style={{ height: 8 }} /><Space><span>Cao</span><Segmented value={x.h} onChange={v => setX({ ...x, h: v as number })} options={[1, 2, 3, 4].map(v => ({ value: v, label: String(v) }))} /></Space></section>
      {x.type === 'stat' && <section><h3>Chỉ số</h3><Select style={{ width: '100%' }} value={c.metric ?? 'late'} onChange={v => set({ metric: v })} options={Object.entries(stats).map(([value, [label]]) => ({ value, label }))} /></section>}
      {x.type === 'service' && <section><h3>Số ngày gần nhất</h3><InputNumber min={1} max={365} value={c.days ?? 30} onChange={v => set({ days: v ?? 30 })} /></section>}
      {x.type === 'note' && <section><h3>Nội dung</h3><Input.TextArea autoSize={{ minRows: 4 }} maxLength={2000} value={c.text} onChange={e => set({ text: e.target.value })} /></section>}
      {x.type === 'report' && <>
        <section><h3>Báo cáo</h3><Select showSearch optionFilterProp="label" style={{ width: '100%' }} placeholder="Chọn báo cáo động" value={c.dataset} onChange={v => set({ dataset: v, defs: {} })} options={(sets.data ?? []).map(d => ({ value: d.id, label: `${d.folder ? d.folder + ' / ' : ''}${d.name}` }))} /></section>
        <section><h3>Hiển thị</h3><Segmented block value={c.view ?? 'chart'} onChange={v => set({ view: v })} options={[{ value: 'chart', label: 'Biểu đồ của báo cáo' }, { value: 'table', label: 'Bảng' }]} /></section>
        {ds && ds.params.filter(p => p.type === 'date').length > 0 && <section><h3>Khoảng ngày</h3><p className="soft small">Để trống thì dùng mặc định của báo cáo.</p>{ds.params.filter(p => p.type === 'date').map(p => <label key={p.name} className="row2">{p.label || p.name}<Select allowClear style={{ width: 200 }} placeholder="Mặc định" value={c.defs?.[p.name]} onChange={v => set({ defs: { ...c.defs, [p.name]: v } })} options={[['today', 'Hôm nay'], ['-6d', '7 ngày trước'], ['-29d', '30 ngày trước'], ['month', 'Đầu tháng'], ['prevmonth', 'Đầu tháng trước'], ['year', 'Đầu năm']].map(([value, label]) => ({ value, label }))} /></label>)}</section>}
        <section><h3>Tự làm mới</h3><Select style={{ width: 200 }} value={c.every ?? 0} onChange={v => set({ every: v })} options={[[0, 'Không'], [1, 'Mỗi phút'], [5, 'Mỗi 5 phút'], [15, 'Mỗi 15 phút']].map(([value, label]) => ({ value, label }))} /></section></>}
    </div></Drawer>
}

export default function BoardPage() {
  const s = useSession(), boards = useGet<Board[]>('/dashboards'), sets = useGet<Dataset[]>(s.can('reports.dynamic', 'reports.design') ? '/datasets' : null), { send, busy } = useSend()
  const [at, setAt] = useState<number | 'plain'>(), [edit, setEdit] = useState<Widget[] | null>(null), [drag, setDrag] = useState<string | null>(null), [cfg, setCfg] = useState<Widget | null>(null), [adding, setAdding] = useState(false), [naming, setNaming] = useState<{ id?: number; name: string; shared: boolean } | null>(null)
  const list = boards.data ?? [], cur = at === 'plain' ? null : list.find(b => b.id === at) ?? list[0] ?? null
  const widgets = edit ?? cur?.widgets ?? plain, canEdit = !cur || cur.editable
  const save = async () => { if (!edit) return; const r = cur ? await send('PUT', `/dashboards/${cur.id}`, { name: cur.name, shared: cur.shared, widgets: edit }) : await send('POST', '/dashboards', { name: 'Dashboard của tôi', shared: false, widgets: edit }); if (r) { setEdit(null); if (!cur) setAt(r.data.id) } }
  const move = (from: string, to: string) => { if (!edit) return; const a = [...edit], i = a.findIndex(x => x.id === from), j = a.findIndex(x => x.id === to); const [x] = a.splice(i, 1); a.splice(j, 0, x); setEdit(a) }
  const patch = (w: Widget) => setEdit((edit ?? widgets).map(x => x.id === w.id ? w : x))
  return <Page title="Dashboard" extra={edit ? <><Button onClick={() => setAdding(true)} icon={<PlusOutlined />}>Thêm widget</Button><Button onClick={() => setEdit(null)}>Hủy</Button><Button type="primary" loading={busy} onClick={save}>Lưu bố cục</Button></>
    : <>{canEdit && <Button icon={<EditOutlined />} onClick={() => setEdit(widgets.map(w => ({ ...w })))}>Sửa bố cục</Button>}<Button icon={<PlusOutlined />} onClick={() => setNaming({ name: '', shared: false })}>Dashboard mới</Button>
      {cur?.editable && <Button icon={<SettingOutlined />} aria-label="Đổi tên" onClick={() => setNaming({ id: cur.id, name: cur.name, shared: cur.shared })} />}
      {cur?.editable && <Popconfirm title={`Xóa dashboard ${cur.name}?`} okText="Xóa" cancelText="Quay lại" onConfirm={async () => { if (await send('DELETE', `/dashboards/${cur.id}`, undefined, 'Đã xóa.')) setAt(undefined) }}><Button danger icon={<DeleteOutlined />} aria-label="Xóa dashboard" /></Popconfirm>}</>}>
    {list.length > 0 && <Tabs activeKey={String(cur?.id ?? 'plain')} onChange={k => { setEdit(null); setAt(k === 'plain' ? 'plain' : +k) }} items={[...list.map(b => ({ key: String(b.id), label: <>{b.name}{b.shared && <small className="soft"> · dùng chung</small>}</> })), { key: 'plain', label: 'Mặc định' }]} />}
    {!cur && !edit && <p className="soft">Đây là bố cục mặc định. Bấm Sửa bố cục để thêm, bớt, kéo đổi chỗ widget; lưu lại thành dashboard của bạn.</p>}
    {cur && !cur.editable && <p className="soft">Dashboard dùng chung, bạn chỉ xem được.</p>}
    {edit && <Alert type="info" showIcon title="Kéo biểu tượng ⋮⋮ để đổi chỗ, dùng nút phóng to, thu nhỏ hoặc cài đặt trên từng widget." style={{ marginBottom: 12 }} />}
    {widgets.length ? <div className={`dash${edit ? ' editing' : ''}`}>{widgets.map(w => <section key={w.id} className={`widget${drag === w.id ? ' drag' : ''}`} style={{ gridColumn: `span ${w.w}`, gridRow: `span ${w.h}` }}
      draggable={!!edit} onDragStart={() => setDrag(w.id)} onDragEnd={() => setDrag(null)} onDragOver={e => { if (edit) e.preventDefault() }} onDrop={() => drag && drag !== w.id && move(drag, w.id)}>
      <header><h2>{edit && <HolderOutlined className="grab" />}{titleOf(w, sets.data)}</h2>{edit && <Space size={2}>
        <Tooltip title="Rộng hơn"><Button size="small" type="text" icon={<ExpandOutlined />} disabled={w.w >= 4} onClick={() => patch({ ...w, w: w.w + 1 })} /></Tooltip>
        <Tooltip title="Hẹp hơn"><Button size="small" type="text" icon={<CompressOutlined />} disabled={w.w <= 1} onClick={() => patch({ ...w, w: w.w - 1 })} /></Tooltip>
        <Tooltip title="Cài đặt"><Button size="small" type="text" icon={<SettingOutlined />} onClick={() => setCfg(w)} /></Tooltip>
        <Tooltip title="Bỏ widget"><Button size="small" type="text" danger icon={<DeleteOutlined />} onClick={() => setEdit(edit!.filter(x => x.id !== w.id))} /></Tooltip></Space>}</header>
      <div className="wbody"><Body w={w} /></div></section>)}</div>
      : <Empty description="Dashboard trống. Bấm Sửa bố cục rồi Thêm widget." />}
    <Setting w={cfg} onClose={() => setCfg(null)} onChange={patch} />
    <Drawer open={adding} title="Thêm widget" size={420} onClose={() => setAdding(false)}><div className="kinds">{Object.entries(kinds).filter(([, k]) => !k.need || s.can(...k.need)).map(([type, k]) => <button key={type} type="button" onClick={() => { const w = { id: uid(), type, w: k.w, h: k.h, config: type === 'stat' ? { metric: 'late' } : {} }; setEdit([...(edit ?? []), w]); setAdding(false); if (type !== 'stat' && type !== 'flow' && type !== 'due' && type !== 'appts') setCfg(w) }}><b>{k.name}</b><small>{k.note}</small></button>)}</div></Drawer>
    <Modal open={!!naming} title={naming?.id ? 'Đổi tên dashboard' : 'Dashboard mới'} okText="Lưu" cancelText="Quay lại" confirmLoading={busy} okButtonProps={{ disabled: !naming?.name.trim() }} onCancel={() => setNaming(null)} onOk={async () => {
      if (!naming) return; const body = { name: naming.name, shared: naming.shared, widgets: naming.id ? cur!.widgets : plain }
      const r = await send(naming.id ? 'PUT' : 'POST', naming.id ? `/dashboards/${naming.id}` : '/dashboards', body); if (r) { setNaming(null); if (!naming.id) { setAt(r.data.id); setEdit(null) } } }}>
      {naming && <><Input autoFocus maxLength={100} placeholder="Ví dụ: Theo dõi doanh thu" value={naming.name} onChange={e => setNaming({ ...naming, name: e.target.value })} />
        {s.can('dashboards.edit') && <Checkbox style={{ marginTop: 12 }} checked={naming.shared} onChange={e => setNaming({ ...naming, shared: e.target.checked })}>Dùng chung cho mọi người</Checkbox>}
        {!naming.id && <p className="soft" style={{ marginTop: 8 }}>Dashboard mới bắt đầu từ bố cục mặc định.</p>}</>}
    </Modal>
  </Page>
}
