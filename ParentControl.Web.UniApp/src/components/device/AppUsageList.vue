<script setup lang="ts">
import type { AppUsageItem, AppUsageSession, QueryHistoryResponse } from '@/types'
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppDateField from '@/components/ui/AppDateField.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import AppLogoTile from '@/components/ui/AppLogoTile.vue'
import NativeTag from '@/components/ui/NativeTag'
import PageHeader from '@/components/ui/PageHeader.vue'
import PanelCard from '@/components/ui/PanelCard.vue'
import { useSelectedDevice } from '@/composables/useSelectedDevice'
import { useWebSocket } from '@/services/websocket'
import { MessageType, RemoteActionType } from '@/types'

// 使用统计页：按日期看这台电脑上每个程序用了多久。今天用实时数据，其它日期向电脑查询。
// 日期放在标题下面：左右两个箭头换一天，中间是日期本身。
const { selectedDevice, selectedDeviceId } = useSelectedDevice()
const ws = useWebSocket()

// 当前查看的日期，默认为今天
const selectedDate = ref(getTodayString())
// 是否正在加载历史数据
const loading = ref(false)
// 历史数据缓存
const historyData = ref<AppUsageItem[] | null>(null)
// 是否是查看历史模式
const isHistoryMode = computed(() => selectedDate.value !== getTodayString())

// 获取今天的本地日期字符串 (yyyy-MM-dd)
function getTodayString(): string {
  const today = new Date()
  const year = today.getFullYear()
  const month = String(today.getMonth() + 1).padStart(2, '0')
  const day = String(today.getDate()).padStart(2, '0')
  return `${year}-${month}-${day}`
}

// 标题里的日期，例如“12月12日 周六”
const dateLabel = computed(() => {
  const [year, month, day] = selectedDate.value.split('-').map(Number)
  const weekday = ['周日', '周一', '周二', '周三', '周四', '周五', '周六'][new Date(year, month - 1, day).getDay()]
  return `${month}月${day}日 ${weekday}`
})

