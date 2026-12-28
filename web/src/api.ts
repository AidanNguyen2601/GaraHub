import { lang, tl } from './i18n'
export type Role = 'Admin' | 'Manager' | 'Foreman' | 'Advisor' | 'Technician' | 'Storekeeper' | 'Cashier' | 'Accountant'

const read = (k: string) => { try { return localStorage.getItem(k) } catch { return null } }
const write = (k: string, v: string | null) => { try { v === null ? localStorage.removeItem(k) : localStorage.setItem(k, v) } catch { /* trình duyệt chặn lưu trữ */ } }
export const store = { get: read, set: write }
export const token = { get: () => read('gara.token'), set: (t: string | null) => write('gara.token', t) }
export const branch = { get: () => read('gara.branch'), set: (id: number) => write('gara.branch', String(id)) }
/** Phiên của chủ xe trên trang công khai, tách khỏi phiên nhân viên. */
export const owner = { get: () => read('gara.owner'), set: (t: string | null) => write('gara.owner', t) }
let onExpired = () => {}
export const setOnExpired = (f: () => void) => { onExpired = f }

async function raw(method: string, path: string, body?: unknown, open = false, as?: string | null) {
  const headers: Record<string, string> = { 'Accept-Language': lang }
  const t = as ?? (open ? null : token.get())
  if (t) { headers.Authorization = `Bearer ${t}`; const p = branch.get(); if (p && !as) headers['X-Branch'] = p }
  const isForm = body instanceof FormData
  if (body !== undefined && !isForm) headers['Content-Type'] = 'application/json'
  let res: Response
  try { res = await fetch('/api' + path, { method, headers, body: body === undefined ? undefined : isForm ? body : JSON.stringify(body) }) }
  catch { throw new Error(tl('Không kết nối được máy chủ.')) }
  if (!res.ok) {
    if (res.status === 401 && t && !as) onExpired()
    const msg = await res.json().then(j => j.message).catch(() => null)
    throw new Error(msg ?? (res.status === 403 ? tl('Bạn không có quyền xem nội dung này.') : res.status === 401 ? tl('Phiên đăng nhập đã hết hạn.') : tl('Có lỗi xảy ra, vui lòng thử lại.')))
  }
  return res
}
const parse = async (r: Response) => { const s = await r.text(); return s ? JSON.parse(s) : undefined }
export const call = async <T = any>(method: string, path: string, body?: unknown): Promise<T> => parse(await raw(method, path, body))
/** Gọi phần công khai, không kèm phiên nhân viên. */
export const open = async <T = any>(method: string, path: string, body?: unknown): Promise<T> => parse(await raw(method, '/public' + path, body, true))
/** Gọi phần của chủ xe đã đăng nhập. */
export const own = async <T = any>(method: string, path: string, body?: unknown): Promise<T> => parse(await raw(method, '/owner' + path, body, true, owner.get()))
export const ownFile = async (path: string) => URL.createObjectURL(await (await raw('GET', '/owner' + path, undefined, true, owner.get())).blob())
export const photo = async (id: string) => URL.createObjectURL(await (await raw('GET', `/files/${id}`)).blob())
export async function download(id: string, name: string) { save(await (await raw('GET', `/files/${id}`)).blob(), name) }
export function save(blob: Blob, name: string) {
  const a = document.createElement('a')
  a.href = URL.createObjectURL(blob); a.download = name; a.click()
  setTimeout(() => URL.revokeObjectURL(a.href), 10_000)
}
