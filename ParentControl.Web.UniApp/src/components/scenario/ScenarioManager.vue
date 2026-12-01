<script setup lang="ts">
import { computed, ref } from 'vue'
import { useScenarioManager } from '@/composables/useScenarioManager'
import { useAppStore } from '@/stores/app'
import type { AppUsageInfo, BlockedAppInScenario, ScenarioTemplate, ScenarioTemplateInfo, TimeSlot } from '@/types'
import { RemoteActionType } from '@/types'
import { ALL_WEEK_DAYS, clampNumber, normalizeProcessName, SETTINGS_LIMITS } from '@/utils/settingsLimits'
import UniPopup from '@dcloudio/uni-ui/lib/uni-popup/uni-popup.vue'
import UniPopupDialog from '@dcloudio/uni-ui/lib/uni-popup-dialog/uni-popup-dialog.vue'

const appStore = useAppStore()
const {
  scenarioTemplates,
  activeScenarioId,
  isLoading,
  activateScenario,
  closeScenario,
  addScenario,
  updateScenario,
  deleteScenario,
} = useScenarioManager()

// 编辑模式状态
const editMode = ref<'none' | 'add' | 'edit'>('none')
const currentEditTab = ref<'basic' | 'timeSlots' | 'blockedApps'>('basic')

// 编辑表单数据
const editForm = ref<Partial<ScenarioTemplate>>({
  id: '',
  name: '',
  description: '',
  isEnabled: true,
  maxDailyMinutes: SETTINGS_LIMITS.maxDailyMinutes.default,
  enableDailyLimit: true,
  enableTimeSlotLimit: false,
  allowedTimeSlots: [],
  actionOnTimeLimit: RemoteActionType.LockScreen,
  timeLimitWarningSeconds: SETTINGS_LIMITS.timeLimitWarningSeconds.default,
  timeLimitActionDelaySeconds: SETTINGS_LIMITS.timeLimitActionDelaySeconds.default,
  blockedApps: [],
})

// 时段编辑（复用给场景允许时段 & 场景单应用禁用时段）
const editingTimeSlot = ref<Partial<TimeSlot>>({
  startTime: '08:00',
  endTime: '22:00',
  daysOfWeek: [...ALL_WEEK_DAYS],
  description: '',
})
const editingTimeSlotIndex = ref(-1)
const editingTimeSlotTarget = ref<'scenario' | 'blockedApp'>('scenario')
const timeSlotPopupRef = ref<InstanceType<typeof UniPopup>>()

// 应用禁用编辑
const editingBlockedApp = ref<Partial<BlockedAppInScenario>>({
  name: '',
  processName: '',
  executablePath: '',
  isEnabled: true,
  enableBlockTimeSlots: false,
  blockTimeSlots: [],
  blockCount: 0,
})
const editingBlockedAppIndex = ref(-1)
const blockedAppPopupRef = ref<InstanceType<typeof UniPopup>>()

// 从应用统计添加
const appUsagePopupRef = ref<InstanceType<typeof UniPopup>>()
const appUsages = computed(() => appStore.deviceStatus?.appUsages || [])

// 星期文本
const weekDays = ['日', '一', '二', '三', '四', '五', '六']

// 进入添加模式
const enterAddMode = () => {
  editForm.value = {
    id: '',
    name: '',
    description: '',
    isEnabled: true,
    maxDailyMinutes: SETTINGS_LIMITS.maxDailyMinutes.default,
    enableDailyLimit: true,
    enableTimeSlotLimit: false,
    allowedTimeSlots: [],
    actionOnTimeLimit: RemoteActionType.LockScreen,
    timeLimitWarningSeconds: SETTINGS_LIMITS.timeLimitWarningSeconds.default,
    timeLimitActionDelaySeconds: SETTINGS_LIMITS.timeLimitActionDelaySeconds.default,
    blockedApps: [],
  }
  currentEditTab.value = 'basic'
  editMode.value = 'add'
}

