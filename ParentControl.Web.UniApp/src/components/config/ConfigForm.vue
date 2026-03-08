<script setup lang="ts">
import { useDeviceControl } from '@/composables/useDeviceControl'
import { useAppStore } from '@/stores/app'

const appStore = useAppStore()
const { saveConfig } = useDeviceControl()

function handleMaxDailyMinutesChange(e: any) {
  appStore.updateConfig({ maxDailyMinutes: Number.parseInt(e.detail.value) || 120 })
}

function handleMonitorIntervalChange(e: any) {
  appStore.updateConfig({ monitorIntervalSeconds: Number.parseInt(e.detail.value) || 5 })
}

function handleActionOnLimitChange(e: any) {
  appStore.updateConfig({ actionOnTimeLimit: Number.parseInt(e.detail.value) || 0 })
}

function handleEnableDailyLimitChange(e: any) {
  appStore.updateConfig({ enableDailyLimit: e.detail.value })
}
</script>

<template>
  <view class="rounded-2xl bg-white p-6 shadow-lg">
    <text class="mb-6 block text-xl font-bold text-gray-800">配置管理</text>

    <view class="space-y-5">
      <!-- 每日时长限制 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">每日时长限制</text>
        <view class="flex items-center gap-3">
          <input
            type="number"
            :value="appStore.appConfig.maxDailyMinutes"
            @input="handleMaxDailyMinutesChange"
          >
          <text class="whitespace-nowrap text-sm text-gray-500">分钟</text>
        </view>
      </view>

      <!-- 启用每日时长限制 -->
      <view class="flex items-center justify-between py-2">
        <text class="text-sm font-medium text-gray-700">启用每日时长限制</text>
        <switch
          :checked="appStore.appConfig.enableDailyLimit"
          color="#667eea"
          @change="handleEnableDailyLimitChange"
        />
      </view>

      <!-- 监控间隔 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">监控间隔</text>
        <view class="flex items-center gap-3">
          <input
            type="number"
            :value="appStore.appConfig.monitorIntervalSeconds"
            @input="handleMonitorIntervalChange"
          >
          <text class="whitespace-nowrap text-sm text-gray-500">秒</text>
        </view>
      </view>

      <!-- 超时动作 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">超时动作</text>
        <picker
          mode="selector"
          :range="['锁定屏幕', '关闭电脑']"
          :value="appStore.appConfig.actionOnTimeLimit"
          @change="handleActionOnLimitChange"
        >
          <view
            class="
              flex items-center justify-between rounded-lg border-2
              border-gray-200 bg-white px-4 py-3
            "
          >
            <text class="text-gray-800">
              {{ appStore.appConfig.actionOnTimeLimit === 0 ? '锁定屏幕' : '关闭电脑' }}
            </text>
            <text class="text-gray-400">▼</text>
          </view>
        </picker>
      </view>

      <!-- 保存按钮 -->
      <button
        class="
          mt-4 w-full rounded-xl bg-gradient-to-r from-indigo-500 to-purple-600
          py-4 font-semibold text-white transition-opacity
          active:opacity-90
        "
        @tap="saveConfig"
      >
        保存配置
      </button>
    </view>
  </view>
</template>

<style lang="scss" scoped>
input {
  -webkit-appearance: none;
}
</style>
