import { useEffect, useMemo, useState } from 'react'
import { Button, Checkbox, Empty, Input, Popconfirm, Select, Space, Tabs, Tag as AntTag, Tooltip } from 'antd'
import { CheckOutlined, CloseOutlined, CopyOutlined, DeleteOutlined, PlusOutlined } from '@ant-design/icons'
import { Grid, Load, Page, Panel, roles, useGet, useSend, useSession } from '../ui'
import { tl, tr } from '../../i18n'

export type PermDef = { key: string; group: string; feature: string; action: string }
type Group = { id: number; name: string; note: string; grants: string[]; system: string | null; users: number }
/** Nhóm tạo sẵn mang tên vai trò: dịch theo ngôn ngữ; nhóm tự tạo giữ nguyên tên. */
const gname = (g: { name: string; system: string | null } | null | undefined) => !g ? '' : g.system ? tr(g.name) : g.name

/** Quyền xếp theo nhóm chức năng rồi theo tính năng, giữ thứ tự máy chủ trả về. */
function useTree(list: PermDef[]) {
  return useMemo(() => {
    const out: [string, [string, PermDef[]][]][] = []
    for (const p of list) {
      let g = out.find(x => x[0] === p.group); if (!g) out.push(g = [p.group, []])
      let f = g[1].find(x => x[0] === p.feature); if (!f) g[1].push(f = [p.feature, []])
      f[1].push(p)
    }
    return out
  }, [list])
}

/** Bảng chọn quyền: mỗi dòng một tính năng, mỗi ô một thao tác. mark trả trạng thái để vẽ ô theo người dùng. */
function Matrix({ list, value, onChange, readOnly, mark, filter }: { list: PermDef[]; value: string[]; onChange?: (v: string[]) => void; readOnly?: boolean; mark?: (k: string) => 'group' | 'grant' | 'deny' | null; filter?: string }) {
  const tree = useTree(list), on = new Set(value), f = filter?.trim().toLowerCase()
  const flip = (keys: string[], yes: boolean) => onChange?.(yes ? [...new Set([...value, ...keys])] : value.filter(k => !keys.includes(k)))
  return <div className="matrix">{tree.map(([g, feats]) => {
    const shown = feats.filter(([name, ps]) => !f || name.toLowerCase().includes(f) || ps.some(p => p.action.toLowerCase().includes(f)))
    if (!shown.length) return null
    const keys = shown.flatMap(x => x[1].map(p => p.key)), all = keys.every(k => on.has(k)), some = keys.some(k => on.has(k))
    return <section key={g}><h3>{!readOnly && !mark ? <Checkbox checked={all} indeterminate={some && !all} onChange={e => flip(keys, e.target.checked)}>{g}</Checkbox> : g}</h3>
      {shown.map(([name, ps]) => <div key={name} className="mrow"><span className="feat">{name}</span><span className="acts">{ps.map(p => {
        const m = mark?.(p.key)
        return mark ? <button key={p.key} type="button" disabled={readOnly} className={`pchip ${m ?? ''}`} aria-pressed={m === 'group' || m === 'grant'} onClick={() => onChange?.([p.key])} title={m === 'group' ? tl('Có từ nhóm quyền. Bấm để bỏ riêng') : m === 'grant' ? tl('Cấp thêm riêng. Bấm để thôi cấp') : m === 'deny' ? tl('Bỏ riêng dù nhóm có. Bấm để trả lại') : tl('Chưa có. Bấm để cấp thêm riêng')}>{m === 'deny' ? <CloseOutlined /> : m ? <CheckOutlined /> : null}{p.action}</button>
          : <Checkbox key={p.key} checked={on.has(p.key)} disabled={readOnly} onChange={e => flip([p.key], e.target.checked)}>{p.action}</Checkbox>
      })}</span></div>)}</section>
  })}</div>
}

