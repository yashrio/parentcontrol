<script setup lang="ts">
// 切换要管理的电脑。名字排成一行，点一下就切换；电脑多的时候这一行可以左右滑动。
import { computed, nextTick, ref, watch } from 'vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import NativeTag from '@/components/ui/NativeTag'
import { useDeviceStatusRefresh } from '@/composables/useDeviceStatusRefresh'
import { useAppStore } from '@/stores/app'

const appStore = useAppStore()
const deviceStatusRefresh = useDeviceStatusRefresh()

const refreshing = ref(false)
const chipsRef = ref<any>(null)

const selectedDeviceId = computed(() => appStore.selectedDeviceId)

const hasDevices = computed(() => appStore.onlineDevices.length > 0)

// 选中的电脑不在线时它不在在线列表里。还有别的电脑在线时把它补上（灰色），让用户看得到自己选的是哪一台
const chips = computed(() => {
  const list = appStore.onlineDevices.map(device => ({
    deviceId: device.deviceId,
    isOnline: device.isOnline,
    isLocked: device.isLocked,
  }))
  if (hasDevices.value && selectedDeviceId.value && !list.some(item => item.deviceId === selectedDeviceId.value)) {
    list.push({ deviceId: selectedDeviceId.value, isOnline: false, isLocked: false })
  }
  return list
})

// 电脑比较多、这一行需要滑动时，把选中的那台滚到看得见的位置
function revealSelectedChip() {
  // #ifdef H5
  const container = (chipsRef.value?.$el ?? chipsRef.value) as HTMLElement | null
  const chip = container?.querySelector?.('[aria-pressed="true"]') as HTMLElement | null
  chip?.scrollIntoView?.({ block: 'nearest', inline: 'center' })
  // #endif
}

watch([selectedDeviceId, () => chips.value.length], () => {
  nextTick(revealSelectedChip)
}, { immediate: true })

// 设置里有没保存的修改时，换一台电脑会丢掉这些修改，先问一下
function selectDevice(deviceId: string) {
  if (deviceId === selectedDeviceId.value) {
    return
  }

  if (appStore.unsavedSettingsChanges) {
    uni.showModal({
      title: '有未保存的修改',
      content: '换一台电脑会丢掉设置里还没保存的修改，是否继续？',
      confirmText: '丢弃并切换',
      success: (result) => {
        if (result.confirm) {
          appStore.setSelectedDevice(deviceId)
        }
      },
    })
    return
  }

  appStore.setSelectedDevice(deviceId)
}

async function refresh() {
  if (refreshing.value) {
    return
  }
  refreshing.value = true
  try {
    const devices = await deviceStatusRefresh.refreshAllDevices()
    if (devices.length === 0) {
      uni.showToast({ title: '没有在线的电脑', icon: 'none' })
    }
  }
  finally {
    refreshing.value = false
  }
}
</script>

<template>
  <view class="device-bar">
    <view v-if="hasDevices" ref="chipsRef" class="device-bar__chips">
      <view
        class="
          flex gap-2
          lg:flex-wrap lg:gap-2.5
        "
      >
        <NativeTag
          v-for="device in chips"
          :key="device.deviceId"
          tag="button"
          type="button"
          class="device-chip shrink-0"
          :class="device.deviceId === selectedDeviceId ? 'device-chip--on' : ''"
          :aria-pressed="device.deviceId === selectedDeviceId"
          @click="selectDevice(device.deviceId)"
        >
          <view
            class="device-chip__dot" :class="device.isOnline ? (device.deviceId === selectedDeviceId ? `
              bg-emerald-300
            ` : `bg-emerald-500`) : `bg-gray-400`"
          />
          <text class="whitespace-nowrap">{{ device.deviceId }}</text>
          <AppIcon
            v-if="device.isLocked"
            name="lock"
            :size="14"
            :class="device.deviceId === selectedDeviceId ? 'text-amber-300' : `
              text-amber-500
            `"
          />
        </NativeTag>
      </view>
    </view>

    <text v-else class="t-body muted flex-1">还没有在线的电脑</text>

    <NativeTag
      tag="button"
      type="button"
      class="icon-btn"
      :class="refreshing ? 'is-disabled' : ''"
      aria-label="刷新电脑列表"
      :disabled="refreshing"
      @click="refresh"
    >
      <AppIcon name="refresh-cw" :size="20" :class="refreshing ? 'animate-spin' : ''" />
    </NativeTag>
  </view>
</template>

<style lang="scss">
// 电脑的一行：左边是电脑的名字，右边是刷新
.device-bar {
  @apply flex items-center gap-2 lg:gap-3;
}

// 手机上这一行可以左右滑动，但不显示滚动条
.device-bar__chips {
  min-width: 0;
  overflow-x: auto;
  scrollbar-width: none;

  &::-webkit-scrollbar {
    display: none;
  }
}

@media (min-width: 1024px) {
  .device-bar__chips {
    overflow: visible;
  }
}

// 切换电脑的按钮：圆角胶囊，手机上 44 像素高
.device-chip {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  height: 44px;
  padding: 0 16px;
  border: 1px solid var(--line-strong);
  border-radius: 999px;
  background: #fff;
  color: var(--ink);
  font-size: var(--t-small);
  font-weight: 500;
  white-space: nowrap;
  cursor: pointer;
  transition:
    border-color var(--dur) var(--ease),
    background-color var(--dur) var(--ease);
}

.device-chip:hover {
  border-color: color-mix(in oklab, var(--ink) 35%, transparent);
}

.device-chip--on {
  border-color: var(--ink);
  background: var(--ink);
  color: var(--bg);
}

.device-chip__dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  flex: none;
}

@media (min-width: 1024px) {
  .device-chip {
    height: 40px;
  }
}
</style>
