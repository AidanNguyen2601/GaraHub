import { useEffect, useSyncExternalStore, type CSSProperties } from 'react'
import { Button, ColorPicker, Drawer, Radio, Segmented, Select, Space, theme as antTheme, type ThemeConfig } from 'antd'
import { prefs, usePref } from './prefs'
import { lang, langs, setLang, tl, type Lang } from '../i18n'

export type MenuAt = 'left' | 'right' | 'top' | 'bottom'
export interface Look { menu: MenuAt; color: string; font: string; size: number; mode: 'light' | 'dark' | 'auto'; dense: boolean; radius: number }
export const plain: Look = { menu: 'left', color: '#2454A6', font: 'barlow', size: 15, mode: 'light', dense: false, radius: 4 }

const colors: [string, string][] = [['#2454A6', tl('Xanh áo thợ')], ['#0F7C8C', tl('Xanh ngọc')], ['#1E8A5A', tl('Xanh lá')], ['#B4372E', tl('Đỏ đô')], ['#C25E00', 'Cam'], ['#6A3FB5', tl('Tím')], ['#384452', tl('Xám than')]]
export const fonts: Record<string, [string, string]> = {
  barlow: [tl('Barlow (mặc định)'), "'Barlow', sans-serif"],
  system: [tl('Chữ của máy'), "system-ui, 'Segoe UI', Roboto, sans-serif"],
  arial: ['Arial', 'Arial, Helvetica, sans-serif'],
  tahoma: ['Tahoma', 'Tahoma, Verdana, sans-serif'],
  serif: [tl('Có chân (Times)'), "'Times New Roman', Times, serif"],
}
const sizes: [number, string][] = [[14, tl('Nhỏ')], [15, tl('Vừa')], [16, tl('Lớn')], [17, tl('Rất lớn')]]

/** Trộn hai màu hex theo tỉ lệ t của màu b. */
const mix = (a: string, b: string, t: number) => {
  const p = (h: string) => [1, 3, 5].map(i => parseInt(h.slice(i, i + 2), 16))
  const [x, y] = [p(a), p(b)]
  return '#' + x.map((v, i) => Math.round(v + (y[i] - v) * t).toString(16).padStart(2, '0')).join('')
}
const dark = matchMedia('(prefers-color-scheme: dark)')
const useSystemDark = () => useSyncExternalStore(f => { dark.addEventListener('change', f); return () => dark.removeEventListener('change', f) }, () => dark.matches)

export function useLook() {
  const [saved, save] = usePref<Partial<Look>>('theme', {}), look: Look = { ...plain, ...saved }
  const sys = useSystemDark(), night = look.mode === 'dark' || look.mode === 'auto' && sys
  const c = /^#[0-9a-f]{6}$/i.test(look.color) ? look.color : plain.color, font = fonts[look.font]?.[1] ?? fonts.barlow[1]
  const head = fonts[look.font] && look.font !== 'barlow' ? font : "'Barlow Semi Condensed', sans-serif"
  // Biến CSS cho phần tự vẽ (admin.css, bits.css); antd nhận màu qua ThemeConfig.
  const vars: Record<string, string> = night
    ? { '--ground': '#12171D', '--paper': '#1B232C', '--ink': '#E3E8ED', '--soft': '#9DABB8', '--line': '#33404C', '--line2': '#29343F', '--hover': '#24303B', '--hover2': '#202A34', '--head': '#222C36', '--blue': mix(c, '#ffffff', .12), '--blue2': mix(c, '#000000', .3), '--pale': mix(c, '#1B232C', .7), '--font': font, '--font-head': head, '--fs': `${look.size}px` }
    : { '--ground': '#EEF1F4', '--paper': '#FFFFFF', '--ink': '#1D2630', '--soft': '#586675', '--line': '#D3DAE1', '--line2': '#E6EAEE', '--hover': '#E1E7ED', '--hover2': '#F4F7FA', '--head': '#E6EBF0', '--blue': c, '--blue2': mix(c, '#000000', .25), '--pale': mix(c, '#ffffff', .84), '--font': font, '--font-head': head, '--fs': `${look.size}px` }
  useEffect(() => {
    const b = document.body
    Object.entries(vars).forEach(([k, v]) => b.style.setProperty(k, v))
    b.classList.toggle('dark', night); b.dataset.menu = look.menu
    document.documentElement.style.colorScheme = night ? 'dark' : 'light'
  }, [JSON.stringify(vars), night, look.menu])
  const config: ThemeConfig = {
    algorithm: [night ? antTheme.darkAlgorithm : antTheme.defaultAlgorithm, ...(look.dense ? [antTheme.compactAlgorithm] : [])],
    token: { colorPrimary: vars['--blue'], colorLink: vars['--blue'], colorSuccess: '#1E8A5A', colorWarning: '#D98E04', colorError: '#C9352B', borderRadius: look.radius, fontFamily: font, fontSize: look.size, controlHeight: look.dense ? 30 : 36, ...(night ? { colorBgLayout: vars['--ground'], colorBgContainer: vars['--paper'], colorBgElevated: '#212B35', colorBorder: vars['--line'], colorBorderSecondary: vars['--line2'] } : { colorTextBase: '#1D2630', colorBgLayout: '#EEF1F4', controlItemBgActive: vars['--pale'] }) },
    components: { Table: { headerBg: vars['--head'], headerColor: vars['--ink'], cellPaddingBlockMD: look.dense ? 5 : 8, cellPaddingInlineMD: 11 }, Tabs: { titleFontSize: look.size + .5 }, Button: { fontWeight: 500 } },
  }
  return { look, save, night, config }
}

