import type { DeviceStatus } from '@/types'

/**
 * 电脑端支持的功能标识。
 *
 * 很旧的电脑端（1.0.26 及更早）收到不认识的“带类型”指令会用默认值覆盖现有设置，
 * 所以发这类指令前必须先确认电脑端支持。
 *
 * 1.0.29 起电脑端会上报能力清单（capabilities）。更早的版本没有这个清单，
 * 但其中有些功能其实已经支持，这时按版本号判断，不能一概当成“版本过低”。
 */
export const DeviceCapability = {
  /** 解除锁定、检查更新、修改密码这类带类型的指令 */
  TypedCommands: 'typedCommands',
  RemoteLaunch: 'remoteLaunch',
  ScreenView: 'screenView',
  /** 强制重启。旧版电脑端对不认识的指令也回“已执行”，所以必须先确认它支持 */
  Restart: 'restart',
} as const

export type DeviceCapabilityValue = typeof DeviceCapability[keyof typeof DeviceCapability]

// 电脑端开始上报能力清单之前，各功能已经支持的最低版本。
// 不在这里的功能，没有能力清单的旧版电脑端一律视为不支持。
const minimumVersionByCapability: Partial<Record<DeviceCapabilityValue, string>> = {
  [DeviceCapability.TypedCommands]: '1.0.27',
}

export function deviceSupports(device: DeviceStatus | null | undefined, capability: DeviceCapabilityValue): boolean {
  const capabilities = device?.capabilities
  if (Array.isArray(capabilities)) {
    return capabilities.includes(capability)
  }

  const minimumVersion = minimumVersionByCapability[capability]
  return minimumVersion !== undefined && compareVersions(device?.version ?? '', minimumVersion) >= 0
}

/** 电脑端是否支持场景指令：以它上报的场景列表为准。 */
export function deviceSupportsScenarios(device: DeviceStatus | null | undefined): boolean {
  return Array.isArray(device?.scenarioTemplates)
}

/**
 * 比较两个版本号（如 1.0.28）。无法解析的版本视为最小。
 * 返回负数、0、正数分别表示第一个小于、等于、大于第二个。
 */
export function compareVersions(left: string, right: string): number {
  const parse = (value: string) => {
    const parts = value.trim().split('.').map(part => Number.parseInt(part, 10))
    return parts.length >= 1 && parts.every(part => !Number.isNaN(part)) ? parts : null
  }
  const leftParts = parse(left)
  const rightParts = parse(right)

  if (leftParts === null || rightParts === null) {
    if (leftParts === rightParts) {
      return 0
    }
    return leftParts === null ? -1 : 1
  }

  for (let index = 0; index < Math.max(leftParts.length, rightParts.length); index++) {
    const difference = (leftParts[index] ?? 0) - (rightParts[index] ?? 0)
    if (difference !== 0) {
      return difference
    }
  }
  return 0
}
