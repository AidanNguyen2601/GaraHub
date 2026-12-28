import { createContext, useContext, useMemo, useRef, useState, type CSSProperties, type PointerEvent as ReactPointerEvent, type ReactNode } from 'react'
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { App, Button, Checkbox, DatePicker, Drawer, Empty, Form, Image, Input, InputNumber, Modal, Popconfirm, Popover, Result, Select, Space, Spin, Switch, Table, TimePicker, Upload, type InputNumberProps, type SelectProps, type TableProps } from 'antd'
import { CameraOutlined, DeleteOutlined, FileExcelOutlined, HolderOutlined, PaperClipOutlined, PlusOutlined, SettingOutlined } from '@ant-design/icons'
import dayjs, { type Dayjs } from 'dayjs'
import { call, download, photo, type Role } from '../api'
import { usePref } from './prefs'
import { locale, tl } from '../i18n'

export interface Branch { id: number; code: string; name: string; city: string; address: string; phone: string; legalName: string; taxCode: string; cars: boolean; motos: boolean; open: string; close: string; breakFrom: string; breakTo: string; discountLimit: number; purchaseLimit: number }
export interface Session { user: { id: number; userName: string; fullName: string; role: Role; trades: string[] }; branch: Branch; branches: Branch[]; today: string; is: (...r: Role[]) => boolean; perms: string[]; /** Có ít nhất một trong các quyền; Quản trị chuỗi luôn có. */ can: (...p: string[]) => boolean; logout: () => void }
export const SessionCtx = createContext<Session>(null!)
export const useSession = () => useContext(SessionCtx)

export function useGet<T = any>(path: string | null, every?: number) { return useQuery<T>({ queryKey: [path], queryFn: () => call<T>('GET', path!), enabled: path !== null, refetchInterval: every }) }
/** Gọi API ghi: báo kết quả và làm mới dữ liệu đang hiển thị. */
export function useSend() {
  const { message } = App.useApp(), qc = useQueryClient()
  const m = useMutation({ mutationFn: (a: { method: string; path: string; body?: unknown }) => call(a.method, a.path, a.body) })
  const send = async <T = any,>(method: string, path: string, body?: unknown, ok: string | null = tl('Đã lưu.')): Promise<{ data: T } | null> => {
    try { const data = await m.mutateAsync({ method, path, body }); if (ok) message.success(ok); qc.invalidateQueries(); return { data } }
    catch (e) { message.error((e as Error).message, 6); return null }
  }
  return { send, busy: m.isPending }
}

// ---------- Tên gọi ----------
type M = Record<string, string>
export const roles: M = { Admin: tl('Quản trị chuỗi'), Manager: tl('Quản lý'), Foreman: tl('Quản đốc'), Advisor: tl('Cố vấn dịch vụ'), Technician: tl('Thợ sửa chữa'), Storekeeper: tl('Thủ kho'), Cashier: tl('Thu ngân'), Accountant: tl('Kế toán') }
export const vehicleKind: M = { Car: tl('Ô tô'), Moto: tl('Xe máy') }
export const trade: M = { Mechanic: tl('Máy gầm'), Electric: tl('Điện lạnh'), Tire: tl('Lốp'), Body: tl('Đồng'), Paint: tl('Sơn'), Care: tl('Chăm sóc xe') }
export const scheme: M = { Piece: tl('Khoán theo công đoạn'), Hours: tl('Giờ công định mức'), Percent: tl('Phần trăm tiền công'), Salary: tl('Lương tháng') }
export const appointment: M = { Booked: tl('Đã hẹn'), Arrived: tl('Đã đến'), NoShow: tl('Không đến'), Cancelled: tl('Đã hủy') }
export const payer: M = { Customer: tl('Khách trả'), Insurer: tl('Bảo hiểm trả'), Warranty: tl('Bảo hành') }
export const lineState: M = { Proposed: tl('Chờ duyệt'), Approved: tl('Đã duyệt'), Declined: tl('Từ chối') }
export const payMethod: M = { Cash: tl('Tiền mặt'), Transfer: tl('Chuyển khoản'), Card: tl('Thẻ'), Wallet: tl('Ví điện tử'), Account: tl('Ghi nợ công ty') }
export const payKind: M = { Deposit: tl('Đặt cọc'), Payment: tl('Thanh toán'), Refund: tl('Hoàn tiền') }
export const partnerKind: M = { Insurer: tl('Bảo hiểm'), Company: tl('Công ty có xe'), Supplier: tl('Nhà cung cấp') }
export const askKind: M = { Part: tl('Xin phụ tùng'), Extra: tl('Hư hỏng phát sinh') }
export const askStatus: M = { Open: tl('Chờ trả lời'), Done: tl('Đã nhận'), Refused: tl('Từ chối') }
export const moveKind: M = { Receive: tl('Nhận hàng mua'), Job: tl('Xuất cho lệnh'), JobReturn: tl('Lệnh trả lại'), TransferOut: tl('Chuyển đi'), TransferIn: tl('Chuyển đến'), Issue: tl('Xuất dùng'), Waste: tl('Hủy hàng'), Count: tl('Kiểm kê'), SupplierReturn: tl('Trả nhà cung cấp') }
export const purchaseStatus: M = { Pending: tl('Chờ duyệt'), Approved: tl('Chờ nhận hàng'), Received: tl('Đã nhận đủ'), Closed: tl('Đã đóng'), Cancelled: tl('Đã hủy') }
export const options = (m: M, only?: string[]) => (only ?? Object.keys(m)).map(value => ({ value, label: m[value] }))

