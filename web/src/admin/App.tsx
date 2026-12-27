import { lazy, Suspense, useEffect, useState, type ReactNode } from 'react'
import { NavLink, Navigate, Route, Routes, useLocation, useNavigate } from 'react-router-dom'
import { useQueryClient } from '@tanstack/react-query'
import { App as AntApp, Alert, Button, ConfigProvider, Drawer, Dropdown, Form, Input, Select, Spin } from 'antd'
import vi from 'antd/locale/vi_VN'
import dayjs from 'dayjs'
import { MenuOutlined, UserOutlined } from '@ant-design/icons'
import { branch, call, setOnExpired, token, type Role } from '../api'
import { roles, SessionCtx, useGet, type Session } from './ui'
import './admin.css'

dayjs.locale('vi')
const Today = lazy(() => import('./pages/Today')), Shop = lazy(() => import('./pages/Shop')), Tv = lazy(() => import('./pages/Tv')), Mine = lazy(() => import('./pages/Mine')), Jobs = lazy(() => import('./pages/Jobs')), NewJob = lazy(() => import('./pages/NewJob')), JobPage = lazy(() => import('./pages/Job')), People = lazy(() => import('./pages/People')), Store = lazy(() => import('./pages/Store')), Money = lazy(() => import('./pages/Money')), Pay = lazy(() => import('./pages/Pay')), Reports = lazy(() => import('./pages/Reports')), Catalogs = lazy(() => import('./pages/Catalogs')), Setup = lazy(() => import('./pages/Setup'))

type Item = [path: string, name: string, roles: Role[], page: ReactNode, more?: string[]]
const desk: Role[] = ['Manager', 'Advisor', 'Foreman'], office: Role[] = [...desk, 'Cashier', 'Accountant']
const menu: [string, Item[]][] = [
  ['Xưởng', [['/', 'Hôm nay', [...office, 'Storekeeper'], <Today />], ['/viec', 'Việc của tôi', ['Technician'], <Mine />], ['/xuong', 'Bảng xưởng', [...office, 'Technician', 'Storekeeper'], <Shop />], ['/kiem-tra', 'Kiểm tra', ['Manager', 'Foreman'], <Shop />], ['/yeu-cau', 'Thợ yêu cầu', [...desk, 'Storekeeper'], <Shop />]]],
  ['Tiếp nhận', [['/lenh', 'Lệnh sửa chữa', office, <Jobs />], ['/lich-hen', 'Lịch hẹn', office, <People />], ['/khach', 'Khách và xe', office, <People />, ['/xe/:id']], ['/nhac', 'Nhắc bảo dưỡng', office, <People />], ['/danh-gia', 'Đánh giá', office, <People />]]],
  ['Phụ tùng', [['/xuat', 'Xuất cho lệnh', ['Manager', 'Storekeeper'], <Store />], ['/kho', 'Tồn kho', [...desk, 'Storekeeper', 'Accountant'], <Store />], ['/mua-hang', 'Mua hàng', ['Manager', 'Storekeeper', 'Accountant'], <Store />]]],
  ['Tiền và công', [['/thu-chi', 'Thu chi, hóa đơn', ['Manager', 'Cashier', 'Accountant', 'Advisor'], <Money />], ['/doi-tac', 'Bảo hiểm, công ty', ['Manager', 'Accountant', 'Storekeeper'], <Money />], ['/cong-tho', 'Công thợ', ['Manager', 'Foreman', 'Accountant'], <Pay />]]],
  ['Quản lý', [['/bao-cao', 'Báo cáo', ['Manager', 'Accountant'], <Reports />], ['/cong-viec', 'Bảng giá công việc', office, <Catalogs />], ['/thiet-lap', 'Thiết lập', ['Manager'], <Setup />]]],
]
const home: Partial<Record<Role, string>> = { Technician: '/viec', Foreman: '/xuong', Storekeeper: '/xuat' }

