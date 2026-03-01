<script setup lang="ts">
import { onMounted, onUnmounted } from 'vue'
import { useAppStore } from '@/stores/app'
import { useWebSocket } from '@/services/websocket'
import { useDeviceStatusRefresh } from '@/composables/useDeviceStatusRefresh'
import DeviceStatus from '@/components/device/DeviceStatus.vue'
import QuickActions from '@/components/actions/QuickActions.vue'
import ConfigForm from '@/components/config/ConfigForm.vue'
import ConnectionStatus from '@/components/device/ConnectionStatus.vue'
import DeviceList from '@/components/device/DeviceList.vue'

const appStore = useAppStore()
const ws = useWebSocket()
const deviceStatusRefresh = useDeviceStatusRefresh()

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
    <view class="bg-white/10 backdrop-blur-md px-4 py-4">
      <view class="flex items-center justify-between">
        <view>
          <text class="text-2xl font-bold text-white">家长控制</text>
          <text class="block text-sm text-white/80 mt-1">远程管理控制台</text>
        </view>
        <ConnectionStatus />
      </view>
    </view>

    <!-- 主内容 -->
    <view class="px-4 py-6 space-y-6 pb-10">
      <!-- 在线设备列表 -->
      <DeviceList />

      <!-- 当前选中的设备状态 -->
      <DeviceStatus />

      <!-- 快速操作 -->
      <QuickActions />

      <!-- 配置管理 -->
      <ConfigForm />
    </view>
  </view>
</template>

<style lang="scss">
page {
  background-color: #f8f9fa;
}
</style>
