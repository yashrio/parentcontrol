<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { useSelectedDevice } from '@/composables/useSelectedDevice'
import { useWebSocket } from '@/services/websocket'
import { MessageType, type QueryHistoryResponse, type AppUsageItem } from '@/types'

const { selectedDevice } = useSelectedDevice()
const ws = useWebSocket()

// 当前查看的日期，默认为今天
const selectedDate = ref(getTodayString())
// 是否正在加载历史数据
const loading = ref(false)
// 历史数据缓存
const historyData = ref<AppUsageItem[] | null>(null)
// 是否是查看历史模式
const isHistoryMode = computed(() => selectedDate.value !== getTodayString())

// 获取今天的日期字符串 (yyyy-MM-dd)
function getTodayString(): string {
  const today = new Date()
  return today.toISOString().split('T')[0]
}

// 应用使用数据（今天用实时数据，历史用查询数据）
const appUsages = computed(() => {
  if (isHistoryMode.value && historyData.value) {
    return historyData.value
  }
  return selectedDevice.value?.appUsages || []
})

const sortedAppUsages = computed(() =>
  [...appUsages.value].sort((a, b) => (b.totalSeconds ?? b.TotalSeconds) - (a.totalSeconds ?? a.TotalSeconds)),
)

const hasActiveApps = computed(() =>
  appUsages.value.some(app => app.isActive ?? app.IsActive),
)

const totalDuration = computed(() => {
  const totalSeconds = appUsages.value.reduce((sum, app) => sum + (app.totalSeconds ?? app.TotalSeconds ?? 0), 0)
  return formatDuration(totalSeconds)
})

const totalForegroundDuration = computed(() => {
  const seconds = appUsages.value.reduce((sum, app) => sum + (app.foregroundSeconds ?? app.ForegroundSeconds ?? 0), 0)
  return formatDuration(seconds)
})

const totalBackgroundDuration = computed(() => {
  const seconds = appUsages.value.reduce((sum, app) => sum + (app.backgroundSeconds ?? app.BackgroundSeconds ?? 0), 0)
  return formatDuration(seconds)
})

function formatDuration(seconds: number): string {
  const hours = Math.floor(seconds / 3600)
  const mins = Math.floor((seconds % 3600) / 60)
  if (hours > 0) { return `${hours}小时${mins}分` }
  return `${mins}分钟`
}

function getRankClass(index: number): string {
  switch (index) {
    case 0: return 'bg-yellow-100 text-yellow-700'
    case 1: return 'bg-gray-200 text-gray-700'
    case 2: return 'bg-orange-100 text-orange-700'
    default: return 'bg-indigo-50 text-indigo-600'
  }
}

// 处理日期变化
function onDateChange(e: any) {
  const newDate = e.detail.value
  selectedDate.value = newDate

  // 如果选择的是今天，清除历史数据，使用实时数据
  if (newDate === getTodayString()) {
    historyData.value = null
    return
  }

  // 查询历史数据
  queryHistoryData(newDate)
}

// 查询历史数据
function queryHistoryData(date: string) {
  if (!selectedDevice.value?.deviceId) {
    uni.showToast({ title: '请先选择设备', icon: 'none' })
    return
  }

  loading.value = true
  historyData.value = null

  // 发送查询请求
  ws.sendQueryUsageHistory(selectedDevice.value.deviceId, date)
}

// 处理查询历史响应
function handleQueryHistoryResponse(response: QueryHistoryResponse) {
  console.log('Received QueryHistoryResponse:', response)
  console.log('Response Success:', response.Success)
  console.log('Response UsageData:', response.UsageData)
  loading.value = false

  if (response.Success && response.UsageData) {
    console.log('Setting history data, AppUsages:', response.UsageData.AppUsages)
    historyData.value = response.UsageData.AppUsages || []
    console.log('historyData.value set to:', historyData.value)
  }
  else {
    console.log('No data in response, ErrorMessage:', response.ErrorMessage)
    historyData.value = []
    uni.showToast({ title: response.ErrorMessage || '暂无数据', icon: 'none' })
  }
}

// 重置为今天
function resetToToday() {
  selectedDate.value = getTodayString()
  historyData.value = null
}

onMounted(() => {
  // 注册消息处理器
  ws.on(MessageType.QueryHistory, handleQueryHistoryResponse)
})

onUnmounted(() => {
  // 取消消息处理器
  ws.off(MessageType.QueryHistory, handleQueryHistoryResponse)
})
</script>