// ---------- Trạng thái ----------
const tone: Record<string, string> = { Working: 'blue', Approved: 'blue', Booked: 'blue', Done: 'green', Ready: 'green', Received: 'mute', Arrived: 'green', Quoted: 'amber', Proposed: 'amber', Paused: 'amber', Checking: 'amber', Check: 'amber', Pending: 'amber', Open: 'amber', Declined: 'mute', NoShow: 'red' }
export const Tag = ({ v, m, c }: { v: string; m: M; c?: string }) => <span className={`tag ${c ?? tone[v] ?? 'mute'}`}>{m[v] ?? v}</span>

// ---------- Định dạng ----------
export const d = (v?: string | null) => v ? dayjs(v).format('DD/MM/YYYY') : ''
export const dm = (v?: string | null) => v ? dayjs(v).format('DD/MM') : ''
export const dt = (v?: string | null) => v ? dayjs(v).format('HH:mm DD/MM') : ''
export const hm = (v?: string | null) => v ? dayjs(v).format('HH:mm') : ''
export const ago = (v: string) => { const m = Math.max(0, dayjs().diff(v, 'minute')); return m < 60 ? tl('{0} phút', m) : m < 1440 ? tl('{0} giờ {1} phút', Math.floor(m / 60), m % 60) : tl('{0} ngày', Math.floor(m / 1440)) }
export const q = (v?: number | null) => v == null ? '' : v.toLocaleString(locale, { maximumFractionDigits: 3 })
export const money = (v?: number | null) => v == null ? '' : Math.round(v).toLocaleString(locale)
export const short = (v: number) => Math.abs(v) >= 1e9 ? (v / 1e9).toLocaleString(locale, { maximumFractionDigits: 2 }) + tl(' tỷ') : Math.abs(v) >= 1e6 ? (v / 1e6).toLocaleString(locale, { maximumFractionDigits: 1 }) + ' tr' : money(v)
export const pct = (v?: number | null) => v == null ? '' : v.toLocaleString(locale, { maximumFractionDigits: 1 }) + '%'
export const iso = (v: Dayjs) => v.format('YYYY-MM-DD')
export const fold = (s: string) => s.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd')
export const search = { filterOption: (s: string, o?: any) => fold(String(o?.label)).includes(fold(s)) }

// ---------- Khung ----------
export const Page = ({ title, extra, children }: { title: ReactNode; extra?: ReactNode; children: ReactNode }) => <><div className="head"><h1>{title}</h1><Space wrap>{extra}</Space></div>{children}</>
export const Panel = ({ title, extra, children, className = '' }: { title?: ReactNode; extra?: ReactNode; children: ReactNode; className?: string }) => <section className={`panel ${className}`}>{title && <h2><span>{title}</span>{extra}</h2>}{children}</section>
export function Load({ q: x, children }: { q: { error: unknown; data?: any; refetch: () => void }; children: (data: any) => ReactNode }) {
  if (x.data !== undefined) return <>{children(x.data)}</>
  if (x.error) return <Result status="warning" title={(x.error as Error).message} extra={<Button onClick={() => x.refetch()}>{tl('Tải lại')}</Button>} />
  return <div className="spin"><Spin /></div>
}
export const None = ({ text }: { text: ReactNode }) => <Empty image={Empty.PRESENTED_IMAGE_SIMPLE} description={text} />
export const Facts = ({ list }: { list: [string, ReactNode][] }) => <dl className="facts">{list.filter(x => x[1] !== null && x[1] !== undefined && x[1] !== '').map(([k, v]) => <div key={k}><dt>{k}</dt><dd>{v}</dd></div>)}</dl>
/** Hỏi một câu trước khi làm, có ô ghi lý do khi cần. */
export function Ask({ title, text, reason, ok, danger, onOk, children, extra }: { title: string; text?: ReactNode; reason?: string; ok: string; danger?: boolean; onOk: (reason: string) => Promise<unknown>; children: (open: () => void) => ReactNode; extra?: ReactNode }) {
  const [open, set] = useState(false), [why, setWhy] = useState(''), [busy, setBusy] = useState(false)
  return <>{children(() => { setWhy(''); set(true) })}<Modal open={open} title={title} okText={ok} cancelText={tl('Quay lại')} confirmLoading={busy} okButtonProps={{ danger, disabled: !!reason && !why.trim() }} onCancel={() => set(false)} onOk={async () => { setBusy(true); if (await onOk(why)) set(false); setBusy(false) }} destroyOnHidden>
    {text && <p>{text}</p>}{extra}{reason && <Input.TextArea autoFocus rows={2} maxLength={200} placeholder={reason} aria-label={reason} value={why} onChange={e => setWhy(e.target.value)} />}</Modal></>
}

