<script setup lang="ts">
import { computed } from 'vue'
import { useSelectedDevice } from '@/composables/useSelectedDevice'

const {
  connectionStatusText,
  connectionStatusColor,
  connectionStatusIcon,
  refreshStatus,
} = useSelectedDevice()

const {
  selectedDevice,
  usageTime,
  remainingTime,
  isLocked,
  lastSeen,
} = useSelectedDevice()

// 版本号显示
const deviceVersion = computed(() => {
  return selectedDevice.value?.version || '-'
})
</script>

<template>
  <view class="rounded-2xl bg-white p-6 shadow-lg">
    <view class="mb-6 flex items-center justify-between">
      <text class="text-xl font-bold text-gray-800">
        {{ selectedDevice ? selectedDevice.deviceId : '未选择设备' }}
      </text>
      <button
        v-if="selectedDevice"
        class="
          rounded-lg bg-indigo-500 px-4 py-2 text-sm font-medium text-white
          transition-opacity
          active:opacity-80
        "
        @tap="refreshStatus"
      >
        刷新
      </button>
    </view>

    <view v-if="!selectedDevice" class="py-8 text-center text-gray-500">
      <text>请从设备列表中选择一个设备</text>
    </view>

    <view v-else class="space-y-4">
      <!-- 连接状态 -->
      <view class="flex items-center justify-between rounded-xl bg-gray-50 p-4">
        <view class="flex items-center gap-3">
          <text class="text-2xl">{{ connectionStatusIcon }}</text>
          <view class="flex flex-col">
            <text class="text-sm text-gray-500">连接状态</text>
            <text class="text-lg font-semibold" :class="[connectionStatusColor]">
              {{ connectionStatusText }}
            </text>
          </view>
        </view>
      </view>

      <!-- 今日使用 -->
      <view class="flex items-center justify-between rounded-xl bg-gray-50 p-4">
        <view class="flex items-center gap-3">
          <text class="text-2xl">📊</text>
          <view class="flex flex-col">
            <text class="text-sm text-gray-500">今日使用</text>
            <text class="text-lg font-semibold text-gray-800">{{ usageTime }}</text>
          </view>
        </view>
      </view>

      <!-- 剩余时间 -->
      <view class="flex items-center justify-between rounded-xl bg-blue-50 p-4">
        <view class="flex items-center gap-3">
          <text class="text-2xl">⏱</text>
          <view class="flex flex-col">
            <text class="text-sm text-gray-500">剩余时间</text>
            <text
              class="text-lg font-semibold"
              :class="isLocked ? 'text-red-500' : 'text-blue-600'"
            >
              {{ remainingTime }}
            </text>
          </view>
        </view>
      </view>

      <!-- 版本号 -->
      <view class="flex items-center justify-between rounded-xl bg-gray-50 p-4">
        <view class="flex items-center gap-3">
          <text class="text-2xl">📦</text>
          <view class="flex flex-col">
            <text class="text-sm text-gray-500">版本号</text>
            <text class="text-lg font-semibold text-gray-800">{{ deviceVersion }}</text>
          </view>
        </view>
      </view>
    </view>
  </view>
</template>
