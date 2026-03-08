<script setup lang="ts">
import { computed } from 'vue'
import { useWebSocket } from '@/services/websocket'

const ws = useWebSocket()

const statusText = computed(() => {
  const status = ws.connectionStatus.value
  switch (status) {
    case 'connected':
      return '在线'
    case 'connecting':
      return '连接中...'
    case 'error':
      return '连接错误'
    case 'disconnected':
    default:
      return '离线'
  }
})

const statusColor = computed(() => {
  const status = ws.connectionStatus.value
  switch (status) {
    case 'connected':
      return 'text-green-400'
    case 'connecting':
      return 'text-blue-400'
    case 'error':
      return 'text-red-400'
    case 'disconnected':
    default:
      return 'text-gray-400'
  }
})

const statusIcon = computed(() => {
  const status = ws.connectionStatus.value
  switch (status) {
    case 'connected':
      return '🟢'
    case 'connecting':
      return '🔄'
    case 'error':
      return '❌'
    case 'disconnected':
    default:
      return '⚠'
  }
})
</script>

<template>
  <view class="flex items-center gap-2">
    <text class="text-2xl">{{ statusIcon }}</text>
    <view class="flex flex-col">
      <text class="text-sm font-medium text-white">连接状态</text>
      <text class="text-xs" :class="[statusColor]">{{ statusText }}</text>
    </view>
  </view>
</template>

<style lang="scss" scoped>
</style>
