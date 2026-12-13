<script setup lang="ts">
// 与服务端的连接状态，显示在顶栏上。
import { computed } from 'vue'
import { useWebSocket } from '@/services/websocket'

const ws = useWebSocket()

const connectionText = computed(() => {
  switch (ws.connectionStatus.value) {
    case 'connected': return '在线'
    case 'connecting': return '连接中'
    case 'error': return '连接错误'
    default: return '离线'
  }
})

const dotClass = computed(() => {
  switch (ws.connectionStatus.value) {
    case 'connected': return 'bg-emerald-500'
    case 'connecting': return 'bg-sky-400'
    case 'error': return 'bg-red-500'
    default: return 'bg-gray-400'
  }
})
</script>

<template>
  <view class="flex shrink-0 items-center gap-1.5" role="status" aria-label="服务端连接状态">
    <view class="h-2 w-2 rounded-full" :class="dotClass" />
    <text
      class="
        t-small muted
        max-[359px]:hidden
      "
    >
      服务端 {{ connectionText }}
    </text>
  </view>
</template>
