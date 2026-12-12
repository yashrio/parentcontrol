<script setup lang="ts">
import { computed, ref } from 'vue'
import { useDeviceControl } from '@/composables/useDeviceControl'
import { useScenarioManager } from '@/composables/useScenarioManager'
import { useAppStore } from '@/stores/app'
import type { AppUsageInfo, BlockedAppInfo, ScheduledShutdownTime, TimeSlot } from '@/types'
import {
  ALL_WEEK_DAYS,
  clampNumber,
  normalizeProcessName,
  normalizeUpdateChannel,
  SETTINGS_LIMITS,
} from '@/utils/settingsLimits'
import UniPopup from '@dcloudio/uni-ui/lib/uni-popup/uni-popup.vue'
import UniPopupDialog from '@dcloudio/uni-ui/lib/uni-popup-dialog/uni-popup-dialog.vue'

const appStore = useAppStore()
const { saveConfig, checkUpdate, changePassword } = useDeviceControl()
const { activeScenario } = useScenarioManager()

// 编辑表单数据（与 appStore 分离，避免实时刷新覆盖）
const editForm = ref({
  maxDailyMinutes: SETTINGS_LIMITS.maxDailyMinutes.default,
  enableDailyLimit: true,
  enableTimeSlotLimit: false,
  allowedTimeSlots: [] as TimeSlot[],
  blockedApps: [] as BlockedAppInfo[],
  enableAppBlocking: true,
  monitorIntervalSeconds: SETTINGS_LIMITS.monitorIntervalSeconds.default,
  actionOnTimeLimit: 0,
  timeLimitWarningSeconds: SETTINGS_LIMITS.timeLimitWarningSeconds.default,
  timeLimitActionDelaySeconds: SETTINGS_LIMITS.timeLimitActionDelaySeconds.default,
  idleTimeoutSeconds: SETTINGS_LIMITS.idleTimeoutSeconds.default,
  enableScheduledShutdown: false,
  scheduledShutdowns: [] as ScheduledShutdownTime[],
  scheduledShutdownGraceSeconds: SETTINGS_LIMITS.scheduledShutdownGraceSeconds.default,
  autoCheckUpdate: true,
  updateCheckIntervalMinutes: SETTINGS_LIMITS.updateCheckIntervalMinutes.default,
  updateChannel: 'stable' as 'stable' | 'beta',
})

// 进入编辑模式
function enterEditMode() {
  editForm.value = {
    maxDailyMinutes: clampNumber(
      appStore.appConfig.maxDailyMinutes,
      SETTINGS_LIMITS.maxDailyMinutes.min,
      SETTINGS_LIMITS.maxDailyMinutes.max,
      SETTINGS_LIMITS.maxDailyMinutes.default,
    ),
    enableDailyLimit: appStore.appConfig.enableDailyLimit,
    enableTimeSlotLimit: appStore.appConfig.enableTimeSlotLimit,
    allowedTimeSlots: JSON.parse(JSON.stringify(appStore.appConfig.allowedTimeSlots || [])),
    blockedApps: JSON.parse(JSON.stringify(appStore.appConfig.blockedApps || [])),
    enableAppBlocking: appStore.appConfig.enableAppBlocking,
    monitorIntervalSeconds: clampNumber(
      appStore.appConfig.monitorIntervalSeconds,
      SETTINGS_LIMITS.monitorIntervalSeconds.min,
      SETTINGS_LIMITS.monitorIntervalSeconds.max,
      SETTINGS_LIMITS.monitorIntervalSeconds.default,
    ),
    actionOnTimeLimit: appStore.appConfig.actionOnTimeLimit,
    timeLimitWarningSeconds: clampNumber(
      appStore.appConfig.timeLimitWarningSeconds,
      SETTINGS_LIMITS.timeLimitWarningSeconds.min,
      SETTINGS_LIMITS.timeLimitWarningSeconds.max,
      SETTINGS_LIMITS.timeLimitWarningSeconds.default,
    ),
    timeLimitActionDelaySeconds: clampNumber(
      appStore.appConfig.timeLimitActionDelaySeconds,
      SETTINGS_LIMITS.timeLimitActionDelaySeconds.min,
      SETTINGS_LIMITS.timeLimitActionDelaySeconds.max,
      SETTINGS_LIMITS.timeLimitActionDelaySeconds.default,
    ),
    idleTimeoutSeconds: clampNumber(
      appStore.appConfig.idleTimeoutSeconds,
      SETTINGS_LIMITS.idleTimeoutSeconds.min,
      SETTINGS_LIMITS.idleTimeoutSeconds.max,
      SETTINGS_LIMITS.idleTimeoutSeconds.default,
    ),
    enableScheduledShutdown: appStore.appConfig.enableScheduledShutdown,
    scheduledShutdowns: JSON.parse(JSON.stringify(appStore.appConfig.scheduledShutdowns || [])),
    scheduledShutdownGraceSeconds: clampNumber(
      appStore.appConfig.scheduledShutdownGraceSeconds,
      SETTINGS_LIMITS.scheduledShutdownGraceSeconds.min,
      SETTINGS_LIMITS.scheduledShutdownGraceSeconds.max,
      SETTINGS_LIMITS.scheduledShutdownGraceSeconds.default,
    ),
    autoCheckUpdate: appStore.appConfig.autoCheckUpdate ?? true,
    updateCheckIntervalMinutes: clampNumber(
      appStore.appConfig.updateCheckIntervalMinutes,
      SETTINGS_LIMITS.updateCheckIntervalMinutes.min,
      SETTINGS_LIMITS.updateCheckIntervalMinutes.max,
      SETTINGS_LIMITS.updateCheckIntervalMinutes.default,
    ),
    updateChannel: normalizeUpdateChannel(appStore.appConfig.updateChannel),
  }
  appStore.isConfigEditing = true
}

// 取消编辑
function cancelEdit() {
  appStore.isConfigEditing = false
}

