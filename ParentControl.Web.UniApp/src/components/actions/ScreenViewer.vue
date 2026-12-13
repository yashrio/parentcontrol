<script setup lang="ts">
import UniPopup from '@dcloudio/uni-ui/lib/uni-popup/uni-popup.vue'
import { computed, onUnmounted, ref, watch } from 'vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppDialog from '@/components/ui/AppDialog.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import AppSwitch from '@/components/ui/AppSwitch.vue'
import NativeTag from '@/components/ui/NativeTag'
import { useSelectedDevice } from '@/composables/useSelectedDevice'
import { useWebSocket } from '@/services/websocket'
import { MessageType, RemoteActionType } from '@/types'
import { DeviceCapability, deviceSupports } from '@/utils/deviceCapabilities'

// “远程工具”里的一项：输入客户端管理员密码后，弹出这台电脑当前的屏幕画面。
const { selectedDevice, selectedDeviceId } = useSelectedDevice()
const ws = useWebSocket()

// 自动刷新间隔（毫秒）。电脑端每秒最多截一张，所以不能再快。
const AUTO_REFRESH_MS = 3000

// 开始查看是“带类型”的指令：旧版电脑端不支持，对它发这条指令会重置电脑上的设置
const isSupported = computed(() =>
  deviceSupports(selectedDevice.value, DeviceCapability.ScreenView))

const passwordDialogRef = ref<InstanceType<typeof AppDialog>>()
const viewerPopupRef = ref<InstanceType<typeof UniPopup>>()

const password = ref('')
const passwordError = ref('')
const authorizing = ref(false)

const viewing = ref(false)
const frame = ref('')
const frameText = ref('')
const notice = ref('')
const autoRefresh = ref(false)
let autoRefreshTimer: ReturnType<typeof setInterval> | null = null
let requesting = false

function openPasswordDialog() {
  if (!isSupported.value) {
    uni.showToast({
      title: '电脑端版本过低，请先升级电脑端客户端',
      icon: 'none',
      duration: 3000,
    })
    return
  }

  password.value = ''
  passwordError.value = ''
  passwordDialogRef.value?.open()
}

function onPasswordInput(event: Event) {
  password.value = (event.target as HTMLInputElement).value
}

// 开始查看：电脑端校验客户端管理员密码，通过后才允许截图
async function startViewing() {
  if (!password.value) {
    passwordError.value = '请输入客户端管理员密码'
    return
  }

  if (authorizing.value) {
    return
  }

  authorizing.value = true
  try {
    const result = await ws.sendCommandWithResult(
      selectedDeviceId.value,
      RemoteActionType.UpdateConfig,
      { type: 'startScreenView', currentPassword: password.value },
    )
    if (!result.success) {
      passwordError.value = result.message || '无法开始查看'
      return
    }

    password.value = ''
    passwordDialogRef.value?.close()
    viewing.value = true
    viewerPopupRef.value?.open()
    await refreshFrame()
  }
  finally {
    authorizing.value = false
  }
}

// 向电脑要一张当前画面
async function refreshFrame() {
  if (requesting || !selectedDeviceId.value) {
    return
  }

  requesting = true
  notice.value = ''
  try {
    const outcome = await ws.sendCommandAwaitingMessage(
      selectedDeviceId.value,
      RemoteActionType.CaptureScreen,
      MessageType.ScreenFrame,
    )
    if (outcome.kind === 'message') {
      const imageBase64 = outcome.message.ImageBase64 ?? outcome.message.imageBase64 ?? ''
      const width = outcome.message.Width ?? outcome.message.width ?? 0
      const height = outcome.message.Height ?? outcome.message.height ?? 0
      if (!imageBase64) {
        notice.value = '电脑端没有返回画面'
        return
      }
      frame.value = `data:image/jpeg;base64,${imageBase64}`
      frameText.value = `${width}×${height} · ${formatNow()}`
    }
    else if (outcome.result.timedOut || !outcome.result.success) {
      notice.value = outcome.result.message || '没有拿到画面'
    }
    else {
      // 电脑回了“已执行”却没有画面：多半是电脑端版本过旧
      notice.value = '电脑端没有返回画面，请把电脑端升级到最新版本'
    }
  }
  finally {
    requesting = false
  }
}

function formatNow() {
  const now = new Date()
  return `${String(now.getHours()).padStart(2, '0')}:${String(now.getMinutes()).padStart(2, '0')}:${String(now.getSeconds()).padStart(2, '0')}`
}

