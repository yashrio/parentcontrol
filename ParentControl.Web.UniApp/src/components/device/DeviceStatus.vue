<script setup lang="ts">
import { computed } from 'vue'
import { useDeviceControl } from '@/composables/useDeviceControl'
import { useSelectedDevice } from '@/composables/useSelectedDevice'
import { useScenarioManager } from '@/composables/useScenarioManager'

const {
  connectionStatusText,
  connectionStatusColor,
  connectionStatusIcon,
  refreshStatus,
} = useDeviceControl()

const {
  selectedDevice,
  usageTime,
  remainingTime,
  isLocked,
  lastSeen,
} = useSelectedDevice()

const {
  activeScenario,
  scenarioOptions,
  isLoading,
  activateScenario,
} = useScenarioManager()

// 版本号显示
const deviceVersion = computed(() => {
  return selectedDevice.value?.version || '-'
})

// 当前选中的场景值（picker 需要的是索引）
const selectedScenarioIndex = computed({
  get: () => {
    const activeId = selectedDevice.value?.activeScenarioId
    if (!activeId) return 0 // 默认配置的索引是 0
    // 找到场景在选项中的索引（+1 因为第一个是默认配置）
    const index = scenarioOptions.value.findIndex(opt => opt.value === activeId)
    return index >= 0 ? index : 0
  },
  set: (index: number) => {
    const option = scenarioOptions.value[index]
    if (option) {
      activateScenario(option.value || null)
    }
  },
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

      <!-- 场景切换 -->
      <view class="rounded-xl bg-indigo-50 p-4">
        <view class="mb-2 flex items-center gap-3">
          <text class="text-2xl">🎭</text>
          <view class="flex flex-col">
            <text class="text-sm text-gray-500">使用场景</text>
          </view>
        </view>
        <picker
          mode="selector"
          :range="scenarioOptions"
          range-key="label"
          :value="selectedScenarioIndex"
          :disabled="isLoading"
          @change="(e: any) => selectedScenarioIndex = e.detail.value"
        >
          <view class="flex items-center justify-between rounded-lg bg-white px-4 py-3 shadow-sm">
            <text class="text-base font-medium text-gray-800">
              {{ activeScenario?.name || '默认配置' }}
            </text>
            <view class="flex items-center gap-2">
              <text v-if="isLoading" class="text-sm text-gray-400">切换中...</text>
              <text class="text-gray-400">▼</text>
            </view>
          </view>
        </picker>
        <text v-if="activeScenario?.description" class="mt-2 text-xs text-gray-500">
          {{ activeScenario.description }}
        </text>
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