// ---------- Bảng ----------
export type Col = { title: ReactNode; key?: string; dataIndex?: string; num?: boolean; money?: boolean; render?: (v: any, r: any) => ReactNode; text?: (r: any) => string | number | null; width?: number | string; className?: string; align?: 'right' | 'center'; fixed?: any; onCell?: any }
type GridProps = Omit<TableProps<any>, 'columns'> & { cols: (Col | false | null | undefined)[]; empty?: ReactNode; bar?: ReactNode; file?: string; whole?: () => Promise<any[]>; total?: boolean }
async function toExcel(name: string, cols: Col[], rows: any[]) {
  const { default: write } = await import('write-excel-file/browser')
  const list = cols.filter(c => typeof c.title === 'string' && c.title)
  const cell = (c: Col, r: any) => { const raw = c.text ? c.text(r) : c.dataIndex ? r[c.dataIndex] : null; if (raw == null || raw === '') return null; if (typeof raw === 'number') return { value: raw, type: Number, format: '#,##0.###' }; return { value: /^\d{4}-\d\d-\d\dT/.test(raw) ? dayjs(raw).format('HH:mm DD/MM/YYYY') : /^\d{4}-\d\d-\d\d$/.test(raw) ? d(raw) : String(raw), type: String } }
  await (write as any)([list.map(c => ({ value: c.title as string, fontWeight: 'bold', backgroundColor: '#DCE6F3' })), ...rows.map(r => list.map(c => cell(c, r)))], { columns: list.map(c => ({ width: c.num || c.money ? 16 : 24 })) }).toFile(`${name} ${dayjs().format('DD-MM-YYYY')}.xlsx`)
}
/** Số dòng mỗi trang cho người dùng chọn; máy chủ cho tối đa 100. */
export const pageSizes = [20, 50, 100]
const colId = (c: Col, i: number) => String(c.key ?? c.dataIndex ?? (typeof c.title === 'string' && c.title ? c.title : i))
/** Cột thao tác cuối bảng (không tiêu đề): luôn hiện, luôn đứng cuối. */
const isAction = (c: Col, i: number, n: number) => i === n - 1 && !c.title && !!c.key
type GridSet = { order?: string[]; hidden?: string[]; width?: Record<string, number> }

/** Ô tiêu đề cột: kéo cả ô để đổi chỗ, kéo mép phải để đổi độ rộng. */
function HeadCell({ col, onMove, onSize, ...p }: any) {
  const th = useRef<HTMLTableCellElement>(null), sizing = useRef(false), [over, setOver] = useState(false)
  if (!col) return <th {...p} />
  const grab = (e: ReactPointerEvent) => {
    e.preventDefault(); e.stopPropagation(); sizing.current = true
    const x0 = e.clientX, w0 = th.current!.offsetWidth
    const move = (v: PointerEvent) => onSize(col, Math.max(56, Math.round(w0 + v.clientX - x0)), th.current)
    const up = () => { sizing.current = false; removeEventListener('pointermove', move); removeEventListener('pointerup', up) }
    addEventListener('pointermove', move); addEventListener('pointerup', up)
  }
  return <th {...p} ref={th} data-col={col} draggable={!!onMove} className={`${p.className ?? ''} gcol${over ? ' over' : ''}`}
    onDragStart={e => { if (sizing.current) return e.preventDefault(); e.dataTransfer.setData('text/x-col', col); e.dataTransfer.effectAllowed = 'move' }}
    onDragOver={e => { if (e.dataTransfer.types.includes('text/x-col')) { e.preventDefault(); setOver(true) } }} onDragLeave={() => setOver(false)}
    onDrop={e => { setOver(false); const from = e.dataTransfer.getData('text/x-col'); if (from && from !== col) onMove?.(from, col) }}>
    {p.children}<span className="grip" role="separator" aria-label={tl('Kéo để đổi độ rộng cột')} onPointerDown={grab} onClick={e => e.stopPropagation()} onDoubleClick={e => { e.stopPropagation(); onSize(col, 0, th.current) }} /></th>
}
const head = { header: { cell: HeadCell } }

