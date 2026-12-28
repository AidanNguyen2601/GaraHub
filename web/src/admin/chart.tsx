import { useEffect, useLayoutEffect, useRef, useState, type CSSProperties, type ReactNode } from 'react'
import dayjs from 'dayjs'
import { money, q, short } from './ui'
import { locale, tl } from '../i18n'

export type ChartType = 'none' | 'bar' | 'line' | 'pie' | 'number'
export type ChartSpec = { type?: ChartType; x?: string; y?: string[] }
export type ColFmt = { key: string; label?: string; format?: string; hidden?: boolean }
export type Data = { columns: { key: string; type: string }[]; rows: any[][] }

/** Định dạng một giá trị theo kiểu cột: money, number, percent, date, datetime, text. */
export const fmt = (v: any, f?: string, type?: string) => {
  if (v == null || v === '') return ''
  const k = f || (type === 'number' ? 'number' : type === 'date' ? 'date' : type === 'datetime' ? 'datetime' : 'text')
  if (k === 'money') return money(Number(v))
  if (k === 'number') return q(Number(v))
  if (k === 'percent') return Number(v).toLocaleString(locale, { maximumFractionDigits: 1 }) + '%'
  if (k === 'date') return dayjs(v).format('DD/MM/YYYY')
  if (k === 'datetime') return dayjs(v).format('HH:mm DD/MM/YYYY')
  if (typeof v === 'boolean') return v ? tl('Có') : tl('Không')
  return String(v)
}
const tick = (v: any, type?: string) => type === 'date' ? dayjs(v).format('DD/MM') : type === 'datetime' ? dayjs(v).format('DD/MM HH:mm') : String(v ?? '')

function useWidth() {
  const ref = useRef<HTMLDivElement>(null), [w, setW] = useState(600)
  useLayoutEffect(() => { const el = ref.current; if (!el) return; const o = new ResizeObserver(e => setW(Math.max(200, Math.floor(e[0].contentRect.width)))); o.observe(el); return () => o.disconnect() }, [])
  return [ref, w] as const
}
const S = (i: number) => `var(--series-${(i % 8) + 1})`

