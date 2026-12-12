<script setup lang="ts">
import type { InstalledAppInfo } from '@/types'
import UniPopup from '@dcloudio/uni-ui/lib/uni-popup/uni-popup.vue'
import { computed, ref } from 'vue'
import { useSelectedDevice } from '@/composables/useSelectedDevice'
import { useWebSocket } from '@/services/websocket'
import { RemoteActionType } from '@/types'

const { selectedDevice, selectedDeviceId } = useSelectedDevice()
const ws = useWebSocket()

const launchPopupRef = ref<InstanceType<typeof UniPopup>>()
const keyword = ref('')
const launchingId = ref('')

// 电脑端上报的应用列表。电脑端版本过旧时没有这个字段。
const isSupported = computed(() => Array.isArray(selectedDevice.value?.installedApps))
const apps = computed<InstalledAppInfo[]>(() => selectedDevice.value?.installedApps || [])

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
  keyword.value = ''
  launchPopupRef.value?.open()
}

function onKeywordInput(e: any) {
  keyword.value = e.detail.value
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
  <view class="rounded-2xl bg-white p-6 shadow-lg">
    <view class="flex items-center justify-between">
      <text class="text-xl font-bold text-gray-800">远程启动</text>
      <button
        class="
          rounded-lg bg-indigo-500 px-4 py-2 text-sm font-medium text-white
          transition-opacity
          active:opacity-80
        "
        :disabled="!isSupported || apps.length === 0"
        @tap="openLaunchList"
      >
        应用列表{{ apps.length ? ` (${apps.length})` : '' }}
      </button>
    </view>

    <text v-if="isSupported" class="mt-2 block text-xs text-gray-500">
      列表来自这台电脑的开始菜单。点击启动等同于在电脑上打开它；电脑锁屏时也会启动，解锁后可见。
    </text>
    <text v-else class="mt-2 block text-xs text-amber-600">
      电脑端客户端版本过低，拿不到应用列表，请升级电脑端后再使用。
    </text>

    <UniPopup ref="launchPopupRef" type="bottom">
      <view class="rounded-t-2xl bg-white p-4">
        <view class="mb-3 flex items-center justify-between">
          <text class="text-lg font-bold text-gray-800">选择要启动的应用</text>
          <view class="p-2" @tap="launchPopupRef?.close()">
            <text class="text-2xl text-gray-400">✕</text>
          </view>
        </view>

        <input
          type="text"
          :value="keyword"
          class="
            mb-3 rounded-lg border border-gray-300 px-3 py-2 text-sm
            text-gray-800
          "
          placeholder="搜索应用名称或分类"
          @input="onKeywordInput"
        >

        <scroll-view scroll-y class="max-h-[60vh]">
          <view
            v-if="filteredApps.length === 0" class="
              py-8 text-center text-sm text-gray-400
            "
          >
            <text>没有匹配的应用</text>
          </view>
          <view v-else class="space-y-2">
            <view
              v-for="app in filteredApps"
              :key="app.id"
              class="
                flex items-center justify-between rounded-xl bg-gray-50 px-3
                py-2
              "
            >
              <view class="min-w-0 flex-1 pr-2">
                <text class="block truncate text-sm font-medium text-gray-800">{{ app.name }}</text>
                <text
                  v-if="app.category" class="
                    block truncate text-xs text-gray-500
                  "
                >
                  {{ app.category }}
                </text>
              </view>
              <button
                class="
                  shrink-0 rounded-lg bg-indigo-500 px-3 py-1.5 text-xs
                  font-medium text-white transition-opacity
                  active:opacity-80
                "
                :disabled="launchingId !== ''"
                @tap="launchApp(app)"
              >
                {{ launchingId === app.id ? '启动中...' : '启动' }}
              </button>
            </view>
          </view>
        </scroll-view>
      </view>
    </UniPopup>
  </view>
</template>