/** Chọn cột hiện và thứ tự cột; kéo dòng để đổi chỗ. */
function ColPicker({ list, set, save }: { list: { id: string; name: string }[]; set: GridSet; save: (v: GridSet | undefined) => void }) {
  const hidden = set.hidden ?? [], [drag, setDrag] = useState<string | null>(null)
  const move = (from: string, to: string) => { const o = list.map(x => x.id).filter(x => x !== from); o.splice(o.indexOf(to), 0, from); save({ ...set, order: o }) }
  return <div className="colpick">
    <p className="soft">{tl('Bỏ chọn để ẩn cột. Kéo dòng, hoặc kéo tiêu đề cột trên bảng, để đổi thứ tự.')}</p>
    {list.map(x => <div key={x.id} draggable onDragStart={() => setDrag(x.id)} onDragEnd={() => setDrag(null)} onDragOver={e => e.preventDefault()} onDrop={() => drag && drag !== x.id && move(drag, x.id)} className={drag === x.id ? 'drag' : ''}>
      <HolderOutlined className="soft" /><Checkbox checked={!hidden.includes(x.id)} disabled={!hidden.includes(x.id) && list.length - hidden.length <= 1} onChange={e => save({ ...set, hidden: e.target.checked ? hidden.filter(h => h !== x.id) : [...hidden, x.id] })}>{x.name}</Checkbox></div>)}
    <Button size="small" block onClick={() => save(undefined)} style={{ marginTop: 8 }}>{tl('Về mặc định')}</Button></div>
}

/** file: tên tệp khi xuất Excel; có thì hiện nút xuất. whole: lấy đủ mọi trang. total: cộng các cột số ở dòng cuối.
 *  id: tên lưu cấu hình cột; mặc định ghép từ trang và tên các cột. */