function toggleAutoRefresh() {
  autoRefresh.value = !autoRefresh.value
  if (autoRefreshTimer) {
    clearInterval(autoRefreshTimer)
    autoRefreshTimer = null
  }
  if (autoRefresh.value) {
    autoRefreshTimer = setInterval(() => {
      if (viewing.value) {
        refreshFrame()
      }
    }, AUTO_REFRESH_MS)
    refreshFrame()
  }
}

// 停止查看：立即取消电脑端的授权
function stopViewing() {
  if (autoRefreshTimer) {
    clearInterval(autoRefreshTimer)
    autoRefreshTimer = null
  }
  autoRefresh.value = false
  viewing.value = false
  frame.value = ''
  viewerPopupRef.value?.close()
  if (selectedDeviceId.value) {
    ws.sendCommandWithResult(
      selectedDeviceId.value,
      RemoteActionType.UpdateConfig,
      { type: 'stopScreenView' },
    )
  }
}

// 切换到其它电脑时结束当前查看
watch(selectedDeviceId, () => {
  if (viewing.value) {
    stopViewing()
  }
})

onUnmounted(() => {
  if (autoRefreshTimer) {
    clearInterval(autoRefreshTimer)
    autoRefreshTimer = null
  }
  if (viewing.value && selectedDeviceId.value) {
    ws.sendCommandWithResult(
      selectedDeviceId.value,
      RemoteActionType.UpdateConfig,
      { type: 'stopScreenView' },
    )
  }
})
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
        <AppIcon name="eye" :size="18" />
      </view>
      <view class="min-w-0 flex-1">
        <view class="t-body font-medium leading-snug">
          查看屏幕
        </view>
        <view v-if="isSupported" class="t-small muted mt-0.5">
          看这台电脑现在的画面。每次开始都要输入客户端管理员密码，电脑上没有任何提示。
        </view>
        <view v-else class="t-small mt-0.5 text-amber-700">
          电脑端版本过低，请先升级电脑端。
        </view>
      </view>
      <AppButton class="shrink-0" :disabled="!isSupported" @click="openPasswordDialog">
        {{ isSupported ? '查看屏幕' : '暂不可用' }}
      </AppButton>
    </view>

    <!-- 客户端管理员密码 -->
    <AppDialog
      ref="passwordDialogRef"
      title="查看屏幕"
      description="这一步由电脑端验证，要输入电脑上的客户端管理员密码。"
      confirm-text="开始查看"
      :busy="authorizing"
      @confirm="startViewing"
      @close="passwordDialogRef?.close()"
    >
      <view class="field">
        <label for="screen-view-password">客户端管理员密码</label>
        <NativeTag
          id="screen-view-password"
          tag="input"
          type="password"
          autocomplete="current-password"
          :value="password"
          :aria-invalid="passwordError ? 'true' : undefined"
          aria-describedby="screen-view-password-error"
          @input="onPasswordInput"
          @keydown.enter.prevent="startViewing"
        />
        <NativeTag
          v-if="passwordError" id="screen-view-password-error" tag="p" class="
            field__error
          "
        >
          {{ passwordError }}
        </NativeTag>
      </view>
    </AppDialog>

    <!-- 画面窗口 -->
    <UniPopup ref="viewerPopupRef" type="center" :is-mask-click="false" mask-background-color="rgba(13, 42, 28, 0.5)">
      <view class="app-dialog app-dialog--viewer">
        <view class="app-dialog__head">
          <view class="min-w-0">
            <NativeTag tag="h2" class="t-card app-dialog__title">
              当前屏幕画面
            </NativeTag>
            <view v-if="frameText" class="t-small muted mt-0.5 font-mono">
              {{ frameText }}
            </view>
          </view>
          <view class="flex shrink-0 flex-wrap items-center gap-2">
            <label class="flex cursor-pointer items-center gap-2">
              <AppSwitch :model-value="autoRefresh" label="每 3 秒刷新一次" @update:model-value="toggleAutoRefresh" />
              <text class="t-small">每 3 秒刷新</text>
            </label>
            <AppButton small @click="refreshFrame">
              <AppIcon name="refresh-cw" :size="16" />
              刷新
            </AppButton>
            <AppButton small class="text-red-600" @click="stopViewing">
              停止查看
            </AppButton>
          </view>
        </view>

        <view class="app-viewer__stage">
          <NativeTag v-if="frame" tag="img" class="app-viewer__frame" :src="frame" alt="电脑当前的屏幕画面" />
          <view v-else-if="notice" class="app-viewer__notice">
            {{ notice }}
          </view>
          <view v-else class="app-viewer__notice">
            正在获取画面…
          </view>
        </view>

        <view v-if="notice && frame" class="t-small px-5 py-2 text-amber-700">
          {{ notice }}
        </view>
      </view>
    </UniPopup>
  </view>
</template>
