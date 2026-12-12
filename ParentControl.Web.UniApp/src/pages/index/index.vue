<script setup lang="ts">
import { computed, onMounted, onUnmounted } from 'vue'
import QuickActions from '@/components/actions/QuickActions.vue'
import RemoteLaunch from '@/components/actions/RemoteLaunch.vue'
import ConfigForm from '@/components/config/ConfigForm.vue'
import AppUsageList from '@/components/device/AppUsageList.vue'
import ConnectionStatus from '@/components/device/ConnectionStatus.vue'
import DeviceList from '@/components/device/DeviceList.vue'
import DeviceStatus from '@/components/device/DeviceStatus.vue'
import ScenarioManager from '@/components/scenario/ScenarioManager.vue'
import { useDeviceStatusRefresh } from '@/composables/useDeviceStatusRefresh'
import { useWebSocket } from '@/services/websocket'
import { useAppStore } from '@/stores/app'

const appStore = useAppStore()
const ws = useWebSocket()
const deviceStatusRefresh = useDeviceStatusRefresh()

// 是否已选择设备
const hasSelectedDevice = computed(() => !!appStore.selectedDeviceId)

onMounted(() => {
  console.log('ParentControl H5 页面加载')

  // 加载保存的配置
  appStore.loadConfig()

  // 连接 WebSocket
  ws.connect()

  // 初始化消息监听
  appStore.initializeMessageListeners()

  // 刷新所有在线设备
  deviceStatusRefresh.refreshAllDevices()

  // 开始设备状态自动刷新（每5秒）
  deviceStatusRefresh.startAutoRefresh('', 5)
})

onUnmounted(() => {
  // 保持 WebSocket 连接，不断开
  deviceStatusRefresh.cleanup()
})
</script>

<template>
  <view class="min-h-screen bg-gradient-to-br from-indigo-500 to-purple-600">
    <!-- 头部 -->
    <view class="bg-white/10 px-4 py-4 backdrop-blur-md">
      <view class="flex items-center justify-between">
        <view>
          <text class="text-2xl font-bold text-white">家长控制</text>
          <text class="mt-1 block text-sm text-white/80">远程管理控制台</text>
        </view>
        <ConnectionStatus />
      </view>
    </view>

    <!-- 主内容 -->
    <view class="space-y-6 px-4 py-6 pb-10">
      <!-- 在线设备列表 -->
      <DeviceList />

      <!-- 未选择设备提示 -->
      <view
        v-if="!hasSelectedDevice" class="
          rounded-2xl bg-white/90 p-8 text-center shadow-lg
        "
      >
        <text class="mb-4 block text-4xl">📱</text>
        <text class="mb-2 block text-lg font-semibold text-gray-700">请选择设备</text>
        <text class="block text-sm text-gray-500">从上方设备列表中选择一个设备以查看状态和执行远程控制</text>
      </view>

      <!-- 已选择设备后显示控制面板 -->
      <template v-else>
        <!-- 当前选中的设备状态 -->
        <DeviceStatus />

        <!-- 场景管理 -->
        <ScenarioManager />

        <!-- 应用使用统计 -->
        <AppUsageList />

        <!-- 快速操作 -->
        <QuickActions />

        <!-- 远程启动电脑上的应用 -->
        <RemoteLaunch />

        <!-- 配置管理 -->
        <ConfigForm />
      </template>
    </view>
  </view>
</template>

<style lang="scss">
page {
  background-color: #f8f9fa;
}
</style>