export function Grid({ cols, empty, bar, file, whole, total, id, ...p }: GridProps & { id?: string }) {
  const { message } = App.useApp(), [busy, setBusy] = useState(false)
  const all = cols.filter(Boolean) as Col[], rows = (p.dataSource ?? []) as any[]
  const named = all.map((c, i) => ({ c, id: colId(c, i), action: isAction(c, i, all.length) }))
  const key = `grid:${location.pathname}:${id ?? file ?? named.map(x => x.id).join(',')}`
  const [set, save] = usePref<GridSet>(key, {}), [size, setSize] = usePref<number>('pageSize', 50)
  // Thứ tự đã lưu trước, cột mới thêm giữ chỗ cũ ở cuối; cột thao tác luôn cuối.
  const order = set.order ?? [], rank = (x: string) => { const k = order.indexOf(x); return k < 0 ? order.length + named.findIndex(n => n.id === x) : k }
  const main = named.filter(x => !x.action).sort((a, b) => rank(a.id) - rank(b.id)), act = named.filter(x => x.action)
  const shown = [...main.filter(x => !set.hidden?.includes(x.id)), ...act], list = shown.map(x => x.c)
  const width = set.width ?? {}, sized = Object.keys(width).length > 0
  const pick = main.filter(x => typeof x.c.title === 'string' && x.c.title).map(x => ({ id: x.id, name: x.c.title as string }))
  const onMove = (from: string, to: string) => { const o = main.map(x => x.id).filter(x => x !== from); o.splice(o.indexOf(to), 0, from); save({ ...set, order: o }) }
  // Lần đầu kéo độ rộng: đo mọi cột đang hiện để bảng chuyển sang độ rộng cố định mà không nhảy.
  const onSize = (col: string, w: number, th: HTMLElement | null) => {
    if (w === 0) { const { [col]: _, ...rest } = width; return save({ ...set, width: Object.keys(rest).length ? rest : undefined }) }
    const base = sized ? width : Object.fromEntries([...(th?.parentElement?.querySelectorAll<HTMLElement>('th[data-col]') ?? [])].map(h => [h.dataset.col!, h.offsetWidth]))
    save({ ...set, width: { ...base, [col]: w } })
  }
  const own = p.pagination, serverSide = own !== undefined
  const pagination = serverSide ? own : rows.length > pageSizes[0] ? { pageSize: size, showSizeChanger: true, pageSizeOptions: pageSizes, showTotal: (n: number) => tl('{0} dòng', q(n)), onChange: (_: number, n: number) => n !== size && setSize(n) } : false
  const tools = pick.length >= 3 && <Popover trigger="click" placement="bottomRight" title={tl('Cột hiển thị')} content={<ColPicker list={pick} set={set} save={save} />}><Button icon={<SettingOutlined />} aria-label={tl('Cấu hình cột')}>{sized || set.hidden?.length || set.order ? tl('Cột (đã chỉnh)') : tl('Cột')}</Button></Popover>
  return <>{(bar || file || tools) && <div className="bar"><div>{bar}</div><Space wrap>{tools}{file && <Button icon={<FileExcelOutlined />} disabled={!rows.length} loading={busy} onClick={async () => { setBusy(true); try { await toExcel(file, list, whole ? await whole() : rows) } catch (e) { message.error((e as Error).message) } setBusy(false) }}>{tl('Xuất Excel')}</Button>}</Space></div>}
    <Table<any> rowKey="id" size="middle" components={head} tableLayout={sized ? 'fixed' : undefined} className={sized ? 'sized' : undefined} scroll={{ x: sized ? Object.entries(width).filter(([k]) => shown.some(x => x.id === k)).reduce((a, [, v]) => a + v, 0) + 80 : 'max-content' }} pagination={pagination} locale={{ emptyText: <None text={empty ?? tl('Chưa có dữ liệu')} /> }} {...(({ pagination: _, ...x }) => x)(p)}
      columns={shown.map(({ c: { num, money: m, text: _, ...c }, id: k, action }, i) => ({ ...c, width: width[k] ?? c.width, fixed: i > 0 && action && innerWidth > 900 ? 'right' as const : undefined, key: k, align: num || m ? 'right' as const : c.align, className: `${c.className ?? ''} ${num || m ? 'num' : ''}`, render: c.render ?? (num ? q : m ? money : undefined), onHeaderCell: () => ({ col: k, onMove: action ? undefined : onMove, onSize }) as any }))}
      summary={total && rows.length ? () => <Table.Summary.Row className="sum">{list.map((c, i) => <Table.Summary.Cell key={i} index={i} align={c.num || c.money ? 'right' : undefined}>{i === 0 ? tl('Tổng') : (c.num || c.money) && c.dataIndex ? (c.money ? money : q)(rows.reduce((a, r) => a + (Number(r[c.dataIndex!]) || 0), 0)) : ''}</Table.Summary.Cell>)}</Table.Summary.Row> : undefined} /></>
}
/** Danh sách lấy từng trang từ máy chủ. Dùng: <Grid {...list.grid} />. Số dòng mỗi trang theo lựa chọn của người dùng. */
export function useList(path: string) {
  const [size, setSize] = usePref<number>('pageSize', 50), [at, setAt] = useState({ path, page: 1 }), page = at.path === path ? at.page : 1
  const url = (p: number, n: number) => `${path}${path.includes('?') ? '&' : '?'}page=${p}&size=${n}`
  const r = useQuery<any>({ queryKey: [url(page, size)], queryFn: () => call('GET', url(page, size)), placeholderData: keepPreviousData })
  const total = r.data?.total ?? 0
  const whole = async () => { const all: any[] = []; for (let p = 1; p <= 100; p++) { const x = await call('GET', url(p, 100)); all.push(...x.items); if (all.length >= x.total) break } return all }
  return { data: r.data, error: r.error, grid: { loading: r.isLoading, dataSource: r.data?.items, whole, pagination: total > pageSizes[0] ? { current: page, pageSize: size, total, showSizeChanger: true, pageSizeOptions: pageSizes, showTotal: (n: number) => tl('{0} dòng', q(n)), onChange: (p: number, n: number) => { if (n !== size) { setSize(n); setAt({ path, page: 1 }) } else setAt({ path, page: p }) } } : false as const } }
}

