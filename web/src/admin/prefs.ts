import { useSyncExternalStore } from 'react'
import { store } from '../api'

/** Tùy chọn của người dùng (giao diện, cột bảng, số dòng, menu): lưu trên máy chủ theo tài khoản, có bản sao trong trình duyệt. */
type Bag = Record<string, unknown>
const local = (k: string): Bag => { try { return JSON.parse(store.get(k) ?? '{}') ?? {} } catch { return {} } }
/** Giao diện lần dùng gần nhất, để màn hình đăng nhập không đổi màu đột ngột. */
const LAST = 'gara.prefs.last'
let key = LAST, bag: Bag = local(LAST)
const subs = new Set<() => void>()
let push: ((all: Bag) => unknown) | null = null, timer = 0
const tell = () => subs.forEach(f => f())

export const prefs = {
  get: <T,>(k: string, first: T): T => (bag[k] ?? first) as T,
  set: (k: string, v: unknown) => {
    bag = { ...bag }
    if (v === undefined || v === null) delete bag[k]; else bag[k] = v
    store.set(key, JSON.stringify(bag)); store.set(LAST, JSON.stringify({ theme: bag.theme })); tell()
    if (push) { clearTimeout(timer); timer = window.setTimeout(() => push?.(bag), 800) }
  },
  /** Khi đăng nhập: bản trên máy chủ thắng; máy chủ chưa có thì gửi bản trong trình duyệt lên. */
  load: (userId: number, server: Bag | null | undefined, send: (all: Bag) => unknown) => {
    key = `gara.prefs.${userId}`; push = send
    const mine = local(key)
    bag = server && Object.keys(server).length ? { ...server } : mine
    store.set(key, JSON.stringify(bag)); store.set(LAST, JSON.stringify({ theme: bag.theme })); tell()
    if (!(server && Object.keys(server).length) && Object.keys(mine).length) send(mine)
  },
  /** Khi đăng xuất: ngừng đồng bộ, chỉ giữ giao diện. */
  reset: () => { clearTimeout(timer); push = null; key = LAST; bag = local(LAST); tell() },
  /** Gửi ngay lên máy chủ (trước khi tải lại trang). */
  flush: async () => { clearTimeout(timer); await Promise.resolve(push?.(bag)) },
  sub: (f: () => void) => { subs.add(f); return () => { subs.delete(f) } },
}

export function usePref<T>(k: string, first: T): [T, (v: T | undefined) => void] {
  const v = useSyncExternalStore(prefs.sub, () => bag[k]) as T | undefined
  return [v ?? first, x => prefs.set(k, x)]
}
