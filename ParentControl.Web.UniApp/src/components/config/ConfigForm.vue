<script setup lang="ts">
import type { AppConfig, AppUsageInfo, BlockedAppInfo, ScheduledShutdownTime, TimeSlot } from '@/types'
import { computed, onUnmounted, ref, watch } from 'vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppDialog from '@/components/ui/AppDialog.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import AppLogoTile from '@/components/ui/AppLogoTile.vue'
import AppSegmented from '@/components/ui/AppSegmented.vue'
import AppSwitchRow from '@/components/ui/AppSwitchRow.vue'
import AppTimeField from '@/components/ui/AppTimeField.vue'
import AppUsagePicker from '@/components/ui/AppUsagePicker.vue'
import AppWeekDayPicker from '@/components/ui/AppWeekDayPicker.vue'
import NativeTag from '@/components/ui/NativeTag'
import NumberField from '@/components/ui/NumberField.vue'
import PageHeader from '@/components/ui/PageHeader.vue'
import PanelCard from '@/components/ui/PanelCard.vue'
import TimeSlotDialog from '@/components/ui/TimeSlotDialog.vue'
import { useDeviceControl } from '@/composables/useDeviceControl'
import { useResponsive } from '@/composables/useResponsive'
import { useScenarioManager } from '@/composables/useScenarioManager'
import { useSelectedDevice } from '@/composables/useSelectedDevice'
import { useAppStore } from '@/stores/app'
import { RemoteActionType } from '@/types'
import { DeviceCapability, deviceSupports } from '@/utils/deviceCapabilities'
import { clampNumber, normalizeProcessName, normalizeUpdateChannel, SETTINGS_LIMITS } from '@/utils/settingsLimits'

// 设置页：这台电脑的默认规则。表单随时可以改，有改动时底部出现“保存”，电脑确认后才生效。
const appStore = useAppStore()
const { saveConfig, checkUpdate, changePassword } = useDeviceControl()
const { activeScenario } = useScenarioManager()
const { selectedDevice } = useSelectedDevice()
const { keyboardOpen } = useResponsive()

// 旧版电脑端不支持“检查更新”“修改密码”这类指令，对它发这些指令会重置电脑上的设置
const supportsTypedCommands = computed(() =>
  deviceSupports(selectedDevice.value, DeviceCapability.TypedCommands))

const weekDays = ['日', '一', '二', '三', '四', '五', '六']
const limits = SETTINGS_LIMITS

// 输入框里现在的文字
function valueOf(event: Event) {
  return (event.target as HTMLInputElement).value
}

// ============ 表单数据 ============
// 数字输入框在输入过程中允许先空着
type NumberInput = number | ''

type NumberKey
  = 'maxDailyMinutes'
    | 'monitorIntervalSeconds'
    | 'timeLimitWarningSeconds'
    | 'timeLimitActionDelaySeconds'
    | 'idleTimeoutSeconds'
    | 'scheduledShutdownGraceSeconds'
    | 'updateCheckIntervalMinutes'

const numberKeys: NumberKey[] = [
  'maxDailyMinutes',
  'monitorIntervalSeconds',
  'timeLimitWarningSeconds',
  'timeLimitActionDelaySeconds',
  'idleTimeoutSeconds',
  'scheduledShutdownGraceSeconds',
  'updateCheckIntervalMinutes',
]

interface SettingsForm {
  maxDailyMinutes: NumberInput
  enableDailyLimit: boolean
  enableTimeSlotLimit: boolean
  allowedTimeSlots: TimeSlot[]
  blockedApps: BlockedAppInfo[]
  enableAppBlocking: boolean
  monitorIntervalSeconds: NumberInput
  actionOnTimeLimit: RemoteActionType
  timeLimitWarningSeconds: NumberInput
  timeLimitActionDelaySeconds: NumberInput
  idleTimeoutSeconds: NumberInput
  enableScheduledShutdown: boolean
  scheduledShutdowns: ScheduledShutdownTime[]
  scheduledShutdownGraceSeconds: NumberInput
  autoCheckUpdate: boolean
  updateCheckIntervalMinutes: NumberInput
  updateChannel: 'stable' | 'beta'
}

function clampTo(key: NumberKey, value: unknown): number {
  const limit = SETTINGS_LIMITS[key]
  return clampNumber(value, limit.min, limit.max, limit.default)
}

