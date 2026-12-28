import { lazy, Suspense, useEffect, useState, type ReactNode } from 'react'
import { NavLink, Navigate, Route, Routes, useLocation, useNavigate } from 'react-router-dom'
import { useQueryClient } from '@tanstack/react-query'
import { App as AntApp, Alert, Button, ConfigProvider, Drawer, Dropdown, Form, Input, Modal, Popover, Select, Spin, Tooltip } from 'antd'
import vi from 'antd/locale/vi_VN'
import enUS from 'antd/locale/en_US'
import dayjs from 'dayjs'
import { ArrowsAltOutlined, BarChartOutlined, CarOutlined, DollarOutlined, DownOutlined, InboxOutlined, MenuFoldOutlined, MenuOutlined, MenuUnfoldOutlined, ShrinkOutlined, ToolOutlined, UserOutlined } from '@ant-design/icons'
import { branch, call, setOnExpired, token, type Role } from '../api'
import { roles, SessionCtx, useGet, type Session } from './ui'
import { prefs, usePref } from './prefs'
import { LookDrawer, useLook, type Look } from './theme'
import './admin.css'
import { lang, langs, setLang, tl, type Lang } from '../i18n'

dayjs.locale(lang === 'en' ? 'en' : 'vi')
const Today = lazy(() => import('./pages/Today')), Shop = lazy(() => import('./pages/Shop')), Tv = lazy(() => import('./pages/Tv')), Mine = lazy(() => import('./pages/Mine')), Jobs = lazy(() => import('./pages/Jobs')), NewJob = lazy(() => import('./pages/NewJob')), JobPage = lazy(() => import('./pages/Job')), People = lazy(() => import('./pages/People')), Store = lazy(() => import('./pages/Store')), Money = lazy(() => import('./pages/Money')), Pay = lazy(() => import('./pages/Pay')), Reports = lazy(() => import('./pages/Reports')), Catalogs = lazy(() => import('./pages/Catalogs')), Setup = lazy(() => import('./pages/Setup')), Perms = lazy(() => import('./pages/Perms')), Dynamic = lazy(() => import('./pages/Dynamic')), BoardPage = lazy(() => import('./pages/Board')), Audit = lazy(() => import('./pages/Audit'))

/** Mục menu: đường dẫn, tên, quyền cần (có một trong các quyền; rỗng là ai cũng vào), trang, đường dẫn phụ. */
type Item = [path: string, name: string, perms: string[], page: ReactNode, more?: string[]]
const menu: [string, Item[]][] = [
  [tl('Xưởng'), [['/', tl('Hôm nay'), ['dashboard.view'], <Today />], ['/dashboard', 'Dashboard', ['dashboard.view', 'reports.dynamic', 'reports.design'], <BoardPage />], ['/viec', tl('Việc của tôi'), ['work.clock'], <Mine />], ['/xuong', tl('Bảng xưởng'), [], <Shop />], ['/kiem-tra', tl('Kiểm tra'), ['shop.check'], <Shop />], ['/yeu-cau', tl('Thợ yêu cầu'), ['asks.reply'], <Shop />]]],
  [tl('Tiếp nhận'), [['/lenh', tl('Lệnh sửa chữa'), ['jobs.view'], <Jobs />], ['/lich-hen', tl('Lịch hẹn'), ['customers.view'], <People />], ['/khach', tl('Khách và xe'), ['customers.view'], <People />, ['/xe/:id']], ['/nhac', tl('Nhắc bảo dưỡng'), ['customers.view'], <People />], ['/danh-gia', tl('Đánh giá'), ['customers.view'], <People />]]],
  [tl('Phụ tùng'), [['/xuat', tl('Xuất cho lệnh'), ['issue.do'], <Store />], ['/kho', tl('Tồn kho'), ['stock.view'], <Store />], ['/mua-hang', tl('Mua hàng'), ['purchases.view'], <Store />]]],
  [tl('Tiền và công'), [['/thu-chi', tl('Thu chi, hóa đơn'), ['payments.view', 'invoices.view'], <Money />], ['/doi-tac', tl('Bảo hiểm, công ty'), ['partners.edit', 'partners.debt'], <Money />], ['/cong-tho', tl('Công thợ'), ['payroll.view', 'shop.logs'], <Pay />]]],
  [tl('Quản lý'), [['/bao-cao', tl('Báo cáo chuẩn'), ['reports.view'], <Reports />], ['/bao-cao-dong', tl('Báo cáo động'), ['reports.dynamic', 'reports.design'], <Dynamic />], ['/cong-viec', tl('Bảng giá công việc'), ['jobs.view', 'operations.edit'], <Catalogs />], ['/phan-quyen', tl('Phân quyền'), ['groups.edit', 'users.edit'], <Perms />], ['/nhat-ky', tl('Nhật ký thao tác'), ['audit.view'], <Audit />], ['/thiet-lap', tl('Thiết lập'), ['users.edit', 'taxes.edit', 'bays.edit', 'warehouses.edit', 'branches.edit'], <Setup />]]],
]
const home: Partial<Record<Role, string>> = { Technician: '/viec', Foreman: '/xuong', Storekeeper: '/xuat' }
const groupIcon: Record<string, ReactNode> = { [tl('Xưởng')]: <ToolOutlined />, [tl('Tiếp nhận')]: <CarOutlined />, [tl('Phụ tùng')]: <InboxOutlined />, [tl('Tiền và công')]: <DollarOutlined />, [tl('Quản lý')]: <BarChartOutlined /> }
const shortcuts: [string, string][] = [['Ctrl + B', tl('Thu nhỏ hoặc mở rộng thanh menu')], ['Alt + [', tl('Thu gọn mọi nhóm menu')], ['Alt + ]', tl('Mở rộng mọi nhóm menu')], ['?', tl('Xem bảng phím tắt này')]]

