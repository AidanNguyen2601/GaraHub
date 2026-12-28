import { useEffect, useState } from 'react'
import { Link, Route, Routes, useLocation, useNavigate, useSearchParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import dayjs from 'dayjs'
import { open, owner } from '../api'
import { Plate, Track, type Seg } from '../bits'
import { OwnerJob, OwnerHome, Tracked } from './Owner'
import './site.css'
import { lang, langs, locale, setLang, tl } from '../i18n'

dayjs.locale(lang === 'en' ? 'en' : 'vi')
export const vnd = (v: number) => Math.round(v).toLocaleString(locale)
export const long = (m: number) => m < 60 ? tl('{0} phút', m) : tl('{0} giờ{1}', Math.floor(m / 60), m % 60 ? tl(' {0} phút', m % 60) : '')
const trades: Record<string, string> = { Mechanic: tl('Máy gầm'), Electric: tl('Điện lạnh'), Tire: tl('Lốp'), Body: tl('Đồng'), Paint: tl('Sơn'), Care: tl('Chăm sóc xe') }
const useOpen = <T = any,>(path: string | null) => useQuery<T>({ queryKey: ['open', path], queryFn: () => open('GET', path!), enabled: path !== null })

const sample = [[tl('Xả dầu, thay lọc dầu'), 25, 24], [tl('Vệ sinh phanh bốn bánh'), 60, 57], [tl('Đảo lốp, cân áp suất'), 25, 0], [tl('Kiểm tra cuối'), 20, 0]] as const
/** Xe mẫu chạy một lượt qua các công đoạn rồi dừng ở đoạn đang làm. */
function Bench() {
  const still = matchMedia('(prefers-reduced-motion: reduce)').matches, [t, setT] = useState(still ? 1 : 0)
  useEffect(() => { if (still) return; const from = performance.now(); let id = 0; const tick = (n: number) => { const p = Math.min(1, (n - from) / 2600); setT(1 - (1 - p) ** 2); if (p < 1) id = requestAnimationFrame(tick) }; id = requestAnimationFrame(tick); return () => cancelAnimationFrame(id) }, [])
  let left = t * 96; const steps: Seg[] = sample.map(([name, minutes], id) => { const real = Math.max(0, Math.min(minutes, left)); left -= minutes; return { id, name, minutes, real, status: real >= minutes ? 'Done' : real > 0 ? 'Working' : 'Waiting' } })
  return <div className="bench wrap"><header><Plate v="51K12345" kind="Car" /><b>{tl('Toyota Vios, bảo dưỡng 20.000 km')}</b><small>{tl('Ví dụ màn hình bạn nhận được')}</small></header><Track lines={[{ id: 1, name: '', steps }]} /><div className="labels">{sample.map(([n, m, r], i) => <span key={n} style={{ flexGrow: m }}><b>{n}</b><small>{steps[i].status === 'Done' ? tl('xong sau {0} phút', r) : steps[i].status === 'Working' ? tl('đang làm') : tl('khoảng {0} phút', m)}</small></span>)}</div></div>
}
function Prices() {
  const x = useOpen<any[]>('/services'), [kind, setKind] = useState('Car'), [trade, setTrade] = useState('')
  const list = (x.data ?? []).filter(o => !o.kind || o.kind === kind), order = Object.keys(trades), has = order.filter(t => list.some(o => o.trade === t)), shown = list.filter(o => !trade || o.trade === trade).sort((a, b) => order.indexOf(a.trade) - order.indexOf(b.trade))
  return <section className="part" id="bang-gia"><div className="wrap"><h2>{tl('Bảng giá')}</h2><p>{tl('Giá đã gồm tiền công, phụ tùng thường dùng và thuế. Xe cần thứ khác thì gara báo giá lại, bạn đồng ý mới làm.')}</p>
    <div className="tabs">{[['Car', tl('Ô tô')], ['Moto', tl('Xe máy')]].map(([k, n]) => <button key={k} aria-pressed={kind === k} onClick={() => { setKind(k); setTrade('') }}>{n}</button>)}<span style={{ width: 12 }} />{has.length > 1 && ['', ...has].map(k => <button key={k} aria-pressed={trade === k} onClick={() => setTrade(k)}>{k ? trades[k] : tl('Tất cả')}</button>)}</div>
    <div className="prices">{shown.map(o => <div key={o.id}><div><b className="name">{o.name}</b><small>{o.description}{o.warrantyMonths > 0 && tl(' Bảo hành {0} tháng.', o.warrantyMonths)}</small></div><div className="mini"><Track lines={[{ id: o.id, name: o.name, steps: o.steps.map((s: any, i: number) => ({ ...s, id: i, status: 'Waiting' })) }]} /><small>{o.steps.length} {tl('công đoạn,')} {long(o.minutes)}</small></div><div className="cost num">{vnd(o.price)} {tl('đ')}</div></div>)}</div></div></section>
}
function Home() {
  const branches = useOpen<any[]>('/branches').data ?? []
  return <><section className="hero"><div className="wrap"><h1>{tl('Xe đang làm tới đâu, bạn thấy tới đó')}</h1><p className="lead">{tl('Mỗi lần sửa được chia thành từng công đoạn có giờ định mức. Bạn duyệt giá từng mục, xem ảnh và biết khi nào lấy xe.')}</p><div className="acts"><Link className="btn" to="/dat-lich">{tl('Đặt lịch sửa xe')}</Link><Link className="btn line" to="/xe-cua-toi">{tl('Xem xe của tôi')}</Link></div></div><Bench /></section>
    <Prices /><section className="part tint" id="chi-nhanh"><div className="wrap"><h2>{tl('Chi nhánh')}</h2><div className="places" style={{ marginTop: 24 }}>{branches.map(b => <div key={b.id}><h3>{b.name}</h3><p>{b.address}, {b.city}<br /><a href={`tel:${b.phone.replace(/\s/g, '')}`}>{b.phone}</a><br />{tl('Mở cửa')} {b.open.slice(0, 5)} {tl('đến')} {b.close.slice(0, 5)}{tl(', nhận')} {[b.cars && tl('ô tô'), b.motos && tl('xe máy')].filter(Boolean).join(tl(' và '))}</p><p className="soft">{b.intro}</p><Link className="btn line small" to={`/dat-lich?cn=${b.code}`}>{tl('Đặt lịch ở đây')}</Link></div>)}</div></div></section></>
}
/** Chọn ngày và giờ còn chỗ của một chi nhánh. */
export function Slots({ code, value, onChange }: { code: string; value?: string; onChange: (v?: string) => void }) {
  const [day, setDay] = useState(dayjs().format('YYYY-MM-DD')), x = useOpen<any[]>(`/branches/${code}/slots?date=${day}`)
  return <div className="full"><label>{tl('Ngày')}<input type="date" value={day} min={dayjs().format('YYYY-MM-DD')} max={dayjs().add(60, 'day').format('YYYY-MM-DD')} onChange={e => { if (e.target.value) { setDay(e.target.value); onChange(undefined) } }} /></label><div className="tabs" style={{ margin: '14px 0 0' }} role="group" aria-label={tl('Giờ đến')}>{x.data?.map(s => <button type="button" key={s.at} disabled={s.left <= 0} aria-pressed={value === s.at} onClick={() => onChange(s.at)}>{dayjs(s.at).format('HH:mm')}</button>)}</div>{x.data?.length === 0 && <p className="soft">{tl('Hết giờ nhận xe trong ngày này. Chọn ngày khác.')}</p>}{x.error && <p className="error">{(x.error as Error).message}</p>}</div>
}
function Book() {
  const [sp] = useSearchParams(), branches = useOpen<any[]>('/branches').data ?? [], [f, set] = useState<any>({ kind: 'Car', name: '', phone: '', plate: '', vehicle: '', want: '' }), [code, setCode] = useState(sp.get('cn') ?? ''), [at, setAt] = useState<string>(), [busy, setBusy] = useState(false), [error, setError] = useState(''), [done, setDone] = useState<any>(null)
  const list = branches.filter(b => f.kind === 'Car' ? b.cars : b.motos), b = list.find(x => x.code === code) ?? list[0], first = branches.find(x => x.code === sp.get('cn'))
  useEffect(() => { if (first && !first.cars) set((x: any) => ({ ...x, kind: 'Moto' })) }, [first?.id])
  if (done) return <div className="narrow"><div className="okbox"><h2 style={{ marginBottom: 8 }}>{tl('Đã giữ chỗ')} {dayjs(done.at).format('HH:mm, dddd DD/MM')}</h2><p>{b?.name}, {b?.address}{tl('. Mã hẹn')} <b>{done.code}</b>{tl('. Cần đổi giờ thì gọi')} {b?.phone}.</p></div></div>
  return <div className="narrow"><h1 style={{ fontSize: '2.2rem', marginBottom: 18 }}>{tl('Đặt lịch sửa xe')}</h1><form className="box" onSubmit={async e => { e.preventDefault(); if (!at) return setError(tl('Chọn giờ đến.')); setBusy(true); setError(''); try { setDone(await open('POST', `/branches/${b.code}/appointments`, { ...f, at })); scrollTo(0, 0) } catch (x) { setError((x as Error).message) } setBusy(false) }}>
    <div className="tabs">{[['Car', tl('Ô tô')], ['Moto', tl('Xe máy')]].map(([k, n]) => <button type="button" key={k} aria-pressed={f.kind === k} onClick={() => { set({ ...f, kind: k }); setAt(undefined) }}>{n}</button>)}</div>
    <div className="fields"><label className="full">{tl('Chi nhánh')}<select value={b?.code ?? ''} onChange={e => { setCode(e.target.value); setAt(undefined) }}>{list.map(x => <option key={x.id} value={x.code}>{x.name}, {x.address}</option>)}</select></label>{b && <Slots key={b.code} code={b.code} value={at} onChange={setAt} />}
      <label>{tl('Biển số')}<input required value={f.plate} placeholder="51K-123.45" autoCapitalize="characters" onChange={e => set({ ...f, plate: e.target.value })} /></label><label>{tl('Dòng xe')}<input value={f.vehicle} placeholder="Toyota Vios 2020" onChange={e => set({ ...f, vehicle: e.target.value })} /></label><label>{tl('Họ tên')}<input required autoComplete="name" value={f.name} onChange={e => set({ ...f, name: e.target.value })} /></label><label>{tl('Điện thoại')}<input required type="tel" autoComplete="tel" value={f.phone} onChange={e => set({ ...f, phone: e.target.value })} /></label><label className="full">{tl('Xe cần làm gì')}<textarea value={f.want} onChange={e => set({ ...f, want: e.target.value })} /></label></div>
    {error && <p className="error">{error}</p>}<button className="btn" disabled={busy || !b} style={{ marginTop: 18 }}>{tl('Đặt lịch')}</button></form></div>
}
function Login() {
  const nav = useNavigate(), [f, set] = useState({ phone: '', code: '' }), [error, setError] = useState(''), [busy, setBusy] = useState(false)
  return <div className="narrow" style={{ maxWidth: 460 }}><h1 style={{ fontSize: '2.2rem', marginBottom: 10 }}>{tl('Xe của tôi')}</h1><p className="soft" style={{ marginBottom: 20 }}>{tl('Mã khách in trên phiếu tiếp nhận xe. Chưa có phiếu thì gọi chi nhánh bạn từng sửa.')}</p><form className="box" onSubmit={async e => { e.preventDefault(); setBusy(true); setError(''); try { owner.set((await open('POST', '/owner-login', f)).token); nav(0) } catch (x) { setError((x as Error).message) } setBusy(false) }}><div className="fields" style={{ gridTemplateColumns: '1fr' }}><label>{tl('Điện thoại')}<input required type="tel" autoComplete="tel" value={f.phone} onChange={e => set({ ...f, phone: e.target.value })} /></label><label>{tl('Mã khách')}<input required autoComplete="off" autoCapitalize="characters" value={f.code} onChange={e => set({ ...f, code: e.target.value.toUpperCase() })} /></label></div>{error && <p className="error">{error}</p>}<button className="btn" disabled={busy} style={{ marginTop: 18, width: '100%' }}>{tl('Xem xe')}</button></form></div>
}
export default function Site() {
  const at = useLocation(), signed = !!owner.get()
  useEffect(() => { document.title = tl('GaraHub, sửa ô tô và xe máy'); document.body.className = 'site' }, [])
  useEffect(() => { if (at.hash) setTimeout(() => document.querySelector(at.hash)?.scrollIntoView(), 80); else scrollTo(0, 0) }, [at.pathname, at.hash])
  return <><div className="wrap sitebar"><Link className="logo" to="/">GaraHub</Link><Link className="hide" to="/#bang-gia">{tl('Bảng giá')}</Link><Link className="hide" to="/#chi-nhanh">{tl('Chi nhánh')}</Link><Link to="/xe-cua-toi">{tl('Xe của tôi')}</Link><Link to="/dat-lich">{tl('Đặt lịch')}</Link></div>
    <Routes><Route path="/" element={<Home />} /><Route path="/dat-lich" element={<Book />} /><Route path="/theo-doi/:code" element={<Tracked />} /><Route path="/xe-cua-toi" element={signed ? <OwnerHome /> : <Login />} /><Route path="/xe-cua-toi/:id" element={signed ? <OwnerJob /> : <Login />} /><Route path="*" element={<div className="narrow"><h1>{tl('Không có trang này')}</h1><p style={{ marginTop: 10 }}><Link to="/">{tl('Về trang chính')}</Link></p></div>} /></Routes>
    <footer className="foot"><div className="wrap"><span>{tl('GaraHub, sửa chữa ô tô và xe máy')}</span><span className="langs">{langs.map(([k, n]) => k === lang ? <b key={k}>{n}</b> : <a key={k} onClick={() => setLang(k) && location.reload()}>{n}</a>)}</span><a href="/admin">{tl('Nhân viên đăng nhập')}</a></div></footer></>
}