// 表单内容和电脑上报的配置分开存放，电脑不断上报新状态时不会冲掉正在填写的内容
function formFromConfig(config: AppConfig): SettingsForm {
  return {
    maxDailyMinutes: clampTo('maxDailyMinutes', config.maxDailyMinutes),
    enableDailyLimit: config.enableDailyLimit,
    enableTimeSlotLimit: config.enableTimeSlotLimit,
    allowedTimeSlots: JSON.parse(JSON.stringify(config.allowedTimeSlots || [])),
    blockedApps: JSON.parse(JSON.stringify(config.blockedApps || [])),
    enableAppBlocking: config.enableAppBlocking,
    monitorIntervalSeconds: clampTo('monitorIntervalSeconds', config.monitorIntervalSeconds),
    actionOnTimeLimit: config.actionOnTimeLimit,
    timeLimitWarningSeconds: clampTo('timeLimitWarningSeconds', config.timeLimitWarningSeconds),
    timeLimitActionDelaySeconds: clampTo('timeLimitActionDelaySeconds', config.timeLimitActionDelaySeconds),
    idleTimeoutSeconds: clampTo('idleTimeoutSeconds', config.idleTimeoutSeconds),
    enableScheduledShutdown: config.enableScheduledShutdown,
    scheduledShutdowns: JSON.parse(JSON.stringify(config.scheduledShutdowns || [])),
    scheduledShutdownGraceSeconds: clampTo('scheduledShutdownGraceSeconds', config.scheduledShutdownGraceSeconds),
    autoCheckUpdate: config.autoCheckUpdate ?? true,
    updateCheckIntervalMinutes: clampTo('updateCheckIntervalMinutes', config.updateCheckIntervalMinutes),
    updateChannel: normalizeUpdateChannel(config.updateChannel),
  }
}

const editForm = ref<SettingsForm>(formFromConfig(appStore.appConfig))
// 保存那一刻的内容。表单和它不一样，就说明有没保存的修改
const baseline = ref(JSON.stringify(editForm.value))
const saving = ref(false)

const isDirty = computed(() => JSON.stringify(editForm.value) !== baseline.value)

function resetForm() {
  editForm.value = formFromConfig(appStore.appConfig)
  baseline.value = JSON.stringify(editForm.value)
}

// 电脑上报了新的配置：没有未保存的修改时跟着更新，有修改时保留用户填的内容
watch(() => appStore.appConfig, () => {
  if (!isDirty.value) {
    resetForm()
  }
})

// 换了一台电脑：换成那台电脑的配置
watch(() => appStore.selectedDeviceId, () => {
  resetForm()
})

// 让切换电脑的地方知道这里有没保存的修改
watch(isDirty, (dirty) => {
  appStore.unsavedSettingsChanges = dirty
}, { immediate: true })

onUnmounted(() => {
  appStore.unsavedSettingsChanges = false
})

function discardChanges() {
  resetForm()
}

// 保存配置。电脑确认成功后才算保存完；失败时保留已经填的内容。
async function handleSave() {
  if (saving.value) {
    return
  }

  // 输入框失焦时已经按范围修正过；这里再统一修正一次，防止填完直接点保存
  const normalized = { ...editForm.value }
  for (const key of numberKeys) {
    normalized[key] = clampTo(key, normalized[key])
  }
  normalized.updateChannel = normalizeUpdateChannel(normalized.updateChannel)
  editForm.value = normalized

  appStore.updateConfig({
    maxDailyMinutes: normalized.maxDailyMinutes as number,
    enableDailyLimit: normalized.enableDailyLimit,
    enableTimeSlotLimit: normalized.enableTimeSlotLimit,
    allowedTimeSlots: normalized.allowedTimeSlots,
    timeSlotsCount: normalized.allowedTimeSlots.length,
    enableAppBlocking: normalized.enableAppBlocking,
    blockedApps: normalized.blockedApps,
    blockedAppsCount: normalized.blockedApps.filter(a => a.isEnabled).length,
    monitorIntervalSeconds: normalized.monitorIntervalSeconds as number,
    actionOnTimeLimit: normalized.actionOnTimeLimit,
    timeLimitWarningSeconds: normalized.timeLimitWarningSeconds as number,
    timeLimitActionDelaySeconds: normalized.timeLimitActionDelaySeconds as number,
    idleTimeoutSeconds: normalized.idleTimeoutSeconds as number,
    enableScheduledShutdown: normalized.enableScheduledShutdown,
    scheduledShutdowns: normalized.scheduledShutdowns,
    scheduledShutdownCount: normalized.scheduledShutdowns.length,
    scheduledShutdownGraceSeconds: normalized.scheduledShutdownGraceSeconds as number,
    autoCheckUpdate: normalized.autoCheckUpdate,
    updateCheckIntervalMinutes: normalized.updateCheckIntervalMinutes as number,
    updateChannel: normalized.updateChannel,
  })

  saving.value = true
  let saved = false
  try {
    const result = await saveConfig()
    saved = Boolean(result?.success)
  }
  finally {
    saving.value = false
  }

  if (saved) {
    baseline.value = JSON.stringify(editForm.value)
  }
}

