import type { CSSProperties } from 'react'
import { tl } from './i18n'

/** Biển số vẽ theo biển thật: ô tô một dòng, xe máy hai dòng. */
export function Plate({ v, kind, size }: { v: string; kind?: string; size?: 'big' | 'small' }) {
  const m = kind === 'Moto' ? /^(\d\d)([A-Z][A-Z0-9])(\d{4,5})$/.exec(v) : /^(\d\d[A-Z]{1,2})(\d{4,5})$/.exec(v), dot = (n: string) => n.length === 5 ? `${n.slice(0, 3)}.${n.slice(3)}` : n
  const [top, end] = !m ? [v, ''] : kind === 'Moto' ? [`${m[1]}-${m[2]}`, dot(m[3])] : [`${m[1]}-${dot(m[2])}`, '']
  return <span className={`plate ${end ? 'two' : ''} ${size ?? ''}`}>{top}{end && <><span className="gap"> </span><span>{end}</span></>}</span>
}

export type Seg = { id: number; name: string; minutes: number; real?: number; status: string; workers?: { name?: string; running?: string | null }[] }
const say: Record<string, string> = { Waiting: tl('chưa làm'), Working: tl('đang làm'), Paused: tl('tạm dừng'), Check: tl('chờ kiểm tra'), Done: tl('xong') }
/** Đường công đoạn: mỗi đoạn dài theo phút định mức, tô dần theo phút đã làm, sọc đỏ khi vượt. */
export function Track({ lines, on, onPick, names }: { lines: { id: number; name: string; steps: Seg[] }[]; on?: number; onPick?: (id: number) => void; names?: boolean }) {
  return <div className={`track ${names ? 'named' : ''}`}>{lines.map(l => <div key={l.id} className="run" title={l.name} style={{ flexGrow: Math.max(15, l.steps.reduce((a, s) => a + s.minutes, 0)) }}>{names && <small>{l.name}</small>}<div>{l.steps.map(s => {
    const over = s.status !== 'Done' && (s.real ?? 0) > s.minutes, fill = s.status === 'Done' || s.status === 'Check' ? 100 : s.minutes ? Math.min(100, (s.real ?? 0) / s.minutes * 100) : 0, text = tl('{0}: {1}, định mức {2} phút{3}{4}', s.name, say[s.status], s.minutes, s.real ? tl(', đã làm {0} phút', s.real) : '', s.workers?.length ? `, ${s.workers.map(w => w.name).join(', ')}` : '')
    const p = { className: `seg ${s.status} ${over ? 'over' : ''} ${on === s.id ? 'on' : ''}`, title: text, style: { flexGrow: Math.max(8, s.minutes), '--f': `${fill}%` } as CSSProperties }
    return onPick ? <button type="button" key={s.id} {...p} aria-label={text} onClick={e => { e.stopPropagation(); onPick(s.id) }} /> : <span key={s.id} {...p} role="img" aria-label={text} />
  })}</div></div>)}</div>
}