// 进入编辑模式
const enterEditMode = (scenario: ScenarioTemplateInfo) => {
  editForm.value = {
    id: scenario.id,
    name: scenario.name,
    description: scenario.description,
    isEnabled: scenario.isEnabled,
    maxDailyMinutes: clampNumber(
      scenario.maxDailyMinutes,
      SETTINGS_LIMITS.maxDailyMinutes.min,
      SETTINGS_LIMITS.maxDailyMinutes.max,
      SETTINGS_LIMITS.maxDailyMinutes.default,
    ),
    enableDailyLimit: scenario.enableDailyLimit,
    enableTimeSlotLimit: scenario.enableTimeSlotLimit,
    allowedTimeSlots: (scenario.allowedTimeSlots || []).map(slot => ({
      ...slot,
      daysOfWeek: [...(slot.daysOfWeek || [])],
    })),
    actionOnTimeLimit: scenario.actionOnTimeLimit ?? RemoteActionType.LockScreen,
    timeLimitWarningSeconds: clampNumber(
      scenario.timeLimitWarningSeconds,
      SETTINGS_LIMITS.timeLimitWarningSeconds.min,
      SETTINGS_LIMITS.timeLimitWarningSeconds.max,
      SETTINGS_LIMITS.timeLimitWarningSeconds.default,
    ),
    timeLimitActionDelaySeconds: clampNumber(
      scenario.timeLimitActionDelaySeconds,
      SETTINGS_LIMITS.timeLimitActionDelaySeconds.min,
      SETTINGS_LIMITS.timeLimitActionDelaySeconds.max,
      SETTINGS_LIMITS.timeLimitActionDelaySeconds.default,
    ),
    blockedApps: (scenario.blockedApps || []).map(app => ({
      name: app.name,
      processName: app.processName,
      executablePath: app.executablePath,
      isEnabled: app.isEnabled ?? true,
      enableBlockTimeSlots: app.enableBlockTimeSlots ?? false,
      blockTimeSlots: (app.blockTimeSlots || []).map(slot => ({
        ...slot,
        daysOfWeek: [...(slot.daysOfWeek || [])],
      })),
      blockCount: app.blockCount ?? 0,
    })),
  }
  currentEditTab.value = 'basic'
  editMode.value = 'edit'
}

// 取消编辑
const cancelEdit = () => {
  editMode.value = 'none'
  currentEditTab.value = 'basic'
}

// 保存场景
const handleSave = async () => {
  if (!editForm.value.name?.trim()) {
    uni.showToast({ title: '请输入场景名称', icon: 'none' })
    return
  }

  editForm.value.maxDailyMinutes = clampNumber(
    editForm.value.maxDailyMinutes,
    SETTINGS_LIMITS.maxDailyMinutes.min,
    SETTINGS_LIMITS.maxDailyMinutes.max,
    SETTINGS_LIMITS.maxDailyMinutes.default,
  )
  editForm.value.timeLimitWarningSeconds = clampNumber(
    editForm.value.timeLimitWarningSeconds,
    SETTINGS_LIMITS.timeLimitWarningSeconds.min,
    SETTINGS_LIMITS.timeLimitWarningSeconds.max,
    SETTINGS_LIMITS.timeLimitWarningSeconds.default,
  )
  editForm.value.timeLimitActionDelaySeconds = clampNumber(
    editForm.value.timeLimitActionDelaySeconds,
    SETTINGS_LIMITS.timeLimitActionDelaySeconds.min,
    SETTINGS_LIMITS.timeLimitActionDelaySeconds.max,
    SETTINGS_LIMITS.timeLimitActionDelaySeconds.default,
  )

  if (editMode.value === 'add') {
    await addScenario(editForm.value)
  }
  else if (editMode.value === 'edit') {
    await updateScenario(editForm.value as ScenarioTemplate)
  }
  editMode.value = 'none'
  currentEditTab.value = 'basic'
}

// 确认删除
const confirmDelete = (scenarioId: string) => {
  uni.showModal({
    title: '确认删除',
    content: '删除后无法恢复，是否确认？',
    success: (res) => {
      if (res.confirm) {
        deleteScenario(scenarioId)
      }
    },
  })
}

// ============ 时段管理（场景允许时段 & 单应用禁用时段共用弹窗） ============
const openAddTimeSlot = (target: 'scenario' | 'blockedApp' = 'scenario') => {
  editingTimeSlotTarget.value = target
  editingTimeSlot.value = {
    startTime: '08:00',
    endTime: '22:00',
    daysOfWeek: [...ALL_WEEK_DAYS],
    description: '',
  }
  editingTimeSlotIndex.value = -1
  timeSlotPopupRef.value?.open()
}

