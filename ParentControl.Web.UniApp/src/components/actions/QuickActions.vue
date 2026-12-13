<script setup lang="ts">
// 概览页的快速操作：四个大按钮，点一下就执行。
// 会弄丢东西的两个（关机、强制重启）图标用红色，另外两个用文字的颜色。
import { computed, ref } from 'vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import NativeTag from '@/components/ui/NativeTag'
import { useDeviceControl } from '@/composables/useDeviceControl'
import { useSelectedDevice } from '@/composables/useSelectedDevice'
import { DeviceCapability, deviceSupports } from '@/utils/deviceCapabilities'

const { lockScreen, shutdown, restart, resetLockState } = useDeviceControl()
const { selectedDevice } = useSelectedDevice()

// 旧版电脑端收到“解除锁定”这类指令会用默认值覆盖设置；对不认识的指令又回“已执行”。
// 所以这两个操作只在电脑端明确支持时才能发。
const supportsUnlock = computed(() =>
  deviceSupports(selectedDevice.value, DeviceCapability.TypedCommands))
const supportsRestart = computed(() =>
  deviceSupports(selectedDevice.value, DeviceCapability.Restart))

const busy = ref(false)

interface QuickAction {
  id: 'lock' | 'shutdown' | 'restart' | 'unlock'
  label: string
  hint: string
  // 图标名，对应 assets/icons/ui-<name>.svg
  icon: string
  // 会让电脑上没保存的内容丢失
  danger: boolean
  unsupported: boolean
  run: () => Promise<unknown>
}

const actions = computed<QuickAction[]>(() => [
  {
    id: 'lock',
    label: '立即锁屏',
    hint: '马上锁定电脑',
    icon: 'lock',
    danger: false,
    unsupported: false,
    run: lockScreen,
  },
  {
    id: 'shutdown',
    label: '立即关机',
    hint: '没保存的内容会丢',
    icon: 'power',
    danger: true,
    unsupported: false,
    run: shutdown,
  },
  {
    id: 'restart',
    label: '强制重启',
    hint: supportsRestart.value ? '不弹出阻止提示' : '需要先升级电脑端',
    icon: 'rotate-cw',
    danger: true,
    unsupported: !supportsRestart.value,
    run: restart,
  },
  {
    id: 'unlock',
    label: '解除锁定',
    hint: supportsUnlock.value ? '重新开始计时' : '需要先升级电脑端',
    icon: 'lock-open',
    danger: false,
    unsupported: !supportsUnlock.value,
    run: resetLockState,
  },
])

// 等电脑回应或等用户确认的这段时间里，其它的按钮先不响应，免得连点两下发出去两条指令
async function run(action: QuickAction) {
  if (busy.value) {
    return
  }

  if (action.unsupported) {
    uni.showToast({ title: '电脑端版本过低，请先升级电脑端客户端', icon: 'none', duration: 3000 })
    return
  }

  busy.value = true
  try {
    await action.run()
  }
  finally {
    busy.value = false
  }
}
</script>

<template>
  <view class="console-actions">
    <NativeTag
      v-for="action in actions"
      :key="action.id"
      tag="button"
      type="button"
      class="app-tile"
      :class="{ 'app-tile--danger': action.danger }"
      :aria-disabled="action.unsupported || undefined"
      @click="run(action)"
    >
      <AppIcon :name="action.icon" :size="24" />
      <view class="app-tile__label">
        {{ action.label }}
      </view>
      <view class="app-tile__hint" :class="action.unsupported ? 'muted' : ''">
        {{ action.hint }}
      </view>
    </NativeTag>
  </view>
</template>