function Login({ onIn }: { onIn: () => void }) {
  const [busy, setBusy] = useState(false), [error, setError] = useState('')
  return <div className="login"><Form layout="vertical" size="large" onFinish={async v => { setBusy(true); setError(''); try { token.set((await call('POST', '/auth/login', v)).token); onIn() } catch (e) { setError((e as Error).message) } setBusy(false) }}>
    <h1>GaraHub</h1><p>Dành cho nhân viên gara</p>{error && <Alert type="error" title={error} style={{ marginBottom: 16 }} />}
    <Form.Item name="userName" label="Tên đăng nhập" rules={[{ required: true, message: 'Nhập tên đăng nhập' }]}><Input autoFocus autoComplete="username" /></Form.Item>
    <Form.Item name="password" label="Mật khẩu" rules={[{ required: true, message: 'Nhập mật khẩu' }]}><Input.Password autoComplete="current-password" /></Form.Item>
    <Button type="primary" htmlType="submit" block loading={busy}>Đăng nhập</Button><p className="center"><a href="/">Trang dành cho chủ xe</a></p></Form></div>
}
function Password({ forced, onDone, onCancel }: { forced?: boolean; onDone: () => void; onCancel: () => void }) {
  const { message } = AntApp.useApp(), [busy, setBusy] = useState(false)
  return <div className="login"><Form layout="vertical" size="large" onFinish={async v => { setBusy(true); try { token.set((await call('POST', '/auth/change-password', { current: v.current, new: v.next })).token); message.success('Đã đổi mật khẩu.'); onDone() } catch (e) { message.error((e as Error).message) } setBusy(false) }}>
    <h1>Đổi mật khẩu</h1>{forced && <p>Tài khoản mới cấp cần đổi mật khẩu trước khi dùng.</p>}
    <Form.Item name="current" label="Mật khẩu hiện tại" rules={[{ required: true, message: 'Nhập mật khẩu hiện tại' }]}><Input.Password autoComplete="current-password" /></Form.Item>
    <Form.Item name="next" label="Mật khẩu mới" rules={[{ required: true, min: 8, message: 'Ít nhất 8 ký tự' }]}><Input.Password autoComplete="new-password" /></Form.Item>
    <Form.Item name="again" label="Nhập lại mật khẩu mới" dependencies={['next']} rules={[f => ({ validator: (_, v) => v === f.getFieldValue('next') ? Promise.resolve() : Promise.reject(new Error('Hai lần nhập chưa giống nhau')) })]}><Input.Password autoComplete="new-password" /></Form.Item>
    <Button type="primary" htmlType="submit" block loading={busy}>Đổi mật khẩu</Button><Button type="link" block onClick={onCancel}>{forced ? 'Đăng xuất' : 'Quay lại'}</Button></Form></div>
}

function Shell({ s, onPassword }: { s: Session; onPassword: () => void }) {
  const nav = useNavigate(), at = useLocation(), qc = useQueryClient(), [open, setOpen] = useState(false)
  useEffect(() => { setOpen(false); scrollTo(0, 0) }, [at.pathname])
  const groups = menu.map(([g, items]) => [g, items.filter(i => s.is(...i[2]))] as const).filter(g => g[1].length)
  const wait = useGet<any>(s.is(...office, 'Storekeeper') ? '/dashboard' : null, 30_000).data?.waiting
  const count: Record<string, number> = { '/lenh': wait?.quotes, '/kiem-tra': wait?.checks, '/yeu-cau': wait?.asks, '/xuat': wait?.issue, '/mua-hang': wait?.purchases, '/danh-gia': wait?.feedbacks }
  const first = home[s.user.role] ?? '/'
  const links = <nav className="side" aria-label="Chính">{groups.map(([g, items]) => <div key={g}><h2>{g}</h2>{items.map(([to, name]) => <NavLink key={to} to={to} end={to === '/'}>{name}{count[to] > 0 && <b>{count[to]}</b>}</NavLink>)}</div>)}</nav>
  if (at.pathname === '/tv') return <SessionCtx value={s}><Suspense><Tv /></Suspense></SessionCtx>
  return <SessionCtx value={s}><div className="shell">
    <header><Button className="burger" icon={<MenuOutlined />} aria-label="Mở menu" onClick={() => setOpen(true)} /><a className="brand" href="/admin">GaraHub</a>
      {s.branches.length > 1 ? <Select aria-label="Chi nhánh" value={s.branch.id} popupMatchSelectWidth={false} options={s.branches.map(p => ({ value: p.id, label: p.name }))} onChange={id => { branch.set(id); qc.clear(); nav('/'); location.reload() }} /> : <b>{s.branch.name}</b>}
      {s.is(...office) && <Input.Search className="find" placeholder="Biển số, tên, điện thoại, mã lệnh" allowClear onSearch={v => v.trim() && nav(`/lenh?q=${encodeURIComponent(v.trim())}`)} />}
      <Dropdown menu={{ items: [{ key: 'pw', label: 'Đổi mật khẩu', onClick: onPassword }, { key: 'tv', label: 'Màn hình treo xưởng', onClick: () => window.open('/admin/tv', '_blank') }, { key: 'site', label: 'Trang dành cho chủ xe', onClick: () => window.open('/', '_blank') }, { type: 'divider' }, { key: 'out', label: 'Đăng xuất', onClick: s.logout }] }} trigger={['click']}><Button className="me" icon={<UserOutlined />}><span className="who">{s.user.fullName}<small>{roles[s.user.role]}</small></span></Button></Dropdown></header>
    <Drawer open={open} onClose={() => setOpen(false)} placement="left" size={260} title="GaraHub">{links}</Drawer>
    <div className="body"><aside>{links}</aside><main><Suspense fallback={<div className="spin"><Spin /></div>}><Routes>
      <Route path="/lenh/moi" element={s.is(...desk) ? <NewJob /> : <Navigate to="/" replace />} /><Route path="/lenh/:id" element={<JobPage />} />
      {menu.flatMap(m => m[1]).flatMap(([path, , who, page, more]) => [path, ...more ?? []].map(p => <Route key={p} path={p} element={p === '/' && at.key === 'default' && first !== '/' || !s.is(...who) ? <Navigate to={first} replace /> : page} />))}
      <Route path="*" element={<Navigate to={first} replace />} />
    </Routes></Suspense></main></div>
  </div></SessionCtx>
}