function Login({ onIn }: { onIn: () => void }) {
  const [busy, setBusy] = useState(false), [error, setError] = useState('')
  return <div className="login"><Form layout="vertical" size="large" onFinish={async v => { setBusy(true); setError(''); try { token.set((await call('POST', '/auth/login', v)).token); onIn() } catch (e) { setError((e as Error).message) } setBusy(false) }}>
    <h1>GaraHub</h1><p>{tl('Dành cho nhân viên gara')}</p>{error && <Alert type="error" title={error} style={{ marginBottom: 16 }} />}
    <Form.Item name="userName" label={tl('Tên đăng nhập')} rules={[{ required: true, message: tl('Nhập tên đăng nhập') }]}><Input autoFocus autoComplete="username" /></Form.Item>
    <Form.Item name="password" label={tl('Mật khẩu')} rules={[{ required: true, message: tl('Nhập mật khẩu') }]}><Input.Password autoComplete="current-password" /></Form.Item>
    <Button type="primary" htmlType="submit" block loading={busy}>{tl('Đăng nhập')}</Button><p className="center"><a href="/">{tl('Trang dành cho chủ xe')}</a></p><p className="center langs">{langs.map(([k, n]) => k === lang ? <b key={k}>{n}</b> : <a key={k} onClick={() => setLang(k) && location.reload()}>{n}</a>)}</p></Form></div>
}
function Password({ forced, onDone, onCancel }: { forced?: boolean; onDone: () => void; onCancel: () => void }) {
  const { message } = AntApp.useApp(), [busy, setBusy] = useState(false)
  return <div className="login"><Form layout="vertical" size="large" onFinish={async v => { setBusy(true); try { token.set((await call('POST', '/auth/change-password', { current: v.current, new: v.next })).token); message.success(tl('Đã đổi mật khẩu.')); onDone() } catch (e) { message.error((e as Error).message) } setBusy(false) }}>
    <h1>{tl('Đổi mật khẩu')}</h1>{forced && <p>{tl('Tài khoản mới cấp cần đổi mật khẩu trước khi dùng.')}</p>}
    <Form.Item name="current" label={tl('Mật khẩu hiện tại')} rules={[{ required: true, message: tl('Nhập mật khẩu hiện tại') }]}><Input.Password autoComplete="current-password" /></Form.Item>
    <Form.Item name="next" label={tl('Mật khẩu mới')} rules={[{ required: true, min: 8, message: tl('Ít nhất 8 ký tự') }]}><Input.Password autoComplete="new-password" /></Form.Item>
    <Form.Item name="again" label={tl('Nhập lại mật khẩu mới')} dependencies={['next']} rules={[f => ({ validator: (_, v) => v === f.getFieldValue('next') ? Promise.resolve() : Promise.reject(new Error(tl('Hai lần nhập chưa giống nhau'))) })]}><Input.Password autoComplete="new-password" /></Form.Item>
    <Button type="primary" htmlType="submit" block loading={busy}>{tl('Đổi mật khẩu')}</Button><Button type="link" block onClick={onCancel}>{forced ? tl('Đăng xuất') : tl('Quay lại')}</Button></Form></div>
}

