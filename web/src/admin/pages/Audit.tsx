import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Input, Segmented, Select } from 'antd'
import dayjs from 'dayjs'
import { Grid, Page, dt, useGet, useList, usePeriod, useSession } from '../ui'
import { tl, tr } from '../../i18n'

const tone: Record<string, string> = { Login: 'mute', Access: 'red', Job: 'blue', Shop: 'amber', Stock: 'green', Money: 'green', Pay: 'amber', Customer: 'blue', Catalog: 'mute', Report: 'blue', System: 'mute' }
/** Mã lệnh, mã phiếu: bấm để mở. */
const refLink = (r: string) => r.startsWith('LS-') ? <Link to={`/lenh?q=${encodeURIComponent(r)}`}>{r}</Link> : r

function Changes({ text }: { text: string }) {
  return <table className="changes"><tbody>{text.split('\n').filter(Boolean).map((l, i) => { const k = l.indexOf(': '), [a, b] = l.slice(k + 2).split(' → '); return k < 0 ? <tr key={i}><td colSpan={3}>{l}</td></tr> : <tr key={i}><th>{l.slice(0, k)}</th><td className="old">{a}</td><td>{b ?? ''}</td></tr> })}</tbody></table>
}

export default function Audit() {
  const s = useSession(), p = usePeriod([dayjs().subtract(6, 'day'), dayjs()]), kinds = useGet<{ kind: string; name: string }[]>('/audit/kinds').data ?? [], users = useGet<any[]>('/audit/users').data ?? []
  const [kind, setKind] = useState<string>(), [user, setUser] = useState<number>(), [q, setQ] = useState(''), [all, setAll] = useState(false)
  const qs = new URLSearchParams({ from: p.from, to: p.to, ...(kind ? { kind } : {}), ...(user ? { userId: String(user) } : {}), ...(q ? { q } : {}), ...(all ? { branch: 'all' } : {}) })
  const list = useList(`/audit?${qs}`), name = (k: string) => tr(kinds.find(x => x.kind === k)?.name ?? k)
  return <Page title={tl('Nhật ký thao tác')} extra={p.picker}>
    <Grid {...list.grid} file={tl('Nhật ký thao tác')} id="audit"
      bar={<div className="filters">
        <Select allowClear placeholder={tl('Mọi nhóm thao tác')} style={{ width: 210 }} value={kind} onChange={setKind} options={kinds.map(k => ({ value: k.kind, label: tr(k.name) }))} />
        <Select allowClear showSearch optionFilterProp="label" placeholder={tl('Mọi người')} style={{ width: 210 }} value={user} onChange={setUser} options={users.map(u => ({ value: u.id, label: `${u.fullName} (${u.userName})` }))} />
        <Input.Search allowClear placeholder={tl('Mã lệnh, nội dung, IP')} onSearch={setQ} style={{ width: 240 }} />
        {s.branches.length > 1 && <Segmented value={all ? 'all' : 'one'} onChange={v => setAll(v === 'all')} options={[{ value: 'one', label: s.branch.name }, { value: 'all', label: tl('Mọi chi nhánh') }]} />}
      </div>}
      expandable={{ rowExpandable: (r: any) => !!r.changes, expandedRowRender: (r: any) => <Changes text={r.changes} /> }}
      cols={[
        { title: tl('Lúc'), dataIndex: 'at', render: dt, text: r => dayjs(r.at).format('HH:mm:ss DD/MM/YYYY') },
        all && { title: tl('Chi nhánh'), dataIndex: 'branch' },
        { title: tl('Người làm'), dataIndex: 'user', render: (v, r) => v ? <><b>{v}</b><br /><small>{r.userName}</small></> : <span className="soft">{tl('Chủ xe hoặc hệ thống')}</span>, text: r => r.user ?? '' },
        { title: tl('Nhóm'), dataIndex: 'kind', render: v => <span className={`tag ${tone[v] ?? 'mute'}`}>{name(v)}</span>, text: r => name(r.kind) },
        { title: tl('Thao tác'), dataIndex: 'action', render: (v, r) => <>{tr(v)}{r.changes && <small className="soft"> · {r.changes.split('\n').length} {tl('thay đổi')}</small>}</> },
        { title: tl('Mã'), dataIndex: 'ref', render: refLink },
        { title: tl('Chi tiết'), dataIndex: 'detail', render: v => <div style={{ whiteSpace: 'normal', minWidth: 240 }}>{v}</div> },
        { title: tl('Thay đổi'), key: 'changes', dataIndex: 'changes', render: v => v ? <span className="soft">{tl('Bấm ⊕ đầu dòng')}</span> : '', text: r => r.changes },
        { title: 'IP', dataIndex: 'ip', render: v => <small>{v}</small> },
      ]} />
  </Page>
}
