import { useEffect, useMemo, useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { Alert, Button, Drawer, Empty, Input, Popconfirm, Select, Space, Table, Tabs, Tree } from 'antd'
import { DeleteOutlined, EditOutlined, PlayCircleOutlined, PlusOutlined, ReloadOutlined } from '@ant-design/icons'
import { call } from '../../api'
import { DateIn, Grid, Num, Page, Panel, useGet, useSend, useSession, type Col } from '../ui'
import { DataChart, fmt, type ChartSpec, type ColFmt, type Data } from '../chart'
import { locale, tl } from '../../i18n'

export type DsParam = { name: string; label?: string; type?: 'date' | 'text' | 'number'; def?: string }
export type Dataset = { id: number; name: string; folder: string; note: string; sql?: string | null; params: DsParam[]; columns: ColFmt[]; chart: ChartSpec; groupIds: number[]; updatedAt: string; updatedBy: string }
export type Result = Data & { cut: boolean; ms: number }

const formats = [['text', tl('Chữ')], ['number', tl('Số')], ['money', tl('Tiền')], ['percent', tl('Phần trăm')], ['date', tl('Ngày')], ['datetime', tl('Ngày giờ')]].map(([value, label]) => ({ value, label }))
const charts = [['none', tl('Không vẽ')], ['bar', tl('Cột')], ['line', tl('Đường')], ['pie', tl('Tròn')], ['number', tl('Một con số')]].map(([value, label]) => ({ value, label }))
const dateDefs = [['today', tl('Hôm nay')], ['-6d', tl('7 ngày trước')], ['-29d', tl('30 ngày trước')], ['month', tl('Đầu tháng này')], ['prevmonth', tl('Đầu tháng trước')], ['year', tl('Đầu năm')]]

/** Giá trị mặc định của tham số, tính ở trình duyệt để hiện lên ô nhập. */
export function paramDefault(p: DsParam): any {
  const d = (p.def ?? '').trim().toLowerCase()
  if (p.type === 'date') {
    const t = new Date(), iso = (x: Date) => `${x.getFullYear()}-${String(x.getMonth() + 1).padStart(2, '0')}-${String(x.getDate()).padStart(2, '0')}`
    if (!d || d === 'today') return iso(t)
    if (d === 'month') return iso(new Date(t.getFullYear(), t.getMonth(), 1))
    if (d === 'prevmonth') return iso(new Date(t.getFullYear(), t.getMonth() - 1, 1))
    if (d === 'year') return iso(new Date(t.getFullYear(), 0, 1))
    const m = /^([+-]?\d+)d$/.exec(d); if (m) return iso(new Date(t.getFullYear(), t.getMonth(), t.getDate() + +m[1]))
    return /^\d{4}-\d\d-\d\d$/.test(d) ? d : iso(t)
  }
  if (p.type === 'number') return d === '' ? null : Number(d)
  return p.def ?? ''
}
export const defaults = (ps: DsParam[]) => Object.fromEntries(ps.filter(p => p.name).map(p => [p.name, paramDefault(p)]))

/** Chạy một dataset đã lưu. */
export function useRun(id: number | null | undefined, values: Record<string, any> | null, every?: number) {
  return useQuery<Result>({ queryKey: ['ds-run', id, values], queryFn: () => call('POST', `/datasets/${id}/run`, { values }), enabled: !!id && !!values, refetchInterval: every, staleTime: 30_000 })
}

/** Bảng kết quả: cột theo cấu hình, xuất Excel, chọn cột như mọi bảng khác. */
export function ResultGrid({ data, cols, file, id }: { data: Data; cols: ColFmt[]; file?: string; id?: string }) {
  const rows = useMemo(() => data.rows.map((r, k) => Object.fromEntries([['id', k], ...r.map((v, i) => [`c${i}`, v])])), [data])
  const list: Col[] = data.columns.map((c, i) => ({ c, i, f: cols.find(x => x.key === c.key) })).filter(x => !x.f?.hidden).map(({ c, i, f }) => {
    const k = f?.format || (c.type === 'number' ? 'number' : c.type), num = k === 'number' || k === 'money' || k === 'percent'
    return { title: f?.label || c.key, key: c.key, dataIndex: `c${i}`, align: num ? 'right' as const : undefined, className: num ? 'num' : '', render: (v: any) => fmt(v, k, c.type), text: (r: any) => r[`c${i}`] }
  })
  return <Grid id={id} dataSource={rows} cols={list} file={file} total={false} />
}

function ParamBar({ params, values, onChange, onRun, busy }: { params: DsParam[]; values: Record<string, any>; onChange: (v: Record<string, any>) => void; onRun: () => void; busy?: boolean }) {
  return <div className="params">{params.filter(p => p.name).map(p => <label key={p.name}>{p.label || p.name}
    {p.type === 'date' ? <DateIn value={values[p.name]} onChange={v => onChange({ ...values, [p.name]: v })} /> : p.type === 'number' ? <Num value={values[p.name]} onChange={v => onChange({ ...values, [p.name]: v })} /> : <Input value={values[p.name]} onChange={e => onChange({ ...values, [p.name]: e.target.value })} onPressEnter={onRun} />}</label>)}
    <Button type="primary" icon={<PlayCircleOutlined />} loading={busy} onClick={onRun}>{tl('Xem báo cáo')}</Button></div>
}

function Viewer({ ds, onEdit }: { ds: Dataset; onEdit?: () => void }) {
  const [values, setValues] = useState(() => defaults(ds.params)), [asked, setAsked] = useState<Record<string, any> | null>(() => defaults(ds.params))
  useEffect(() => { const v = defaults(ds.params); setValues(v); setAsked(v) }, [ds.id, ds.updatedAt])
  const run = useRun(ds.id, asked)
  return <Panel title={ds.name} extra={<Space>{onEdit && <Button size="small" icon={<EditOutlined />} onClick={onEdit}>{tl('Sửa')}</Button>}<Button size="small" icon={<ReloadOutlined />} onClick={() => run.refetch()} aria-label={tl('Chạy lại')} /></Space>}>
    {ds.note && <p className="soft">{ds.note}</p>}
    <ParamBar params={ds.params} values={values} onChange={setValues} busy={run.isFetching} onRun={() => { setAsked({ ...values }); if (JSON.stringify(values) === JSON.stringify(asked)) run.refetch() }} />
    {run.error ? <Alert type="error" title={(run.error as Error).message} /> : run.data && <>
      {run.data.cut && <Alert type="warning" title={tl('Chỉ hiện 5.000 dòng đầu. Thu hẹp điều kiện để xem đủ.')} style={{ marginBottom: 10 }} />}
      <DataChart spec={ds.chart} data={run.data} cols={ds.columns} />
      <p className="soft small">{run.data.rows.length.toLocaleString(locale)} {tl('dòng,')} {run.data.ms} ms</p>
      <ResultGrid data={run.data} cols={ds.columns} file={ds.name} id={`ds:${ds.id}`} /></>}
  </Panel>
}

/** Ngăn soạn dataset: SQL, tham số, định dạng cột, biểu đồ, ai được xem. */
function Designer({ ds, onClose, onSaved }: { ds: Partial<Dataset> | null; onClose: () => void; onSaved: (id: number) => void }) {
  const { send, busy } = useSend(), groups = useGet<any[]>(ds ? '/groups' : null), schema = useGet<any[]>(ds ? '/datasets/schema' : null)
  const [d, setD] = useState<Partial<Dataset>>({}), [res, setRes] = useState<Result | null>(null), [err, setErr] = useState(''), [running, setRunning] = useState(false), [tab, setTab] = useState('sql')
  useEffect(() => { if (ds) { setD({ name: '', folder: '', note: '', sql: 'SELECT\n  \nFROM "Jobs" j\nWHERE j."BranchId" = @branch', params: [], columns: [], chart: { type: 'none' }, groupIds: [], ...ds }); setRes(null); setErr(''); setTab('sql') } }, [ds])
  const params = d.params ?? [], cols = d.columns ?? [], chart = d.chart ?? {}
  const tryRun = async () => { setRunning(true); setErr(''); try { setRes(await call('POST', '/datasets/try', { sql: d.sql, params, values: defaults(params) })) } catch (e) { setErr((e as Error).message); setRes(null) } setRunning(false) }
  const known = res?.columns ?? cols.map(c => ({ key: c.key, type: 'text' }))
  const colOf = (k: string) => cols.find(c => c.key === k) ?? { key: k }
  const setCol = (k: string, v: Partial<ColFmt>) => setD({ ...d, columns: [...cols.filter(c => c.key !== k), { ...colOf(k), ...v }] })
  const insert = (text: string) => setD({ ...d, sql: `${d.sql ?? ''}${text}` })
  const tree = (schema.data ?? []).map((t: any) => ({ title: t.table, key: t.table, children: t.columns.map((c: any) => ({ title: <span>{c.name} <small>{c.type}</small></span>, key: `${t.table}.${c.name}`, isLeaf: true })) }))
  return <Drawer open={!!ds} onClose={onClose} size="min(1180px, 100vw)" title={d.id ? tl('Sửa báo cáo: {0}', d.name) : tl('Báo cáo động mới')} destroyOnHidden
    footer={<Space><Button type="primary" loading={busy} onClick={async () => { const r = await send(d.id ? 'PUT' : 'POST', d.id ? `/datasets/${d.id}` : '/datasets', d); if (r) onSaved(d.id ?? r.data.id) }}>{tl('Lưu')}</Button><Button onClick={onClose}>{tl('Đóng')}</Button></Space>}>
    <div className="form2"><label className="fl">{tl('Tên báo cáo')}<Input value={d.name} maxLength={150} onChange={e => setD({ ...d, name: e.target.value })} /></label><label className="fl">{tl('Thư mục')}<Input value={d.folder} maxLength={100} placeholder={tl('Ví dụ: Doanh thu')} onChange={e => setD({ ...d, folder: e.target.value })} /></label>
      <label className="full fl">{tl('Mô tả')}<Input value={d.note} maxLength={1000} onChange={e => setD({ ...d, note: e.target.value })} /></label>
      <label className="full fl">{tl('Nhóm quyền được xem')}<Select mode="multiple" allowClear placeholder={tl('Để trống: ai có quyền Báo cáo động cũng xem được')} value={d.groupIds} onChange={v => setD({ ...d, groupIds: v })} options={(groups.data ?? []).map(g => ({ value: g.id, label: g.name }))} /></label></div>
    <Tabs activeKey={tab} onChange={setTab} items={[
      { key: 'sql', label: tl('Câu truy vấn'), children: <div className="sqlbox"><div>
        <Input.TextArea className="sql" spellCheck={false} autoSize={{ minRows: 14, maxRows: 30 }} value={d.sql ?? ''} onChange={e => setD({ ...d, sql: e.target.value })} />
        <p className="soft small">{tl('SQL của PostgreSQL, một câu SELECT hoặc WITH. Tên bảng, cột đặt trong ngoặc kép:')} <code>"Jobs"."Status"</code>{tl('. Tham số dựng sẵn:')} <code>@branch</code> {tl('chi nhánh đang chọn,')} <code>@branches</code> {tl('các chi nhánh được vào (dùng')} <code>= ANY(@branches)</code>), <code>@me</code> {tl('người đang xem. Nên luôn lọc theo chi nhánh. Truy vấn chạy chỉ đọc, tối đa 15 giây, 5.000 dòng.')}</p>
        <Button icon={<PlayCircleOutlined />} loading={running} onClick={tryRun}>{tl('Chạy thử')}</Button></div>
        <div className="schema"><b>{tl('Bảng và cột')}</b><Tree showLine selectable onSelect={k => { const s = String(k[0] ?? ''); if (s) insert(s.includes('.') ? ` "${s.split('.')[0]}"."${s.split('.')[1]}"` : ` "${s}"`) }} treeData={tree} height={420} /></div></div> },
      { key: 'p', label: tl('Tham số ({0})', params.length), children: <><p className="soft">{tl('Dùng trong câu truy vấn bằng')} <code>{tl('@tên')}</code>{tl('. Ngày mặc định: hôm nay, số ngày trước (ví dụ -6d), đầu tháng, đầu năm.')}</p>
        <Table size="small" rowKey={(_, i) => String(i)} pagination={false} dataSource={params} columns={[
          { title: tl('Tên'), render: (_, p, i) => <Input value={p.name} placeholder="from" onChange={e => setD({ ...d, params: params.map((x, k) => k === i ? { ...x, name: e.target.value.replace(/[^A-Za-z0-9_]/g, '') } : x) })} /> },
          { title: tl('Nhãn'), render: (_, p, i) => <Input value={p.label} placeholder={tl('Từ ngày')} onChange={e => setD({ ...d, params: params.map((x, k) => k === i ? { ...x, label: e.target.value } : x) })} /> },
          { title: tl('Kiểu'), width: 130, render: (_, p, i) => <Select style={{ width: '100%' }} value={p.type ?? 'text'} onChange={v => setD({ ...d, params: params.map((x, k) => k === i ? { ...x, type: v, def: '' } : x) })} options={[{ value: 'date', label: tl('Ngày') }, { value: 'number', label: tl('Số') }, { value: 'text', label: tl('Chữ') }]} /> },
          { title: tl('Mặc định'), render: (_, p, i) => p.type === 'date' ? <Select style={{ width: '100%' }} value={p.def || 'today'} onChange={v => setD({ ...d, params: params.map((x, k) => k === i ? { ...x, def: v } : x) })} options={dateDefs.map(([value, label]) => ({ value, label }))} /> : <Input value={p.def} onChange={e => setD({ ...d, params: params.map((x, k) => k === i ? { ...x, def: e.target.value } : x) })} /> },
          { title: '', width: 50, render: (_, __, i) => <Button danger size="small" icon={<DeleteOutlined />} aria-label={tl('Bỏ tham số')} onClick={() => setD({ ...d, params: params.filter((_, k) => k !== i) })} /> }]} />
        <Button icon={<PlusOutlined />} style={{ marginTop: 8 }} onClick={() => setD({ ...d, params: [...params, { name: '', label: '', type: 'date', def: 'today' }] })}>{tl('Thêm tham số')}</Button></> },
      { key: 'c', label: tl('Cột và biểu đồ'), children: <>{!res && <Alert type="info" title={tl('Bấm Chạy thử ở thẻ Câu truy vấn để lấy danh sách cột.')} style={{ marginBottom: 10 }} />}
        <Table size="small" rowKey="key" pagination={false} dataSource={known} columns={[
          { title: tl('Cột'), dataIndex: 'key', render: v => <b>{v}</b> },
          { title: tl('Tên hiển thị'), render: (_, c) => <Input value={colOf(c.key).label} placeholder={c.key} onChange={e => setCol(c.key, { label: e.target.value })} /> },
          { title: tl('Định dạng'), width: 150, render: (_, c) => <Select style={{ width: '100%' }} value={colOf(c.key).format ?? (c.type === 'number' ? 'number' : c.type === 'date' || c.type === 'datetime' ? c.type : 'text')} onChange={v => setCol(c.key, { format: v })} options={formats} /> },
          { title: tl('Ẩn'), width: 60, render: (_, c) => <input type="checkbox" checked={!!colOf(c.key).hidden} onChange={e => setCol(c.key, { hidden: e.target.checked })} aria-label={tl('Ẩn cột {0}', c.key)} /> }]} />
        <h3 style={{ margin: '16px 0 8px' }}>{tl('Biểu đồ')}</h3>
        <div className="form2"><label className="fl">{tl('Kiểu')}<Select value={chart.type ?? 'none'} onChange={v => setD({ ...d, chart: { ...chart, type: v } })} options={charts} /></label>
          <label className="fl">{tl('Cột nhãn (trục ngang, phần của hình tròn)')}<Select allowClear value={chart.x} onChange={v => setD({ ...d, chart: { ...chart, x: v } })} options={known.map(c => ({ value: c.key, label: c.key }))} /></label>
          <label className="full fl">{tl('Cột số (tối đa 4 chuỗi; hình tròn và con số dùng cột đầu)')}<Select mode="multiple" maxCount={4} value={chart.y ?? []} onChange={v => setD({ ...d, chart: { ...chart, y: v } })} options={known.filter(c => c.type === 'number' || !res).map(c => ({ value: c.key, label: c.key }))} /></label></div></> },
    ]} />
    {err && <Alert type="error" title={err} style={{ marginTop: 10 }} />}
    {res && <Panel title={tl('Kết quả chạy thử: {0} dòng, {1} ms', res.rows.length, res.ms)} className="preview"><DataChart spec={chart} data={res} cols={cols} height={220} /><ResultGrid data={res} cols={cols} id="ds-try" /></Panel>}
  </Drawer>
}

