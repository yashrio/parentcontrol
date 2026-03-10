<script setup lang="ts">
import { ref } from 'vue'
import { useDeviceControl } from '@/composables/useDeviceControl'
import { useAppStore } from '@/stores/app'

const appStore = useAppStore()
const { saveConfig } = useDeviceControl()

// 编辑表单数据（与 appStore 分离，避免实时刷新覆盖）
const editForm = ref({
  maxDailyMinutes: 120,
  enableDailyLimit: true,
  monitorIntervalSeconds: 5,
  actionOnTimeLimit: 0,
  timeLimitActionDelaySeconds: 60,
})

// 进入编辑模式
function enterEditMode() {
  // 从当前配置复制数据到编辑表单
  editForm.value = {
    maxDailyMinutes: appStore.appConfig.maxDailyMinutes,
    enableDailyLimit: appStore.appConfig.enableDailyLimit,
    monitorIntervalSeconds: appStore.appConfig.monitorIntervalSeconds,
    actionOnTimeLimit: appStore.appConfig.actionOnTimeLimit,
    timeLimitActionDelaySeconds: appStore.appConfig.timeLimitActionDelaySeconds,
  }
  // 设置编辑状态，阻止实时刷新覆盖
  appStore.isConfigEditing = true
}

// 取消编辑
function cancelEdit() {
  appStore.isConfigEditing = false
}

// 保存配置
function handleSave() {
  // 将编辑表单数据同步到 appStore
  appStore.updateConfig({
    maxDailyMinutes: editForm.value.maxDailyMinutes,
    enableDailyLimit: editForm.value.enableDailyLimit,
    monitorIntervalSeconds: editForm.value.monitorIntervalSeconds,
    actionOnTimeLimit: editForm.value.actionOnTimeLimit,
    timeLimitActionDelaySeconds: editForm.value.timeLimitActionDelaySeconds,
  })
  // 保存到服务器
  saveConfig()
  // 退出编辑模式
  appStore.isConfigEditing = false
}

// 编辑状态下的输入处理
function handleMaxDailyMinutesChange(e: any) {
  editForm.value.maxDailyMinutes = Number.parseInt(e.detail.value) || 120
}

function handleMonitorIntervalChange(e: any) {
  editForm.value.monitorIntervalSeconds = Number.parseInt(e.detail.value) || 5
}

function handleActionOnLimitChange(e: any) {
  editForm.value.actionOnTimeLimit = Number.parseInt(e.detail.value) || 0
}

function handleEnableDailyLimitChange(e: any) {
  editForm.value.enableDailyLimit = e.detail.value
}

function handleActionDelayChange(e: any) {
  editForm.value.timeLimitActionDelaySeconds = Number.parseInt(e.detail.value) || 60
}

// 超时动作文本
const actionText = computed(() => {
  const action = appStore.isConfigEditing ? editForm.value.actionOnTimeLimit : appStore.appConfig.actionOnTimeLimit
  return action === 0 ? '锁定屏幕' : '关闭电脑'
})
</script>