// 保存配置
function handleSave() {
  const normalizedMaxDaily = clampNumber(
    editForm.value.maxDailyMinutes,
    SETTINGS_LIMITS.maxDailyMinutes.min,
    SETTINGS_LIMITS.maxDailyMinutes.max,
    SETTINGS_LIMITS.maxDailyMinutes.default,
  )
  const normalizedMonitorInterval = clampNumber(
    editForm.value.monitorIntervalSeconds,
    SETTINGS_LIMITS.monitorIntervalSeconds.min,
    SETTINGS_LIMITS.monitorIntervalSeconds.max,
    SETTINGS_LIMITS.monitorIntervalSeconds.default,
  )
  const normalizedWarning = clampNumber(
    editForm.value.timeLimitWarningSeconds,
    SETTINGS_LIMITS.timeLimitWarningSeconds.min,
    SETTINGS_LIMITS.timeLimitWarningSeconds.max,
    SETTINGS_LIMITS.timeLimitWarningSeconds.default,
  )
  const normalizedDelay = clampNumber(
    editForm.value.timeLimitActionDelaySeconds,
    SETTINGS_LIMITS.timeLimitActionDelaySeconds.min,
    SETTINGS_LIMITS.timeLimitActionDelaySeconds.max,
    SETTINGS_LIMITS.timeLimitActionDelaySeconds.default,
  )
  const normalizedIdle = clampNumber(
    editForm.value.idleTimeoutSeconds,
    SETTINGS_LIMITS.idleTimeoutSeconds.min,
    SETTINGS_LIMITS.idleTimeoutSeconds.max,
    SETTINGS_LIMITS.idleTimeoutSeconds.default,
  )
  const normalizedGrace = clampNumber(
    editForm.value.scheduledShutdownGraceSeconds,
    SETTINGS_LIMITS.scheduledShutdownGraceSeconds.min,
    SETTINGS_LIMITS.scheduledShutdownGraceSeconds.max,
    SETTINGS_LIMITS.scheduledShutdownGraceSeconds.default,
  )
  const normalizedUpdateInterval = clampNumber(
    editForm.value.updateCheckIntervalMinutes,
    SETTINGS_LIMITS.updateCheckIntervalMinutes.min,
    SETTINGS_LIMITS.updateCheckIntervalMinutes.max,
    SETTINGS_LIMITS.updateCheckIntervalMinutes.default,
  )

  appStore.updateConfig({
    maxDailyMinutes: normalizedMaxDaily,
    enableDailyLimit: editForm.value.enableDailyLimit,
    enableTimeSlotLimit: editForm.value.enableTimeSlotLimit,
    allowedTimeSlots: editForm.value.allowedTimeSlots,
    timeSlotsCount: editForm.value.allowedTimeSlots.length,
    enableAppBlocking: editForm.value.enableAppBlocking,
    blockedApps: editForm.value.blockedApps,
    blockedAppsCount: editForm.value.blockedApps.filter(a => a.isEnabled).length,
    monitorIntervalSeconds: normalizedMonitorInterval,
    actionOnTimeLimit: editForm.value.actionOnTimeLimit,
    timeLimitWarningSeconds: normalizedWarning,
    timeLimitActionDelaySeconds: normalizedDelay,
    idleTimeoutSeconds: normalizedIdle,
    enableScheduledShutdown: editForm.value.enableScheduledShutdown,
    scheduledShutdowns: editForm.value.scheduledShutdowns,
    scheduledShutdownCount: editForm.value.scheduledShutdowns.length,
    scheduledShutdownGraceSeconds: normalizedGrace,
    autoCheckUpdate: editForm.value.autoCheckUpdate,
    updateCheckIntervalMinutes: normalizedUpdateInterval,
    updateChannel: normalizeUpdateChannel(editForm.value.updateChannel),
  })
  saveConfig()
  appStore.isConfigEditing = false
}

// ============ 时段管理 ============
const weekDays = ['日', '一', '二', '三', '四', '五', '六']
const editingTimeSlot = ref<Partial<TimeSlot>>({
  startTime: '08:00',
  endTime: '22:00',
  daysOfWeek: [...ALL_WEEK_DAYS],
  description: '',
})
const editingTimeSlotIndex = ref(-1)
const timeSlotPopupRef = ref<InstanceType<typeof UniPopup>>()

const openAddTimeSlot = () => {
  editingTimeSlot.value = {
    startTime: '08:00',
    endTime: '22:00',
    daysOfWeek: [...ALL_WEEK_DAYS],
    description: '',
  }
  editingTimeSlotIndex.value = -1
  timeSlotPopupRef.value?.open()
}

const openEditTimeSlot = (index: number) => {
  const slot = editForm.value.allowedTimeSlots[index]
  if (slot) {
    editingTimeSlot.value = JSON.parse(JSON.stringify(slot))
    editingTimeSlotIndex.value = index
    timeSlotPopupRef.value?.open()
  }
}

const deleteTimeSlot = (index: number) => {
  uni.showModal({
    title: '确认删除',
    content: '删除该时段？',
    success: (res) => {
      if (res.confirm) {
        editForm.value.allowedTimeSlots.splice(index, 1)
      }
    },
  })
}

const saveTimeSlot = () => {
  const slot = editingTimeSlot.value as TimeSlot
  if (!slot.startTime || !slot.endTime) {
    uni.showToast({ title: '请填写完整时间', icon: 'none' })
    return
  }
  if (!slot.daysOfWeek || slot.daysOfWeek.length === 0) {
    uni.showToast({ title: '请至少选择一天', icon: 'none' })
    return
  }

  if (editingTimeSlotIndex.value >= 0) {
    editForm.value.allowedTimeSlots[editingTimeSlotIndex.value] = slot
  }
  else {
    editForm.value.allowedTimeSlots.push(slot)
  }
  timeSlotPopupRef.value?.close()
}

const toggleDayOfWeek = (day: number) => {
  const days = editingTimeSlot.value.daysOfWeek || []
  const index = days.indexOf(day)
  if (index >= 0) {
    days.splice(index, 1)
  }
  else {
    days.push(day)
    days.sort()
  }
}

// ============ 全局禁用程序管理 ============
const editingBlockedApp = ref<Partial<BlockedAppInfo>>({
  name: '',
  processName: '',
  executablePath: '',
  isEnabled: true,
  blockCount: 0,
})
const editingBlockedAppIndex = ref(-1)
const blockedAppPopupRef = ref<InstanceType<typeof UniPopup>>()
const appUsagePopupRef = ref<InstanceType<typeof UniPopup>>()
const appUsages = computed(() => appStore.deviceStatus?.appUsages || [])

const openAddBlockedApp = () => {
  editingBlockedApp.value = {
    name: '',
    processName: '',
    executablePath: '',
    isEnabled: true,
    blockCount: 0,
  }
  editingBlockedAppIndex.value = -1
  blockedAppPopupRef.value?.open()
}

const openAppUsageSelector = () => {
  appUsagePopupRef.value?.open()
}

const selectAppFromUsage = (usage: AppUsageInfo) => {
  const processName = normalizeProcessName(usage.processName)
  editingBlockedApp.value = {
    name: usage.appName || processName,
    processName,
    executablePath: usage.executablePath || '',
    isEnabled: true,
    blockCount: 0,
  }
  editingBlockedAppIndex.value = -1
  appUsagePopupRef.value?.close()
  blockedAppPopupRef.value?.open()
}