function Gate() {
  const qc = useQueryClient(), { message } = AntApp.useApp()
  const [signed, setSigned] = useState(!!token.get()), [pw, setPw] = useState(false)
  const me = useGet<any>(signed ? '/auth/me' : null)
  const out = () => { token.set(null); qc.clear(); setSigned(false); setPw(false) }
  useEffect(() => { document.title = 'GaraHub, quản lý xưởng'; document.body.className = 'admin'; setOnExpired(() => { if (token.get()) { message.info('Phiên đăng nhập đã hết hạn.'); out() } }) }, [])
  if (!signed) return <Login onIn={() => setSigned(true)} />
  if (me.error) return <div className="login"><div><p>{(me.error as Error).message}</p><Button onClick={() => me.refetch()}>Tải lại</Button> <Button type="link" onClick={out}>Đăng xuất</Button></div></div>
  if (!me.data) return <div className="spin"><Spin /></div>
  const { user, branches, branchId, today } = me.data
  if (user.mustChangePassword || pw) return <Password forced={user.mustChangePassword} onDone={() => { setPw(false); me.refetch() }} onCancel={() => user.mustChangePassword ? out() : setPw(false)} />
  const at = branches.find((p: any) => p.id === branchId)
  if (!at) return <div className="login"><div><p>Tài khoản chưa được giao chi nhánh nào. Liên hệ quản trị chuỗi.</p><Button onClick={out}>Đăng xuất</Button></div></div>
  branch.set(at.id)
  return <Shell onPassword={() => setPw(true)} s={{ user, branch: at, branches, today, is: (...r) => user.role === 'Admin' || r.includes(user.role), logout: out }} />
}

export default function Admin() {
  return <ConfigProvider locale={vi} theme={{ token: { colorPrimary: '#2454A6', colorLink: '#2454A6', colorSuccess: '#1E8A5A', colorWarning: '#D98E04', colorError: '#C9352B', colorTextBase: '#1D2630', borderRadius: 4, fontFamily: "'Barlow', sans-serif", fontSize: 15, controlHeight: 36, colorBgLayout: '#EEF1F4', controlItemBgActive: '#DCE6F3' }, components: { Table: { headerBg: '#E6EBF0', headerColor: '#1D2630', cellPaddingBlockMD: 8, cellPaddingInlineMD: 11 }, Tabs: { titleFontSize: 15.5 }, Button: { fontWeight: 500 } } }}><AntApp><Gate /></AntApp></ConfigProvider>
}