// ============ 允许使用时段 ============
const timeSlotDialogRef = ref<InstanceType<typeof TimeSlotDialog>>()
const editingTimeSlotIndex = ref(-1)

function openAddTimeSlot() {
  editingTimeSlotIndex.value = -1
  timeSlotDialogRef.value?.open()
}

function openEditTimeSlot(index: number) {
  const slot = editForm.value.allowedTimeSlots[index]
  if (slot) {
    editingTimeSlotIndex.value = index
    timeSlotDialogRef.value?.open(slot)
  }
}

function onTimeSlotSave(slot: TimeSlot) {
  if (editingTimeSlotIndex.value >= 0) {
    editForm.value.allowedTimeSlots[editingTimeSlotIndex.value] = slot
  }
  else {
    editForm.value.allowedTimeSlots.push(slot)
  }
}

function deleteTimeSlot(index: number) {
  uni.showModal({
    title: '确认删除',
    content: '删除该时段？',
    confirmColor: '#dc2626',
    success: (res) => {
      if (res.confirm) {
        editForm.value.allowedTimeSlots.splice(index, 1)
      }
    },
  })
}

function formatDaysOfWeek(days: number[]) {
  if (!days || days.length === 7) {
    return '每天'
  }
  if (days.length === 0) {
    return '无'
  }
  return days.map(d => weekDays[d]).join('、')
}

// ============ 禁用程序 ============
const editingBlockedApp = ref<Partial<BlockedAppInfo>>({
  name: '',
  processName: '',
  executablePath: '',
  isEnabled: true,
  blockCount: 0,
})
const editingBlockedAppIndex = ref(-1)
const blockedAppDialogRef = ref<InstanceType<typeof AppDialog>>()
const appUsagePickerRef = ref<InstanceType<typeof AppUsagePicker>>()

function openAddBlockedApp() {
  editingBlockedApp.value = {
    name: '',
    processName: '',
    executablePath: '',
    isEnabled: true,
    blockCount: 0,
  }
  editingBlockedAppIndex.value = -1
  blockedAppDialogRef.value?.open()
}

function selectAppFromUsage(usage: AppUsageInfo) {
  const processName = normalizeProcessName(usage.processName)
  editingBlockedApp.value = {
    name: usage.appName || processName,
    processName,
    executablePath: usage.executablePath || '',
    isEnabled: true,
    blockCount: 0,
  }
  editingBlockedAppIndex.value = -1
  blockedAppDialogRef.value?.open()
}

function openEditBlockedApp(index: number) {
  const app = editForm.value.blockedApps[index]
  if (app) {
    editingBlockedApp.value = JSON.parse(JSON.stringify(app))
    editingBlockedAppIndex.value = index
    blockedAppDialogRef.value?.open()
  }
}

function deleteBlockedApp(index: number) {
  uni.showModal({
    title: '确认删除',
    content: '删除该禁用程序？',
    confirmColor: '#dc2626',
    success: (res) => {
      if (res.confirm) {
        editForm.value.blockedApps.splice(index, 1)
      }
    },
  })
}

function saveBlockedApp() {
  const processName = normalizeProcessName(editingBlockedApp.value.processName)
  const name = editingBlockedApp.value.name?.trim() || processName
  if (!processName) {
    uni.showToast({ title: '请填写进程名', icon: 'none' })
    return
  }

  const app: BlockedAppInfo = {
    name,
    processName,
    executablePath: editingBlockedApp.value.executablePath?.trim() || undefined,
    isEnabled: editingBlockedApp.value.isEnabled ?? true,
    blockCount: editingBlockedApp.value.blockCount ?? 0,
  }

  if (editingBlockedAppIndex.value >= 0) {
    editForm.value.blockedApps[editingBlockedAppIndex.value] = app
  }
  else {
    editForm.value.blockedApps.push(app)
  }
  blockedAppDialogRef.value?.close()
}

