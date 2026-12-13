<script setup lang="ts">
import type { AppUsageInfo } from '@/types'
import { computed, ref } from 'vue'
import AppLogoTile from '@/components/ui/AppLogoTile.vue'
import AppSheet from '@/components/ui/AppSheet.vue'
import NativeTag from '@/components/ui/NativeTag'
import { useAppStore } from '@/stores/app'

// 从这台电脑今天的使用记录里挑一个程序加进禁用列表。设置页和场景页共用。
const emit = defineEmits<{
  (e: 'select', usage: AppUsageInfo): void
}>()

const appStore = useAppStore()
const sheetRef = ref<InstanceType<typeof AppSheet>>()

const appUsages = computed(() => appStore.deviceStatus?.appUsages || [])

function open() {
  sheetRef.value?.open()
}

function close() {
  sheetRef.value?.close()
}

function pick(usage: AppUsageInfo) {
  close()
  emit('select', usage)
}

defineExpose({ open, close })
</script>

<template>
  <AppSheet
    ref="sheetRef"
    title="从使用记录添加"
    description="这台电脑今天用过的程序，点一个就加进禁用列表。"
  >
    <view v-if="!appUsages.length" class="t-body muted py-8 text-center">
      今天还没有使用记录，可以改用“手动添加”
    </view>
    <view v-else class="ic-list">
      <NativeTag
        v-for="(usage, idx) in appUsages"
        :key="`${usage.processName}-${idx}`"
        tag="button"
        type="button"
        class="ic-row w-full cursor-pointer text-left"
        @click="pick(usage)"
      >
        <AppLogoTile :name="usage.appName" :process-name="usage.processName" />
        <view class="ic-row__main">
          <view class="ic-row__title">
            {{ usage.appName }}
          </view>
          <view class="ic-row__meta font-mono">
            {{ usage.processName }}
          </view>
        </view>
        <view class="t-small muted">
          添加
        </view>
      </NativeTag>
    </view>
  </AppSheet>
</template>