function Groups({ list, canEdit }: { list: PermDef[]; canEdit: boolean }) {
  const groups = useGet<Group[]>('/groups'), { send, busy } = useSend(), [at, setAt] = useState<number | 'new' | null>(null), [draft, setDraft] = useState<Partial<Group>>({}), [q, setQ] = useState('')
  const data = groups.data ?? [], cur = at === 'new' ? null : data.find(g => g.id === at) ?? null
  useEffect(() => { if (at === null && data.length) setAt(data[0].id) }, [data.length])
  useEffect(() => { if (cur) setDraft({ name: cur.name, note: cur.note, grants: cur.grants }) }, [cur?.id, groups.dataUpdatedAt])
  const dirty = at === 'new' || !!cur && (draft.name !== cur.name || draft.note !== cur.note || JSON.stringify([...(draft.grants ?? [])].sort()) !== JSON.stringify([...cur.grants].sort()))
  const save = async () => { const r = await send(at === 'new' ? 'POST' : 'PUT', at === 'new' ? '/groups' : `/groups/${at}`, draft); if (r && at === 'new') setAt(r.data.id) }
  return <div className="split">
    <Panel title={tl('Nhóm quyền')} extra={canEdit && <Button size="small" icon={<PlusOutlined />} onClick={() => { setAt('new'); setDraft({ name: '', note: '', grants: [] }) }}>{tl('Thêm')}</Button>}>
      <div className="glist">{data.map(g => <button key={g.id} type="button" aria-pressed={g.id === at} onClick={() => setAt(g.id)}><b>{gname(g)}</b><small>{g.grants.length} {tl('quyền,')} {g.users} {tl('người')}{g.system && tl(' · tạo sẵn')}</small></button>)}
        {at === 'new' && <button type="button" aria-pressed><b>{draft.name || tl('Nhóm mới')}</b><small>{tl('Chưa lưu')}</small></button>}</div>
    </Panel>
    <Panel title={at === 'new' ? tl('Nhóm mới') : cur ? gname(cur) : tl('Chọn một nhóm')} extra={(cur || at === 'new') && <Space wrap>
      {canEdit && cur && <Tooltip title={tl('Tạo nhóm mới có cùng quyền')}><Button size="small" icon={<CopyOutlined />} onClick={() => { setAt('new'); setDraft({ name: tl('{0} (bản sao)', cur.name), note: cur.note, grants: cur.grants }) }}>{tl('Nhân bản')}</Button></Tooltip>}
      {canEdit && cur && !cur.system && <Popconfirm title={tl('Xóa nhóm {0}?', gname(cur))} okText={tl('Xóa')} cancelText={tl('Quay lại')} onConfirm={async () => { if (await send('DELETE', `/groups/${cur.id}`, undefined, tl('Đã xóa.'))) setAt(null) }}><Button size="small" danger icon={<DeleteOutlined />}>{tl('Xóa')}</Button></Popconfirm>}
      {canEdit && <Button type="primary" size="small" disabled={!dirty || !draft.name?.trim()} loading={busy} onClick={save}>{tl('Lưu')}</Button>}</Space>}>
      {cur || at === 'new' ? <>
        <div className="form2"><label className="full fl">{tl('Tên nhóm')}<Input value={draft.name} disabled={!canEdit} maxLength={100} onChange={e => setDraft({ ...draft, name: e.target.value })} /></label>
          <label className="full fl">{tl('Ghi chú')}<Input value={draft.note} disabled={!canEdit} maxLength={300} onChange={e => setDraft({ ...draft, note: e.target.value })} /></label></div>
        {cur?.system && <p className="soft">{tl('Nhóm tạo sẵn cho vai trò')} {roles[cur.system]}{tl('. Sửa được quyền, không xóa được.')}{cur.system === 'Admin' && tl(' Quản trị chuỗi luôn có mọi quyền dù nhóm này thế nào.')}</p>}
        {!canEdit && <p className="soft">{tl('Bạn chỉ xem được. Sửa nhóm quyền cần quyền "Nhóm quyền: thêm, sửa, xóa".')}</p>}
        <div className="bar"><Input.Search allowClear placeholder={tl('Lọc tính năng, thao tác')} onChange={e => setQ(e.target.value)} style={{ maxWidth: 300 }} /><span className="soft">{draft.grants?.length ?? 0} / {list.length} {tl('quyền')}</span></div>
        <Matrix list={list} value={draft.grants ?? []} readOnly={!canEdit} filter={q} onChange={grants => setDraft({ ...draft, grants })} /></>
        : <Empty description={tl('Chọn một nhóm bên trái')} />}
    </Panel></div>
}