// ---------- Ô nhập ----------
export const Num = (p: InputNumberProps<number>) => <InputNumber<number> controls={false} style={{ width: '100%' }} {...p} formatter={v => { if (v == null) return ''; const [a, b] = `${v}`.split('.'); return a.replace(/\B(?=(\d{3})+(?!\d))/g, '.') + (b === undefined ? '' : ',' + b) }} parser={v => Number((v ?? '').replaceAll('.', '').replace(',', '.').replace(/[^\d.-]/g, ''))} />
export const DateIn = ({ value, onChange, allowClear = false, ...p }: { value?: string | null; onChange?: (v: string | null) => void; allowClear?: boolean; disabled?: boolean; id?: string; min?: string }) => <DatePicker format="DD/MM/YYYY" style={{ width: '100%', minWidth: 130 }} allowClear={allowClear} id={p.id} disabled={p.disabled} minDate={p.min ? dayjs(p.min) : undefined} value={value ? dayjs(value) : null} onChange={v => onChange?.(v ? iso(v) : null)} />
export const TimeIn = ({ value, onChange, id }: { value?: string; onChange?: (v: string) => void; id?: string }) => <TimePicker id={id} format="HH:mm" minuteStep={5} allowClear={false} needConfirm={false} style={{ width: '100%' }} value={value ? dayjs('2000-01-01T' + value) : null} onChange={v => v && onChange?.(v.format('HH:mm:ss'))} />
export const StampIn = ({ value, onChange, id }: { value?: string; onChange?: (v: string) => void; id?: string }) => <DatePicker id={id} showTime={{ format: 'HH:mm', minuteStep: 5 }} format="HH:mm DD/MM/YYYY" allowClear={false} needConfirm={false} style={{ width: '100%' }} value={value ? dayjs(value) : null} onChange={v => v && onChange?.(v.format('YYYY-MM-DDTHH:mm:00') + '+07:00')} />
export function Pick({ from, label = x => x.name, only, ...p }: SelectProps & { from: string; label?: (x: any) => string; only?: (x: any) => boolean }) {
  const list = useGet<any[]>(from).data ?? []
  return <Select placeholder={tl('Chọn')} popupMatchSelectWidth={false} style={{ width: '100%' }} {...p} showSearch={search} options={list.filter(x => (x.isActive !== false && (!only || only(x))) || x.id === p.value).map(x => ({ value: x.id, label: label(x) }))} />
}
export function usePeriod(first: [Dayjs, Dayjs]) {
  const [r, set] = useState(first), now = dayjs()
  return { from: iso(r[0]), to: iso(r[1]), qs: `from=${iso(r[0])}&to=${iso(r[1])}`, picker: <DatePicker.RangePicker value={r} allowClear={false} format="DD/MM/YYYY" onChange={v => v && set(v as [Dayjs, Dayjs])} presets={[{ label: tl('Hôm nay'), value: [now, now] }, { label: tl('7 ngày qua'), value: [now.subtract(6, 'day'), now] }, { label: tl('Tháng này'), value: [now.startOf('month'), now] }, { label: tl('Tháng trước'), value: [now.subtract(1, 'month').startOf('month'), now.subtract(1, 'month').endOf('month')] }]} /> }
}

