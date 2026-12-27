import { useEffect, useState } from 'react'
import dayjs from 'dayjs'
import { useGet } from '../ui'
import { Car, Legend } from './Shop'

/** Màn hình treo xưởng: tự lật trang khi nhiều xe, không cần chạm. */
export default function Tv() {
  const x = useGet<any>('/board', 10_000).data, [now, setNow] = useState(dayjs()), [page, setPage] = useState(0), per = Math.max(4, Math.floor((innerHeight - 170) / 92))
  useEffect(() => { const a = setInterval(() => setNow(dayjs()), 1000), b = setInterval(() => setPage(p => p + 1), 15_000); return () => { clearInterval(a); clearInterval(b) } }, [])
  const jobs = x?.jobs ?? [], pages = Math.max(1, Math.ceil(jobs.length / per)), at = page % pages
  return <div className="tv"><header><h1>{x?.branch.name}{pages > 1 && <small> trang {at + 1}/{pages}</small>}</h1><span className="clock">{now.format('HH:mm')}</span></header><div className="board">{jobs.slice(at * per, at * per + per).map((j: any) => <Car key={j.id} j={j} />)}</div><Legend /></div>
}