function Shell({ s, onPassword }: { s: Session; onPassword: () => void }) {
  const nav = useNavigate(), at = useLocation(), qc = useQueryClient(), [open, setOpen] = useState(false)
  useEffect(() => { setOpen(false); scrollTo(0, 0) }, [at.pathname])
  const may = (p: string[]) => !p.length || s.can(...p)
  const groups = menu.map(([g, items]) => [g, items.filter(i => may(i[2]))] as const).filter(g => g[1].length)
  const wait = useGet<any>(s.can('dashboard.view') ? '/dashboard' : null, 30_000).data?.waiting
  const count: Record<string, number> = { '/lenh': wait?.quotes, '/kiem-tra': wait?.checks, '/yeu-cau': wait?.asks, '/xuat': wait?.issue, '/mua-hang': wait?.purchases, '/danh-gia': wait?.feedbacks }
  const paths = groups.flatMap(g => g[1].map(i => i[0])), first = [home[s.user.role], ...paths].find(p => p && paths.includes(p)) ?? '/xuong'
  const [look] = usePref<Partial<Look>>('theme', {}), pos = look.menu ?? 'left', side = pos === 'left' || pos === 'right', [lookOpen, setLookOpen] = useState(false)
  const [mini, setMini] = usePref<boolean>('menu.mini', false), [closed, setClosed] = usePref<string[]>('menu.closed', []), [keys, setKeys] = useState(false)
  const foldAll = () => setClosed(groups.map(g => g[0])), openAll = () => setClosed([])
  useEffect(() => {
    const on = (e: KeyboardEvent) => {
      const typing = e.target instanceof HTMLElement && (e.target.isContentEditable || /^(INPUT|TEXTAREA|SELECT)$/.test(e.target.tagName))
      const k = e.key.toLowerCase()
      if ((e.ctrlKey || e.metaKey) && !e.shiftKey && !e.altKey && k === 'b') { if (!side) return; e.preventDefault(); setMini(!mini) }
      else if (e.altKey && !e.ctrlKey && (e.code === 'BracketLeft' || e.code === 'BracketRight')) { e.preventDefault(); e.code === 'BracketLeft' ? foldAll() : openAll() }
      else if (!typing && e.key === '?' && !e.ctrlKey && !e.altKey) setKeys(true)
    }
    addEventListener('keydown', on); return () => removeEventListener('keydown', on)
  }, [mini, groups.length, side])
  const sum = (items: readonly Item[]) => items.reduce((a, i) => a + (count[i[0]] || 0), 0)
  const linkList = (items: readonly Item[]) => items.map(([to, name]) => <NavLink key={to} to={to} end={to === '/'}>{name}{count[to] > 0 && <b>{count[to]}</b>}</NavLink>)
  const links = (full: boolean) => <nav className="side" aria-label={tl('Chính')}>
    {full && groups.length > 1 && <div className="fold"><Tooltip title="Alt + ["><Button size="small" type="text" icon={<ShrinkOutlined />} onClick={foldAll}>{tl('Thu gọn')}</Button></Tooltip><Tooltip title="Alt + ]"><Button size="small" type="text" icon={<ArrowsAltOutlined />} onClick={openAll}>{tl('Mở rộng')}</Button></Tooltip></div>}
    {groups.map(([g, items]) => { const shut = full && closed.includes(g) && !items.some(i => i[0] === at.pathname); return <div key={g} className={shut ? 'shut' : ''}>
      <h2><button type="button" aria-expanded={!shut} onClick={() => setClosed(closed.includes(g) ? closed.filter(x => x !== g) : [...closed, g])}>{groupIcon[g]}<span className="lbl">{g}</span>{shut && sum(items) > 0 && <b>{sum(items)}</b>}<DownOutlined className="caret" /></button></h2>
      {!shut && linkList(items)}</div> })}</nav>
  const minis = <nav className="side mini" aria-label={tl('Chính')}>{groups.map(([g, items]) => <Popover key={g} placement="rightTop" arrow={false} content={<div className="side flyout"><h2>{g}</h2>{linkList(items)}</div>}>
    <button type="button" className={items.some(i => i[0] === at.pathname || (i[0] !== '/' && at.pathname.startsWith(i[0] + '/'))) ? 'on' : ''} aria-label={g}>{groupIcon[g]}{sum(items) > 0 && <b>{sum(items)}</b>}<small>{g}</small></button></Popover>)}</nav>
  const strip = <nav className={`strip ${pos}`} aria-label={tl('Chính')}>{groups.map(([g, items]) => <Popover key={g} placement={pos === 'bottom' ? 'top' : 'bottomLeft'} arrow={false} content={<div className="side flyout">{linkList(items)}</div>}>
    <button type="button" className={items.some(i => i[0] === at.pathname || (i[0] !== '/' && at.pathname.startsWith(i[0] + '/'))) ? 'on' : ''}>{groupIcon[g]}<span>{g}</span>{sum(items) > 0 && <b>{sum(items)}</b>}</button></Popover>)}</nav>
  if (at.pathname === '/tv') return <SessionCtx value={s}><Suspense><Tv /></Suspense></SessionCtx>
  return <SessionCtx value={s}><div className={`shell menu-${pos}${mini && side ? ' is-mini' : ''}`}>
    <header><Button className="burger" icon={<MenuOutlined />} aria-label={tl('Mở menu')} onClick={() => setOpen(true)} />{side && <Tooltip title={`${mini ? tl('Mở rộng') : tl('Thu nhỏ')} menu (Ctrl + B)`}><Button className="toggle" icon={mini ? <MenuUnfoldOutlined /> : <MenuFoldOutlined />} aria-label={mini ? tl('Mở rộng menu') : tl('Thu nhỏ menu')} onClick={() => setMini(!mini)} /></Tooltip>}<a className="brand" href="/admin">GaraHub</a>
      {s.branches.length > 1 ? <Select aria-label={tl('Chi nhánh')} value={s.branch.id} popupMatchSelectWidth={false} options={s.branches.map(p => ({ value: p.id, label: p.name }))} onChange={id => { branch.set(id); qc.clear(); nav('/'); location.reload() }} /> : <b>{s.branch.name}</b>}
      {s.can('jobs.view') && <Input.Search className="find" placeholder={tl('Biển số, tên, điện thoại, mã lệnh')} allowClear onSearch={v => v.trim() && nav(`/lenh?q=${encodeURIComponent(v.trim())}`)} />}
      <Dropdown menu={{ items: [{ key: 'pw', label: tl('Đổi mật khẩu'), onClick: onPassword }, { key: 'look', label: tl('Giao diện'), onClick: () => setLookOpen(true) }, { key: 'keys', label: tl('Phím tắt (?)'), onClick: () => setKeys(true) }, { key: 'tv', label: tl('Màn hình treo xưởng'), onClick: () => window.open('/admin/tv', '_blank') }, { key: 'site', label: tl('Trang dành cho chủ xe'), onClick: () => window.open('/', '_blank') }, { type: 'divider' }, { key: 'out', label: tl('Đăng xuất'), onClick: s.logout }] }} trigger={['click']}><Button className="me" icon={<UserOutlined />}><span className="who">{s.user.fullName}<small>{roles[s.user.role]}</small></span></Button></Dropdown></header>
    <Drawer open={open} onClose={() => setOpen(false)} placement="left" size={260} title="GaraHub">{links(true)}</Drawer>
    <LookDrawer open={lookOpen} onClose={() => setLookOpen(false)} />
    {pos === 'top' && strip}
    <Modal open={keys} title={tl('Phím tắt')} footer={null} onCancel={() => setKeys(false)}><table className="keys"><tbody>{shortcuts.map(([k, v]) => <tr key={k}><td><kbd>{k}</kbd></td><td>{v}</td></tr>)}</tbody></table></Modal>
    <div className="body">{side && <aside>{mini ? minis : links(true)}</aside>}<main><Suspense fallback={<div className="spin"><Spin /></div>}><Routes>
      <Route path="/lenh/moi" element={s.can('jobs.add') ? <NewJob /> : <Navigate to="/" replace />} /><Route path="/lenh/:id" element={<JobPage />} />
      {menu.flatMap(m => m[1]).flatMap(([path, , who, page, more]) => [path, ...more ?? []].map(p => <Route key={p} path={p} element={p === '/' && at.key === 'default' && first !== '/' || !may(who) ? <Navigate to={first} replace /> : page} />))}
      <Route path="*" element={<Navigate to={first} replace />} />
    </Routes></Suspense></main></div>
    {pos === 'bottom' && strip}
  </div></SessionCtx>
}