const openEditBlockedApp = (index: number) => {
  const app = editForm.value.blockedApps[index]
  if (app) {
    editingBlockedApp.value = JSON.parse(JSON.stringify(app))
    editingBlockedAppIndex.value = index
    blockedAppPopupRef.value?.open()
  }
}

const deleteBlockedApp = (index: number) => {
  uni.showModal({
    title: '确认删除',
    content: '删除该禁用程序？',
    success: (res) => {
      if (res.confirm) {
        editForm.value.blockedApps.splice(index, 1)
      }
    },
  })
}

const saveBlockedApp = () => {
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
  blockedAppPopupRef.value?.close()
}

const handleBlockedAppNameChange = (e: any) => {
  editingBlockedApp.value.name = e.detail.value
}

const handleBlockedAppProcessChange = (e: any) => {
  editingBlockedApp.value.processName = e.detail.value
}

const handleBlockedAppPathChange = (e: any) => {
  editingBlockedApp.value.executablePath = e.detail.value
}

const handleBlockedAppEnabledChange = (e: any) => {
  editingBlockedApp.value.isEnabled = e.detail.value
}

const formatDaysOfWeek = (days: number[]) => {
  if (!days || days.length === 7) return '每天'
  if (days.length === 0) return '无'
  return days.map(d => weekDays[d]).join('、')
}

const handleSlotStartTimeChange = (e: any) => editingTimeSlot.value.startTime = e.detail.value
const handleSlotEndTimeChange = (e: any) => editingTimeSlot.value.endTime = e.detail.value
const handleSlotDescriptionChange = (e: any) => editingTimeSlot.value.description = e.detail.value

// ============ 其他输入处理 ============
function handleMaxDailyMinutesChange(e: any) {
  const value = e.detail.value
  if (value === '' || value === undefined || value === null) {
    editForm.value.maxDailyMinutes = '' as any
    return
  }
  const num = Number.parseInt(value, 10)
  if (!Number.isNaN(num) && num >= 0) {
    editForm.value.maxDailyMinutes = Math.min(num, SETTINGS_LIMITS.maxDailyMinutes.max)
  }
}

function handleMaxDailyMinutesBlur() {
  editForm.value.maxDailyMinutes = clampNumber(
    editForm.value.maxDailyMinutes,
    SETTINGS_LIMITS.maxDailyMinutes.min,
    SETTINGS_LIMITS.maxDailyMinutes.max,
    SETTINGS_LIMITS.maxDailyMinutes.default,
  )
}

function handleMonitorIntervalChange(e: any) {
  const value = e.detail.value
  if (value === '' || value === undefined || value === null) {
    editForm.value.monitorIntervalSeconds = '' as any
    return
  }
  const num = Number.parseInt(value, 10)
  if (!Number.isNaN(num) && num >= 0) {
    editForm.value.monitorIntervalSeconds = Math.min(num, SETTINGS_LIMITS.monitorIntervalSeconds.max)
  }
}

function handleMonitorIntervalBlur() {
  editForm.value.monitorIntervalSeconds = clampNumber(
    editForm.value.monitorIntervalSeconds,
    SETTINGS_LIMITS.monitorIntervalSeconds.min,
    SETTINGS_LIMITS.monitorIntervalSeconds.max,
    SETTINGS_LIMITS.monitorIntervalSeconds.default,
  )
}

function handleActionOnLimitChange(e: any) {
  editForm.value.actionOnTimeLimit = Number.parseInt(e.detail.value, 10) || 0
}

function handleEnableAppBlockingChange(e: any) {
  editForm.value.enableAppBlocking = e.detail.value
}

function handleEnableDailyLimitChange(e: any) {
  editForm.value.enableDailyLimit = e.detail.value
}

function handleEnableTimeSlotLimitChange(e: any) {
  editForm.value.enableTimeSlotLimit = e.detail.value
}

function handleWarningSecondsChange(e: any) {
  const value = e.detail.value
  if (value === '' || value === undefined || value === null) {
    editForm.value.timeLimitWarningSeconds = '' as any
    return
  }
  const num = Number.parseInt(value, 10)
  if (!Number.isNaN(num) && num >= 0) {
    editForm.value.timeLimitWarningSeconds = Math.min(num, SETTINGS_LIMITS.timeLimitWarningSeconds.max)
  }
}

function handleWarningSecondsBlur() {
  editForm.value.timeLimitWarningSeconds = clampNumber(
    editForm.value.timeLimitWarningSeconds,
    SETTINGS_LIMITS.timeLimitWarningSeconds.min,
    SETTINGS_LIMITS.timeLimitWarningSeconds.max,
    SETTINGS_LIMITS.timeLimitWarningSeconds.default,
  )
}

function handleActionDelayChange(e: any) {
  const value = e.detail.value
  if (value === '' || value === undefined || value === null) {
    editForm.value.timeLimitActionDelaySeconds = '' as any
    return
  }
  const num = Number.parseInt(value, 10)
  if (!Number.isNaN(num) && num >= 0) {
    editForm.value.timeLimitActionDelaySeconds = Math.min(num, SETTINGS_LIMITS.timeLimitActionDelaySeconds.max)
  }
}

function handleActionDelayBlur() {
  editForm.value.timeLimitActionDelaySeconds = clampNumber(
    editForm.value.timeLimitActionDelaySeconds,
    SETTINGS_LIMITS.timeLimitActionDelaySeconds.min,
    SETTINGS_LIMITS.timeLimitActionDelaySeconds.max,
    SETTINGS_LIMITS.timeLimitActionDelaySeconds.default,
  )
}

function handleIdleTimeoutChange(e: any) {
  const value = e.detail.value
  if (value === '' || value === undefined || value === null) {
    editForm.value.idleTimeoutSeconds = '' as any
    return
  }
  const num = Number.parseInt(value, 10)
  if (!Number.isNaN(num) && num >= 0) {
    editForm.value.idleTimeoutSeconds = Math.min(num, SETTINGS_LIMITS.idleTimeoutSeconds.max)
  }
}

function handleIdleTimeoutBlur() {
  editForm.value.idleTimeoutSeconds = clampNumber(
    editForm.value.idleTimeoutSeconds,
    SETTINGS_LIMITS.idleTimeoutSeconds.min,
    SETTINGS_LIMITS.idleTimeoutSeconds.max,
    SETTINGS_LIMITS.idleTimeoutSeconds.default,
  )
}

function handleShutdownGraceChange(e: any) {
  const value = e.detail.value
  if (value === '' || value === undefined || value === null) {
    editForm.value.scheduledShutdownGraceSeconds = '' as any
    return
  }
  const num = Number.parseInt(value, 10)
  if (!Number.isNaN(num) && num >= 0) {
    editForm.value.scheduledShutdownGraceSeconds = Math.min(num, SETTINGS_LIMITS.scheduledShutdownGraceSeconds.max)
  }
}

