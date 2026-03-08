<script setup lang="ts">
import { computed } from 'vue'
import { useSelectedDevice } from '@/composables/useSelectedDevice'

const { selectedDevice } = useSelectedDevice()

const appUsages = computed(() => selectedDevice.value?.appUsages || [])

const sortedAppUsages = computed(() =>
  [...appUsages.value].sort((a, b) => b.totalSeconds - a.totalSeconds),
)

const hasActiveApps = computed(() =>
  appUsages.value.some(app => app.isActive),
)

const totalDuration = computed(() => {
  const totalSeconds = appUsages.value.reduce((sum, app) => sum + app.totalSeconds, 0)
  return formatDuration(totalSeconds)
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
          v-if="hasActiveApps" class="
            h-2 w-2 animate-pulse rounded-full bg-green-500
          "
        />
        <text class="text-xs text-gray-500">
          今日
        </text>
      </view>
    </view>

    <!-- Empty state -->
    <view v-if="appUsages.length === 0" class="py-12 text-center">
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
        暂无应用使用数据
      </text>
      <text class="mt-1 block text-xs text-gray-300">
        应用使用记录将在设备开始使用后显示
      </text>
    </view>

    <!-- App list -->
    <view v-else class="space-y-3">
      <view
        v-for="(app, index) in sortedAppUsages"
        :key="app.processName"
        class="flex items-center justify-between rounded-xl p-3 transition-all"
        :class="{
          'bg-green-50 ring-1 ring-green-200': app.isActive,
          'bg-gray-50': !app.isActive,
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
              {{ app.appName || app.processName }}
            </text>
            <text class="text-xs text-gray-500">
              {{ app.processName }}
            </text>
          </view>
        </view>

        <!-- Duration and status -->
        <view class="text-right">
          <text class="block font-semibold text-gray-800">
            {{ formatDuration(app.totalSeconds) }}
          </text>
          <view
            v-if="app.isActive" class="
              mt-1 flex items-center justify-end space-x-1
            "
          >
            <view class="h-1.5 w-1.5 animate-pulse rounded-full bg-green-500" />
            <text class="text-xs text-green-600">
              使用中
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
    </view>
  </view>
</template>
