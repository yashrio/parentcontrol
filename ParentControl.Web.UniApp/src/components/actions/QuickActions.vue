<script setup lang="ts">
import { useDeviceControl } from '@/composables/useDeviceControl'

const { lockScreen, shutdown, resetLockState } = useDeviceControl()
</script>

<template>
  <view class="rounded-2xl bg-white p-6 shadow-lg">
    <text class="mb-6 block text-xl font-bold text-gray-800">快速操作</text>

    <view class="grid grid-cols-3 gap-3">
      <!-- 立即锁屏 -->
      <button
        class="
          flex flex-col items-center gap-2 rounded-xl bg-gradient-to-br
          from-red-500 to-red-600 p-4 transition-opacity
          active:opacity-90
        "
        @tap="lockScreen"
      >
        <text class="text-2xl">🔒</text>
        <text class="text-center text-sm font-medium text-white">立即锁屏</text>
      </button>

      <!-- 立即关机 -->
      <button
        class="
          flex flex-col items-center gap-2 rounded-xl bg-gradient-to-br
          from-orange-500 to-orange-600 p-4 transition-opacity
          active:opacity-90
        "
        @tap="shutdown"
      >
        <text class="text-2xl">⚠</text>
        <text class="text-center text-sm font-medium text-white">立即关机</text>
      </button>

      <!-- 解除锁定 -->
      <button
        class="
          flex flex-col items-center gap-2 rounded-xl bg-gradient-to-br
          from-emerald-500 to-teal-600 p-4 transition-opacity
          active:opacity-90
        "
        @tap="resetLockState"
      >
        <text class="text-2xl">🔓</text>
        <text class="text-center text-sm font-medium text-white">解除锁定</text>
      </button>
    </view>
  </view>
</template>

<style lang="scss" scoped>
</style>