<template>
  <view class="mt-4 rounded-2xl bg-white/90 p-4 shadow-lg">
    <view class="mb-4 flex items-center justify-between">
      <view class="flex items-center space-x-2">
        <view class="h-5 w-1 rounded-full bg-indigo-500" />
        <text class="text-lg font-semibold text-gray-800">
          应用使用统计
        </text>
      </view>
      <view class="flex items-center space-x-2">
        <view
          v-if="hasActiveApps && !isHistoryMode" class="
            h-2 w-2 animate-pulse rounded-full bg-green-500
          "
        />
        <text v-if="isHistoryMode" class="text-xs text-orange-500">
          历史
        </text>
        <text v-else class="text-xs text-gray-500">
          今日
        </text>
      </view>
    </view>

    <!-- 日期选择器 -->
    <view class="mb-4 rounded-xl bg-gray-50 p-3">
      <view class="flex items-center justify-between">
        <picker mode="date" :value="selectedDate" :end="getTodayString()" @change="onDateChange">
          <view class="flex items-center space-x-2">
            <text class="text-sm text-gray-600">日期:</text>
            <text class="text-base font-medium text-indigo-600">{{ selectedDate }}</text>
            <text class="text-xs text-gray-400">点击选择</text>
          </view>
        </picker>
        <view
          v-if="isHistoryMode"
          class="rounded-lg bg-indigo-100 px-3 py-1"
          @click="resetToToday"
        >
          <text class="text-xs font-medium text-indigo-600">返回今天</text>
        </view>
      </view>
    </view>

    <!-- 加载状态 -->
    <view v-if="loading" class="py-12 text-center">
      <view class="mx-auto mb-3 h-8 w-8 animate-spin rounded-full border-2 border-indigo-500 border-t-transparent" />
      <text class="text-sm text-gray-500">加载历史数据中...</text>
    </view>

    <!-- Empty state -->
    <view v-else-if="appUsages.length === 0" class="py-12 text-center">
      <view
        class="
          mx-auto mb-3 flex h-16 w-16 items-center justify-center rounded-full
          bg-gray-100
        "
      >
        <text class="text-2xl">
          📱
        </text>
      </view>
      <text class="text-sm text-gray-400">
        {{ isHistoryMode ? '该日期暂无应用使用数据' : '暂无应用使用数据' }}
      </text>
      <text v-if="!isHistoryMode" class="mt-1 block text-xs text-gray-300">
        应用使用记录将在设备开始使用后显示
      </text>
    </view>

    <!-- App list -->
    <view v-else class="space-y-3">
      <view
        v-for="(app, index) in sortedAppUsages"
        :key="app.processName || app.ProcessName"
        class="flex items-center justify-between rounded-xl p-3 transition-all"
        :class="{
          'bg-green-50 ring-1 ring-green-200': (app.isActive ?? app.IsActive) && !isHistoryMode,
          'bg-gray-50': !(app.isActive ?? app.IsActive) || isHistoryMode,
        }"
      >
        <view class="flex items-center space-x-3">
          <!-- Rank badge -->
          <view
            class="flex h-8 w-8 items-center justify-center rounded-lg"
            :class="getRankClass(index)"
          >
            <text class="text-sm font-bold">
              {{ index + 1 }}
            </text>
          </view>

          <!-- App info -->
          <view>
            <text class="block max-w-[160px] truncate font-medium text-gray-800">
              {{ app.appName || app.AppName || app.processName || app.ProcessName }}
            </text>
            <text class="text-xs text-gray-500">
              {{ app.processName || app.ProcessName }}
            </text>
          </view>
        </view>

        <!-- Duration and status -->
        <view class="text-right">
          <text class="block font-semibold text-gray-800">
            {{ formatDuration(app.totalSeconds ?? app.TotalSeconds) }}
          </text>
          <text class="mt-1 block text-xs text-gray-400">
            前{{ formatDuration(app.foregroundSeconds ?? app.ForegroundSeconds ?? 0) }} 后{{ formatDuration(app.backgroundSeconds ?? app.BackgroundSeconds ?? 0) }}
          </text>
          <view
            v-if="(app.isActive ?? app.IsActive) && !isHistoryMode" class="
              mt-1 flex items-center justify-end space-x-1
            "
          >
          >
            <view class="h-1.5 w-1.5 animate-pulse rounded-full bg-green-500" />
            <text class="text-xs text-green-600">
              使用中
            </text>
          </view>
          <view
            v-else-if="isHistoryMode" class="
              mt-1 flex items-center justify-end
            "
          >
            <text class="text-xs text-gray-400">
              {{ (app.sessions ?? app.Sessions)?.length || 0 }} 次
            </text>
          </view>
        </view>
      </view>
    </view>

    <!-- Summary footer -->
    <view v-if="appUsages.length > 0" class="mt-4 border-t border-gray-100 pt-4">
      <view class="flex justify-between text-xs text-gray-500">
        <text>共 {{ appUsages.length }} 个应用</text>
        <text>总时长 {{ totalDuration }}</text>
      </view>
      <view class="mt-1 flex justify-between text-xs text-gray-400">
        <text>前台 {{ totalForegroundDuration }} / 后台 {{ totalBackgroundDuration }}</text>
      </view>
    </view>
  </view>
</template>