// ---------- Danh mục thêm, sửa ----------
export type FieldDef = { name: string; label: string; kind?: 'text' | 'area' | 'num' | 'money' | 'switch' | 'date' | 'time' | 'stamp' | 'select' | 'tags' | 'pick' | 'custom'; options?: { value: any; label: string }[]; from?: string; pickLabel?: (x: any) => string; only?: (x: any) => boolean; multiple?: boolean; required?: boolean; half?: boolean; hint?: ReactNode; first?: any; render?: (form: any) => ReactNode; suffix?: string }
export const FieldItem = ({ f, form }: { f: FieldDef; form?: any }) => {
  if (f.kind === 'custom') return <div className="full">{f.render!(form)}</div>
  const c = f.kind === 'area' ? <Input.TextArea autoSize={{ minRows: 2, maxRows: 6 }} /> : f.kind === 'num' || f.kind === 'money' ? <Num suffix={f.kind === 'money' ? tl('đ') : f.suffix} /> : f.kind === 'switch' ? <Switch /> : f.kind === 'date' ? <DateIn allowClear={!f.required} /> : f.kind === 'time' ? <TimeIn /> : f.kind === 'stamp' ? <StampIn /> : f.kind === 'select' ? <Select options={f.options} showSearch={search} mode={f.multiple ? 'multiple' : undefined} /> : f.kind === 'tags' ? <Select mode="tags" options={f.options} tokenSeparators={[',']} /> : f.kind === 'pick' ? <Pick from={f.from!} label={f.pickLabel} only={f.only} allowClear={!f.required} mode={f.multiple ? 'multiple' : undefined} /> : <Input />
  return <Form.Item className={f.half ? '' : 'full'} name={f.name} label={f.label} valuePropName={f.kind === 'switch' ? 'checked' : 'value'} extra={f.hint} rules={f.required ? [{ required: true, message: tl('Nhập {0}', f.label.toLowerCase()) }] : undefined}>{c}</Form.Item>
}
export function EditForm({ open, title, value, fields, onClose, onSave, wide }: { open: boolean; title: string; value: any; fields: FieldDef[]; onClose: () => void; onSave: (v: any) => Promise<unknown>; wide?: boolean }) {
  const [form] = Form.useForm(), [busy, setBusy] = useState(false)
  const start = useMemo(() => ({ ...Object.fromEntries(fields.filter(f => f.first !== undefined).map(f => [f.name, f.first])), ...value }), [value, open])
  return <Drawer open={open} title={title} size={wide ? 760 : 520} onClose={onClose} destroyOnHidden footer={<Space><Button type="primary" loading={busy} onClick={() => form.submit()}>{tl('Lưu')}</Button><Button onClick={onClose}>{tl('Đóng')}</Button></Space>}>
    <Form form={form} layout="vertical" className="form2" initialValues={start} onFinish={async v => { setBusy(true); if (await onSave({ ...value, ...form.getFieldsValue(true), ...v })) onClose(); setBusy(false) }}>{fields.map(f => <FieldItem key={f.name} f={f} form={form} />)}</Form></Drawer>
}
/** Trang danh mục: bảng, nút thêm, ngăn sửa. */
export function Catalog({ path, name, cols, fields, can = true, wide, blank = {}, remove, filter, bar, extra, map = v => v }: { path: string; name: string; cols: (Col | false)[]; fields: FieldDef[]; can?: boolean; wide?: boolean; blank?: any; remove?: boolean; filter?: (x: any) => boolean; bar?: ReactNode; extra?: (x: any) => ReactNode; map?: (v: any) => any }) {
  const list = useGet<any[]>(path), { send } = useSend(), [edit, setEdit] = useState<any>(null), base = path.split('?')[0]
  return <><Grid loading={list.isLoading} dataSource={filter ? list.data?.filter(filter) : list.data} bar={<Space wrap>{can && <Button type="primary" icon={<PlusOutlined />} onClick={() => setEdit({ ...blank, isActive: true })}>{tl('Thêm')} {name}</Button>}{bar}</Space>}
    cols={[...cols, { title: '', key: 'x', align: 'right', render: (_, x) => <Space>{extra?.(x)}{can && <Button size="small" onClick={() => setEdit(x)}>{tl('Sửa')}</Button>}{can && remove && <Popconfirm title={tl('Xóa {0} này?', name)} okText={tl('Xóa')} cancelText={tl('Quay lại')} onConfirm={() => send('DELETE', `${base}/${x.id}`, undefined, tl('Đã xóa.'))}><Button size="small" danger icon={<DeleteOutlined />} aria-label={tl('Xóa')} /></Popconfirm>}</Space> }]} />
    <EditForm open={!!edit} wide={wide} title={edit?.id ? tl('Sửa {0}', name) : tl('Thêm {0}', name)} value={edit} fields={fields} onClose={() => setEdit(null)} onSave={v => send(edit.id ? 'PUT' : 'POST', edit.id ? `${base}/${edit.id}` : base, map(v))} /></>
}
export const active: Col = { title: tl('Đang dùng'), dataIndex: 'isActive', render: v => v ? tl('Có') : <span className="mute">{tl('Đã tắt')}</span>, text: r => r.isActive ? tl('Có') : tl('Không') }

/** Ảnh cần phiên đăng nhập mới tải được; bấm để xem to. */
export function Photo({ id, name, onRemove }: { id: string; name: string; onRemove?: () => void }) {
  const x = useQuery({ queryKey: ['photo', id], queryFn: () => photo(id), staleTime: Infinity })
  return <span className="thumb">{x.data ? <Image src={x.data} alt={name} width={112} height={84} /> : <i />}{onRemove && <Popconfirm title={tl('Xóa ảnh này?')} okText={tl('Xóa')} cancelText={tl('Quay lại')} onConfirm={onRemove}><Button size="small" danger icon={<DeleteOutlined />} aria-label={tl('Xóa {0}', name)} /></Popconfirm>}</span>
}
/** Ảnh, tệp của một đối tượng: job:1, step:2, ask:3, purchase:4. */
export function Attach({ owner, canAdd = true, label = tl('Thêm ảnh') }: { owner: string; canAdd?: boolean; label?: string }) {
  const { message } = App.useApp(), list = useGet<any[]>(`/files?owner=${owner}`), { send } = useSend(), [busy, setBusy] = useState(false)
  if (!canAdd && !list.data?.length) return null
  return <div className="files">{list.data?.map(f => f.contentType.startsWith('image/') ? <Photo key={f.id} id={f.id} name={f.name} onRemove={canAdd ? () => send('DELETE', `/files/${f.id}`, undefined, tl('Đã xóa.')) : undefined} /> : <Button key={f.id} icon={<PaperClipOutlined />} onClick={() => download(f.id, f.name).catch(e => message.error(e.message))}>{f.name}</Button>)}
    {canAdd && <Upload showUploadList={false} accept="image/jpeg,image/png,image/webp,application/pdf" multiple customRequest={async ({ file }) => { setBusy(true); try { const b = new FormData(); b.append('file', file as File); await call('POST', `/files?owner=${owner}`, b); await list.refetch() } catch (e) { message.error((e as Error).message) } setBusy(false) }}><Button icon={<CameraOutlined />} loading={busy}>{label}</Button></Upload>}</div>
}

