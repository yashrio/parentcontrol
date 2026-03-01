<script setup lang="ts">
import { useAppStore } from '@/stores/app'
import { useDeviceControl } from '@/composables/useDeviceControl'

const appStore = useAppStore()
const { saveConfig } = useDeviceControl()

const handleMaxDailyMinutesChange = (e: any) => {
  appStore.updateConfig({ maxDailyMinutes: parseInt(e.detail.value) || 120 })
}

const handleMonitorIntervalChange = (e: any) => {
  appStore.updateConfig({ monitorIntervalSeconds: parseInt(e.detail.value) || 5 })
}

const handleActionOnLimitChange = (e: any) => {
  appStore.updateConfig({ actionOnTimeLimit: parseInt(e.detail.value) || 0 })
}

const handleEnableDailyLimitChange = (e: any) => {
  appStore.updateConfig({ enableDailyLimit: e.detail.value })
}
</script>

<template>
  <view class="bg-white rounded-2xl p-6 shadow-lg">
    <text class="text-xl font-bold text-gray-800 mb-6 block">配置管理</text>

    <view class="space-y-5">
      <!-- 每日时长限制 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">每日时长限制</text>
        <view class="flex items-center gap-3">
          <input
            class="flex-1 px-4 py-3 border-2 border-gray-200 rounded-lg text-gray-800 focus:border-indigo-500 focus:outline-none"
            type="number"
            :value="appStore.appConfig.maxDailyMinutes"
            @input="handleMaxDailyMinutesChange"
          />
          <text class="text-sm text-gray-500 whitespace-nowrap">分钟</text>
        </view>
      </view>

      <!-- 启用每日时长限制 -->
      <view class="flex items-center justify-between py-2">
        <text class="text-sm font-medium text-gray-700">启用每日时长限制</text>
        <switch
          :checked="appStore.appConfig.enableDailyLimit"
          @change="handleEnableDailyLimitChange"
          color="#667eea"
        />
      </view>

      <!-- 监控间隔 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">监控间隔</text>
        <view class="flex items-center gap-3">
          <input
            class="flex-1 px-4 py-3 border-2 border-gray-200 rounded-lg text-gray-800 focus:border-indigo-500 focus:outline-none"
            type="number"
            :value="appStore.appConfig.monitorIntervalSeconds"
            @input="handleMonitorIntervalChange"
          />
          <text class="text-sm text-gray-500 whitespace-nowrap">秒</text>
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
          <view class="flex items-center justify-between px-4 py-3 border-2 border-gray-200 rounded-lg bg-white">
            <text class="text-gray-800">
              {{ appStore.appConfig.actionOnTimeLimit === 0 ? '锁定屏幕' : '关闭电脑' }}
            </text>
            <text class="text-gray-400">▼</text>
          </view>
        </picker>
      </view>

      <!-- 保存按钮 -->
      <button 
        class="w-full py-4 bg-gradient-to-r from-indigo-500 to-purple-600 text-white font-semibold rounded-xl active:opacity-90 transition-opacity mt-4"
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