function handleShutdownGraceBlur() {
  editForm.value.scheduledShutdownGraceSeconds = clampNumber(
    editForm.value.scheduledShutdownGraceSeconds,
    SETTINGS_LIMITS.scheduledShutdownGraceSeconds.min,
    SETTINGS_LIMITS.scheduledShutdownGraceSeconds.max,
    SETTINGS_LIMITS.scheduledShutdownGraceSeconds.default,
  )
}

function handleAutoCheckUpdateChange(e: any) {
  editForm.value.autoCheckUpdate = e.detail.value
}

function handleUpdateIntervalChange(e: any) {
  const value = e.detail.value
  if (value === '' || value === undefined || value === null) {
    editForm.value.updateCheckIntervalMinutes = '' as any
    return
  }
  const num = Number.parseInt(value, 10)
  if (!Number.isNaN(num) && num >= 0) {
    editForm.value.updateCheckIntervalMinutes = Math.min(num, SETTINGS_LIMITS.updateCheckIntervalMinutes.max)
  }
}

function handleUpdateIntervalBlur() {
  editForm.value.updateCheckIntervalMinutes = clampNumber(
    editForm.value.updateCheckIntervalMinutes,
    SETTINGS_LIMITS.updateCheckIntervalMinutes.min,
    SETTINGS_LIMITS.updateCheckIntervalMinutes.max,
    SETTINGS_LIMITS.updateCheckIntervalMinutes.default,
  )
}

function handleUpdateChannelChange(e: any) {
  const idx = Number.parseInt(e.detail.value, 10) || 0
  editForm.value.updateChannel = idx === 1 ? 'beta' : 'stable'
}

const actionText = computed(() => {
  const action = appStore.isConfigEditing ? editForm.value.actionOnTimeLimit : appStore.appConfig.actionOnTimeLimit
  return action === 0 ? '锁定屏幕' : '关闭电脑'
})

const updateChannelIndex = computed(() => {
  const channel = appStore.isConfigEditing ? editForm.value.updateChannel : appStore.appConfig.updateChannel
  return channel === 'beta' ? 1 : 0
})

const updateChannelText = computed(() => (updateChannelIndex.value === 1 ? '测试版' : '稳定版'))

// ============ 定时关机管理 ============
const editingShutdown = ref<Partial<ScheduledShutdownTime>>({
  time: '00:00',
  daysOfWeek: [...ALL_WEEK_DAYS],
  isEnabled: true,
  description: '',
})
const editingShutdownIndex = ref(-1)
const shutdownPopupRef = ref<InstanceType<typeof UniPopup>>()

const openAddShutdown = () => {
  editingShutdown.value = {
    time: '00:00',
    daysOfWeek: [...ALL_WEEK_DAYS],
    isEnabled: true,
    description: '',
  }
  editingShutdownIndex.value = -1
  shutdownPopupRef.value?.open()
}

const openEditShutdown = (index: number) => {
  const item = editForm.value.scheduledShutdowns[index]
  if (item) {
    editingShutdown.value = JSON.parse(JSON.stringify(item))
    editingShutdownIndex.value = index
    shutdownPopupRef.value?.open()
  }
}

const deleteShutdown = (index: number) => {
  uni.showModal({
    title: '确认删除',
    content: '删除该定时关机？',
    success: (res) => {
      if (res.confirm) {
        editForm.value.scheduledShutdowns.splice(index, 1)
      }
    },
  })
}

const saveShutdown = () => {
  const item: ScheduledShutdownTime = {
    time: editingShutdown.value.time || '00:00',
    daysOfWeek: editingShutdown.value.daysOfWeek || [],
    isEnabled: editingShutdown.value.isEnabled ?? true,
    description: editingShutdown.value.description?.trim() || '',
  }
  if (!item.time) {
    uni.showToast({ title: '请选择关机时间', icon: 'none' })
    return
  }
  if (!item.daysOfWeek || item.daysOfWeek.length === 0) {
    uni.showToast({ title: '请至少选择一天', icon: 'none' })
    return
  }

  if (editingShutdownIndex.value >= 0) {
    editForm.value.scheduledShutdowns[editingShutdownIndex.value] = item
  }
  else {
    editForm.value.scheduledShutdowns.push(item)
  }
  shutdownPopupRef.value?.close()
}

const toggleShutdownDayOfWeek = (day: number) => {
  const days = editingShutdown.value.daysOfWeek || []
  const index = days.indexOf(day)
  if (index >= 0) {
    days.splice(index, 1)
  }
  else {
    days.push(day)
    days.sort()
  }
}

const handleShutdownTimeChange = (e: any) => editingShutdown.value.time = e.detail.value
const handleShutdownDescriptionChange = (e: any) => editingShutdown.value.description = e.detail.value
const handleShutdownItemEnabledChange = (e: any) => editingShutdown.value.isEnabled = e.detail.value
const handleEnableScheduledShutdownChange = (e: any) => editForm.value.enableScheduledShutdown = e.detail.value

// ============ 修改管理员密码 ============
const passwordPopupRef = ref<InstanceType<typeof UniPopup>>()
const passwordForm = ref({
  currentPassword: '',
  newPassword: '',
  confirmPassword: '',
})

const openChangePassword = () => {
  passwordForm.value = {
    currentPassword: '',
    newPassword: '',
    confirmPassword: '',
  }
  passwordPopupRef.value?.open()
}

const handleCurrentPasswordChange = (e: any) => passwordForm.value.currentPassword = e.detail.value
const handleNewPasswordChange = (e: any) => passwordForm.value.newPassword = e.detail.value
const handleConfirmPasswordChange = (e: any) => passwordForm.value.confirmPassword = e.detail.value

const submitChangePassword = async () => {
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
  const result = await changePassword(passwordForm.value.currentPassword, passwordForm.value.newPassword)
  if (result.success) {
    passwordForm.value = {
      currentPassword: '',
      newPassword: '',
      confirmPassword: '',
    }
    passwordPopupRef.value?.close()
  }
}
</script>

