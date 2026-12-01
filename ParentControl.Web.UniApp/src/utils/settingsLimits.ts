export const SETTINGS_LIMITS = {
  maxDailyMinutes: { min: 1, max: 1440, default: 120 },
  monitorIntervalSeconds: { min: 1, max: 60, default: 5 },
  timeLimitWarningSeconds: { min: 0, max: 600, default: 60 },
  timeLimitActionDelaySeconds: { min: 0, max: 3600, default: 60 },
  idleTimeoutSeconds: { min: 0, max: 3600, default: 300 },
  scheduledShutdownGraceSeconds: { min: 0, max: 300, default: 60 },
  updateCheckIntervalMinutes: { min: 1, max: 1440, default: 5 },
} as const

export const ALL_WEEK_DAYS = [0, 1, 2, 3, 4, 5, 6]

export function clampNumber(value: unknown, min: number, max: number, fallback: number): number {
  const num = typeof value === 'number' ? value : Number.parseInt(String(value ?? ''), 10)
  if (Number.isNaN(num)) {
    return fallback
  }
  return Math.min(max, Math.max(min, Math.trunc(num)))
}

export function normalizeProcessName(processName?: string | null): string {
  if (!processName) {
    return ''
  }
  let normalized = processName.trim()
  while (normalized.toLowerCase().endsWith('.exe')) {
    normalized = normalized.slice(0, -4).trim()
  }
  return normalized
}

export function normalizeUpdateChannel(channel?: string | null): 'stable' | 'beta' {
  return channel?.trim().toLowerCase() === 'beta' ? 'beta' : 'stable'
}