<template>
  <view class="rounded-2xl bg-white p-6 shadow-lg">
    <view class="mb-6 flex items-center justify-between">
      <text class="text-xl font-bold text-gray-800">配置管理</text>
      <!-- 编辑/取消按钮 -->
      <button
        v-if="!appStore.isConfigEditing"
        class="rounded-lg bg-indigo-100 px-4 py-2 text-sm font-medium text-indigo-600 transition-opacity active:opacity-70"
        @tap="enterEditMode"
      >
        编辑
      </button>
      <button
        v-else
        class="rounded-lg bg-gray-100 px-4 py-2 text-sm font-medium text-gray-600 transition-opacity active:opacity-70"
        @tap="cancelEdit"
      >
        取消
      </button>
    </view>

    <view class="space-y-5">
      <!-- 每日时长限制 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">每日时长限制</text>
        <view class="flex items-center gap-3">
          <!-- 查看模式 -->
          <text v-if="!appStore.isConfigEditing" class="text-gray-800">
            {{ appStore.appConfig.maxDailyMinutes }} 分钟
          </text>
          <!-- 编辑模式 -->
          <input
            v-else
            type="number"
            :value="editForm.maxDailyMinutes"
            class="rounded-lg border border-gray-300 px-3 py-0"
            @input="handleMaxDailyMinutesChange"
          >
          <text v-if="appStore.isConfigEditing" class="whitespace-nowrap text-sm text-gray-500">分钟</text>
        </view>
      </view>

      <!-- 启用每日时长限制 -->
      <view class="flex items-center justify-between py-2">
        <text class="text-sm font-medium text-gray-700">启用每日时长限制</text>
        <!-- 查看模式 -->
        <text v-if="!appStore.isConfigEditing" class="text-gray-800">
          {{ appStore.appConfig.enableDailyLimit ? '是' : '否' }}
        </text>
        <!-- 编辑模式 -->
        <switch
          v-else
          :checked="editForm.enableDailyLimit"
          color="#667eea"
          @change="handleEnableDailyLimitChange"
        />
      </view>

      <!-- 监控间隔 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">监控间隔</text>
        <view class="flex items-center gap-3">
          <!-- 查看模式 -->
          <text v-if="!appStore.isConfigEditing" class="text-gray-800">
            {{ appStore.appConfig.monitorIntervalSeconds }} 秒
          </text>
          <!-- 编辑模式 -->
          <input
            v-else
            type="number"
            :value="editForm.monitorIntervalSeconds"
            class="rounded-lg border border-gray-300 px-3 py-0"
            @input="handleMonitorIntervalChange"
          >
          <text v-if="appStore.isConfigEditing" class="whitespace-nowrap text-sm text-gray-500">秒</text>
        </view>
      </view>

      <!-- 超时动作 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">超时动作</text>
        <!-- 查看模式 -->
        <text v-if="!appStore.isConfigEditing" class="text-gray-800">
          {{ appStore.appConfig.actionOnTimeLimit === 0 ? '锁定屏幕' : '关闭电脑' }}
        </text>
        <!-- 编辑模式 -->
        <picker
          v-else
          mode="selector"
          :range="['锁定屏幕', '关闭电脑']"
          :value="editForm.actionOnTimeLimit"
          @change="handleActionOnLimitChange"
        >
          <view
            class="
              flex items-center justify-between rounded-lg border-2
              border-gray-200 bg-white px-4 py-3
            "
          >
            <text class="text-gray-800">{{ actionText }}</text>
            <text class="text-gray-400">▼</text>
          </view>
        </picker>
      </view>

      <!-- 执行倒计时 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">执行倒计时（秒）</text>
        <view class="flex items-center gap-3">
          <!-- 查看模式 -->
          <text v-if="!appStore.isConfigEditing" class="text-gray-800">
            {{ appStore.appConfig.timeLimitActionDelaySeconds }} 秒
            <text class="text-xs text-gray-500">
              ({{ appStore.appConfig.timeLimitActionDelaySeconds === 0 ? '立即执行' : '超时后弹窗倒计时' }})
            </text>
          </text>
          <!-- 编辑模式 -->
          <input
            v-else
            type="number"
            :value="editForm.timeLimitActionDelaySeconds"
            class="rounded-lg border border-gray-300 px-3 py-0"
            @input="handleActionDelayChange"
          >
          <text v-if="appStore.isConfigEditing" class="whitespace-nowrap text-sm text-gray-500">秒（0表示立即执行）</text>
        </view>
      </view>

      <!-- 保存按钮（仅编辑模式显示） -->
      <button
        v-if="appStore.isConfigEditing"
        class="
          mt-4 w-full rounded-xl bg-gradient-to-r from-indigo-500 to-purple-600
          py-4 font-semibold text-white transition-opacity
          active:opacity-90
        "
        @tap="handleSave"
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