/** Biểu đồ từ kết quả dataset: cột, đường, tròn hoặc một con số lớn. Bảng số liệu nằm ngay dưới làm bản xem dạng bảng. */
export function DataChart({ spec, data, cols = [], height = 260 }: { spec: ChartSpec; data: Data; cols?: ColFmt[]; height?: number }) {
  const [ref, width] = useWidth(), [hover, setHover] = useState<number | null>(null)
  useEffect(() => setHover(null), [data])
  const t = spec.type ?? 'none', xi = data.columns.findIndex(c => c.key === spec.x)
  const ys = (spec.y ?? []).map(k => data.columns.findIndex(c => c.key === k)).filter(i => i >= 0 && data.columns[i].type === 'number')
  const label = (k: string) => cols.find(c => c.key === k)?.label || k, f = (i: number) => cols.find(c => c.key === data.columns[i].key)?.format
  if (t === 'none' || !data.rows.length) return null
  if (t === 'number') {
    const i = ys[0] ?? data.columns.findIndex(c => c.type === 'number'); if (i < 0) return null
    return <div className="hero"><b>{fmt(data.rows[0][i], f(i), 'number')}</b><span>{label(data.columns[i].key)}</span></div>
  }
  if (xi < 0 || !ys.length) return <p className="soft">{tl('Chọn cột nhãn và cột số trong phần Biểu đồ để vẽ.')}</p>
  const legend = ys.length > 1 && <div className="clegend">{ys.map((i, n) => <span key={i}><i style={{ background: S(n) }} />{label(data.columns[i].key)}</span>)}</div>
  const tip = (r: number, extra?: ReactNode) => <div className="ctip"><b>{fmt(data.rows[r][xi], f(xi), data.columns[xi].type)}</b>{ys.map((i, n) => <div key={i}><i style={{ background: S(n) }} />{label(data.columns[i].key)}<span className="num">{fmt(data.rows[r][i], f(i), 'number')}</span></div>)}{extra}</div>

  if (t === 'pie') {
    const yi = ys[0], all = data.rows.map((r, k) => ({ k, name: tick(r[xi], data.columns[xi].type), v: Math.max(0, Number(r[yi]) || 0) })).sort((a, b) => b.v - a.v)
    const top = all.slice(0, 6), rest = all.slice(6).reduce((a, x) => a + x.v, 0), parts = rest > 0 ? [...top, { k: -1, name: tl('Khác'), v: rest }] : top
    const sum = parts.reduce((a, x) => a + x.v, 0) || 1, R = Math.min(height, width) / 2 - 6, r0 = R * 0.58
    let a0 = -Math.PI / 2
    const arcs = parts.map((p, n) => { const a1 = a0 + (p.v / sum) * Math.PI * 2, big = a1 - a0 > Math.PI ? 1 : 0, P = (a: number, r: number) => `${R + 6 + r * Math.cos(a)},${R + 6 + r * Math.sin(a)}`; const d = parts.length === 1 ? '' : `M${P(a0, R)}A${R},${R} 0 ${big} 1 ${P(a1, R)}L${P(a1, r0)}A${r0},${r0} 0 ${big} 0 ${P(a0, r0)}Z`; a0 = a1; return { ...p, d, n } })
    const on = hover == null ? null : parts[hover]
    return <div className="chart pie" ref={ref}><svg width={2 * R + 12} height={2 * R + 12} role="img" aria-label={`${label(data.columns[yi].key)}: ${parts.map(p => `${p.name} ${fmt(p.v, f(yi), 'number')}`).join(', ')}`}>
      {parts.length === 1 ? <circle cx={R + 6} cy={R + 6} r={(R + r0) / 2} fill="none" stroke={S(0)} strokeWidth={R - r0} /> : arcs.map(a => <path key={a.n} d={a.d} fill={S(a.n)} stroke="var(--paper)" strokeWidth={2} opacity={hover == null || hover === a.n ? 1 : .45} onMouseEnter={() => setHover(a.n)} onMouseLeave={() => setHover(null)} />)}
      <text x={R + 6} y={R + 2} textAnchor="middle" className="pv">{on ? `${Math.round(on.v / sum * 100)}%` : short(sum)}</text><text x={R + 6} y={R + 22} textAnchor="middle" className="pl">{on ? on.name : tl('Tổng')}</text></svg>
      <div className="clegend col">{parts.map((p, n) => <span key={n} onMouseEnter={() => setHover(n)} onMouseLeave={() => setHover(null)} className={hover === n ? 'on' : ''}><i style={{ background: S(n) }} />{p.name}<b className="num">{fmt(p.v, f(yi), 'number')}</b></span>)}</div></div>
  }

  // Cột và đường: một trục, gốc 0.
  const L = 64, B = 26, T = 10, Rr = 10, W = width, H = height, pw = W - L - Rr, ph = H - T - B
  const vals = data.rows.flatMap(r => ys.map(i => Number(r[i]) || 0)), max = Math.max(0, ...vals), min = Math.min(0, ...vals)
  const step = (() => { const raw = (max - min) / 4 || 1, p = 10 ** Math.floor(Math.log10(raw)), m = raw / p; return (m <= 1 ? 1 : m <= 2 ? 2 : m <= 5 ? 5 : 10) * p })()
  const top = Math.ceil(max / step) * step || step, bot = Math.floor(min / step) * step, yv = (v: number) => T + ph * (top - v) / (top - bot || 1)
  const ticks: number[] = []; for (let v = bot; v <= top + step / 2; v += step) ticks.push(v)
  const n = data.rows.length, band = pw / n, every = Math.max(1, Math.ceil(n / Math.floor(pw / 70)))
  const xc = (k: number) => L + band * k + band / 2
  const move = (e: React.MouseEvent<SVGRectElement>) => { const x = e.nativeEvent.offsetX - L; setHover(Math.max(0, Math.min(n - 1, Math.floor(x / band)))) }
  return <div className="chart" ref={ref}>{legend}<div className="cwrap"><svg width={W} height={H} role="img" aria-label={`${ys.map(i => label(data.columns[i].key)).join(', ')} theo ${label(data.columns[xi].key)}`}>
    {ticks.map(v => <g key={v}><line x1={L} x2={W - Rr} y1={yv(v)} y2={yv(v)} className={v === 0 ? 'base' : 'grid'} /><text x={L - 6} y={yv(v) + 4} textAnchor="end" className="ax">{short(v)}</text></g>)}
    {data.rows.map((r, k) => k % every === 0 && <text key={k} x={xc(k)} y={H - 8} textAnchor="middle" className="ax">{tick(r[xi], data.columns[xi].type).slice(0, 14)}</text>)}
    {hover != null && t === 'line' && <line x1={xc(hover)} x2={xc(hover)} y1={T} y2={T + ph} className="cross" />}
    {t === 'bar' ? data.rows.map((r, k) => { const g = Math.min(band * 0.72, 56 * ys.length), bw = Math.max(2, (g - 2 * (ys.length - 1)) / ys.length); return ys.map((i, s) => { const v = Number(r[i]) || 0, y1 = yv(Math.max(0, v)), y0 = yv(Math.min(0, v)), x = xc(k) - g / 2 + s * (bw + 2), h = Math.max(1, y0 - y1), rr = Math.min(4, bw / 2, h); return <path key={`${k}-${s}`} fill={S(s)} opacity={hover == null || hover === k ? 1 : .5} d={v >= 0 ? `M${x},${y0}V${y1 + rr}Q${x},${y1} ${x + rr},${y1}H${x + bw - rr}Q${x + bw},${y1} ${x + bw},${y1 + rr}V${y0}Z` : `M${x},${y1}V${y0 - rr}Q${x},${y0} ${x + rr},${y0}H${x + bw - rr}Q${x + bw},${y0} ${x + bw},${y0 - rr}V${y1}Z`} /> }) })
      : ys.map((i, s) => <g key={i}><polyline fill="none" stroke={S(s)} strokeWidth={2} strokeLinejoin="round" points={data.rows.map((r, k) => `${xc(k)},${yv(Number(r[i]) || 0)}`).join(' ')} />{(n <= 40 || hover != null) && data.rows.map((r, k) => (n <= 40 || k === hover) && <circle key={k} cx={xc(k)} cy={yv(Number(r[i]) || 0)} r={k === hover ? 5 : 3} fill={S(s)} stroke="var(--paper)" strokeWidth={2} />)}</g>)}
    <rect x={L} y={T} width={pw} height={ph} fill="transparent" onMouseMove={move} onMouseLeave={() => setHover(null)} />
  </svg>{hover != null && <div className="ctipwrap" style={{ left: Math.min(W - 200, Math.max(0, xc(hover) + 12)) } as CSSProperties}>{tip(hover)}</div>}</div></div>
}
