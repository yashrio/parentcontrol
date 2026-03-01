<script setup lang="ts">
import { useDeviceControl } from '@/composables/useDeviceControl'

const { lockScreen, shutdown } = useDeviceControl()
</script>

<template>
  <view class="bg-white rounded-2xl p-6 shadow-lg">
    <text class="text-xl font-bold text-gray-800 mb-6 block">快速操作</text>

    <view class="grid grid-cols-2 gap-4">
      <!-- 立即锁屏 -->
      <button 
        class="flex flex-col items-center gap-3 p-6 bg-gradient-to-br from-red-500 to-red-600 rounded-xl active:opacity-90 transition-opacity"
        @tap="lockScreen"
      >
        <text class="text-3xl">🔒</text>
        <text class="text-white font-medium text-center">立即锁屏</text>
      </button>

      <!-- 立即关机 -->
      <button 
        class="flex flex-col items-center gap-3 p-6 bg-gradient-to-br from-orange-500 to-orange-600 rounded-xl active:opacity-90 transition-opacity"
        @tap="shutdown"
      >
        <text class="text-3xl">⚠</text>
        <text class="text-white font-medium text-center">立即关机</text>
      </button>
    </view>
  </view>
</template>

<style lang="scss" scoped>
</style>
