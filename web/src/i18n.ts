import en from './en'

/** Ngôn ngữ giao diện: vi (gốc) hoặc en. Đọc một lần khi tải trang; đổi ngôn ngữ thì tải lại trang. */
export type Lang = 'vi' | 'en'
const KEY = 'gara.lang'
const read = (): Lang => { try { return localStorage.getItem(KEY) === 'en' ? 'en' : 'vi' } catch { return 'vi' } }
export const lang: Lang = read()
document.documentElement.lang = lang

/** Đổi ngôn ngữ. Trả true nếu khác ngôn ngữ đang dùng (người gọi tải lại trang). */
export function setLang(l: Lang): boolean {
  try { localStorage.setItem(KEY, l) } catch { /* trình duyệt chặn lưu trữ */ }
  return l !== lang
}

const fill = (s: string, args: unknown[]) => args.length ? s.replace(/\{(\d+)\}/g, (m, i) => i < args.length ? String(args[+i] ?? '') : m) : s
/**
 * Dịch một câu. Câu tiếng Việt là khóa; {0}, {1} là chỗ điền giá trị.
 * Chưa có bản dịch thì giữ tiếng Việt, để không bao giờ hiện chuỗi trống.
 */
export function tl(vi: string, ...args: unknown[]): string {
  return fill(lang === 'en' ? (en[vi] ?? vi) : vi, args)
}
/** Dịch nội dung do máy chủ gửi (tên quyền, tên thao tác trong nhật ký...) nếu có trong từ điển. */
export const tr = (vi: string | null | undefined) => vi ? tl(vi) : ''
/** Định dạng số, ngày theo ngôn ngữ. */
export const locale = lang === 'en' ? 'en-US' : 'vi-VN'
/** Ô chọn ngôn ngữ nhỏ cho màn hình đăng nhập và trang chủ xe. */
export const langs: [Lang, string][] = [['vi', 'Tiếng Việt'], ['en', 'English']]
