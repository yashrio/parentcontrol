<script setup lang="ts">
// 概览页上的四个数字：今日使用、剩余时间、当前场景、客户端版本。
// 是真正的一组定义列表（dl）：每个数字上面是名字，下面是一句说明。
import { computed } from 'vue'
import AppButton from '@/components/ui/AppButton.vue'
import NativeTag from '@/components/ui/NativeTag'
import { useScenarioManager } from '@/composables/useScenarioManager'
import { useSelectedDevice } from '@/composables/useSelectedDevice'

// 后两个数字下面各有一个去向：场景页、设置页
const emit = defineEmits<{
  (e: 'navigate', tab: 'scenarios' | 'settings'): void
}>()

const { selectedDevice } = useSelectedDevice()
const { activeScenario } = useScenarioManager()

// 电脑端用很大的数表示不限制
const UNLIMITED_SECONDS = 2147483647

function toMinutes(seconds: number | undefined) {
  if (seconds === undefined || seconds >= UNLIMITED_SECONDS) {
    return '不限'
  }
  return String(Math.floor(seconds / 60))
}

const device = selectedDevice
const usage = computed(() => toMinutes(device.value?.usageSeconds))
const remaining = computed(() => toMinutes(device.value?.remainingSeconds))
const isLocked = computed(() => device.value?.isLocked ?? false)
const dailyLimited = computed(() => device.value?.enableDailyLimit ?? false)

const usageRatio = computed(() => {
  const current = device.value
  if (!current || !current.maxDailyMinutes) {
    return 0
  }
  return current.usageSeconds / (current.maxDailyMinutes * 60)
})
const usagePercent = computed(() => `${Math.min(100, Math.round(usageRatio.value * 100))}%`)
const overtime = computed(() => dailyLimited.value && usageRatio.value >= 1)

const timeoutActionText = computed(() =>
  device.value?.actionOnTimeLimit === 1 ? '关闭电脑' : '锁定屏幕')

const scenarioName = computed(() => activeScenario.value?.name || '默认配置')
const scenarioNote = computed(() =>
  activeScenario.value ? `每天 ${activeScenario.value.maxDailyMinutes} 分钟` : '没有启用场景')

const pendingUpdateVersion = computed(() => device.value?.pendingUpdateVersion || '')
const updateError = computed(() => device.value?.lastUpdateError || '')
</script>

<template>
  <NativeTag tag="dl" class="console-stats">
    <!-- 今日使用 -->
    <NativeTag tag="div" class="console-stat">
      <NativeTag tag="dt" class="console-stat__label">
        今日使用
      </NativeTag>
      <NativeTag tag="dd" class="console-stat__value">
        <text class="t-stat">{{ usage }}</text>
        <text v-if="usage !== '不限'" class="console-stat__unit">分钟</text>
      </NativeTag>
      <NativeTag
        v-if="dailyLimited" tag="p" class="console-stat__note" :class="overtime ? `
          text-red-600
        ` : `muted`"
      >
        <view class="console-stat__bar" aria-hidden="true">
          <view
            class="console-stat__fill" :class="overtime ? 'bg-red-500' : `
              bg-action
            `" :style="{ width: usagePercent }"
          />
        </view>
        每日 {{ device?.maxDailyMinutes }} 分钟{{ overtime ? '，已超时' : '' }}
      </NativeTag>
      <NativeTag v-else tag="p" class="console-stat__note muted">
        未限制每日时长
      </NativeTag>
    </NativeTag>

    <!-- 剩余时间 -->
    <NativeTag tag="div" class="console-stat">
      <NativeTag tag="dt" class="console-stat__label">
        剩余时间
      </NativeTag>
      <NativeTag
        tag="dd" class="console-stat__value" :class="isLocked ? `text-red-600` : ''"
      >
        <text class="t-stat">{{ remaining }}</text>
        <text v-if="remaining !== '不限'" class="console-stat__unit">分钟</text>
      </NativeTag>
      <NativeTag
        tag="p" class="console-stat__note" :class="isLocked ? `text-red-600` : `
          muted
        `"
      >
        {{ isLocked ? '电脑已锁定' : `超时后${timeoutActionText}` }}
      </NativeTag>
    </NativeTag>

    <!-- 当前场景 -->
    <NativeTag tag="div" class="console-stat">
      <NativeTag tag="dt" class="console-stat__label">
        当前场景
      </NativeTag>
      <NativeTag tag="dd" class="console-stat__value console-stat__value--text">
        {{ scenarioName }}
      </NativeTag>
      <NativeTag tag="p" class="console-stat__note muted">
        {{ scenarioNote }}
      </NativeTag>
    </NativeTag>

    <!-- 客户端版本 -->
    <NativeTag tag="div" class="console-stat">
      <NativeTag tag="dt" class="console-stat__label">
        客户端版本
      </NativeTag>
      <NativeTag tag="dd" class="console-stat__value console-stat__value--text">
        {{ device?.version || '-' }}
      </NativeTag>
      <NativeTag tag="p" class="console-stat__note">
        <AppButton
          small :class="pendingUpdateVersion || updateError ? `text-amber-700` : `
            muted
          `" @click="emit('navigate', 'settings')"
        >
          {{ pendingUpdateVersion ? `新版本 ${pendingUpdateVersion} 已下载` : (updateError ? '自动更新失败' : '已是最新') }}
        </AppButton>
      </NativeTag>
    </NativeTag>
  </NativeTag>
</template>