function People({ list }: { list: PermDef[] }) {
  const s = useSession(), users = useGet<any[]>('/users'), groups = useGet<Group[]>('/groups'), { send, busy } = useSend(), [id, setId] = useState<number>(), [d, setD] = useState<any>(null), [q, setQ] = useState('')
  const cur = users.data?.find(u => u.id === id)
  useEffect(() => { if (cur) setD({ groupIds: cur.groupIds, grants: cur.grants, denies: cur.denies }) }, [cur?.id, users.dataUpdatedAt])
  const fromGroups = new Set((groups.data ?? []).filter(g => d?.groupIds?.includes(g.id)).flatMap(g => g.grants))
  const mark = (k: string) => cur?.role === 'Admin' ? 'group' : d?.denies?.includes(k) ? 'deny' : d?.grants?.includes(k) ? 'grant' : fromGroups.has(k) ? 'group' : null
  const cycle = ([k]: string[]) => { if (!d) return; const m = mark(k); setD(m === 'group' ? { ...d, denies: [...d.denies, k] } : m === 'deny' ? { ...d, denies: d.denies.filter((x: string) => x !== k) } : m === 'grant' ? { ...d, grants: d.grants.filter((x: string) => x !== k) } : { ...d, grants: [...d.grants, k] }) }
  const self = cur?.id === s.user.id, total = list.filter(p => { const m = mark(p.key); return m === 'group' || m === 'grant' }).length
  return <>
    <div className="bar"><Select showSearch style={{ minWidth: 320 }} placeholder={tl('Chọn người dùng')} value={id} onChange={setId} optionFilterProp="label" options={(users.data ?? []).map(u => ({ value: u.id, label: `${u.fullName} (${u.userName}) · ${roles[u.role]}${u.isActive ? '' : tl(' · đã khóa')}` }))} />
      {cur && <Button type="primary" loading={busy} disabled={self || cur.role === 'Admin'} onClick={() => send('PUT', `/users/${cur.id}`, { ...cur, ...d })}>{tl('Lưu quyền')}</Button>}</div>
    {!cur || !d ? <Panel><Empty description={tl('Chọn một người để xem và chỉnh quyền')} /></Panel> : <div className="split">
      <Panel title={tl('Nhóm và vùng dữ liệu')}>
        <p className="soft">{tl('Vai trò:')} <b>{roles[cur.role]}</b>{tl('. Vai trò quyết định màn hình đầu tiên và việc của thợ; quyền thao tác lấy từ nhóm quyền.')}</p>
        <label className="fl">{tl('Nhóm quyền')}<Select mode="multiple" style={{ width: '100%' }} disabled={self || cur.role === 'Admin'} value={d.groupIds} onChange={v => setD({ ...d, groupIds: v })} options={(groups.data ?? []).map(g => ({ value: g.id, label: gname(g) }))} /></label>
        <h3 style={{ margin: '16px 0 6px' }}>{tl('Vùng dữ liệu')}</h3>
        <p>{tl('Chi nhánh:')} {cur.role === 'Admin' ? <b>{tl('tất cả')}</b> : cur.branchIds.length ? cur.branchIds.map((b: number) => <AntTag key={b}>{s.branches.find(x => x.id === b)?.name ?? `#${b}`}</AntTag>) : <span className="red">{tl('chưa giao chi nhánh nào')}</span>}</p>
        <p className="soft">{tl('Đổi chi nhánh ở Thiết lập, Nhân viên. Phạm vi lệnh và việc xem giá, liên lạc khách chỉnh ở nhóm "Vùng dữ liệu" bên phải.')}</p>
        <h3 style={{ margin: '16px 0 6px' }}>{tl('Chú thích')}</h3>
        <div className="legend2"><span className="pchip group"><CheckOutlined />{tl('Có từ nhóm')}</span><span className="pchip grant"><CheckOutlined />{tl('Cấp thêm riêng')}</span><span className="pchip deny"><CloseOutlined />{tl('Bỏ riêng')}</span><span className="pchip">{tl('Chưa có')}</span></div>
        {self && <p className="red" style={{ marginTop: 12 }}>{tl('Không tự đổi quyền của mình được.')}</p>}
        {cur.role === 'Admin' && <p className="soft" style={{ marginTop: 12 }}>{tl('Quản trị chuỗi luôn có mọi quyền.')}</p>}
      </Panel>
      <Panel title={tl('Quyền thực tế: {0} / {1}', total, list.length)} extra={<Input.Search allowClear size="small" placeholder={tl('Lọc')} onChange={e => setQ(e.target.value)} style={{ width: 200 }} />}>
        <Matrix list={list} value={[]} mark={mark} readOnly={self || cur.role === 'Admin'} onChange={cycle} filter={q} /></Panel></div>}
  </>
}

/** Ma trận đối chiếu: dòng là quyền, cột là nhóm. */
function Compare({ list }: { list: PermDef[] }) {
  const groups = useGet<Group[]>('/groups').data ?? []
  return <Grid id="perm-compare" rowKey="key" dataSource={list} file={tl('Ma trận phân quyền')} cols={[{ title: tl('Nhóm chức năng'), dataIndex: 'group' }, { title: tl('Tính năng'), dataIndex: 'feature', render: v => <b>{v}</b> }, { title: tl('Thao tác'), dataIndex: 'action' }, ...groups.map(g => ({ title: gname(g), key: `g${g.id}`, align: 'center' as const, render: (_: any, r: PermDef) => g.system === 'Admin' || g.grants.includes(r.key) ? <CheckOutlined className="green" /> : '', text: (r: PermDef) => g.system === 'Admin' || g.grants.includes(r.key) ? 'x' : '' }))]} />
}

export default function Perms() {
  const s = useSession(), list = useGet<PermDef[]>('/perms')
  return <Page title={tl('Phân quyền')}><Load q={list}>{(raw: PermDef[]) => { const p = raw.map(x => ({ ...x, group: tr(x.group), feature: tr(x.feature), action: tr(x.action) })); return <Tabs destroyOnHidden items={[
    ...(s.can('groups.edit', 'users.edit') ? [{ key: 'g', label: tl('Nhóm quyền'), children: <Groups list={p} canEdit={s.can('groups.edit')} /> }] : []),
    ...(s.can('users.edit') ? [{ key: 'u', label: tl('Theo người dùng'), children: <People list={p} /> }] : []),
    { key: 'm', label: tl('Ma trận đối chiếu'), children: <Compare list={p} /> }]} /> }}</Load></Page>
}