export default function Dynamic() {
  const s = useSession(), list = useGet<Dataset[]>('/datasets'), { send } = useSend(), [id, setId] = useState<number>(), [edit, setEdit] = useState<Partial<Dataset> | null>(null), [q, setQ] = useState('')
  const design = s.can('reports.design'), data = list.data ?? [], cur = data.find(x => x.id === id) ?? data[0]
  const shown = data.filter(x => !q || `${x.name} ${x.folder}`.toLowerCase().includes(q.toLowerCase()))
  const folders = [...new Set(shown.map(x => x.folder || tl('Khác')))]
  return <Page title={tl('Báo cáo động')} extra={design && <Button type="primary" icon={<PlusOutlined />} onClick={() => setEdit({})}>{tl('Thêm báo cáo')}</Button>}>
    <div className="split">
      <Panel title={tl('Danh sách')}><Input.Search allowClear placeholder={tl('Tìm báo cáo')} onChange={e => setQ(e.target.value)} style={{ marginBottom: 8 }} />
        <div className="glist">{folders.map(f => <div key={f}><h4>{f}</h4>{shown.filter(x => (x.folder || tl('Khác')) === f).map(x => <button key={x.id} type="button" aria-pressed={x.id === cur?.id} onClick={() => setId(x.id)}><b>{x.name}</b>{x.note && <small>{x.note}</small>}</button>)}</div>)}
          {!shown.length && <Empty description={data.length ? tl('Không có báo cáo khớp') : design ? tl('Chưa có báo cáo. Bấm Thêm báo cáo.') : tl('Chưa có báo cáo nào được chia sẻ cho bạn')} />}</div></Panel>
      <div>{cur ? <><Viewer ds={cur} onEdit={design ? () => setEdit(cur) : undefined} />
        {design && <p className="soft small">{tl('Sửa lần cuối')} {new Date(cur.updatedAt).toLocaleString(locale)} {tl('bởi')} {cur.updatedBy}. <Popconfirm title={tl('Xóa báo cáo {0}?', cur.name)} okText={tl('Xóa')} cancelText={tl('Quay lại')} onConfirm={async () => { if (await send('DELETE', `/datasets/${cur.id}`, undefined, tl('Đã xóa.'))) setId(undefined) }}><a className="red">{tl('Xóa báo cáo')}</a></Popconfirm></p>}</>
        : <Panel><Empty description={tl('Chọn một báo cáo')} /></Panel>}</div>
    </div>
    <Designer ds={edit} onClose={() => setEdit(null)} onSaved={x => { setEdit(null); setId(x) }} />
  </Page>
}
