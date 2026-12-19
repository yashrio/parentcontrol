<script setup lang="ts">
onLaunch(() => {
  console.log('App Launch')
})
onShow(() => {
  console.log('App Show')
})
onHide(() => {
  console.log('App Hide')
})
</script>

<style lang="scss">
// ---- 设计系统 ----
// 控制台和登录页（static/login.html）用同一套设计系统：工具包（design-taste-frontend）的样式、字体和调色板。
// 工具包的样式在 styles/base.scss 里按顺序引入（基础重置 → 工具包 → 组件类 → 工具类），字体在 index.html 里引入。
@use './styles/base';
@use 'tailwindcss/components';
@use 'tailwindcss/utilities';

// 和登录页的调色板完全一致（工具包 start.mjs 打印出来的那一块）。放在最后，盖过工具包的默认值。
:root {
  --p-bg: #f7f7f7;
  --p-surface: #ebebeb;
  --p-ink: #0d2a1c;
  --p-muted: #5f6b64;
  --p-accent: #f6e016;
  --p-accent-ink: #0d2a1c;
  --p-action: #0d2a1c;
  --p-action-ink: #f7f7f7;
  --p-inv-bg: #0d2a1c;
  --p-inv-surface: #1c3629;
  --p-inv-ink: #f7f7f7;
  --p-inv-muted: #97a39c;
  --p-inv-accent: #f6e016;
  --p-inv-accent-ink: #0d2a1c;
  --p-inv-action: #f6e016;
  --p-inv-action-ink: #0d2a1c;
  --font-display: 'Chivo', system-ui, sans-serif;
  --font-text: 'Chivo', system-ui, sans-serif;
  --font-mono: 'Chivo Mono', ui-monospace, 'SFMono-Regular', Menlo, Consolas, monospace;
  --display-weight: 400;
  --display-tracking: -0.03em;
  --display-tracking-xl: -0.04em;
  --ly-scale: 0.96;
}

/*  #ifdef  H5  */
svg {
  display: initial;
}

/*  #endif  */

@layer components {
  // ---- 图标按钮（关闭、刷新、上一步、下一步）：44 像素的圆形，手机上也够点 ----
  // 鼠标悬停效果只在支持悬停的设备（电脑）上生效，手机上点完不会留着悬停色。
  .icon-btn {
    @apply box-border inline-flex shrink-0 cursor-pointer select-none items-center justify-center rounded-full border border-transparent bg-transparent text-muted transition-[background-color,color,transform] duration-150;
    width: 44px;
    height: 44px;
  }

  .icon-btn:hover {
    @apply bg-gray-100 text-ink;
  }

  .icon-btn:active {
    @apply scale-95;
  }

  .icon-btn.is-disabled,
  .icon-btn[disabled] {
    @apply pointer-events-none opacity-40;
  }

  // ---- 表单排版 ----
  // 标签和说明在左、控件在右的一行。行和行之间用一条细线隔开
  .field-row {
    @apply flex items-center justify-between gap-4 border-b border-line py-3;
  }

  .field-row:last-child {
    @apply border-b-0;
  }

  // 标签在上、控件在下的一块
  .field-stack {
    @apply py-3;
  }

  .field-label {
    @apply block text-sm font-medium leading-snug text-ink;
  }

  .field-hint {
    @apply mt-0.5 block text-xs leading-snug text-muted;
  }

  // 列表里的一行：左边名称和说明，右边数量或操作
  .list-row {
    @apply flex items-center justify-between gap-3 rounded-lg bg-gray-50 px-3 py-2.5;
  }

  // ---- 标签（状态、类别）：和工具包的 .pill 一个样子 ----
  .tag {
    @apply inline-flex h-8 shrink-0 items-center gap-1.5 rounded-full border border-line bg-white px-3 text-xs text-ink;
  }
}