const openEditTimeSlot = (index: number, target: 'scenario' | 'blockedApp' = 'scenario') => {
  editingTimeSlotTarget.value = target
  const sourceList = target === 'blockedApp'
    ? editingBlockedApp.value.blockTimeSlots
    : editForm.value.allowedTimeSlots
  const slot = sourceList?.[index]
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
        editForm.value.allowedTimeSlots?.splice(index, 1)
      }
    },
  })
}

const deleteAppBlockTimeSlot = (index: number) => {
  editingBlockedApp.value.blockTimeSlots?.splice(index, 1)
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

  if (editingTimeSlotTarget.value === 'blockedApp') {
    if (!editingBlockedApp.value.blockTimeSlots) {
      editingBlockedApp.value.blockTimeSlots = []
    }
    if (editingTimeSlotIndex.value >= 0) {
      editingBlockedApp.value.blockTimeSlots[editingTimeSlotIndex.value] = slot
    }
    else {
      editingBlockedApp.value.blockTimeSlots.push(slot)
    }
  }
  else {
    if (!editForm.value.allowedTimeSlots) {
      editForm.value.allowedTimeSlots = []
    }
    if (editingTimeSlotIndex.value >= 0) {
      editForm.value.allowedTimeSlots[editingTimeSlotIndex.value] = slot
    }
    else {
      editForm.value.allowedTimeSlots.push(slot)
    }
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

const formatDaysOfWeek = (days: number[]) => {
  if (!days || days.length === 7) return '每天'
  if (days.length === 0) return '无'
  return days.map(d => weekDays[d]).join('、')
}

// ============ 应用禁用管理 ============
const openAddBlockedApp = () => {
  editingBlockedApp.value = {
    name: '',
    processName: '',
    executablePath: '',
    isEnabled: true,
    enableBlockTimeSlots: false,
    blockTimeSlots: [],
    blockCount: 0,
  }
  editingBlockedAppIndex.value = -1
  blockedAppPopupRef.value?.open()
}

const openEditBlockedApp = (index: number) => {
  const app = editForm.value.blockedApps?.[index]
  if (app) {
    editingBlockedApp.value = JSON.parse(JSON.stringify(app))
    if (!editingBlockedApp.value.blockTimeSlots) {
      editingBlockedApp.value.blockTimeSlots = []
    }
    editingBlockedAppIndex.value = index
    blockedAppPopupRef.value?.open()
  }
}

const deleteBlockedApp = (index: number) => {
  uni.showModal({
    title: '确认删除',
    content: '从禁用列表移除该应用？',
    success: (res) => {
      if (res.confirm) {
        editForm.value.blockedApps?.splice(index, 1)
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

  const app: BlockedAppInScenario = {
    name,
    processName,
    executablePath: editingBlockedApp.value.executablePath?.trim() || undefined,
    isEnabled: editingBlockedApp.value.isEnabled ?? true,
    enableBlockTimeSlots: editingBlockedApp.value.enableBlockTimeSlots ?? false,
    blockTimeSlots: editingBlockedApp.value.blockTimeSlots || [],
    blockCount: editingBlockedApp.value.blockCount ?? 0,
  }

  if (!editForm.value.blockedApps) {
    editForm.value.blockedApps = []
  }

  if (editingBlockedAppIndex.value >= 0) {
    editForm.value.blockedApps[editingBlockedAppIndex.value] = app
  }
  else {
    editForm.value.blockedApps.push(app)
  }
  blockedAppPopupRef.value?.close()
}

// 从应用统计添加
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
    enableBlockTimeSlots: false,
    blockTimeSlots: [],
    blockCount: 0,
  }
  editingBlockedAppIndex.value = -1
  appUsagePopupRef.value?.close()
  blockedAppPopupRef.value?.open()
}

// 输入处理
const handleNameChange = (e: any) => editForm.value.name = e.detail.value
const handleDescriptionChange = (e: any) => editForm.value.description = e.detail.value

const handleMaxDailyMinutesChange = (e: any) => {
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
const handleMaxDailyMinutesBlur = () => {
  editForm.value.maxDailyMinutes = clampNumber(
    editForm.value.maxDailyMinutes,
    SETTINGS_LIMITS.maxDailyMinutes.min,
    SETTINGS_LIMITS.maxDailyMinutes.max,
    SETTINGS_LIMITS.maxDailyMinutes.default,
  )
}

const handleEnableDailyLimitChange = (e: any) => editForm.value.enableDailyLimit = e.detail.value
const handleEnableTimeSlotLimitChange = (e: any) => editForm.value.enableTimeSlotLimit = e.detail.value
const handleActionChange = (e: any) => editForm.value.actionOnTimeLimit = Number.parseInt(e.detail.value, 10) || 0
const handleIsEnabledChange = (e: any) => editForm.value.isEnabled = e.detail.value

const handleWarningSecondsChange = (e: any) => {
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
const handleWarningSecondsBlur = () => {
  editForm.value.timeLimitWarningSeconds = clampNumber(
    editForm.value.timeLimitWarningSeconds,
    SETTINGS_LIMITS.timeLimitWarningSeconds.min,
    SETTINGS_LIMITS.timeLimitWarningSeconds.max,
    SETTINGS_LIMITS.timeLimitWarningSeconds.default,
  )
}

const handleDelaySecondsChange = (e: any) => {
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
const handleDelaySecondsBlur = () => {
  editForm.value.timeLimitActionDelaySeconds = clampNumber(
    editForm.value.timeLimitActionDelaySeconds,
    SETTINGS_LIMITS.timeLimitActionDelaySeconds.min,
    SETTINGS_LIMITS.timeLimitActionDelaySeconds.max,
    SETTINGS_LIMITS.timeLimitActionDelaySeconds.default,
  )
}

// 时段输入处理
const handleSlotStartTimeChange = (e: any) => editingTimeSlot.value.startTime = e.detail.value
const handleSlotEndTimeChange = (e: any) => editingTimeSlot.value.endTime = e.detail.value
const handleSlotDescriptionChange = (e: any) => editingTimeSlot.value.description = e.detail.value

// 应用输入处理
const handleAppNameChange = (e: any) => editingBlockedApp.value.name = e.detail.value
const handleAppProcessChange = (e: any) => editingBlockedApp.value.processName = e.detail.value
const handleAppPathChange = (e: any) => editingBlockedApp.value.executablePath = e.detail.value
const handleAppEnabledChange = (e: any) => editingBlockedApp.value.isEnabled = e.detail.value
const handleAppEnableTimeSlotsChange = (e: any) => editingBlockedApp.value.enableBlockTimeSlots = e.detail.value

const actionText = computed(() => {
  const action = editForm.value.actionOnTimeLimit ?? RemoteActionType.LockScreen
  return action === RemoteActionType.LockScreen ? '锁定屏幕' : '关闭电脑'
})
</script>

<template>
  <view class="rounded-2xl bg-white p-6 shadow-lg">
    <!-- 头部 -->
    <view class="mb-6 flex items-center justify-between">
      <text class="text-xl font-bold text-gray-800">场景管理</text>
      <button
        v-if="editMode === 'none'"
        class="rounded-lg bg-indigo-100 px-4 py-2 text-sm font-medium text-indigo-600 transition-opacity active:opacity-70"
        @tap="enterAddMode"
      >
        添加场景
      </button>
      <button
        v-else
        class="rounded-lg bg-gray-100 px-4 py-2 text-sm font-medium text-gray-600 transition-opacity active:opacity-70"
        @tap="cancelEdit"
      >
        取消
      </button>
    </view>

    <!-- 场景列表（仅在非编辑模式显示） -->
    <view v-if="editMode === 'none'">
      <view v-if="!appStore.selectedDeviceId" class="py-4 text-center text-gray-500">
        <text>请先选择设备</text>
      </view>

      <view v-else-if="scenarioTemplates.length === 0" class="py-4 text-center text-gray-500">
        <text>暂无场景，点击上方按钮添加</text>
      </view>

      <view v-else class="space-y-3">
        <view
          v-for="scenario in scenarioTemplates"
          :key="scenario.id"
          class="rounded-xl border border-gray-100 bg-gray-50 p-4 transition-all active:scale-[0.99]"
          :class="activeScenarioId === scenario.id ? 'ring-2 ring-indigo-500' : ''"
        >
          <view class="flex items-start justify-between">
            <view class="flex-1">
              <view class="flex items-center gap-2">
                <text class="text-base font-semibold text-gray-800">{{ scenario.name }}</text>
                <text
                  v-if="activeScenarioId === scenario.id"
                  class="rounded-full bg-indigo-100 px-2 py-0.5 text-xs text-indigo-600"
                >
                  当前激活
                </text>
                <text
                  v-if="!scenario.isEnabled"
                  class="rounded-full bg-gray-200 px-2 py-0.5 text-xs text-gray-500"
                >
                  已禁用
                </text>
              </view>
              <text v-if="scenario.description" class="mt-1 text-sm text-gray-500">
                {{ scenario.description }}
              </text>
              <view class="mt-2 flex flex-wrap gap-2 text-xs text-gray-500">
                <text v-if="scenario.enableDailyLimit" class="rounded bg-blue-50 px-2 py-1 text-blue-600">
                  {{ scenario.maxDailyMinutes }}分钟
                </text>
                <text v-if="scenario.enableTimeSlotLimit" class="rounded bg-green-50 px-2 py-1 text-green-600">
                  {{ scenario.allowedTimeSlots?.length || 0 }}个时段
                </text>
                <text v-if="scenario.blockedAppsCount > 0" class="rounded bg-red-50 px-2 py-1 text-red-600">
                  禁用{{ scenario.blockedAppsCount }}个应用
                </text>
              </view>
            </view>
            <view class="flex flex-col gap-2">
              <button
                v-if="activeScenarioId === scenario.id"
                class="rounded-lg bg-gray-200 px-3 py-1.5 text-xs font-medium text-gray-700 transition-opacity active:opacity-80"
                :disabled="isLoading"
                @tap.stop="closeScenario"
              >
                关闭
              </button>
              <button
                v-else
                class="rounded-lg bg-indigo-500 px-3 py-1.5 text-xs font-medium text-white transition-opacity active:opacity-80"
                :disabled="isLoading || !scenario.isEnabled"
                @tap.stop="activateScenario(scenario.id)"
              >
                激活
              </button>
              <button
                class="rounded-lg bg-orange-100 px-3 py-1.5 text-xs font-medium text-orange-600 transition-opacity active:opacity-80"
                @tap.stop="enterEditMode(scenario as ScenarioTemplateInfo)"
              >
                编辑
              </button>
              <button
                class="rounded-lg bg-red-100 px-3 py-1.5 text-xs font-medium text-red-600 transition-opacity active:opacity-80"
                @tap.stop="confirmDelete(scenario.id)"
              >
                删除
              </button>
            </view>
          </view>
        </view>
      </view>
    </view>

    <!-- 场景配置面板（添加/编辑模式显示） -->
    <view v-else class="space-y-5">
      <view class="mb-4">
        <text class="text-lg font-semibold text-gray-800">
          {{ editMode === 'add' ? '添加场景' : '编辑场景' }}
        </text>
      </view>

      <!-- 标签页导航 -->
      <view class="mb-4 flex border-b border-gray-200">
        <button
          class="flex-1 py-3 text-sm font-medium transition-colors"
          :class="currentEditTab === 'basic' ? 'border-b-2 border-indigo-500 text-indigo-600' : 'text-gray-500'"
          @tap="currentEditTab = 'basic'"
        >
          基本信息
        </button>
        <button
          class="flex-1 py-3 text-sm font-medium transition-colors"
          :class="currentEditTab === 'timeSlots' ? 'border-b-2 border-indigo-500 text-indigo-600' : 'text-gray-500'"
          @tap="currentEditTab = 'timeSlots'"
        >
          时段限制
        </button>
        <button
          class="flex-1 py-3 text-sm font-medium transition-colors"
          :class="currentEditTab === 'blockedApps' ? 'border-b-2 border-indigo-500 text-indigo-600' : 'text-gray-500'"
          @tap="currentEditTab = 'blockedApps'"
        >
          应用禁用
        </button>
      </view>

      <!-- 基本信息标签页 -->
      <view v-if="currentEditTab === 'basic'" class="space-y-5">
        <view class="flex flex-col gap-2">
          <text class="text-sm font-medium text-gray-700">场景名称</text>
          <input
            type="text"
            :value="editForm.name"
            class="rounded-lg border border-gray-300 px-3 py-0 text-sm text-gray-800"
            placeholder="请输入场景名称"
            @input="handleNameChange"
          >
        </view>

        <view class="flex flex-col gap-2">
          <text class="text-sm font-medium text-gray-700">描述</text>
          <textarea
            :value="editForm.description"
            class="h-20 rounded-lg border border-gray-300 px-3 py-0 text-sm text-gray-800"
            placeholder="可选：输入场景描述"
            @input="handleDescriptionChange"
          />
        </view>

        <view class="flex flex-col gap-2">
          <text class="text-sm font-medium text-gray-700">每日使用时长（1-1440 分钟）</text>
          <view class="flex items-center gap-3">
            <input
              type="number"
              :value="editForm.maxDailyMinutes"
              class="rounded-lg border border-gray-300 px-3 py-0 text-sm text-gray-800"
              placeholder="120"
              @input="handleMaxDailyMinutesChange"
              @blur="handleMaxDailyMinutesBlur"
            >
            <text class="whitespace-nowrap text-sm text-gray-500">分钟</text>
          </view>
        </view>

        <view class="flex items-center justify-between py-2">
          <text class="text-sm font-medium text-gray-700">启用每日时长限制</text>
          <switch
            :checked="editForm.enableDailyLimit"
            color="#667eea"
            @change="handleEnableDailyLimitChange"
          />
        </view>

        <view class="flex items-center justify-between py-2">
          <text class="text-sm font-medium text-gray-700">启用时段限制</text>
          <switch
            :checked="editForm.enableTimeSlotLimit"
            color="#667eea"
            @change="handleEnableTimeSlotLimitChange"
          />
        </view>

        <view class="flex flex-col gap-2">
          <text class="text-sm font-medium text-gray-700">超时动作</text>
          <picker
            mode="selector"
            :range="['锁定屏幕', '关闭电脑']"
            :value="editForm.actionOnTimeLimit ?? 0"
            @change="handleActionChange"
          >
            <view class="flex items-center justify-between rounded-lg border border-gray-300 bg-white px-3 py-2">
              <text class="text-sm text-gray-800">{{ actionText }}</text>
              <text class="text-gray-400">▼</text>
            </view>
          </picker>
        </view>

        <view class="flex flex-col gap-2">
          <text class="text-sm font-medium text-gray-700">超时前提醒时间（0-600 秒）</text>
          <view class="flex items-center gap-3">
            <input
              type="number"
              :value="editForm.timeLimitWarningSeconds"
              class="rounded-lg border border-gray-300 px-3 py-0 text-sm text-gray-800"
              placeholder="60"
              @input="handleWarningSecondsChange"
              @blur="handleWarningSecondsBlur"
            >
            <text class="whitespace-nowrap text-sm text-gray-500">秒（0表示不提醒）</text>
          </view>
        </view>

        <view class="flex flex-col gap-2">
          <text class="text-sm font-medium text-gray-700">超时后延迟执行时间（0-3600 秒）</text>
          <view class="flex items-center gap-3">
            <input
              type="number"
              :value="editForm.timeLimitActionDelaySeconds"
              class="rounded-lg border border-gray-300 px-3 py-0 text-sm text-gray-800"
              placeholder="60"
              @input="handleDelaySecondsChange"
              @blur="handleDelaySecondsBlur"
            >
            <text class="whitespace-nowrap text-sm text-gray-500">秒（0表示立即执行）</text>
          </view>
        </view>

        <view class="flex items-center justify-between py-2">
          <text class="text-sm font-medium text-gray-700">启用场景</text>
          <switch
            :checked="editForm.isEnabled"
            color="#667eea"
            @change="handleIsEnabledChange"
          />
        </view>
      </view>

      <!-- 时段限制标签页 -->
      <view v-if="currentEditTab === 'timeSlots'" class="space-y-4">
        <view class="flex items-center justify-between">
          <text class="text-sm text-gray-500">已设置 {{ editForm.allowedTimeSlots?.length || 0 }} 个时段</text>
          <button
            class="rounded-lg bg-indigo-500 px-4 py-2 text-sm font-medium text-white"
            @tap="openAddTimeSlot('scenario')"
          >
            + 添加时段
          </button>
        </view>

        <view v-if="!editForm.allowedTimeSlots?.length" class="py-8 text-center text-gray-500">
          <text>暂无时段，点击上方添加</text>
        </view>
        <view v-else class="space-y-3">
          <view
            v-for="(slot, index) in editForm.allowedTimeSlots"
            :key="index"
            class="rounded-xl border border-gray-200 bg-gray-50 p-4"
          >
            <view class="flex items-center justify-between">
              <view class="flex-1">
                <view class="flex items-center gap-2">
                  <text class="text-base font-semibold text-gray-800">{{ slot.startTime }} - {{ slot.endTime }}</text>
                </view>
                <text class="mt-1 block text-sm text-gray-500">{{ formatDaysOfWeek(slot.daysOfWeek) }}</text>
                <text v-if="slot.description" class="mt-1 block text-xs text-gray-400">{{ slot.description }}</text>
              </view>
              <view class="flex flex-col gap-2">
                <button
                  class="rounded-lg bg-orange-100 px-3 py-1.5 text-xs font-medium text-orange-600"
                  @tap="openEditTimeSlot(index, 'scenario')"
                >
                  编辑
                </button>
                <button
                  class="rounded-lg bg-red-100 px-3 py-1.5 text-xs font-medium text-red-600"
                  @tap="deleteTimeSlot(index)"
                >
                  删除
                </button>
              </view>
            </view>
          </view>
        </view>
      </view>

      <!-- 应用禁用标签页 -->
      <view v-if="currentEditTab === 'blockedApps'" class="space-y-4">
        <view class="flex items-center justify-between gap-2">
          <text class="text-sm text-gray-500">已设置 {{ editForm.blockedApps?.length || 0 }} 个应用</text>
          <view class="flex gap-2">
            <button
              class="rounded-lg bg-indigo-500 px-3 py-2 text-sm font-medium text-white"
              @tap="openAppUsageSelector"
            >
              + 从统计添加
            </button>
            <button
              class="rounded-lg bg-indigo-100 px-3 py-2 text-sm font-medium text-indigo-600"
              @tap="openAddBlockedApp"
            >
              + 手动添加
            </button>
          </view>
        </view>

        <view v-if="!editForm.blockedApps?.length" class="py-8 text-center text-gray-500">
          <text>暂无禁用应用，点击上方添加</text>
        </view>
        <view v-else class="space-y-3">
          <view
            v-for="(app, index) in editForm.blockedApps"
            :key="`${app.processName}-${index}`"
            class="rounded-xl border border-gray-200 bg-gray-50 p-4"
            :class="!app.isEnabled ? 'opacity-60' : ''"
          >
            <view class="flex items-center justify-between">
              <view class="flex-1 pr-2">
                <view class="flex flex-wrap items-center gap-2">
                  <text class="text-base font-semibold text-gray-800">{{ app.name }}</text>
                  <text
                    v-if="app.enableBlockTimeSlots && app.blockTimeSlots?.length"
                    class="rounded-full bg-orange-100 px-2 py-0.5 text-xs text-orange-600"
                  >
                    {{ app.blockTimeSlots.length }}个禁用时段
                  </text>
                  <text
                    v-else
                    class="rounded-full bg-blue-50 px-2 py-0.5 text-xs text-blue-600"
                  >
                    全天禁用
                  </text>
                  <text
                    v-if="app.blockCount > 0"
                    class="rounded-full bg-red-50 px-2 py-0.5 text-xs text-red-500"
                  >
                    已阻止 {{ app.blockCount }} 次
                  </text>
                  <text
                    v-if="!app.isEnabled"
                    class="rounded-full bg-gray-200 px-2 py-0.5 text-xs text-gray-500"
                  >
                    已停用
                  </text>
                </view>
                <text class="mt-1 block text-sm text-gray-500">{{ app.processName }}</text>
                <text v-if="app.executablePath" class="mt-0.5 block truncate text-xs text-gray-400">
                  {{ app.executablePath }}
                </text>
              </view>
              <view class="flex flex-col gap-2">
                <button
                  class="rounded-lg bg-orange-100 px-3 py-1.5 text-xs font-medium text-orange-600"
                  @tap="openEditBlockedApp(index)"
                >
                  编辑
                </button>
                <button
                  class="rounded-lg bg-red-100 px-3 py-1.5 text-xs font-medium text-red-600"
                  @tap="deleteBlockedApp(index)"
                >
                  删除
                </button>
              </view>
            </view>
          </view>
        </view>
      </view>

      <!-- 保存按钮 -->
      <button
        class="mt-4 w-full rounded-xl bg-gradient-to-r from-indigo-500 to-purple-600 py-4 font-semibold text-white transition-opacity active:opacity-90"
        @tap="handleSave"
      >
        {{ editMode === 'add' ? '添加场景' : '保存修改' }}
      </button>
    </view>

    <!-- 应用编辑弹窗 -->
    <UniPopup ref="blockedAppPopupRef" type="dialog">
      <UniPopupDialog
        :title="editingBlockedAppIndex >= 0 ? '编辑应用' : '添加应用'"
        type="info"
        :before-close="true"
        @confirm="saveBlockedApp"
        @close="blockedAppPopupRef?.close()"
      >
        <view class="max-h-[60vh] space-y-4 overflow-y-auto p-2">
          <view>
            <text class="mb-1 block text-sm text-gray-600">应用名称</text>
            <input
              type="text"
              :value="editingBlockedApp.name"
              class="w-full rounded-lg border border-gray-300 px-3 py-0 text-sm"
              placeholder="应用显示名称"
              @input="handleAppNameChange"
            >
          </view>
          <view>
            <text class="mb-1 block text-sm text-gray-600">进程名（不含 .exe）</text>
            <input
              type="text"
              :value="editingBlockedApp.processName"
              class="w-full rounded-lg border border-gray-300 px-3 py-0 text-sm"
              placeholder="例如: Weixin"
              @input="handleAppProcessChange"
            >
          </view>
          <view>
            <text class="mb-1 block text-sm text-gray-600">可执行路径（可选）</text>
            <input
              type="text"
              :value="editingBlockedApp.executablePath"
              class="w-full rounded-lg border border-gray-300 px-3 py-0 text-sm"
              placeholder="可选，用于精确匹配"
              @input="handleAppPathChange"
            >
          </view>
          <view class="flex items-center justify-between">
            <text class="text-sm text-gray-600">启用此禁用规则</text>
            <switch
              :checked="editingBlockedApp.isEnabled"
              color="#667eea"
              @change="handleAppEnabledChange"
            />
          </view>
          <view class="flex items-center justify-between">
            <text class="text-sm text-gray-600">仅在指定时段禁用</text>
            <switch
              :checked="editingBlockedApp.enableBlockTimeSlots"
              color="#667eea"
              @change="handleAppEnableTimeSlotsChange"
            />
          </view>

          <!-- 应用专属禁用时段列表 -->
          <view v-if="editingBlockedApp.enableBlockTimeSlots" class="space-y-2 rounded-lg bg-gray-50 p-2">
            <view class="flex items-center justify-between">
              <text class="text-xs font-medium text-gray-600">禁用时段（留空表示全天）</text>
              <button
                class="rounded bg-indigo-500 px-2 py-1 text-xs text-white"
                @tap="openAddTimeSlot('blockedApp')"
              >
                + 添加时段
              </button>
            </view>
            <view v-if="!editingBlockedApp.blockTimeSlots?.length" class="py-2 text-center text-xs text-gray-400">
              <text>暂无禁用时段</text>
            </view>
            <view v-else class="space-y-1.5">
              <view
                v-for="(slot, sIdx) in editingBlockedApp.blockTimeSlots"
                :key="sIdx"
                class="flex items-center justify-between rounded border border-gray-200 bg-white px-2 py-1.5 text-xs"
              >
                <view class="flex-1">
                  <text class="font-medium text-gray-800">{{ slot.startTime }} - {{ slot.endTime }}</text>
                  <text class="ml-1 text-gray-500">{{ formatDaysOfWeek(slot.daysOfWeek) }}</text>
                </view>
                <view class="flex gap-2">
                  <text class="text-orange-500" @tap="openEditTimeSlot(sIdx, 'blockedApp')">编辑</text>
                  <text class="text-red-500" @tap="deleteAppBlockTimeSlot(sIdx)">删除</text>
                </view>
              </view>
            </view>
          </view>
        </view>
      </UniPopupDialog>
    </UniPopup>

    <!-- 应用统计选择器 -->
    <UniPopup ref="appUsagePopupRef" type="bottom">
      <view class="max-h-[70vh] rounded-t-2xl bg-white p-6">
        <view class="mb-4 flex items-center justify-between">
          <text class="text-lg font-bold text-gray-800">选择应用</text>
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

    <!-- 时段编辑弹窗（置于应用弹窗之后确保叠层在最上） -->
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
  </view>
</template>

<style lang="scss" scoped>
input, textarea {
  -webkit-appearance: none;
}
</style>