// ============ 定时关机 ============
const editingShutdown = ref<Partial<ScheduledShutdownTime>>({
  time: '22:00',
  daysOfWeek: [1, 2, 3, 4, 5],
  isEnabled: true,
  description: '',
})
const editingShutdownIndex = ref(-1)
const shutdownDialogRef = ref<InstanceType<typeof AppDialog>>()

function openAddShutdown() {
  editingShutdown.value = {
    time: '22:00',
    daysOfWeek: [1, 2, 3, 4, 5],
    isEnabled: true,
    description: '',
  }
  editingShutdownIndex.value = -1
  shutdownDialogRef.value?.open()
}

function openEditShutdown(index: number) {
  const item = editForm.value.scheduledShutdowns[index]
  if (item) {
    editingShutdown.value = JSON.parse(JSON.stringify(item))
    editingShutdownIndex.value = index
    shutdownDialogRef.value?.open()
  }
}

function deleteShutdown(index: number) {
  uni.showModal({
    title: '确认删除',
    content: '删除该定时关机？',
    confirmColor: '#dc2626',
    success: (res) => {
      if (res.confirm) {
        editForm.value.scheduledShutdowns.splice(index, 1)
      }
    },
  })
}

function saveShutdown() {
  const days = editingShutdown.value.daysOfWeek || []
  if (days.length === 0) {
    uni.showToast({ title: '请至少选择一天', icon: 'none' })
    return
  }

  const item: ScheduledShutdownTime = {
    time: editingShutdown.value.time || '22:00',
    daysOfWeek: [...days].sort(),
    isEnabled: editingShutdown.value.isEnabled ?? true,
    description: editingShutdown.value.description?.trim() || '',
  }

  if (editingShutdownIndex.value >= 0) {
    editForm.value.scheduledShutdowns[editingShutdownIndex.value] = item
  }
  else {
    editForm.value.scheduledShutdowns.push(item)
  }
  shutdownDialogRef.value?.close()
}

// ============ 更新设置 ============
const actionOptions = [
  { label: '锁定屏幕', value: RemoteActionType.LockScreen },
  { label: '关闭电脑', value: RemoteActionType.Shutdown },
]
const channelOptions = [
  { label: '稳定版', value: 'stable' },
  { label: '测试版', value: 'beta' },
]

function onActionChange(value: number | string) {
  editForm.value.actionOnTimeLimit = Number(value)
}

function onChannelChange(value: number | string) {
  editForm.value.updateChannel = value === 'beta' ? 'beta' : 'stable'
}

const pendingUpdateVersion = computed(() => selectedDevice.value?.pendingUpdateVersion || '')
const lastUpdateError = computed(() => selectedDevice.value?.lastUpdateError || '')

// ============ 修改管理员密码 ============
const passwordDialogRef = ref<InstanceType<typeof AppDialog>>()
const changingPassword = ref(false)
const passwordForm = ref({
  currentPassword: '',
  newPassword: '',
  confirmPassword: '',
})

function openChangePassword() {
  passwordForm.value = {
    currentPassword: '',
    newPassword: '',
    confirmPassword: '',
  }
  passwordDialogRef.value?.open()
}

async function submitChangePassword() {
  if (changingPassword.value) {
    return
  }
  if (!passwordForm.value.currentPassword) {
    uni.showToast({ title: '请输入当前密码', icon: 'none' })
    return
  }
  if (!passwordForm.value.newPassword || passwordForm.value.newPassword.length < 4) {
    uni.showToast({ title: '新密码长度至少为4位', icon: 'none' })
    return
  }
  if (passwordForm.value.newPassword !== passwordForm.value.confirmPassword) {
    uni.showToast({ title: '两次输入的新密码不一致', icon: 'none' })
    return
  }

  // 等电脑校验当前密码后再决定是否关闭弹窗
  changingPassword.value = true
  let changed = false
  try {
    const result = await changePassword(passwordForm.value.currentPassword, passwordForm.value.newPassword)
    changed = result.success
  }
  finally {
    changingPassword.value = false
  }

  if (changed) {
    passwordDialogRef.value?.close()
  }
}
</script>