function shiftDate(days: number): string {
  const [year, month, day] = selectedDate.value.split('-').map(Number)
  const date = new Date(year, month - 1, day + days)
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, '0')}-${String(date.getDate()).padStart(2, '0')}`
}

// 明天不能超过今天
const canGoNext = computed(() => shiftDate(1) <= getTodayString())

function goNext() {
  const next = shiftDate(1)
  if (next <= getTodayString()) {
    selectedDate.value = next
  }
}

function resetToToday() {
  selectedDate.value = getTodayString()
}

function getForegroundSeconds(app: any): number {
  return app.foregroundSeconds ?? app.ForegroundSeconds ?? app.totalSeconds ?? app.TotalSeconds ?? 0
}

function getBackgroundSeconds(app: any): number {
  return app.backgroundSeconds ?? app.BackgroundSeconds ?? 0
}

function isAppActive(app: any): boolean {
  return Boolean(app.isActive ?? app.IsActive)
}

function getAppName(app: any): string {
  return app.appName || app.AppName || app.processName || app.ProcessName || ''
}

// 应用使用数据（今天用实时数据，历史用查询数据）
const appUsages = computed(() => {
  if (isHistoryMode.value && historyData.value) {
    return historyData.value
  }
  return selectedDevice.value?.appUsages || []
})

const sortedAppUsages = computed(() =>
  [...appUsages.value].sort((a, b) => getForegroundSeconds(b) - getForegroundSeconds(a)))

const maxForeground = computed(() =>
  sortedAppUsages.value.reduce((max, app) => Math.max(max, getForegroundSeconds(app)), 0))

const activeCount = computed(() =>
  appUsages.value.filter(app => isAppActive(app)).length)

const totalForegroundSeconds = computed(() =>
  appUsages.value.reduce((sum, app) => sum + getForegroundSeconds(app), 0))

const totalSessionCount = computed(() =>
  appUsages.value.reduce((sum, app) => sum + ((app.sessions ?? app.Sessions)?.length || 0), 0))

function barWidth(app: any): string {
  if (maxForeground.value <= 0) {
    return '0%'
  }
  return `${Math.max(2, Math.round((getForegroundSeconds(app) / maxForeground.value) * 100))}%`
}

function formatDuration(seconds: number): string {
  if (seconds < 60) {
    return `${Math.round(seconds)}秒`
  }
  const hours = Math.floor(seconds / 3600)
  const mins = Math.floor((seconds % 3600) / 60)
  if (hours > 0) {
    return mins > 0 ? `${hours}小时${mins}分` : `${hours}小时`
  }
  return `${mins}分钟`
}

// ---- 时段明细：点程序行尾的箭头展开，看这一天“几点到几点”用了这个程序 ----
function rowKey(app: any, index: number): string {
  return `${app.processName || app.ProcessName}-${index}`
}

function getSessions(app: any): AppUsageSession[] {
  return (app.sessions ?? app.Sessions ?? []) as AppUsageSession[]
}

// 服务端转发的字段是首字母大写，网页的类型是小写开头：两种写法都兼容
function sessionStart(session: any): string | undefined {
  return session.startTime ?? session.StartTime
}

function sessionEnd(session: any): string | undefined {
  return session.endTime ?? session.EndTime
}

const expandedKey = ref<string | null>(null)
const detailLoading = ref<string | null>(null)
const detailError = ref<Record<string, string>>({})
const detailSessions = ref<Record<string, AppUsageSession[]>>({})

function toTime(value?: string): Date | null {
  if (!value) {
    return null
  }
  const date = new Date(value)
  return Number.isNaN(date.getTime()) ? null : date
}

function fmtTime(date: Date): string {
  return `${String(date.getHours()).padStart(2, '0')}:${String(date.getMinutes()).padStart(2, '0')}`
}

function fmtSessionRange(session: any): string {
  const start = toTime(sessionStart(session))
  if (!start) {
    return '—'
  }
  const end = toTime(sessionEnd(session))
  return end ? `${fmtTime(start)} – ${fmtTime(end)}` : `${fmtTime(start)} – 进行中`
}

function fmtSessionDuration(session: any): string {
  const start = toTime(sessionStart(session))
  const end = sessionEnd(session) ? toTime(sessionEnd(session)) : new Date()
  if (!start || !end || end <= start) {
    return ''
  }
  return formatDuration((end.getTime() - start.getTime()) / 1000)
}

function sortedSessions(sessions: AppUsageSession[]): AppUsageSession[] {
  return [...sessions].sort((a, b) => ((sessionStart(a) ?? '') < (sessionStart(b) ?? '') ? 1 : -1))
}

// 一个时段里的窗口标题变化（服务端转发的字段是首字母大写）
function sessionTitles(session: any): any[] {
  return session.titles ?? session.Titles ?? []
}

function fmtTitleTime(item: any): string {
  const date = toTime(item.time ?? item.Time)
  return date ? fmtTime(date) : '—'
}

// 展开时：今天的状态里没有时段数据，向电脑查这一天；历史日期的数据里本来就带着
async function toggleRow(app: any, index: number): Promise<void> {
  const key = rowKey(app, index)
  if (expandedKey.value === key) {
    expandedKey.value = null
    return
  }

  expandedKey.value = key
  detailError.value = { ...detailError.value, [key]: '' }

  const localSessions = getSessions(app)
  if (localSessions.length) {
    detailSessions.value = { ...detailSessions.value, [key]: localSessions }
    return
  }

  if (!selectedDeviceId.value || detailLoading.value) {
    return
  }

  detailLoading.value = key
  try {
    const outcome = await ws.sendCommandAwaitingMessage(
      selectedDeviceId.value,
      RemoteActionType.QueryUsageHistory,
      MessageType.QueryHistory,
      { date: selectedDate.value },
      15000,
    )

    if (outcome.kind !== 'message') {
      delete detailSessions.value[key]
      detailError.value = { ...detailError.value, [key]: outcome.result.message || '没有查询到时段明细' }
      return
    }

    const data = outcome.message.UsageData ?? outcome.message.usageData
    const list = (data?.AppUsages ?? data?.appUsages ?? []) as any[]
    const processName = app.processName || app.ProcessName
    const hit = list.find(item =>
      String(item.processName ?? item.ProcessName ?? '').toLowerCase() === processName.toLowerCase())
    detailSessions.value = { ...detailSessions.value, [key]: (hit?.Sessions ?? hit?.sessions ?? []) as AppUsageSession[] }
  }
  finally {
    detailLoading.value = null
  }
}

// 电脑一直没有回应时不能再转圈：这么久还没结果就当作查不到
const HISTORY_TIMEOUT_MS = 15000
let historyTimer: ReturnType<typeof setTimeout> | null = null

function clearHistoryTimer() {
  if (historyTimer) {
    clearTimeout(historyTimer)
    historyTimer = null
  }
}

// 查询历史数据
function queryHistoryData(date: string) {
  if (!selectedDeviceId.value) {
    uni.showToast({ title: '请先选择设备', icon: 'none' })
    return
  }

  loading.value = true
  historyData.value = null

  // 发送查询请求
  ws.sendQueryUsageHistory(selectedDeviceId.value, date)
  clearHistoryTimer()
  historyTimer = setTimeout(() => {
    historyTimer = null
    loading.value = false
    historyData.value = []
    uni.showToast({ title: '电脑没有回应这一天的记录', icon: 'none' })
  }, HISTORY_TIMEOUT_MS)
}

// 日期变化：选回今天就用实时数据，否则向电脑查询。已展开的明细收起
watch(selectedDate, (date) => {
  clearHistoryTimer()
  expandedKey.value = null
  detailLoading.value = null
  if (date === getTodayString()) {
    historyData.value = null
    loading.value = false
    return
  }
  queryHistoryData(date)
})

// 换了一台电脑：明细和展开状态一起清掉
watch(() => selectedDeviceId.value, () => {
  expandedKey.value = null
  detailLoading.value = null
  detailError.value = {}
  detailSessions.value = {}
})

// 处理查询历史响应
function handleQueryHistoryResponse(response: QueryHistoryResponse | any) {
  clearHistoryTimer()
  loading.value = false

  const success = response.Success ?? response.success
  const usageData = response.UsageData ?? response.usageData
  const errorMessage = response.ErrorMessage ?? response.errorMessage

  if (success && usageData) {
    historyData.value = usageData.AppUsages ?? usageData.appUsages ?? []
  }
  else {
    historyData.value = []
    uni.showToast({ title: errorMessage || '暂无数据', icon: 'none' })
  }
}

onMounted(() => {
  // 注册消息处理器
  ws.on(MessageType.QueryHistory, handleQueryHistoryResponse)
})

onUnmounted(() => {
  // 取消消息处理器
  ws.off(MessageType.QueryHistory, handleQueryHistoryResponse)
  clearHistoryTimer()
})
</script>

<template>
  <view>
    <PageHeader
      title="使用统计"
      :description="`${selectedDevice?.deviceId || ''} · ${dateLabel}，每个程序用了多久`"
    >
      <template #action>
        <view class="flex flex-wrap items-end gap-1">
          <NativeTag tag="button" type="button" class="icon-btn" aria-label="前一天" @click="selectedDate = shiftDate(-1)">
            <AppIcon name="chevron-left" :size="20" />
          </NativeTag>
          <AppDateField v-model="selectedDate" label="日期" :max="getTodayString()" />
          <NativeTag
            tag="button"
            type="button"
            class="icon-btn"
            :class="canGoNext ? '' : 'is-disabled'"
            aria-label="后一天"
            :disabled="!canGoNext"
            @click="goNext"
          >
            <AppIcon name="chevron-right" :size="20" />
          </NativeTag>
          <AppButton v-if="isHistoryMode" class="ml-2" @click="resetToToday">
            回到今天
          </AppButton>
        </view>
      </template>
    </PageHeader>

    <!-- 汇总：一行三格 -->
    <NativeTag tag="dl" class="usage-totals mt-7">
      <NativeTag tag="div" class="usage-total">
        <NativeTag tag="dt" class="usage-total__label">
          前台合计
        </NativeTag>
        <NativeTag tag="dd" class="usage-total__value">
          {{ formatDuration(totalForegroundSeconds) }}
        </NativeTag>
      </NativeTag>
      <NativeTag tag="div" class="usage-total">
        <NativeTag tag="dt" class="usage-total__label">
          用过的程序
        </NativeTag>
        <NativeTag tag="dd" class="usage-total__value">
          {{ appUsages.length }} 个
        </NativeTag>
      </NativeTag>
      <NativeTag tag="div" class="usage-total">
        <NativeTag tag="dt" class="usage-total__label">
          {{ isHistoryMode ? '打开次数' : '正在使用' }}
        </NativeTag>
        <NativeTag tag="dd" class="usage-total__value">
          {{ isHistoryMode ? `${totalSessionCount} 次` : `${activeCount} 个` }}
        </NativeTag>
      </NativeTag>
    </NativeTag>

    <PanelCard class="mt-7" :body-class="loading || sortedAppUsages.length === 0 ? '' : 'p-0'">
      <!-- 正在向电脑查询 -->
      <view v-if="loading" class="flex flex-col items-center gap-3 py-16">
        <AppIcon name="loader-circle" :size="28" class="muted animate-spin" />
        <text class="t-body muted">正在向电脑查询这一天的记录…</text>
      </view>

      <!-- 没有记录 -->
      <view
        v-else-if="sortedAppUsages.length === 0" class="
          flex flex-col items-center gap-2 py-16 text-center
        "
      >
        <view class="ic-tile ic-tile--48 ic-tile--glyph mb-2" aria-hidden="true">
          <AppIcon name="chart-column" :size="24" />
        </view>
        <text class="t-body font-medium">{{ isHistoryMode ? '这一天电脑上没有使用记录' : '今天还没有使用记录' }}</text>
        <text class="t-small muted">{{ isHistoryMode ? '换一天试试' : '电脑开始使用后，这里会实时出现各个程序的使用时间' }}</text>
      </view>

      <!-- 有记录：一行一个程序。电脑和手机是同一份标记，只是每行的排法不同 -->
      <NativeTag v-else tag="ul" class="usage-list">
        <li class="usage-list__head" aria-hidden="true">
          <span>程序</span>
          <span>用时</span>
          <span>后台</span>
          <span>{{ isHistoryMode ? '次数' : '状态' }}</span>
        </li>
        <NativeTag
          v-for="(app, index) in sortedAppUsages"
          :key="`${app.processName || app.ProcessName}-${index}`"
          tag="li"
          class="usage-row"
        >
          <AppLogoTile :name="getAppName(app)" :process-name="app.processName || app.ProcessName" :size="32" />
          <view class="usage-row__name">
            {{ getAppName(app) }}
          </view>
          <view class="usage-row__process font-mono">
            {{ app.processName || app.ProcessName }}
          </view>
          <view class="usage-row__bar" aria-hidden="true">
            <view class="usage-row__fill" :style="{ width: barWidth(app) }" />
          </view>
          <text class="usage-row__time font-mono">
            {{ formatDuration(getForegroundSeconds(app)) }}
          </text>
          <text class="usage-row__back font-mono">
            {{ getBackgroundSeconds(app) > 0 ? formatDuration(getBackgroundSeconds(app)) : '—' }}
          </text>
          <view class="usage-row__state">
            <view
              v-if="isAppActive(app) && !isHistoryMode" class="
                pill usage-row__pill
              "
            >
              <view class="h-2 w-2 shrink-0 rounded-full bg-emerald-500" />
              使用中
            </view>
            <text v-else-if="isHistoryMode" class="font-mono">{{ (app.sessions ?? app.Sessions)?.length || 0 }}</text>
            <text v-else class="muted">—</text>
            <NativeTag
              tag="button"
              type="button"
              class="icon-btn usage-row__toggle"
              :aria-expanded="expandedKey === rowKey(app, index) ? 'true' : 'false'"
              :aria-label="expandedKey === rowKey(app, index) ? '收起使用时段' : '查看使用时段'"
              @click="toggleRow(app, index)"
            >
              <AppIcon
                name="chevron-down"
                :size="18"
                class="transition-transform duration-200"
                :class="expandedKey === rowKey(app, index) ? 'rotate-180' : ''"
              />
            </NativeTag>
          </view>

          <!-- 时段明细：这一天的“几点到几点用了它” -->
          <view
            v-if="expandedKey === rowKey(app, index)" class="usage-row__detail"
          >
            <view
              v-if="detailLoading === rowKey(app, index)" class="
                flex items-center gap-2
              "
            >
              <AppIcon
                name="loader-circle" :size="16" class="muted animate-spin"
              />
              <text class="t-small muted">正在向电脑查询时段明细…</text>
            </view>
            <view
              v-else-if="detailError[rowKey(app, index)]" class="
                t-small text-red-600
              "
            >
              {{ detailError[rowKey(app, index)] }}
            </view>
            <view
              v-else-if="!detailSessions[rowKey(app, index)]?.length" class="
                t-small muted
              "
            >
              这一天没有这个程序的时段记录
            </view>
            <NativeTag v-else tag="ol" class="session-list">
              <li
                v-for="(session, sessionIndex) in sortedSessions(detailSessions[rowKey(app, index)])" :key="sessionIndex" class="
                  session-list__item
                "
              >
                <view class="session-list__head">
                  <text class="font-mono">{{ fmtSessionRange(session) }}</text>
                  <text class="muted">{{ fmtSessionDuration(session) }}</text>
                </view>
                <!-- 这段时间里窗口标题的变化：干什么的痕迹（浏览器里就是看的页面） -->
                <view
                  v-if="sessionTitles(session).length" class="
                    session-list__titles
                  "
                >
                  <view
                    v-for="(item, titleIndex) in sessionTitles(session)" :key="titleIndex" class="
                      session-list__title
                    "
                  >
                    <text class="muted font-mono">{{ fmtTitleTime(item) }}</text>
                    <text class="session-list__title-text">{{ item.title ?? item.Title }}</text>
                  </view>
                </view>
              </li>
            </NativeTag>
          </view>
        </NativeTag>
      </NativeTag>
    </PanelCard>
  </view>
</template>