@layer components {
  // ---- 顶栏右侧：连接状态和退出登录 ----
  // 手机上也要显示，所以不用工具包的 .nav__actions（工具包在 1024 像素以下把它藏起来，换成菜单按钮）
  .console-nav__tools {
    @apply ml-auto flex shrink-0 items-center gap-1;
  }

  .console-nav__logout {
    @apply cursor-pointer gap-1.5;
    min-height: 44px;
  }

  // 手机上工具包的分段选择按钮（.tab，原本 36 像素高）也要够 44
  @media (max-width: 639px) {
    .tab {
      height: 44px;
    }
  }

  // ---- 页面区域 ----
  // 顶栏固定在顶上，内容从它下面开始；手机上底部标签栏会盖住最下面一截，所以下面多留一段
  .console-main {
    padding-top: var(--nav);
    padding-bottom: 40px;
  }

  @media (min-width: 1024px) {
    .console-main {
      padding-bottom: var(--s-7);
    }
  }

  .console-page__body {
    @apply mt-5;
  }

  @media (min-width: 1024px) {
    .console-page__body {
      @apply mt-7;
    }
  }

  // ---- 页面标题：标题在左，这一页的主要操作在右（手机上操作排在标题下面）----
  .page-head {
    @apply flex flex-col gap-4;
  }

  .page-head__title {
    @apply mt-1;
  }

  .page-head__lead {
    @apply mt-3 max-w-[62ch];
  }

  .page-head__actions {
    @apply flex shrink-0 flex-wrap items-center gap-2;
  }

  @media (min-width: 1024px) {
    .page-head {
      @apply flex-row items-end justify-between;
    }
  }

  // ---- 手机和平板上的底部标签栏（nav.actionbar）----
  // actionbar 是工具包自己的类名：工具包默认把它藏起来（display: none），只在 640 像素以下、
  // 并且带着 data-bar="shown" 或 "always" 时才显示（见 AppTabBar.vue）。控制台在 1024 像素以下都要显示它，
  // 所以这里写明 display: block。
  .actionbar {
    @apply fixed inset-x-0 bottom-0 z-30 block border-t border-line bg-canvas;
    padding-bottom: env(safe-area-inset-bottom);
    transition: transform 200ms var(--ease);
  }

  @media (min-width: 1024px) {
    .actionbar {
      display: none;
    }
  }

  .actionbar--hidden {
    transform: translateY(110%);
  }

  .actionbar__row {
    @apply flex;
  }

  .actionbar__tab {
    @apply flex flex-1 cursor-pointer flex-col items-center justify-center gap-1 text-muted;
    min-height: 56px;
    font-size: var(--t-label);
    font-weight: 500;
  }

  .actionbar__tab[aria-current='page'] {
    @apply text-ink;
  }

  // ---- 概览页的四个数字：名字在上，数字在中间，说明在下面 ----
  .console-stats {
    display: grid;
    @apply grid-cols-2 gap-x-6 gap-y-6;
  }

  @media (min-width: 768px) {
    .console-stats {
      @apply grid-cols-4 gap-x-8;
    }
  }

  .console-stat {
    @apply flex min-w-0 flex-col gap-1;
  }

  .console-stat__label {
    font-size: var(--t-small);
    line-height: 1.4;
    color: var(--muted);
  }

  .console-stat__value {
    @apply flex min-w-0 items-baseline gap-1;
    margin: 0;
  }

  .console-stat__value .t-stat {
    font-size: clamp(30px, 1.2vw + 24px, 42px);
  }

  .console-stat__unit {
    font-size: var(--t-small);
    color: var(--muted);
  }

  // 文字而不是数字的两个（场景名、版本号）
  .console-stat__value--text {
    @apply block;
    min-height: 1em;
    font-family: var(--font-display);
    font-size: clamp(30px, 1.2vw + 24px, 42px);
    line-height: 1.1;
    letter-spacing: var(--display-tracking);
    overflow-wrap: anywhere;
  }

  .console-stat__note {
    font-size: var(--t-small);
    line-height: 1.5;
    margin: 2px 0 0;
  }

  .console-stat__bar {
    @apply mb-1 h-1.5 overflow-hidden rounded-full;
    background: var(--line);
  }

  .console-stat__fill {
    @apply h-full rounded-full;
    transition: width 500ms var(--ease);
  }

  // ---- 使用统计页：三个合计数字 ----
  // 注意：这里写 display: grid 而不用 @apply grid。工具包也有一个叫 .grid 的类（它自己的 12 栏栅格），
  // 和样式工具的 grid 同名，@apply grid 会把工具包那条规则也合并进来。
  .usage-totals {
    display: grid;
    @apply grid-cols-3 gap-4 lg:gap-8;
  }

  .usage-total {
    @apply flex min-w-0 flex-col gap-1;
  }

  .usage-total__label {
    font-size: var(--t-small);
    line-height: 1.4;
    color: var(--muted);
  }

  .usage-total__value {
    margin: 0;
    font-family: var(--font-mono);
    font-size: 20px;
    font-weight: 500;
    line-height: 1.3;
    font-variant-numeric: tabular-nums;
    overflow-wrap: anywhere;
  }

  @media (min-width: 1024px) {
    .usage-total__value {
      font-size: 24px;
    }
  }

  // ---- 使用统计的列表：一行一个程序 ----
  // 手机上：左边图标，中间是名称和进程名，右上是用时、右下是状态，条形图占满最后一行
  .usage-list {
    @apply block;
  }

  .usage-list__head {
    @apply hidden;
  }

  .usage-row {
    display: grid;
    @apply items-center gap-x-3 gap-y-1 border-b border-line px-4 py-3;
    grid-template-columns: auto minmax(0, 1fr) auto;
    grid-template-areas:
      'icon name time'
      'icon process state'
      'bar bar bar';
  }

  .usage-row:last-child {
    @apply border-b-0;
  }

  .usage-row > :first-child {
    grid-area: icon;
  }

  .usage-row__name {
    @apply min-w-0 truncate;
    grid-area: name;
    font-size: var(--t-body);
    font-weight: 500;
    line-height: 1.35;
  }

  .usage-row__process {
    @apply min-w-0 truncate;
    grid-area: process;
    font-size: var(--t-label);
    color: var(--muted);
  }

  .usage-row__bar {
    @apply h-1.5 overflow-hidden rounded-full;
    grid-area: bar;
    background: var(--line);
  }

  .usage-row__fill {
    @apply h-full rounded-full bg-action;
  }

  .usage-row__time {
    @apply text-right;
    grid-area: time;
    font-size: var(--t-body);
    font-weight: 500;
    font-variant-numeric: tabular-nums;
  }

  .usage-row__back {
    display: none;
    grid-area: back;
    font-size: var(--t-small);
    color: var(--muted);
    font-variant-numeric: tabular-nums;
  }

  .usage-row__state {
    @apply flex justify-end;
    grid-area: state;
    font-size: var(--t-small);
    color: var(--muted);
  }

  .usage-row__pill {
    height: 24px;
    padding: 0 10px;
  }

  // 展开时段明细的箭头
  .usage-row__toggle {
    @apply ml-1 h-8 w-8;
  }

  // 时段明细：横跨整行，垫一层浅底
  .usage-row__detail {
    @apply rounded-lg bg-gray-50 p-3;
    grid-column: 1 / -1;
  }

  .session-list {
    @apply grid gap-1;
  }

  .session-list__item {
    @apply flex flex-col gap-1;
    font-size: var(--t-small);
    line-height: 1.6;
  }

  .session-list__head {
    @apply flex items-center justify-between gap-3;
  }

  // 这段时间里窗口标题的变化：干什么的痕迹
  .session-list__titles {
    @apply flex flex-col gap-0.5 border-l-2 border-line pl-3;
  }

  .session-list__title {
    @apply flex min-w-0 items-baseline gap-3;
  }

  .session-list__title-text {
    @apply min-w-0 truncate;
    color: var(--ink);
  }

  // 电脑上：图标和程序名 | 条形图 | 用时 | 后台 | 状态
  @media (min-width: 1024px) {
    .usage-list__head {
      display: grid;
      @apply gap-4 border-b border-line px-5 py-2.5;
      grid-template-columns: minmax(0, 2.4fr) minmax(0, 2fr) 96px 96px 116px;
      font-size: var(--t-label);
      font-weight: 500;
      color: var(--muted);

      > :nth-child(1) {
        grid-column: 1;
        padding-left: 44px;
      }

      > :nth-child(2) {
        @apply text-right;
        grid-column: 3;
      }

      > :nth-child(3) {
        @apply text-right;
        grid-column: 4;
      }

      > :nth-child(4) {
        @apply text-center;
        grid-column: 5;
      }
    }

    .usage-row {
      @apply gap-4 gap-y-0 px-5 py-2.5;
      grid-template-columns: minmax(0, 2.4fr) minmax(0, 2fr) 96px 96px 116px;
      grid-template-areas: none;
      grid-template-rows: auto;

      > :first-child {
        grid-area: auto;
        grid-column: 1;
        grid-row: 1;
        justify-self: start;
      }

      // 时段明细横跨整行（在第二行）
      .usage-row__detail {
        grid-column: 1 / -1;
        grid-row: 3;
      }
    }

    .usage-row__name,
    .usage-row__process {
      grid-area: auto;
      grid-column: 1;
      padding-left: 44px;
    }

    .usage-row__name {
      grid-row: 1;
    }

    .usage-row__process {
      grid-row: 2;
    }

    .usage-row__bar,
    .usage-row__time,
    .usage-row__back,
    .usage-row__state {
      grid-area: auto;
      grid-row: 1 / span 2;
    }

    .usage-row__bar {
      grid-column: 2;
    }

    .usage-row__time {
      grid-column: 3;
    }

    .usage-row__back {
      display: block;
      grid-column: 4;
      @apply text-right;
    }

    .usage-row__state {
      grid-column: 5;
      @apply justify-center;
    }
  }

  // ---- 快速操作的大按钮（真实的 button）----
  .console-actions {
    display: grid;
    @apply grid-cols-2 gap-3;
  }

  @media (min-width: 1024px) {
    .console-actions {
      @apply grid-cols-4 gap-4;
    }
  }

  .app-tile {
    @apply flex cursor-pointer flex-col items-start justify-center gap-1 rounded-xl border border-line bg-card p-4 text-left;
    min-height: 116px;
    transition:
      border-color var(--dur) var(--ease),
      transform var(--dur) var(--ease),
      box-shadow var(--dur) var(--ease);
  }

  // 悬停时抬起 2 像素（只在能用鼠标的设备上）
  @media (hover: hover) and (pointer: fine) {
    .app-tile:hover {
      border-color: var(--line-strong);
      transform: translateY(-2px);
      box-shadow: 0 8px 18px -10px color-mix(in oklab, var(--ink) 40%, transparent);
    }
  }

  .app-tile:active {
    transform: translateY(0) scale(0.99);
  }

  .app-tile[aria-disabled='true'] {
    opacity: 0.55;
  }

  // 会让电脑上没保存的内容丢失的操作，图标是红的
  .app-tile--danger .app-icon {
    color: #b42318;
  }

  .app-tile__label {
    margin-top: 8px;
    font-size: var(--t-body);
    font-weight: 500;
    line-height: 1.3;
  }

  .app-tile__hint {
    font-size: var(--t-small);
    line-height: 1.4;
    color: var(--muted);
  }

  // ---- 一行说明（提醒、原因）：淡黄色底，一圈细线 ----
  .app-note {
    @apply flex items-start gap-2 rounded-lg border border-amber-200 bg-amber-50 px-3 py-2;
    font-size: var(--t-small);
    line-height: 1.55;
    color: var(--ink);
  }

  // ---- 手机上点开选择器的按钮（日期、时间）：和工具包的 .tab 一个样子，44 像素高 ----
  .pick-trigger {
    @apply inline-flex items-center gap-2 rounded-lg border border-strong bg-canvas px-3;
    height: 44px;
    font-size: var(--t-small);
    font-weight: 500;
    color: var(--ink);
  }

  // ---- 选“一周里的哪几天”的七个圆：选中的是实心的 ----
  .day-dot {
    @apply flex h-11 max-w-11 flex-1 cursor-pointer items-center justify-center rounded-full border text-sm font-medium;
    border-color: var(--line-strong);
    color: var(--ink);
    transition:
      background-color var(--dur) var(--ease),
      border-color var(--dur) var(--ease),
      color var(--dur) var(--ease);
  }

  .day-dot--on {
    border-color: var(--ink);
    background: var(--ink);
    color: var(--bg);
  }

  .scenario-timeline__track {
    fill: var(--line);
  }

  .scenario-timeline__on {
    fill: var(--ink);
  }

  .scenario-timeline__tick {
    fill: currentColor;
    font: 500 9px var(--font-mono);
  }

  // 不能点的按钮（工具包没有给 .btn 写这一条）：颜色变淡，鼠标不是手形
  .btn:disabled {
    opacity: 0.45;
    cursor: default;
    transform: none;
  }

  // ---- 场景卡片 ----
  .scenario-card {
    @apply flex min-w-0 flex-col gap-5 rounded-xl border border-line bg-card p-4;
    transition:
      border-color var(--dur) var(--ease),
      transform var(--dur) var(--ease);
  }

  @media (min-width: 1024px) {
    .scenario-card {
      @apply gap-4 p-5;
    }
  }

  // 正在使用的场景：边线是文字的颜色
  .scenario-card--on {
    border-color: var(--ink);
  }

  .scenario-card__title {
    @apply flex flex-wrap items-center gap-2;
  }

  .scenario-card__name {
    font-size: var(--t-card);
    font-weight: 500;
    line-height: 1.3;
    letter-spacing: -0.01em;
  }

  .scenario-card__actions {
    @apply mt-auto flex items-center justify-between gap-2 border-t border-line pt-4;
  }

  // 场景卡片里的“一天里的哪些时间可以用”：一条 24 小时的横条，能用的时段是实心的
  .scenario-timeline {
    @apply block w-full;
    height: auto;
    color: var(--muted);
  }

  // ---- 场景卡片排成几栏：手机一栏，平板两栏，电脑三栏 ----
  .scenario-grid {
    display: grid;
    @apply grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3;
  }

  // ---- 列表还是空的时候显示的一块 ----
  .empty-box {
    @apply rounded-xl border border-dashed border-strong py-8 text-center;
    font-size: var(--t-body);
    color: var(--muted);
  }

  // ---- 白色面板：一块内容一个面板，细线边框，12 像素圆角 ----
  .app-panel {
    @apply flex min-w-0 flex-col rounded-xl border border-line bg-card;
    box-shadow: 0 1px 2px color-mix(in oklab, var(--ink) 5%, transparent);
  }

  .app-panel__head {
    @apply flex shrink-0 items-start justify-between gap-3 border-b border-line px-4 py-3;
  }

  @media (min-width: 1024px) {
    .app-panel__head {
      @apply px-5 py-4;
    }
  }

  .app-panel__title {
    @apply leading-tight;
  }

  .app-panel__action {
    @apply flex shrink-0 flex-wrap items-center gap-2;
  }

  .app-panel__body {
    @apply min-w-0 flex-1 p-4;
  }

  @media (min-width: 1024px) {
    .app-panel__body {
      @apply p-5;
    }
  }

  // ---- 对话框和选择面板 ----
  .app-dialog {
    @apply flex max-h-[85vh] w-[calc(100vw-2rem)] max-w-md flex-col overflow-hidden rounded-[var(--r-lg)] bg-card;
    box-shadow: 0 24px 48px -12px color-mix(in oklab, var(--ink) 35%, transparent);
  }

  .app-dialog--center {
    max-width: 36rem;
  }

  .app-dialog--sheet {
    @apply w-full max-w-none rounded-b-none;
    max-height: 88vh;
  }

  .app-dialog__head {
    @apply flex shrink-0 items-start justify-between gap-3 border-b border-line px-5 py-4;
  }

  .app-dialog__title {
    @apply leading-tight;
  }

  .app-dialog__body {
    @apply min-h-0 flex-1 overflow-y-auto px-5 py-4;
  }

  .app-dialog__foot {
    @apply flex shrink-0 flex-wrap items-center justify-end gap-2 border-t border-line px-5 py-3;
  }

  // 手机上对话框底部的按钮一个占一行
  @media (max-width: 639px) {
    .app-dialog__foot {
      @apply flex-col items-stretch;
    }

    .app-dialog__foot > * {
      @apply w-full;
    }
  }

  // ---- 查看屏幕的窗口：比普通对话框宽，画面放在深色的底上 ----
  .app-dialog--viewer {
    @apply w-[94vw] max-w-[960px];
  }

  .app-viewer__stage {
    @apply flex items-center justify-center bg-[#0b1f16];
    aspect-ratio: 16 / 9;
    min-height: 200px;
  }

  .app-viewer__frame {
    @apply h-full w-full object-contain;
  }

  .app-viewer__notice {
    @apply px-6 text-center;
    font-size: var(--t-body);
    color: #c9d3ce;
  }

  // ---- 设置页“有没保存的修改”的那一条：手机上贴在底部标签栏上方，电脑上浮在内容底部中间 ----
  .save-bar {
    @apply fixed inset-x-0 z-20;
    bottom: calc(3.625rem + env(safe-area-inset-bottom));
  }

  @media (min-width: 1024px) {
    .save-bar {
      @apply inset-x-auto bottom-6 left-1/2 w-[34rem] -translate-x-1/2;
    }
  }

  .save-bar__inner {
    @apply flex items-center justify-between gap-3 border-t border-line bg-card px-4 py-3;
    box-shadow: 0 -6px 16px -8px color-mix(in oklab, var(--ink) 30%, transparent);
  }

  @media (min-width: 1024px) {
    .save-bar__inner {
      @apply rounded-xl border px-5;
      box-shadow: 0 16px 32px -12px color-mix(in oklab, var(--ink) 40%, transparent);
    }
  }

  // ---- 概览页最后的那句话：一行大字，上面一条细线（字的样子由动效自己的样式表定）----
  .console-statement {
    @apply mt-10 border-t border-line pt-8;
  }

  .console-statement .mo-wh__text {
    max-width: 24em;
  }

  // ---- 页脚：一行说明 ----
  // 页脚：一行说明。手机上底部标签栏是固定在底下的，页脚在页面最末尾，下面要多留出标签栏那么高，免得被它盖住
  .console-footer {
    @apply border-t border-line py-5;
    padding-bottom: calc(1.25rem + 76px + env(safe-area-inset-bottom));
  }

  @media (min-width: 1024px) {
    .console-footer {
      padding-bottom: 1.25rem;
    }
  }
}

// ---- 输入框 ----
// 网页上用浏览器原生的输入框（见 components/ui/NativeTag.ts 和 NumberField.vue），
// 外面套一层工具包的 .field，输入框的样子（高度、细线边框、圆角）就由工具包决定。
// uni-app 自己的 <input> 把高度写死了，套不上工具包的样式，所以不用它。
.native-input {
  width: 100%;
  height: var(--btn-h);
  padding: 0 var(--s-3);
  border: 1px solid var(--line-strong);
  border-radius: var(--r-sm);
  background: var(--bg);
  color: var(--ink);
  font: 400 var(--t-body)/1.4 var(--font-text);
  outline: none;
  transition:
    border-color var(--dur) var(--ease),
    box-shadow var(--dur) var(--ease);
}

.native-input:focus {
  border-color: var(--ink);
  box-shadow: 0 0 0 3px color-mix(in oklab, var(--accent) 55%, transparent);
}

.native-input:disabled {
  opacity: 0.5;
}

/*  #ifdef  H5  */
// uni-app 会按屏幕宽度改写网页的基准字号：375 像素宽的屏幕是 16 像素，屏幕更宽时等比例放大
// （最大按 960 像素算），结果平板上整个界面会放大一倍以上。
// 本项目的样式都以 16 像素的基准字号书写，所以超过 16 像素的部分压回 16 像素。
html {
  font-size: min(16px, 4.2667vw) !important;
}

// 电脑上把滚动条调细一些
@media (min-width: 1024px) {
  ::-webkit-scrollbar {
    width: 10px;
    height: 10px;
  }

  ::-webkit-scrollbar-thumb {
    border: 2px solid transparent;
    border-radius: 8px;
    background-clip: padding-box;
    background-color: #c2c9c5;
  }

  ::-webkit-scrollbar-thumb:hover {
    background-color: #a9b5ae;
  }
}
/*  #endif  */
</style>