const Swatch = ({ c, on }: { c: string; on: boolean }) => <span className={`swatch${on ? ' on' : ''}`} style={{ '--c': c } as CSSProperties} />

/** Ngăn chỉnh giao diện; mọi thay đổi áp dụng ngay và lưu theo tài khoản. */
export function LookDrawer({ open, onClose }: { open: boolean; onClose: () => void }) {
  const { look, save } = useLook(), set = (v: Partial<Look>) => save({ ...look, ...v })
  const menus: [MenuAt, string][] = [['left', tl('Trái')], ['right', tl('Phải')], ['top', tl('Trên')], ['bottom', tl('Dưới')]]
  return <Drawer open={open} onClose={onClose} title={tl('Giao diện')} size={380} footer={<Space><Button onClick={() => save(undefined)}>{tl('Về mặc định')}</Button><Button type="primary" onClick={onClose}>{tl('Xong')}</Button></Space>}>
    <div className="look">
      <section><h3>{tl('Ngôn ngữ')}{lang === 'vi' ? ' · Language' : ''}</h3><Segmented block value={lang} onChange={async v => { prefs.set('lang', v); await prefs.flush(); if (setLang(v as Lang)) location.reload() }} options={langs.map(([value, label]) => ({ value, label }))} /></section>
      <section><h3>{tl('Vị trí menu')}</h3><div className="menupick">{menus.map(([k, n]) => <button key={k} type="button" aria-pressed={look.menu === k} onClick={() => set({ menu: k })}><i className={`mp ${k}`}><b /><u /></i>{n}</button>)}</div></section>
      <section><h3>{tl('Chế độ màu')}</h3><Segmented block value={look.mode} onChange={v => set({ mode: v as Look['mode'] })} options={[{ value: 'light', label: tl('Sáng') }, { value: 'dark', label: tl('Tối') }, { value: 'auto', label: tl('Theo máy') }]} /></section>
      <section><h3>{tl('Màu chủ đạo')}</h3><div className="swatches">{colors.map(([c, n]) => <button key={c} type="button" title={n} aria-label={n} aria-pressed={look.color.toLowerCase() === c.toLowerCase()} onClick={() => set({ color: c })}><Swatch c={c} on={look.color.toLowerCase() === c.toLowerCase()} /></button>)}
        <ColorPicker value={look.color} disabledAlpha onChangeComplete={v => set({ color: v.toHexString().slice(0, 7) })}><Button size="small">{tl('Màu khác')}</Button></ColorPicker></div></section>
      <section><h3>{tl('Font chữ')}</h3><Select style={{ width: '100%' }} value={look.font} onChange={v => set({ font: v })} options={Object.entries(fonts).map(([k, [n, f]]) => ({ value: k, label: <span style={{ fontFamily: f }}>{n}</span> }))} /></section>
      <section><h3>{tl('Cỡ chữ')}</h3><Segmented block value={look.size} onChange={v => set({ size: v as number })} options={sizes.map(([v, label]) => ({ value: v, label }))} /></section>
      <section><h3>{tl('Mật độ')}</h3><Radio.Group value={look.dense} onChange={e => set({ dense: e.target.value })} options={[{ value: false, label: tl('Thoáng') }, { value: true, label: tl('Gọn, nhiều dòng hơn') }]} /></section>
      <section><h3>{tl('Bo góc')}</h3><Segmented block value={look.radius} onChange={v => set({ radius: v as number })} options={[{ value: 0, label: tl('Vuông') }, { value: 4, label: tl('Vừa') }, { value: 8, label: tl('Tròn') }]} /></section>
      <p className="soft">{tl('Cài đặt lưu theo tài khoản, đăng nhập máy khác vẫn giữ.')}</p>
    </div></Drawer>
}