function Gate() {
  const qc = useQueryClient(), { message } = AntApp.useApp()
  const [signed, setSigned] = useState(!!token.get()), [pw, setPw] = useState(false)
  const me = useGet<any>(signed ? '/auth/me' : null)
  const uid = me.data?.user.id
  useEffect(() => {
    if (!uid) return
    prefs.load(uid, me.data.prefs, all => call('PUT', '/auth/prefs', all).catch(() => {}))
    // Ngôn ngữ theo tài khoản: khác ngôn ngữ đang hiện thì đổi và tải lại; chưa chọn thì lưu ngôn ngữ đang dùng.
    const want = prefs.get<Lang | null>('lang', null)
    if (want && setLang(want)) location.reload()
    else if (!want && lang !== 'vi') prefs.set('lang', lang)
  }, [uid])
  const out = () => { token.set(null); qc.clear(); prefs.reset(); setSigned(false); setPw(false) }
  useEffect(() => { document.title = tl('GaraHub, quản lý xưởng'); document.body.classList.add('admin'); setOnExpired(() => { if (token.get()) { message.info(tl('Phiên đăng nhập đã hết hạn.')); out() } }) }, [])
  if (!signed) return <Login onIn={() => setSigned(true)} />
  if (me.error) return <div className="login"><div><p>{(me.error as Error).message}</p><Button onClick={() => me.refetch()}>{tl('Tải lại')}</Button> <Button type="link" onClick={out}>{tl('Đăng xuất')}</Button></div></div>
  if (!me.data) return <div className="spin"><Spin /></div>
  const { user, branches, branchId, today } = me.data
  if (user.mustChangePassword || pw) return <Password forced={user.mustChangePassword} onDone={() => { setPw(false); me.refetch() }} onCancel={() => user.mustChangePassword ? out() : setPw(false)} />
  const at = branches.find((p: any) => p.id === branchId)
  if (!at) return <div className="login"><div><p>{tl('Tài khoản chưa được giao chi nhánh nào. Liên hệ quản trị chuỗi.')}</p><Button onClick={out}>{tl('Đăng xuất')}</Button></div></div>
  branch.set(at.id)
  return <Shell onPassword={() => setPw(true)} s={{ user, branch: at, branches, today, is: (...r) => user.role === 'Admin' || r.includes(user.role), perms: me.data.perms ?? [], can: (...p) => user.role === 'Admin' || p.some(x => (me.data.perms ?? []).includes(x)), logout: out }} />
}

export default function Admin() {
  const { config } = useLook()
  return <ConfigProvider locale={lang === 'en' ? enUS : vi} theme={config}><AntApp><Gate /></AntApp></ConfigProvider>
}
