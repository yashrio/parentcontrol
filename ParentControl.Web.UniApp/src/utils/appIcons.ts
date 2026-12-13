// 常见程序的图标。文件在 static/assets/icons 里，是用工具包的 icons.mjs 按程序自己的真实标志取下来的
// （来源和许可见同目录的 icons-credits.json）。按程序名或进程名找；找不到的程序显示名字的第一个字。
interface KnownApp {
  pattern: RegExp
  icon: string
}

// 先写的先匹配，所以名字里带别的程序名的要写在前面（QQ 音乐不是 QQ，PowerPoint 不是 Word）
const knownApps: KnownApp[] = [
  { pattern: /winword|\bword\b/i, icon: 'word' },
  { pattern: /excel/i, icon: 'excel' },
  { pattern: /powerpnt|powerpoint|\bppt\b/i, icon: 'powerpoint' },
  { pattern: /photoshop/i, icon: 'photoshop' },
  { pattern: /illustrator|^ai$/i, icon: 'ai' },
  { pattern: /cloudmusic|网易云/i, icon: 'neteasecloudmusic' },
  { pattern: /wechat|weixin|微信/i, icon: 'wechat' },
  { pattern: /(^|[^a-z])qq([^a-z]|$)|腾讯qq/i, icon: 'qq' },
  { pattern: /bilibili|哔哩/i, icon: 'bilibili' },
  { pattern: /baidu|百度/i, icon: 'baidu' },
  { pattern: /zhihu|知乎/i, icon: 'zhihu' },
  { pattern: /minecraft|我的世界/i, icon: 'minecraft' },
  { pattern: /steam/i, icon: 'steam' },
  { pattern: /epic/i, icon: 'epic-games' },
  { pattern: /roblox/i, icon: 'roblox' },
  { pattern: /league|英雄联盟/i, icon: 'leagueoflegends' },
  { pattern: /valorant|无畏/i, icon: 'valorant' },
  { pattern: /counter.?strike|cs2|csgo/i, icon: 'counterstrike' },
  { pattern: /msedge|\bedge\b/i, icon: 'microsoft-edge' },
  { pattern: /chrom(e|ium)/i, icon: 'google-chrome' },
  { pattern: /firefox/i, icon: 'firefox' },
]

/**
 * 程序图标的地址（相对站点根目录）。没有对应图标时返回空字符串。
 */
export function appIconPath(...names: Array<string | undefined>): string {
  const text = names.filter(Boolean).join(' ')
  const hit = knownApps.find(item => item.pattern.test(text))
  return hit ? `static/assets/icons/${hit.icon}.svg` : ''
}

/** 名字的第一个字（大写），给没有图标的程序用 */
export function appInitial(name: string): string {
  const first = Array.from((name || '').trim())[0] || '?'
  return first.toUpperCase()
}

/**
 * 没有图标的程序，按名字固定选一种底色（1 到 5，工具包界面的五种头像底色），同一个程序每次都一样。
 */
export function appTone(name: string): number {
  let hash = 0
  for (const char of name || '') {
    hash = (hash * 31 + char.codePointAt(0)!) >>> 0
  }
  return (hash % 5) + 1
}
