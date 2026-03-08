<script setup lang="ts">
import { computed } from 'vue'
import { useDeviceStatusRefresh } from '@/composables/useDeviceStatusRefresh'
import { useAppStore } from '@/stores/app'

// 在线设备列表组件
const appStore = useAppStore()
const deviceStatusRefresh = useDeviceStatusRefresh()

// 在线设备列表
const onlineDevices = computed(() => appStore.onlineDevices)
const selectedDeviceId = computed(() => appStore.selectedDeviceId)

// 选中的设备
const selectedDevice = computed(() => {
  return onlineDevices.value.find(d => d.deviceId === selectedDeviceId.value) || null
})

// 刷新设备列表
async function refreshDevices() {
  uni.showToast({
    title: '刷新中...',
    icon: 'loading',
  })
  await deviceStatusRefresh.refreshAllDevices()
  uni.hideToast()
  uni.showToast({
    title: '刷新完成',
    icon: 'success',
    duration: 1500,
  })
}
</script>

<template>
  <view class="rounded-2xl bg-white p-6 shadow-lg">
    <view class="mb-6 flex items-center justify-between">
      <text class="text-xl font-bold text-gray-800">在线设备列表</text>
      <button
        class="
          rounded-lg bg-indigo-500 px-4 py-2 text-sm font-medium text-white
          transition-opacity
          active:opacity-80
        "
        @tap="refreshDevices"
      >
        刷新
      </button>
    </view>

    <!-- 无设备提示 -->
    <view
      v-if="onlineDevices.length === 0" class="py-8 text-center text-gray-500"
    >
      <text class="text-lg">暂无在线设备</text>
      <text class="text-sm text-gray-400">请确保parentcontrol应用已启动并连接到Cloud Server</text>
    </view>

    <!-- 设备列表 -->
    <scroll-view scroll-y="true" class="h-96">
      <view
        v-for="device in onlineDevices"
        :key="device.deviceId"
        class="rounded-xl border-2 p-4 transition-all duration-200"
      >
        <!-- 设备ID -->
        <view class="mb-2">
          <text class="text-xs text-gray-500">设备ID</text>
          <text class="font-mono text-sm font-semibold text-gray-800">{{ device.deviceId }}</text>
        </view>

        <!-- 设备信息 -->
        <view
          class="flex items-center justify-between rounded-xl bg-gray-50 p-4"
        >
          <view class="flex items-center gap-3">
            <text class="text-2xl">
              {{ device.isOnline ? '🟢' : '🔴' }}
            </text>
            <view class="flex flex-col">
              <text class="text-sm text-gray-500">连接状态</text>
              <text
                class="text-lg font-semibold" :class="[
                  device.isOnline ? 'text-green-600' : 'text-gray-500',
                ]"
              >
                {{ device.isOnline ? '在线' : '离线' }}
              </text>
            </view>
          </view>
        </view>

        <!-- 使用时间 -->
        <view class="mb-2 rounded-xl bg-gray-50 p-4">
          <view class="flex items-center gap-3">
            <text class="text-2xl">📊</text>
            <view class="flex flex-col">
              <text class="text-sm text-gray-500">今日使用</text>
              <text class="text-lg font-semibold text-gray-800">
                {{ Math.floor(device.usageSeconds / 60) }} 分钟
              </text>
            </view>
          </view>
        </view>

        <!-- 剩余时间 -->
        <view class="mb-2 rounded-xl bg-blue-50 p-4">
          <view class="flex items-center gap-3">
            <text class="text-2xl">⏱</text>
            <view class="flex flex-col">
              <text class="text-sm text-gray-500">剩余时间</text>
              <text
                class="text-lg font-semibold"
                :class="device.isLocked ? 'text-red-500' : 'text-blue-600'"
              >
                {{ Math.floor(device.remainingSeconds / 60) }} 分钟
              </text>
            </view>
          </view>
        </view>

        <!-- 限制配置 -->
        <view class="space-y-2 rounded-xl bg-gray-50 p-4">
          <!-- 每日限制 -->
          <view
            v-if="device.enableDailyLimit" class="
              mb-2 flex items-center justify-between
            "
          >
            <text class="text-sm text-gray-600">每日限制</text>
            <text class="text-sm font-semibold text-gray-800">{{ device.maxDailyMinutes }} 分钟</text>
          </view>

          <!-- 时段限制 -->
          <view
            v-if="device.enableTimeSlotLimit" class="
              mb-2 flex items-center justify-between
            "
          >
            <text class="text-sm text-gray-600">时段限制</text>
            <text class="text-sm font-semibold text-green-600">已启用</text>
          </view>

          <view v-else class="mb-2 flex items-center justify-between">
            <text class="text-sm text-gray-600">时段限制</text>
            <text class="text-sm font-semibold text-gray-400">已禁用</text>
          </view>

          <!-- 程序阻止 -->
          <view
            v-if="device.enableAppBlocking" class="
              mb-2 flex items-center justify-between
            "
          >
            <text class="text-sm text-gray-600">程序阻止</text>
            <text class="text-sm font-semibold text-orange-600">已启用（{{ device.blockedAppsCount }} 个程序）</text>
          </view>

          <view v-else class="mb-2 flex items-center justify-between">
            <text class="text-sm text-gray-600">程序阻止</text>
            <text class="text-sm font-semibold text-gray-400">已禁用</text>
          </view>
        </view>

        <!-- 选择按钮 -->
        <button
          class="
            mt-4 w-full rounded-lg py-3 font-medium transition-all duration-200
          "
          :class="[
            selectedDevice?.deviceId === device.deviceId
              ? `
                bg-indigo-600
                active:scale-95
              `
              : `
                bg-gray-200
                hover:bg-gray-300
              `,
          ]"
          @tap="appStore.setSelectedDevice(device.deviceId)"
        >
          <text class="text-lg font-medium">
            {{ selectedDevice?.deviceId === device.deviceId ? '✓ 当前选中' : '选择此设备' }}
          </text>
        </button>
      </view>
    </scroll-view>
  </view>
</template>

<style lang="scss" scoped>
scroll-view {
  scrollbar-width: thin;
  scrollbar-color: #cbd5e1;
}

scroll-view ::-webkit-scrollbar {
  width: 6px;
}

scroll-view ::-webkit-scrollbar-thumb {
  background: #cbd5e1;
  border-radius: 3px;
}

scroll-view ::-webkit-scrollbar-thumb:hover {
  background: #9ca3af;
}
</style>
