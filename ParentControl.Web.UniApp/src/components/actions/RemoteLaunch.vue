<script setup lang="ts">
import type { InstalledAppInfo } from '@/types'
import { computed, ref } from 'vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import AppLogoTile from '@/components/ui/AppLogoTile.vue'
import AppSheet from '@/components/ui/AppSheet.vue'
import NativeTag from '@/components/ui/NativeTag'
import { useSelectedDevice } from '@/composables/useSelectedDevice'
import { useWebSocket } from '@/services/websocket'
import { RemoteActionType } from '@/types'

// “远程工具”里的一项：左边说明，右边一个文字链；点它从下往上弹出电脑上的程序列表。
const { selectedDevice, selectedDeviceId } = useSelectedDevice()
const ws = useWebSocket()

const sheetRef = ref<InstanceType<typeof AppSheet>>()
const keyword = ref('')
const launchingId = ref('')

// 电脑端上报的程序列表。电脑端版本过旧时没有这个字段。
const isSupported = computed(() => Array.isArray(selectedDevice.value?.installedApps))
const apps = computed<InstalledAppInfo[]>(() => selectedDevice.value?.installedApps || [])
const canLaunch = computed(() => isSupported.value && apps.value.length > 0)

const filteredApps = computed(() => {
  const query = keyword.value.trim().toLowerCase()
  return apps.value
    .filter(app => !query
      || app.name.toLowerCase().includes(query)
      || (app.category || '').toLowerCase().includes(query))
    .sort((a, b) =>
      (a.category || '').localeCompare(b.category || '', 'zh-Hans-CN')
      || a.name.localeCompare(b.name, 'zh-Hans-CN'))
})

function openLaunchList() {
  if (!canLaunch.value) {
    return
  }
  keyword.value = ''
  sheetRef.value?.open()
}

function onKeywordInput(event: Event) {
  keyword.value = (event.target as HTMLInputElement).value
}

// 启动后等电脑回传结果。电脑端最多等 5 秒确认管理员权限提示，这里多留一些时间。
async function launchApp(app: InstalledAppInfo) {
  if (launchingId.value || !selectedDeviceId.value) {
    return
  }

  launchingId.value = app.id
  try {
    const result = await ws.sendCommandWithResult(
      selectedDeviceId.value,
      RemoteActionType.LaunchApp,
      { appId: app.id },
      15000,
    )
    if (result.message) {
      uni.showModal({
        title: result.success ? '远程启动' : '启动失败',
        content: result.message,
        showCancel: false,
      })
    }
  }
  finally {
    launchingId.value = ''
  }
}
</script>

<template>
  <view>
    <view
      class="
        flex flex-col items-start gap-3
        lg:flex-row lg:items-start lg:gap-3.5
      "
    >
      <view class="ic-tile ic-tile--32 ic-tile--glyph shrink-0" aria-hidden="true">
        <AppIcon name="rocket" :size="18" />
      </view>
      <view class="min-w-0 flex-1">
        <view class="t-body font-medium leading-snug">
          远程启动程序
        </view>
        <view v-if="isSupported" class="t-small muted mt-0.5">
          打开这台电脑开始菜单里的程序，电脑锁屏时也会启动。
        </view>
        <view v-else class="t-small mt-0.5 text-amber-700">
          电脑端版本过低，拿不到程序列表，请先升级电脑端。
        </view>
      </view>
      <AppButton class="shrink-0" :disabled="!canLaunch" @click="openLaunchList">
        {{ canLaunch ? `选择程序（${apps.length}）` : '暂不可用' }}
      </AppButton>
    </view>

    <AppSheet
      ref="sheetRef"
      title="选择要启动的程序"
      description="列表来自这台电脑的开始菜单，可以按名称或分类找。"
    >
      <view class="field">
        <NativeTag
          tag="input"
          type="search"
          :value="keyword"
          aria-label="按名称或分类找程序"
          placeholder="名称或分类"
          @input="onKeywordInput"
        />
      </view>

      <view
        v-if="filteredApps.length === 0" class="t-body muted py-10 text-center"
      >
        没有找到这样的程序
      </view>
      <view v-else class="ic-list mt-3">
        <view v-for="app in filteredApps" :key="app.id" class="ic-row">
          <AppLogoTile :name="app.name" :category="app.category" />
          <view class="ic-row__main">
            <view class="ic-row__title">
              {{ app.name }}
            </view>
            <view v-if="app.category" class="ic-row__meta">
              {{ app.category }}
            </view>
          </view>
          <view class="ic-row__end">
            <AppButton :disabled="launchingId !== ''" @click="launchApp(app)">
              {{ launchingId === app.id ? '启动中…' : '启动' }}
            </AppButton>
          </view>
        </view>
      </view>
    </AppSheet>
  </view>
</template>
