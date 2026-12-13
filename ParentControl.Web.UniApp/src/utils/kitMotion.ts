// 工具包的动效层（static/assets 里的 motion.js、moments.js）是按普通网页写的：它加载的时候自己找一遍页面上要动的东西。
// 控制台是登录之后才渲染出来的，所以要等渲染完，再请它来。这两个文件在 index.html 里预先加载了。

/**
 * 控制台第一次画出来的时候让标题入场一次（工具包的 hero entrance）：标题从下往上出来，后面几行依次淡入，
// 大约 1 秒，只在打开页面时播放一次。系统设了“减少动态效果”时不动，标题直接显示。
 */
export async function playEntrance(): Promise<void> {
  const root = document.documentElement
  if (root.classList.contains('m-enter')) {
    return
  }
  root.classList.add('m-enter')
  // 和登录页 head 里那一行一样：700 毫秒后放行，万一动效层没加载到，标题也照样显示出来
  window.setTimeout(() => root.classList.add('m-enter-done'), 700)

  try {
    const motion = await import(/* @vite-ignore */ new URL('static/assets/motion/motion.js', document.baseURI).href)
    motion.refresh()
  }
  catch {
    // 动效层没加载到：上面那个 700 毫秒的标记到点后标题就显示了
  }
}

/**
 * 把一个带 data-moment 的元素交给工具包的动效加载器挂载（发牌得到的那个动效）。
 */
export async function mountMoment(el: Element | null): Promise<void> {
  if (!el) {
    return
  }
  try {
    const moments = await import(/* @vite-ignore */ new URL('static/assets/moments/moments.js', document.baseURI).href)
    await moments.mount(el)
  }
  catch {
    // 加载器没加载到：那句话不动，内容照样显示
  }
}