<template>
  <view>
    <PageHeader
      title="设置"
      :description="`${selectedDevice?.deviceId || ''} 的默认规则，保存后在电脑上立即生效`"
    />

    <!-- 启用了场景时，每日时长和时段以场景为准 -->
    <view v-if="activeScenario" class="app-note mt-7">
      <AppIcon name="info" />
      <text>
        这台电脑现在用的是场景“{{ activeScenario.name }}”，每天可用多久、哪些时段能用以场景为准。这里改的是默认规则，停用场景后生效。
      </text>
    </view>

    <view
      class="
        mt-7 grid grid-cols-1 gap-4
        lg:grid-cols-2
      "
    >
      <!-- 使用时间 -->
      <PanelCard title="使用时间" description="每天能用多久、什么时候能用">
        <AppSwitchRow v-model="editForm.enableDailyLimit" label="限制每天的时长" hint="用满当天的时长后执行超时动作" />

        <NativeTag
          tag="label"
          class="field-row" :class="!editForm.enableDailyLimit ? `opacity-50` : ''"
        >
          <text class="field-label">每天可用</text>
          <NumberField
            v-model="editForm.maxDailyMinutes"
            unit="分钟"
            :min="limits.maxDailyMinutes.min"
            :max="limits.maxDailyMinutes.max"
            :fallback="limits.maxDailyMinutes.default"
            :disabled="!editForm.enableDailyLimit"
          />
        </NativeTag>

        <AppSwitchRow v-model="editForm.enableTimeSlotLimit" label="限制使用的时段" hint="只在下面的时段里可以用" />

        <view class="field-stack">
          <view class="flex flex-wrap items-center justify-between gap-3">
            <text class="field-label">允许使用的时段</text>
            <AppButton small @click="openAddTimeSlot">
              <AppIcon name="plus" :size="16" />
              添加时段
            </AppButton>
          </view>

          <text v-if="!editForm.allowedTimeSlots.length" class="empty-box mt-3">
            还没有时段{{ editForm.enableTimeSlotLimit ? '，开了时段限制后将无时段可用' : '' }}
          </text>
          <view v-else class="mt-3 space-y-2">
            <view
              v-for="(slot, index) in editForm.allowedTimeSlots"
              :key="index"
              class="list-row"
            >
              <view class="min-w-0 flex-1">
                <text class="t-body block font-medium">{{ slot.startTime }} – {{ slot.endTime }}</text>
                <text class="t-small muted block truncate">{{ formatDaysOfWeek(slot.daysOfWeek) }}{{ slot.description ? ` · ${slot.description}` : '' }}</text>
              </view>
              <view class="flex shrink-0 gap-0.5">
                <NativeTag tag="button" type="button" class="icon-btn" aria-label="编辑时段" @click="openEditTimeSlot(index)">
                  <AppIcon name="pencil" :size="18" />
                </NativeTag>
                <NativeTag
                  tag="button" type="button" class="icon-btn text-red-600" aria-label="删除时段" @click="deleteTimeSlot(index)"
                >
                  <AppIcon name="trash-2" :size="18" />
                </NativeTag>
              </view>
            </view>
          </view>
        </view>
      </PanelCard>

      <!-- 超时与提醒 -->
      <PanelCard title="超时与提醒" description="用满时长之后电脑怎么处理">
        <view class="field-row">
          <text class="field-label">超时动作</text>
          <AppSegmented :model-value="editForm.actionOnTimeLimit" :options="actionOptions" label="超时动作" @update:model-value="onActionChange" />
        </view>

        <NativeTag tag="label" class="field-row">
          <view class="min-w-0">
            <text class="field-label">超时前提醒</text>
            <text class="field-hint">提前这么多秒弹出提醒，0 表示不提醒</text>
          </view>
          <NumberField
            v-model="editForm.timeLimitWarningSeconds"
            unit="秒"
            :min="limits.timeLimitWarningSeconds.min"
            :max="limits.timeLimitWarningSeconds.max"
            :fallback="limits.timeLimitWarningSeconds.default"
          />
        </NativeTag>

        <NativeTag tag="label" class="field-row">
          <view class="min-w-0">
            <text class="field-label">超时后倒计时</text>
            <text class="field-hint">给孩子保存东西的时间，0 表示立即执行</text>
          </view>
          <NumberField
            v-model="editForm.timeLimitActionDelaySeconds"
            unit="秒"
            :min="limits.timeLimitActionDelaySeconds.min"
            :max="limits.timeLimitActionDelaySeconds.max"
            :fallback="limits.timeLimitActionDelaySeconds.default"
          />
        </NativeTag>

        <NativeTag tag="label" class="field-row">
          <view class="min-w-0">
            <text class="field-label">空闲多久不算使用</text>
            <text class="field-hint">没有鼠标键盘操作超过这么久就暂停计时，0 表示不启用</text>
          </view>
          <NumberField
            v-model="editForm.idleTimeoutSeconds"
            unit="秒"
            :min="limits.idleTimeoutSeconds.min"
            :max="limits.idleTimeoutSeconds.max"
            :fallback="limits.idleTimeoutSeconds.default"
          />
        </NativeTag>

        <NativeTag tag="label" class="field-row">
          <view class="min-w-0">
            <text class="field-label">检查间隔</text>
            <text class="field-hint">多久检查一次前台程序，越短越及时</text>
          </view>
          <NumberField
            v-model="editForm.monitorIntervalSeconds"
            unit="秒"
            :min="limits.monitorIntervalSeconds.min"
            :max="limits.monitorIntervalSeconds.max"
            :fallback="limits.monitorIntervalSeconds.default"
          />
        </NativeTag>
      </PanelCard>

      <!-- 程序阻止 -->
      <PanelCard title="程序阻止" description="这些程序在这台电脑上打不开">
        <AppSwitchRow v-model="editForm.enableAppBlocking" label="禁用列表里的程序" hint="关掉后下面的列表暂不生效" />

        <view class="field-stack">
          <view class="flex flex-wrap items-center justify-between gap-3">
            <text class="field-label">禁用的程序</text>
            <view class="flex flex-wrap items-center gap-3">
              <AppButton small @click="appUsagePickerRef?.open()">
                <AppIcon name="chart-column" :size="16" />
                从使用记录添加
              </AppButton>
              <AppButton small @click="openAddBlockedApp">
                <AppIcon name="plus" :size="16" />
                手动添加
              </AppButton>
            </view>
          </view>

          <text v-if="!editForm.blockedApps.length" class="empty-box mt-3">
            还没有禁用的程序
          </text>
          <view v-else class="mt-3 space-y-2">
            <view
              v-for="(app, index) in editForm.blockedApps"
              :key="`${app.processName}-${index}`"
              class="list-row"
              :class="!app.isEnabled ? 'opacity-60' : ''"
            >
              <AppLogoTile :name="app.name" :process-name="app.processName" />
              <view class="min-w-0 flex-1">
                <view class="flex flex-wrap items-center gap-2">
                  <text class="t-body font-medium">{{ app.name }}</text>
                  <text v-if="app.blockCount > 0" class="t-small text-red-600">已阻止 {{ app.blockCount }} 次</text>
                  <text v-if="!app.isEnabled" class="t-small muted">已停用</text>
                </view>
                <text class="t-small muted block truncate font-mono">{{ app.processName }}</text>
              </view>
              <view class="flex shrink-0 gap-0.5">
                <NativeTag tag="button" type="button" class="icon-btn" aria-label="编辑" @click="openEditBlockedApp(index)">
                  <AppIcon name="pencil" :size="18" />
                </NativeTag>
                <NativeTag
                  tag="button" type="button" class="icon-btn text-red-600" aria-label="删除" @click="deleteBlockedApp(index)"
                >
                  <AppIcon name="trash-2" :size="18" />
                </NativeTag>
              </view>
            </view>
          </view>
        </view>
      </PanelCard>

      <!-- 定时关机 -->
      <PanelCard title="定时关机" description="到了设定的时间，电脑必须关机">
        <AppSwitchRow v-model="editForm.enableScheduledShutdown" label="定时关机" hint="到点强制关机，关机失败会立刻重试" />

        <NativeTag tag="label" class="field-row">
          <view class="min-w-0">
            <text class="field-label">开机宽限</text>
            <text class="field-hint">开机后先留这么久，再执行定时关机，0 表示不等</text>
          </view>
          <NumberField
            v-model="editForm.scheduledShutdownGraceSeconds"
            unit="秒"
            :min="limits.scheduledShutdownGraceSeconds.min"
            :max="limits.scheduledShutdownGraceSeconds.max"
            :fallback="limits.scheduledShutdownGraceSeconds.default"
          />
        </NativeTag>

        <view class="field-stack">
          <view class="flex flex-wrap items-center justify-between gap-3">
            <text class="field-label">关机时间</text>
            <AppButton small @click="openAddShutdown">
              <AppIcon name="plus" :size="16" />
              添加时间
            </AppButton>
          </view>

          <text
            v-if="!editForm.scheduledShutdowns.length" class="empty-box mt-3"
          >
            还没有定时关机时间
          </text>
          <view v-else class="mt-3 space-y-2">
            <view
              v-for="(item, index) in editForm.scheduledShutdowns"
              :key="index"
              class="list-row"
              :class="!item.isEnabled ? 'opacity-60' : ''"
            >
              <view class="min-w-0 flex-1">
                <text class="t-body block font-mono font-medium">{{ item.time }}</text>
                <text class="t-small muted block truncate">{{ formatDaysOfWeek(item.daysOfWeek) }}{{ item.description ? ` · ${item.description}` : '' }}</text>
              </view>
              <view class="flex shrink-0 items-center gap-0.5">
                <text v-if="!item.isEnabled" class="t-small muted mr-2">已停用</text>
                <NativeTag tag="button" type="button" class="icon-btn" aria-label="编辑" @click="openEditShutdown(index)">
                  <AppIcon name="pencil" :size="18" />
                </NativeTag>
                <NativeTag
                  tag="button" type="button" class="icon-btn text-red-600" aria-label="删除" @click="deleteShutdown(index)"
                >
                  <AppIcon name="trash-2" :size="18" />
                </NativeTag>
              </view>
            </view>
          </view>
        </view>
      </PanelCard>

      <!-- 自动更新 -->
      <PanelCard title="自动更新" description="电脑端自己检查、下载新版本，下次启动时完成升级">
        <template #action>
          <AppButton small :disabled="!supportsTypedCommands" @click="checkUpdate">
            <AppIcon name="refresh-cw" :size="16" />
            检查更新
          </AppButton>
        </template>

        <view class="t-small space-y-0.5">
          <view>当前版本 {{ selectedDevice?.version || '-' }}</view>
          <view v-if="pendingUpdateVersion" class="text-emerald-700">
            新版本 {{ pendingUpdateVersion }} 已下载，电脑下次启动时自动升级
          </view>
          <view v-if="lastUpdateError" class="text-amber-700">
            自动更新失败：{{ lastUpdateError }}
          </view>
          <view v-if="!supportsTypedCommands" class="text-amber-700">
            这台电脑的客户端版本过低，远程检查更新需要先升级电脑端。
          </view>
        </view>

        <view class="mt-2">
          <AppSwitchRow v-model="editForm.autoCheckUpdate" label="自动检查更新" hint="发现新版本后在后台下载，不打扰孩子" />

          <NativeTag
            tag="label"
            class="field-row" :class="!editForm.autoCheckUpdate ? `opacity-50` : ''"
          >
            <text class="field-label">检查间隔</text>
            <NumberField
              v-model="editForm.updateCheckIntervalMinutes"
              unit="分钟"
              :min="limits.updateCheckIntervalMinutes.min"
              :max="limits.updateCheckIntervalMinutes.max"
              :fallback="limits.updateCheckIntervalMinutes.default"
              :disabled="!editForm.autoCheckUpdate"
            />
          </NativeTag>

          <view class="field-row">
            <text class="field-label">更新通道</text>
            <AppSegmented :model-value="editForm.updateChannel" :options="channelOptions" label="更新通道" @update:model-value="onChannelChange" />
          </view>
        </view>
      </PanelCard>

      <!-- 安全 -->
      <PanelCard title="安全" description="电脑上打开家长控制时要输入的密码">
        <view class="field-row">
          <view class="min-w-0">
            <text class="field-label">客户端管理员密码</text>
            <text class="field-hint">
              {{ supportsTypedCommands ? '修改时要先输入当前密码，由电脑验证' : '这台电脑的客户端版本过低，请在电脑上修改密码' }}
            </text>
          </view>
          <AppButton class="shrink-0" :disabled="!supportsTypedCommands" @click="openChangePassword">
            <AppIcon name="key-round" :size="16" />
            修改密码
          </AppButton>
        </view>
      </PanelCard>
    </view>

    <!-- 有未保存的修改时出现。手机上在底部标签栏上方，电脑上浮在内容底部居中 -->
    <view
      v-if="isDirty"
      class="save-bar"
      :class="keyboardOpen ? 'bottom-0' : ''"
    >
      <view class="save-bar__inner">
        <view class="flex min-w-0 items-center gap-2">
          <AppIcon name="circle-alert" :size="20" class="text-amber-500" />
          <text class="t-body truncate">有没保存的修改</text>
        </view>
        <view class="flex shrink-0 items-center gap-1">
          <AppButton :disabled="saving" @click="discardChanges">
            放弃
          </AppButton>
          <AppButton kind="primary" :disabled="saving" @click="handleSave">
            {{ saving ? '正在保存…' : '保存设置' }}
          </AppButton>
        </view>
      </view>
    </view>

    <!-- 时段编辑 -->
    <TimeSlotDialog ref="timeSlotDialogRef" @save="onTimeSlotSave" />

    <!-- 禁用程序编辑 -->
    <AppDialog
      ref="blockedAppDialogRef"
      :title="editingBlockedAppIndex >= 0 ? '编辑禁用程序' : '添加禁用程序'"
      :confirm-text="editingBlockedAppIndex >= 0 ? '保存' : '添加'"
      @confirm="saveBlockedApp"
      @close="blockedAppDialogRef?.close()"
    >
      <view class="space-y-5">
        <view class="field">
          <label for="blocked-name">程序名称</label>
          <NativeTag
            id="blocked-name"
            tag="input"
            type="text"
            :value="editingBlockedApp.name"
            placeholder="显示用的名字，例如 微信"
            @input="editingBlockedApp.name = valueOf($event)"
          />
        </view>
        <view class="field">
          <label for="blocked-process">进程名</label>
          <NativeTag
            id="blocked-process"
            tag="input"
            type="text"
            class="font-mono"
            :value="editingBlockedApp.processName"
            placeholder="不带 .exe，例如 Weixin"
            @input="editingBlockedApp.processName = valueOf($event)"
          />
        </view>
        <view class="field">
          <label for="blocked-path">程序路径</label>
          <NativeTag
            id="blocked-path"
            tag="input"
            type="text"
            class="font-mono"
            :value="editingBlockedApp.executablePath"
            placeholder="可不填，用来精确匹配"
            @input="editingBlockedApp.executablePath = valueOf($event)"
          />
        </view>
        <AppSwitchRow v-model="editingBlockedApp.isEnabled" label="禁用这个程序" />
      </view>
    </AppDialog>

    <!-- 从使用记录选择 -->
    <AppUsagePicker ref="appUsagePickerRef" @select="selectAppFromUsage" />

    <!-- 定时关机编辑 -->
    <AppDialog
      ref="shutdownDialogRef"
      :title="editingShutdownIndex >= 0 ? '编辑定时关机' : '添加定时关机'"
      :confirm-text="editingShutdownIndex >= 0 ? '保存' : '添加'"
      @confirm="saveShutdown"
      @close="shutdownDialogRef?.close()"
    >
      <view class="space-y-5">
        <AppTimeField :model-value="editingShutdown.time || ''" label="关机时间" @update:model-value="editingShutdown.time = $event" />

        <AppWeekDayPicker
          :model-value="editingShutdown.daysOfWeek || []"
          @update:model-value="editingShutdown.daysOfWeek = $event"
        />

        <view class="field">
          <label for="shutdown-note">备注</label>
          <NativeTag
            id="shutdown-note"
            tag="input"
            type="text"
            :value="editingShutdown.description"
            placeholder="可不填"
            @input="editingShutdown.description = valueOf($event)"
          />
        </view>

        <AppSwitchRow v-model="editingShutdown.isEnabled" label="启用这个时间" />
      </view>
    </AppDialog>

    <!-- 修改管理员密码 -->
    <AppDialog
      ref="passwordDialogRef"
      title="修改管理员密码"
      description="电脑会先核对当前密码，核对通过才会改。"
      confirm-text="修改密码"
      :busy="changingPassword"
      @confirm="submitChangePassword"
      @close="passwordDialogRef?.close()"
    >
      <view class="space-y-5">
        <view class="field">
          <label for="password-current">当前密码</label>
          <NativeTag
            id="password-current"
            tag="input"
            type="password"
            autocomplete="current-password"
            :value="passwordForm.currentPassword"
            @input="passwordForm.currentPassword = valueOf($event)"
          />
        </view>
        <view class="field">
          <label for="password-new">新密码</label>
          <NativeTag
            id="password-new"
            tag="input"
            type="password"
            autocomplete="new-password"
            placeholder="至少 4 位"
            :value="passwordForm.newPassword"
            @input="passwordForm.newPassword = valueOf($event)"
          />
        </view>
        <view class="field">
          <label for="password-confirm">再输一次新密码</label>
          <NativeTag
            id="password-confirm"
            tag="input"
            type="password"
            autocomplete="new-password"
            :value="passwordForm.confirmPassword"
            @input="passwordForm.confirmPassword = valueOf($event)"
          />
        </view>
      </view>
    </AppDialog>
  </view>
</template>