<template>
  <view class="rounded-2xl bg-white p-6 shadow-lg">
    <view class="mb-4 flex items-center justify-between">
      <text class="text-xl font-bold text-gray-800">配置管理</text>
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

    <!-- 激活场景覆盖提示 -->
    <view
      v-if="activeScenario"
      class="mb-5 rounded-xl border border-amber-200 bg-amber-50 px-3 py-2.5 text-xs text-amber-800"
    >
      <text>
        当前已激活场景「{{ activeScenario.name }}」，每日时长、允许时段与超时策略暂以该场景为准；以下为全局默认配置（关闭场景后生效）。
      </text>
    </view>

    <view class="space-y-5">
      <!-- 每日时长限制 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">每日时长限制（1-1440）</text>
        <view class="flex items-center gap-3">
          <text v-if="!appStore.isConfigEditing" class="text-gray-800">
            {{ appStore.appConfig.maxDailyMinutes }} 分钟
          </text>
          <input
            v-else
            type="number"
            :value="editForm.maxDailyMinutes"
            class="rounded-lg border border-gray-300 px-3 py-0"
            @input="handleMaxDailyMinutesChange"
            @blur="handleMaxDailyMinutesBlur"
          >
          <text v-if="appStore.isConfigEditing" class="whitespace-nowrap text-sm text-gray-500">分钟</text>
        </view>
      </view>

      <!-- 启用每日时长限制 -->
      <view class="flex items-center justify-between py-2">
        <text class="text-sm font-medium text-gray-700">启用每日时长限制</text>
        <text v-if="!appStore.isConfigEditing" class="text-gray-800">
          {{ appStore.appConfig.enableDailyLimit ? '是' : '否' }}
        </text>
        <switch
          v-else
          :checked="editForm.enableDailyLimit"
          color="#667eea"
          @change="handleEnableDailyLimitChange"
        />
      </view>

      <!-- 启用时段限制 -->
      <view class="flex items-center justify-between py-2">
        <text class="text-sm font-medium text-gray-700">启用时段限制</text>
        <text v-if="!appStore.isConfigEditing" class="text-gray-800">
          {{ appStore.appConfig.enableTimeSlotLimit ? '是' : '否' }}
        </text>
        <switch
          v-else
          :checked="editForm.enableTimeSlotLimit"
          color="#667eea"
          @change="handleEnableTimeSlotLimitChange"
        />
      </view>

      <!-- 允许使用时段列表（始终可见，便于预配置） -->
      <view class="flex flex-col gap-2">
        <view class="flex items-center justify-between">
          <view class="flex items-center gap-2">
            <text class="text-sm font-medium text-gray-700">允许使用时段</text>
            <text
              v-if="!(appStore.isConfigEditing ? editForm.enableTimeSlotLimit : appStore.appConfig.enableTimeSlotLimit)"
              class="rounded bg-gray-100 px-1.5 py-0.5 text-xs text-gray-400"
            >
              未启用
            </text>
          </view>
          <button
            v-if="appStore.isConfigEditing"
            class="rounded-lg bg-indigo-500 px-3 py-1.5 text-xs font-medium text-white"
            @tap="openAddTimeSlot"
          >
            + 添加时段
          </button>
        </view>

        <view v-if="(appStore.isConfigEditing ? editForm.allowedTimeSlots : appStore.appConfig.allowedTimeSlots || []).length === 0" class="py-3 text-center text-sm text-gray-400">
          <text>暂无时段</text>
        </view>
        <view v-else class="space-y-2">
          <view
            v-for="(slot, index) in (appStore.isConfigEditing ? editForm.allowedTimeSlots : appStore.appConfig.allowedTimeSlots || [])"
            :key="index"
            class="flex items-center justify-between rounded-lg border border-gray-200 bg-gray-50 px-3 py-2"
          >
            <view class="flex-1">
              <text class="text-sm font-semibold text-gray-800">{{ slot.startTime }} - {{ slot.endTime }}</text>
              <text class="ml-2 text-xs text-gray-500">{{ formatDaysOfWeek(slot.daysOfWeek) }}</text>
              <text v-if="slot.description" class="mt-0.5 block text-xs text-gray-400">{{ slot.description }}</text>
            </view>
            <view v-if="appStore.isConfigEditing" class="flex gap-2">
              <button class="text-xs text-orange-500" @tap="openEditTimeSlot(index)">编辑</button>
              <button class="text-xs text-red-500" @tap="deleteTimeSlot(index)">删除</button>
            </view>
          </view>
        </view>
      </view>

      <!-- 程序阻止 -->
      <view class="flex items-center justify-between py-2">
        <text class="text-sm font-medium text-gray-700">启用程序阻止</text>
        <text v-if="!appStore.isConfigEditing" class="text-gray-800">
          {{ appStore.appConfig.enableAppBlocking ? '是' : '否' }}
        </text>
        <switch
          v-else
          :checked="editForm.enableAppBlocking"
          color="#667eea"
          @change="handleEnableAppBlockingChange"
        />
      </view>

      <!-- 全局禁用程序列表 -->
      <view class="flex flex-col gap-2">
        <view class="flex items-center justify-between gap-2">
          <text class="text-sm font-medium text-gray-700">禁用程序</text>
          <view v-if="appStore.isConfigEditing" class="flex gap-2">
            <button
              class="rounded-lg bg-indigo-500 px-3 py-1.5 text-xs font-medium text-white"
              @tap="openAppUsageSelector"
            >
              + 从统计添加
            </button>
            <button
              class="rounded-lg bg-red-500 px-3 py-1.5 text-xs font-medium text-white"
              @tap="openAddBlockedApp"
            >
              + 手动添加
            </button>
          </view>
        </view>

        <view v-if="(appStore.isConfigEditing ? editForm.blockedApps : appStore.appConfig.blockedApps || []).length === 0" class="py-3 text-center text-sm text-gray-400">
          <text>暂无禁用程序</text>
        </view>
        <view v-else class="space-y-2">
          <view
            v-for="(app, index) in (appStore.isConfigEditing ? editForm.blockedApps : appStore.appConfig.blockedApps || [])"
            :key="`${app.processName}-${index}`"
            class="flex items-center justify-between rounded-lg border border-gray-200 bg-gray-50 px-3 py-2"
            :class="!app.isEnabled ? 'opacity-60' : ''"
          >
            <view class="flex-1 pr-2">
              <view class="flex items-center gap-2">
                <text class="text-sm font-semibold text-gray-800">{{ app.name }}</text>
                <text v-if="app.blockCount > 0" class="rounded bg-red-50 px-1.5 py-0.5 text-xs text-red-500">
                  已阻止 {{ app.blockCount }} 次
                </text>
              </view>
              <text class="block text-xs text-gray-500">{{ app.processName }}</text>
              <text v-if="app.executablePath" class="block truncate text-xs text-gray-400">{{ app.executablePath }}</text>
            </view>
            <view class="flex items-center gap-2">
              <text class="text-xs" :class="app.isEnabled ? 'text-green-600' : 'text-gray-400'">
                {{ app.isEnabled ? '启用' : '停用' }}
              </text>
              <view v-if="appStore.isConfigEditing" class="flex gap-2">
                <button class="text-xs text-orange-500" @tap="openEditBlockedApp(index)">编辑</button>
                <button class="text-xs text-red-500" @tap="deleteBlockedApp(index)">删除</button>
              </view>
            </view>
          </view>
        </view>
      </view>

      <!-- 监控间隔 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">监控间隔（1-60 秒）</text>
        <view class="flex items-center gap-3">
          <text v-if="!appStore.isConfigEditing" class="text-gray-800">
            {{ appStore.appConfig.monitorIntervalSeconds }} 秒
          </text>
          <input
            v-else
            type="number"
            :value="editForm.monitorIntervalSeconds"
            class="rounded-lg border border-gray-300 px-3 py-0"
            @input="handleMonitorIntervalChange"
            @blur="handleMonitorIntervalBlur"
          >
          <text v-if="appStore.isConfigEditing" class="whitespace-nowrap text-sm text-gray-500">秒</text>
        </view>
      </view>

      <!-- 超时动作 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">超时动作</text>
        <text v-if="!appStore.isConfigEditing" class="text-gray-800">
          {{ appStore.appConfig.actionOnTimeLimit === 0 ? '锁定屏幕' : '关闭电脑' }}
        </text>
        <picker
          v-else
          mode="selector"
          :range="['锁定屏幕', '关闭电脑']"
          :value="editForm.actionOnTimeLimit"
          @change="handleActionOnLimitChange"
        >
          <view class="flex items-center justify-between rounded-lg border-2 border-gray-200 bg-white px-4 py-3">
            <text class="text-gray-800">{{ actionText }}</text>
            <text class="text-gray-400">▼</text>
          </view>
        </picker>
      </view>

      <!-- 超时前提醒 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">超时前提醒（0-600 秒）</text>
        <view class="flex items-center gap-3">
          <text v-if="!appStore.isConfigEditing" class="text-gray-800">
            {{ appStore.appConfig.timeLimitWarningSeconds }} 秒
          </text>
          <input
            v-else
            type="number"
            :value="editForm.timeLimitWarningSeconds"
            class="rounded-lg border border-gray-300 px-3 py-0"
            @input="handleWarningSecondsChange"
            @blur="handleWarningSecondsBlur"
          >
          <text v-if="appStore.isConfigEditing" class="whitespace-nowrap text-sm text-gray-500">秒（0表示不提醒）</text>
        </view>
      </view>

      <!-- 执行倒计时 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">执行倒计时（0-3600 秒）</text>
        <view class="flex items-center gap-3">
          <text v-if="!appStore.isConfigEditing" class="text-gray-800">
            {{ appStore.appConfig.timeLimitActionDelaySeconds }} 秒
            <text class="text-xs text-gray-500">
              ({{ appStore.appConfig.timeLimitActionDelaySeconds === 0 ? '立即执行' : '超时后弹窗倒计时' }})
            </text>
          </text>
          <input
            v-else
            type="number"
            :value="editForm.timeLimitActionDelaySeconds"
            class="rounded-lg border border-gray-300 px-3 py-0"
            @input="handleActionDelayChange"
            @blur="handleActionDelayBlur"
          >
          <text v-if="appStore.isConfigEditing" class="whitespace-nowrap text-sm text-gray-500">秒（0表示立即执行）</text>
        </view>
      </view>

      <!-- 空闲检测 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">空闲不计入（0-3600 秒）</text>
        <view class="flex items-center gap-3">
          <text v-if="!appStore.isConfigEditing" class="text-gray-800">
            {{ appStore.appConfig.idleTimeoutSeconds }} 秒
            <text class="text-xs text-gray-500">
              ({{ appStore.appConfig.idleTimeoutSeconds === 0 ? '不启用' : '无输入超过该时间暂停统计' }})
            </text>
          </text>
          <input
            v-else
            type="number"
            :value="editForm.idleTimeoutSeconds"
            class="rounded-lg border border-gray-300 px-3 py-0"
            @input="handleIdleTimeoutChange"
            @blur="handleIdleTimeoutBlur"
          >
          <text v-if="appStore.isConfigEditing" class="whitespace-nowrap text-sm text-gray-500">秒（0表示不启用）</text>
        </view>
      </view>

      <!-- 定时关机 -->
      <view class="border-t border-gray-100 pt-4">
        <view class="flex items-center justify-between py-2">
          <text class="text-sm font-medium text-gray-700">定时关机</text>
          <text v-if="!appStore.isConfigEditing" class="text-gray-800">
            {{ appStore.appConfig.enableScheduledShutdown ? '已启用' : '未启用' }}
          </text>
          <switch
            v-else
            :checked="editForm.enableScheduledShutdown"
            color="#667eea"
            @change="handleEnableScheduledShutdownChange"
          />
        </view>

        <view class="mt-2 flex flex-col gap-2">
          <view class="flex items-center gap-3">
            <text class="w-28 shrink-0 text-sm font-medium text-gray-700">开机宽限（0-300）</text>
            <text v-if="!appStore.isConfigEditing" class="text-gray-800">
              {{ appStore.appConfig.scheduledShutdownGraceSeconds }} 秒
            </text>
            <input
              v-else
              type="number"
              :value="editForm.scheduledShutdownGraceSeconds"
              class="rounded-lg border border-gray-300 px-3 py-0"
              @input="handleShutdownGraceChange"
              @blur="handleShutdownGraceBlur"
            >
            <text v-if="appStore.isConfigEditing" class="whitespace-nowrap text-sm text-gray-500">秒（0表示立即）</text>
          </view>

          <view class="flex items-center justify-between">
            <view class="flex items-center gap-2">
              <text class="text-sm font-medium text-gray-700">关机时间</text>
              <text
                v-if="!(appStore.isConfigEditing ? editForm.enableScheduledShutdown : appStore.appConfig.enableScheduledShutdown)"
                class="rounded bg-gray-100 px-1.5 py-0.5 text-xs text-gray-400"
              >
                未启用
              </text>
            </view>
            <button
              v-if="appStore.isConfigEditing"
              class="rounded-lg bg-red-500 px-3 py-1.5 text-xs font-medium text-white"
              @tap="openAddShutdown"
            >
              + 添加时间
            </button>
          </view>

          <view v-if="(appStore.isConfigEditing ? editForm.scheduledShutdowns : appStore.appConfig.scheduledShutdowns || []).length === 0" class="py-3 text-center text-sm text-gray-400">
            <text>暂无定时关机</text>
          </view>
          <view v-else class="space-y-2">
            <view
              v-for="(item, index) in (appStore.isConfigEditing ? editForm.scheduledShutdowns : appStore.appConfig.scheduledShutdowns || [])"
              :key="index"
              class="flex items-center justify-between rounded-lg border border-gray-200 bg-gray-50 px-3 py-2"
              :class="!item.isEnabled ? 'opacity-60' : ''"
            >
              <view class="flex-1">
                <text class="text-sm font-semibold text-gray-800">{{ item.time }}</text>
                <text class="ml-2 text-xs text-gray-500">{{ formatDaysOfWeek(item.daysOfWeek) }}</text>
                <text v-if="item.description" class="ml-2 text-xs text-gray-400">{{ item.description }}</text>
              </view>
              <view class="flex items-center gap-2">
                <text class="text-xs" :class="item.isEnabled ? 'text-green-600' : 'text-gray-400'">
                  {{ item.isEnabled ? '启用' : '停用' }}
                </text>
                <view v-if="appStore.isConfigEditing" class="flex gap-2">
                  <button class="text-xs text-orange-500" @tap="openEditShutdown(index)">编辑</button>
                  <button class="text-xs text-red-500" @tap="deleteShutdown(index)">删除</button>
                </view>
              </view>
            </view>
          </view>
        </view>
      </view>

      <!-- 自动更新设置 -->
      <view class="space-y-4 border-t border-gray-100 pt-4">
        <view class="flex items-center justify-between">
          <text class="text-base font-semibold text-gray-800">自动更新设置</text>
          <button
            class="rounded-lg bg-indigo-50 px-3 py-1.5 text-xs font-medium text-indigo-600"
            @tap="checkUpdate"
          >
            立即检查更新
          </button>
        </view>

        <view class="flex items-center justify-between py-1">
          <text class="text-sm font-medium text-gray-700">自动检查更新</text>
          <text v-if="!appStore.isConfigEditing" class="text-gray-800">
            {{ appStore.appConfig.autoCheckUpdate ? '是' : '否' }}
          </text>
          <switch
            v-else
            :checked="editForm.autoCheckUpdate"
            color="#667eea"
            @change="handleAutoCheckUpdateChange"
          />
        </view>

        <view class="flex flex-col gap-2">
          <text class="text-sm font-medium text-gray-700">检查间隔（1-1440 分钟）</text>
          <view class="flex items-center gap-3">
            <text v-if="!appStore.isConfigEditing" class="text-gray-800">
              {{ appStore.appConfig.updateCheckIntervalMinutes }} 分钟
            </text>
            <input
              v-else
              type="number"
              :value="editForm.updateCheckIntervalMinutes"
              class="rounded-lg border border-gray-300 px-3 py-0"
              @input="handleUpdateIntervalChange"
              @blur="handleUpdateIntervalBlur"
            >
            <text v-if="appStore.isConfigEditing" class="whitespace-nowrap text-sm text-gray-500">分钟</text>
          </view>
        </view>

        <view class="flex flex-col gap-2">
          <text class="text-sm font-medium text-gray-700">更新通道</text>
          <text v-if="!appStore.isConfigEditing" class="text-gray-800">
            {{ updateChannelText }}
          </text>
          <picker
            v-else
            mode="selector"
            :range="['稳定版', '测试版']"
            :value="updateChannelIndex"
            @change="handleUpdateChannelChange"
          >
            <view class="flex items-center justify-between rounded-lg border-2 border-gray-200 bg-white px-4 py-3">
              <text class="text-gray-800">{{ updateChannelText }}</text>
              <text class="text-gray-400">▼</text>
            </view>
          </picker>
        </view>
      </view>

      <!-- 安全设置：修改管理员密码 -->
      <view class="flex items-center justify-between border-t border-gray-100 pt-4">
        <view>
          <text class="block text-sm font-medium text-gray-700">客户端管理员密码</text>
          <text class="text-xs text-gray-400">修改需验证客户端当前密码</text>
        </view>
        <button
          class="rounded-lg bg-gray-100 px-3 py-1.5 text-xs font-medium text-gray-700"
          @tap="openChangePassword"
        >
          修改密码
        </button>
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

    <!-- 时段编辑弹窗 -->
    <UniPopup ref="timeSlotPopupRef" type="dialog">
      <UniPopupDialog
        :title="editingTimeSlotIndex >= 0 ? '编辑时段' : '添加时段'"
        type="info"
        :before-close="true"
        @confirm="saveTimeSlot"
        @close="timeSlotPopupRef?.close()"
      >
        <view class="space-y-5 px-1 py-2">
          <view class="flex items-center justify-between">
            <text class="text-sm font-medium text-gray-700">开始时间</text>
            <picker mode="time" :value="editingTimeSlot.startTime" @change="handleSlotStartTimeChange">
              <view class="min-w-[100px] rounded-lg border border-gray-300 bg-white px-4 py-2 text-center text-sm text-gray-800">
                {{ editingTimeSlot.startTime }}
              </view>
            </picker>
          </view>
          <view class="flex items-center justify-between">
            <text class="text-sm font-medium text-gray-700">结束时间</text>
            <picker mode="time" :value="editingTimeSlot.endTime" @change="handleSlotEndTimeChange">
              <view class="min-w-[100px] rounded-lg border border-gray-300 bg-white px-4 py-2 text-center text-sm text-gray-800">
                {{ editingTimeSlot.endTime }}
              </view>
            </picker>
          </view>
          <view>
            <text class="mb-3 block text-sm font-medium text-gray-700">适用日期</text>
            <view class="flex justify-center gap-2">
              <view
                v-for="(day, index) in weekDays"
                :key="index"
                class="flex h-8 w-8 items-center justify-center rounded-full text-xs"
                :class="editingTimeSlot.daysOfWeek?.includes(index) ? 'bg-indigo-500 text-white' : 'bg-gray-200 text-gray-600'"
                @tap="toggleDayOfWeek(index)"
              >
                {{ day }}
              </view>
            </view>
          </view>
          <view>
            <text class="mb-2 block text-sm font-medium text-gray-700">描述</text>
            <input
              type="text"
              :value="editingTimeSlot.description"
              class="w-full rounded-lg border border-gray-300 px-3 py-0 text-sm text-gray-800"
              placeholder="可选"
              @input="handleSlotDescriptionChange"
            >
          </view>
        </view>
      </UniPopupDialog>
    </UniPopup>

    <!-- 禁用程序编辑弹窗 -->
    <UniPopup ref="blockedAppPopupRef" type="dialog">
      <UniPopupDialog
        :title="editingBlockedAppIndex >= 0 ? '编辑禁用程序' : '添加禁用程序'"
        type="info"
        :before-close="true"
        @confirm="saveBlockedApp"
        @close="blockedAppPopupRef?.close()"
      >
        <view class="space-y-4 px-1 py-2">
          <view>
            <text class="mb-2 block text-sm font-medium text-gray-700">程序名称</text>
            <input
              type="text"
              :value="editingBlockedApp.name"
              class="w-full rounded-lg border border-gray-300 px-3 py-0 text-sm text-gray-800"
              placeholder="例如 微信"
              @input="handleBlockedAppNameChange"
            >
          </view>
          <view>
            <text class="mb-2 block text-sm font-medium text-gray-700">进程名（不含 .exe）</text>
            <input
              type="text"
              :value="editingBlockedApp.processName"
              class="w-full rounded-lg border border-gray-300 px-3 py-0 text-sm text-gray-800"
              placeholder="例如 Weixin"
              @input="handleBlockedAppProcessChange"
            >
          </view>
          <view>
            <text class="mb-2 block text-sm font-medium text-gray-700">可执行路径</text>
            <input
              type="text"
              :value="editingBlockedApp.executablePath"
              class="w-full rounded-lg border border-gray-300 px-3 py-0 text-sm text-gray-800"
              placeholder="可选，用于精确匹配"
              @input="handleBlockedAppPathChange"
            >
          </view>
          <view class="flex items-center justify-between">
            <text class="text-sm font-medium text-gray-700">启用此禁用规则</text>
            <switch
              :checked="editingBlockedApp.isEnabled"
              color="#667eea"
              @change="handleBlockedAppEnabledChange"
            />
          </view>
        </view>
      </UniPopupDialog>
    </UniPopup>

    <!-- 从应用统计选择弹窗 -->
    <UniPopup ref="appUsagePopupRef" type="bottom">
      <view class="max-h-[70vh] rounded-t-2xl bg-white p-6">
        <view class="mb-4 flex items-center justify-between">
          <text class="text-lg font-bold text-gray-800">从应用统计添加</text>
          <button class="p-2" @tap="appUsagePopupRef?.close()">
            <text class="text-2xl text-gray-400">✕</text>
          </button>
        </view>
        <view v-if="!appUsages.length" class="py-8 text-center text-gray-500">
          <text>暂无应用使用数据</text>
        </view>
        <scroll-view v-else scroll-y class="max-h-[50vh]">
          <view class="space-y-2">
            <view
              v-for="(usage, idx) in appUsages"
              :key="`${usage.processName}-${idx}`"
              class="flex items-center justify-between rounded-xl bg-gray-50 p-3 active:bg-gray-100"
              @tap="selectAppFromUsage(usage)"
            >
              <view class="flex-1 pr-2">
                <text class="block text-sm font-medium text-gray-800">{{ usage.appName }}</text>
                <text class="mt-0.5 block text-xs text-gray-500">{{ usage.processName }}</text>
                <text v-if="usage.executablePath" class="block truncate text-xs text-gray-400">{{ usage.executablePath }}</text>
              </view>
              <text class="text-xs text-indigo-500">点击添加</text>
            </view>
          </view>
        </scroll-view>
      </view>
    </UniPopup>

    <!-- 定时关机编辑弹窗 -->
    <UniPopup ref="shutdownPopupRef" type="dialog">
      <UniPopupDialog
        :title="editingShutdownIndex >= 0 ? '编辑定时关机' : '添加定时关机'"
        type="info"
        :before-close="true"
        @confirm="saveShutdown"
        @close="shutdownPopupRef?.close()"
      >
        <view class="space-y-5 px-1 py-2">
          <view class="flex items-center justify-between">
            <text class="text-sm font-medium text-gray-700">关机时间</text>
            <picker mode="time" :value="editingShutdown.time" @change="handleShutdownTimeChange">
              <view class="min-w-[100px] rounded-lg border border-gray-300 bg-white px-4 py-2 text-center text-sm text-gray-800">
                {{ editingShutdown.time }}
              </view>
            </picker>
          </view>
          <view>
            <text class="mb-3 block text-sm font-medium text-gray-700">适用日期</text>
            <view class="flex justify-center gap-2">
              <view
                v-for="(day, index) in weekDays"
                :key="index"
                class="flex h-8 w-8 items-center justify-center rounded-full text-xs"
                :class="editingShutdown.daysOfWeek?.includes(index) ? 'bg-red-500 text-white' : 'bg-gray-200 text-gray-600'"
                @tap="toggleShutdownDayOfWeek(index)"
              >
                {{ day }}
              </view>
            </view>
          </view>
          <view>
            <text class="mb-2 block text-sm font-medium text-gray-700">描述</text>
            <input
              type="text"
              :value="editingShutdown.description"
              class="w-full rounded-lg border border-gray-300 px-3 py-0 text-sm text-gray-800"
              placeholder="可选"
              @input="handleShutdownDescriptionChange"
            >
          </view>
          <view class="flex items-center justify-between">
            <text class="text-sm font-medium text-gray-700">启用此定时关机</text>
            <switch
              :checked="editingShutdown.isEnabled"
              color="#667eea"
              @change="handleShutdownItemEnabledChange"
            />
          </view>
        </view>
      </UniPopupDialog>
    </UniPopup>

    <!-- 修改管理员密码弹窗 -->
    <UniPopup ref="passwordPopupRef" type="dialog">
      <UniPopupDialog
        title="修改管理员密码"
        type="info"
        :before-close="true"
        @confirm="submitChangePassword"
        @close="passwordPopupRef?.close()"
      >
        <view class="space-y-4 px-1 py-2">
          <view>
            <text class="mb-1 block text-sm font-medium text-gray-700">当前密码</text>
            <input
              type="password"
              :value="passwordForm.currentPassword"
              class="w-full rounded-lg border border-gray-300 px-3 py-0 text-sm text-gray-800"
              placeholder="请输入当前管理员密码"
              @input="handleCurrentPasswordChange"
            >
          </view>
          <view>
            <text class="mb-1 block text-sm font-medium text-gray-700">新密码（至少4位）</text>
            <input
              type="password"
              :value="passwordForm.newPassword"
              class="w-full rounded-lg border border-gray-300 px-3 py-0 text-sm text-gray-800"
              placeholder="请输入新密码"
              @input="handleNewPasswordChange"
            >
          </view>
          <view>
            <text class="mb-1 block text-sm font-medium text-gray-700">确认新密码</text>
            <input
              type="password"
              :value="passwordForm.confirmPassword"
              class="w-full rounded-lg border border-gray-300 px-3 py-0 text-sm text-gray-800"
              placeholder="请再次输入新密码"
              @input="handleConfirmPasswordChange"
            >
          </view>
        </view>
      </UniPopupDialog>
    </UniPopup>
  </view>
</template>

<style lang="scss" scoped>
input {
  -webkit-appearance: none;
}
</style>
