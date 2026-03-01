<script setup lang="ts">
import { computed } from 'vue'
import { useSelectedDevice } from '@/composables/useSelectedDevice'

const { 
  connectionStatusText, 
  connectionStatusColor, 
  connectionStatusIcon,
  refreshStatus 
} = useSelectedDevice()

const { 
  selectedDevice,
  usageTime, 
  remainingTime, 
  isLocked, 
  lastSeen 
} = useSelectedDevice()
</script>

<template>
  <view class="bg-white rounded-2xl p-6 shadow-lg">
    <view class="flex items-center justify-between mb-6">
      <text class="text-xl font-bold text-gray-800">
        {{ selectedDevice ? selectedDevice.deviceId : '未选择设备' }}
      </text>
      <button 
        v-if="selectedDevice"
        class="px-4 py-2 bg-indigo-500 text-white rounded-lg text-sm font-medium active:opacity-80 transition-opacity"
        @tap="refreshStatus"
      >
        刷新
      </button>
    </view>

    <view v-if="!selectedDevice" class="text-center text-gray-500 py-8">
      <text>请从设备列表中选择一个设备</text>
    </view>

    <view v-else class="space-y-4">
      <!-- 连接状态 -->
      <view class="flex items-center justify-between p-4 bg-gray-50 rounded-xl">
        <view class="flex items-center gap-3">
          <text class="text-2xl">{{ connectionStatusIcon }}</text>
          <view class="flex flex-col">
            <text class="text-sm text-gray-500">连接状态</text>
            <text :class="['text-lg font-semibold', connectionStatusColor]">
              {{ connectionStatusText }}
            </text>
          </view>
        </view>
      </view>

      <!-- 今日使用 -->
      <view class="flex items-center justify-between p-4 bg-gray-50 rounded-xl">
        <view class="flex items-center gap-3">
          <text class="text-2xl">📊</text>
          <view class="flex flex-col">
            <text class="text-sm text-gray-500">今日使用</text>
            <text class="text-lg font-semibold text-gray-800">{{ usageTime }}</text>
          </view>
        </view>
      </view>

      <!-- 剩余时间 -->
      <view class="flex items-center justify-between p-4 bg-blue-50 rounded-xl">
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
    </view>
  </view>
</template>
