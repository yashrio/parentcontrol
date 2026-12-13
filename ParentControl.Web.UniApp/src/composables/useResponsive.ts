import { ref } from 'vue'

// 电脑端（窗口宽度 1024 像素及以上）按鼠标操作的习惯来：弹窗居中、日期和时间用浏览器自带的控件。
// 这个宽度和样式表里的 lg 断点一致。
const DESKTOP_QUERY = '(min-width: 1024px)'

function readIsDesktop(): boolean {
  // #ifdef H5
  if (typeof window !== 'undefined' && typeof window.matchMedia === 'function') {
    return window.matchMedia(DESKTOP_QUERY).matches
  }
  // #endif
  return false
}

const isDesktop = ref(readIsDesktop())
// 手机上弹出软键盘时，贴底的标签栏会挡住输入框，输入期间把它藏起来
const keyboardOpen = ref(false)

let watching = false

function startWatching() {
  if (watching) {
    return
  }
  watching = true

  // #ifdef H5
  if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') {
    return
  }

  const query = window.matchMedia(DESKTOP_QUERY)
  const onWidthChange = () => {
    isDesktop.value = query.matches
  }
  if (typeof query.addEventListener === 'function') {
    query.addEventListener('change', onWidthChange)
  }
  else {
    query.addListener(onWidthChange)
  }

  const isTextControl = (target: EventTarget | null) =>
    target instanceof HTMLElement && (target.tagName === 'INPUT' || target.tagName === 'TEXTAREA')
  window.document.addEventListener('focusin', (event) => {
    keyboardOpen.value = !isDesktop.value && isTextControl(event.target)
  })
  window.document.addEventListener('focusout', () => {
    keyboardOpen.value = false
  })
  // #endif
}

export function useResponsive() {
  startWatching()
  return { isDesktop, keyboardOpen }
}
