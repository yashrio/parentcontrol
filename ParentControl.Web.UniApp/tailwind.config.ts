import type { Config } from 'tailwindcss'
import { getIconCollections, iconsPlugin } from '@egoist/tailwindcss-icons'
import cssMacro from 'weapp-tailwindcss/css-macro'
import { isH5, isMp } from './platform'

// 控制台用的颜色：和登录页（static/login.html）的调色板是同一套，由 design-taste-frontend 发牌得到。
// 名字沿用样式工具的习惯叫法（gray 是中性色，indigo 是主色，red / amber / emerald / sky 是几种状态色），
// 模板里的类名不用逐个改。取值都是具体的颜色值，这样“颜色/透明度”的写法（例如 bg-white/70）照常可用。
//
// 主色：墨绿 #0d2a1c（文字、主要按钮），底色米白 #f7f7f7，卡片纯白，黄色 #f6e016 只用在状态和焦点上。
// 文字用的几档都核对过对比度：在白色卡片和米白底上都不低于 4.5 : 1。
const palette = {
  // 中性色：由墨绿加白调出来的一组灰
  gray: {
    50: '#f7f7f7',
    100: '#ebebeb',
    200: '#d5dad7',
    300: '#c2c9c5',
    400: '#68736d',
    500: '#5f6b64',
    600: '#4a564f',
    700: '#36423b',
    800: '#182b21',
    900: '#0d2a1c',
  },
  // 主色（按钮、选中的项、链接）
  indigo: {
    50: '#e6eae8',
    100: '#d6ddd9',
    200: '#c3ccc7',
    300: '#a9b5ae',
    400: '#6d7b74',
    500: '#2f4a3c',
    600: '#0d2a1c',
    700: '#0a2317',
    800: '#071c10',
    900: '#04110a',
  },
  // 危险、出错（关机、失败）
  red: {
    50: '#fbeded',
    100: '#f7d9d9',
    200: '#efb8b8',
    300: '#e49b9b',
    400: '#d9483d',
    500: '#c81e14',
    600: '#b42318',
    700: '#961d13',
    800: '#7a170f',
    900: '#5e110b',
  },
  // 提醒（已锁定、需要注意）
  amber: {
    50: '#fdf6d5',
    100: '#f9ea9e',
    200: '#efd96a',
    300: '#f6e016',
    400: '#c9a000',
    500: '#a07a00',
    600: '#86680a',
    700: '#6f560b',
    800: '#5a450a',
    900: '#453408',
  },
  // 正常（在线、成功）
  emerald: {
    50: '#e8f3ec',
    100: '#d3e9db',
    200: '#bfe0cb',
    300: '#95cdb0',
    400: '#3fae6d',
    500: '#1f9d55',
    600: '#188a4a',
    700: '#12723e',
    800: '#0d5c31',
    900: '#094525',
  },
  // 信息（连接中、提示）
  sky: {
    50: '#eef2f6',
    100: '#dbe4ec',
    200: '#c6d3df',
    300: '#a3b6c6',
    400: '#7fa3c4',
    500: '#4f7397',
    600: '#3f6a92',
    700: '#33567a',
    800: '#284261',
    900: '#1d2f47',
  },
}

export default <Config>{
  // 网页端：鼠标悬停效果只在支持悬停的设备（电脑）上生效，手机上点完不会留着悬停色
  // https://tailwindcss.com/docs/hover-focus-and-other-states#future-enable-hover-only-when-supported
  future: {
    hoverOnlyWhenSupported: isH5,
  },
  content: ['./index.html', './src/**/*.{html,js,ts,jsx,tsx,vue}'],
  theme: {
    colors: {
      inherit: 'inherit',
      current: 'currentColor',
      transparent: 'transparent',
      black: '#0d2a1c',
      white: '#ffffff',
      // 语义色：直接引用工具包的变量（文字、次要文字、细线、底色、主按钮、点缀色），新写的样式优先用这些名字
      ink: 'var(--ink)',
      muted: 'var(--muted)',
      line: 'var(--line)',
      strong: 'var(--line-strong)',
      canvas: 'var(--bg)',
      surface: 'var(--surface)',
      card: '#ffffff',
      action: 'var(--action)',
      'action-ink': 'var(--action-ink)',
      accent: 'var(--accent)',
      'accent-ink': 'var(--accent-ink)',
      ...palette,
      // 模板里还用到的一些色名，归到上面五组里
      slate: palette.gray,
      neutral: palette.gray,
      zinc: palette.gray,
      stone: palette.gray,
      rose: palette.red,
      pink: palette.red,
      orange: palette.amber,
      yellow: palette.amber,
      lime: palette.emerald,
      green: palette.emerald,
      teal: palette.emerald,
      cyan: palette.sky,
      blue: palette.sky,
      violet: palette.indigo,
      purple: palette.indigo,
      fuchsia: palette.indigo,
    },
    fontFamily: {
      sans: ['Chivo', 'system-ui', '-apple-system', 'Segoe UI', 'sans-serif'],
      mono: ['"Chivo Mono"', 'ui-monospace', 'SFMono-Regular', 'Menlo', 'Consolas', 'monospace'],
    },
  },
  // https://tw.icebreaker.top/docs/quick-start/uni-app-css-macro
  plugins: [
    cssMacro({
      variantsMap: {
        'wx': 'MP-WEIXIN',
        '-wx': {
          value: 'MP-WEIXIN',
          negative: true,
        },
      },
    }),
    iconsPlugin({
      // 在这里可以选择你要使用的 icon, 更多详见:
      // https://icon-sets.iconify.design/
      collections: getIconCollections(['svg-spinners', 'mdi']),
    }),
  ],
  corePlugins: {
    // 小程序去使用 h5 的 preflight 和响应式 container 没有意义
    preflight: !isMp,
    container: !isMp,
  },
}