// ---------- Thu tiền ----------
export function PayModal({ open, title, amount, kinds = ['Payment'], partnerId, account, onClose, onOk }: { open: boolean; title: string; amount: number; kinds?: string[]; partnerId?: number | null; account?: boolean; onClose: () => void; onOk: (v: any) => Promise<unknown> }) {
  const [form] = Form.useForm(), [busy, setBusy] = useState(false), kind = Form.useWatch('kind', form), method = Form.useWatch('method', form)
  return <Modal open={open} title={title} onCancel={onClose} okText={kind === 'Refund' ? tl('Hoàn tiền') : tl('Thu tiền')} cancelText={tl('Quay lại')} confirmLoading={busy} onOk={() => form.submit()} destroyOnHidden><Form form={form} layout="vertical" initialValues={{ kind: kinds[0], method: account && partnerId ? 'Account' : 'Transfer', amount: amount > 0 ? amount : undefined, partnerId }} onFinish={async v => { setBusy(true); if (await onOk(v)) onClose(); setBusy(false) }}>
    {kinds.length > 1 ? <Form.Item name="kind" label={tl('Loại phiếu')}><Select options={options(payKind, kinds)} /></Form.Item> : <Form.Item name="kind" hidden><Input /></Form.Item>}
    <Form.Item name="method" label={tl('Hình thức')}><Select options={options(payMethod, account && kind === 'Payment' ? undefined : ['Cash', 'Transfer', 'Card', 'Wallet'])} /></Form.Item>
    {method === 'Account' && <Form.Item name="partnerId" label={tl('Công ty nhận nợ')} rules={[{ required: true, message: tl('Chọn công ty') }]}><Pick from="/partners?kind=Company" /></Form.Item>}
    <Form.Item name="amount" label={tl('Số tiền')} rules={[{ required: true, message: tl('Nhập số tiền') }]}><Num suffix={tl('đ')} autoFocus /></Form.Item><Form.Item name="ref" label={tl('Mã giao dịch, ghi chú')}><Input maxLength={100} /></Form.Item></Form></Modal>
}

// ---------- Biểu đồ nhỏ ----------
/** Cột theo ngày; một chuỗi số, nhãn ở cột đang trỏ và cột cao nhất. */
export function Columns({ data, format = short, label, height = 150 }: { data: { key: string; value: number; name: string; soft?: boolean }[]; format?: (n: number) => string; label: string; height?: number }) {
  const [on, set] = useState<number | null>(null), max = Math.max(1, ...data.map(x => x.value)), top = data.findIndex(x => x.value === max), at = on ?? top
  return <figure className="cols" role="img" aria-label={`${label}: ${data.map(x => `${x.name} ${format(x.value)}`).join(', ')}`} style={{ '--h': `${height}px` } as CSSProperties} onMouseLeave={() => set(null)}>{data.map((x, i) => <div key={x.key} onMouseEnter={() => set(i)} className={i === at ? 'on' : ''}>{i === at && <b>{format(x.value)}</b>}<i className={x.soft ? 'soft' : ''} style={{ height: `calc((100% - 22px) * ${Math.max(0, x.value) / max})` }} />{(data.length <= 16 || i % Math.ceil(data.length / 12) === 0) && <span>{x.name}</span>}</div>)}</figure>
}
export const Bars = ({ data, format = money }: { data: { name: ReactNode; value: number }[]; format?: (n: number) => string }) => { const max = Math.max(1, ...data.map(x => x.value)); return <div className="hbars">{data.map((x, i) => <div key={i}><span>{x.name}</span><i><b style={{ width: `${Math.max(0, x.value) / max * 100}%` }} /></i><span className="num">{format(x.value)}</span></div>)}</div> }
export const Toggle = ({ value, onChange, children }: { value: boolean; onChange: (v: boolean) => void; children: ReactNode }) => <Checkbox checked={value} onChange={e => onChange(e.target.checked)}>{children}</Checkbox>

/** Phút thành giờ phút: 95 → 1 giờ 35. */
export const mins = (v?: number | null) => v == null ? '' : v < 60 ? tl('{0} phút', Math.round(v)) : tl('{0} giờ{1}', Math.floor(v / 60), Math.round(v % 60) ? ` ${Math.round(v % 60)}` : '')
export const hours = (v?: number | null) => v == null ? '' : (v / 60).toLocaleString(locale, { maximumFractionDigits: 1 })
/** Mốc giờ: trong hôm nay chỉ ghi giờ. */
export const when = (v?: string | null) => !v ? '' : dayjs(v).isSame(dayjs(), 'day') ? dayjs(v).format('HH:mm') : dayjs(v).format('HH:mm DD/MM')
