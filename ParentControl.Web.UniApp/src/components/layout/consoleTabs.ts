// 控制台的几个页面。电脑上显示在顶栏中间，手机上显示在底部标签栏。
export type ConsoleTab = 'overview' | 'usage' | 'scenarios' | 'settings'

export interface ConsoleTabItem {
  id: ConsoleTab
  label: string
  // 手机底部标签栏上的图标，对应 assets/icons/ui-<name>.svg
  icon: string
}

export const consoleTabs: ConsoleTabItem[] = [
  { id: 'overview', label: '概览', icon: 'layout-dashboard' },
  { id: 'usage', label: '使用统计', icon: 'chart-column' },
  { id: 'scenarios', label: '场景', icon: 'sliders-horizontal' },
  { id: 'settings', label: '设置', icon: 'settings' },
]
