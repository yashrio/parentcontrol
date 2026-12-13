<script setup lang="ts">
import type { BlockedAppInScenario, ScenarioTemplate, ScenarioTemplateInfo, TimeSlot } from '@/types'
import { ref } from 'vue'
import AppButton from '@/components/ui/AppButton.vue'
import AppDialog from '@/components/ui/AppDialog.vue'
import AppIcon from '@/components/ui/AppIcon.vue'
import AppLogoTile from '@/components/ui/AppLogoTile.vue'
import AppSegmented from '@/components/ui/AppSegmented.vue'
import AppSheet from '@/components/ui/AppSheet.vue'
import AppSwitchRow from '@/components/ui/AppSwitchRow.vue'
import AppUsagePicker from '@/components/ui/AppUsagePicker.vue'
import NativeTag from '@/components/ui/NativeTag'
import NumberField from '@/components/ui/NumberField.vue'
import PageHeader from '@/components/ui/PageHeader.vue'
import TimeSlotDialog from '@/components/ui/TimeSlotDialog.vue'
import { useScenarioManager } from '@/composables/useScenarioManager'
import { RemoteActionType } from '@/types'
import { clampNumber, normalizeProcessName, SETTINGS_LIMITS } from '@/utils/settingsLimits'
import ScenarioTimeline from './ScenarioTimeline.vue'

// 场景页：一套限制规则存成一个场景，启用后立即生效。添加和修改在弹出的面板里完成。

// 输入框里现在的文字
function valueOf(event: Event) {
  return (event.target as HTMLInputElement).value
}
const {
  scenarioTemplates,
  activeScenarioId,
  supportsScenarios,
  isLoading,
  activateScenario,
  closeScenario,
  addScenario,
  updateScenario,
  deleteScenario,
} = useScenarioManager()

type EditTab = 'basic' | 'timeSlots' | 'blockedApps'
// 数字输入框在输入过程中允许先空着
type NumberInput = number | ''

interface ScenarioForm {
  id: string
  name: string
  description: string
  isEnabled: boolean
  maxDailyMinutes: NumberInput
  enableDailyLimit: boolean
  enableTimeSlotLimit: boolean
  allowedTimeSlots: TimeSlot[]
  actionOnTimeLimit: RemoteActionType
  timeLimitWarningSeconds: NumberInput
  timeLimitActionDelaySeconds: NumberInput
  blockedApps: BlockedAppInScenario[]
}

const limits = SETTINGS_LIMITS

const editTabs: { label: string, value: number | string }[] = [
  { label: '基本信息', value: 'basic' },
  { label: '时段限制', value: 'timeSlots' },
  { label: '应用禁用', value: 'blockedApps' },
]

const actionOptions = [
  { label: '锁定屏幕', value: RemoteActionType.LockScreen },
  { label: '关闭电脑', value: RemoteActionType.Shutdown },
]

const editMode = ref<'none' | 'add' | 'edit'>('none')
const currentEditTab = ref<EditTab>('basic')
const saving = ref(false)
const editSheetRef = ref<InstanceType<typeof AppSheet>>()

const editForm = ref<ScenarioForm>(emptyForm())

function emptyForm(): ScenarioForm {
  return {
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
}

function openSheet(mode: 'add' | 'edit', form: ScenarioForm) {
  editForm.value = form
  currentEditTab.value = 'basic'
  editMode.value = mode
  editSheetRef.value?.open()
}

// 进入添加模式
function enterAddMode() {
  openSheet('add', emptyForm())
}

// 进入编辑模式
function enterEditMode(scenario: ScenarioTemplateInfo) {
  openSheet('edit', {
    id: scenario.id,
    name: scenario.name,
    description: scenario.description || '',
    isEnabled: scenario.isEnabled,
    maxDailyMinutes: clampNumber(
      scenario.maxDailyMinutes,
      limits.maxDailyMinutes.min,
      limits.maxDailyMinutes.max,
      limits.maxDailyMinutes.default,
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
      limits.timeLimitWarningSeconds.min,
      limits.timeLimitWarningSeconds.max,
      limits.timeLimitWarningSeconds.default,
    ),
    timeLimitActionDelaySeconds: clampNumber(
      scenario.timeLimitActionDelaySeconds,
      limits.timeLimitActionDelaySeconds.min,
      limits.timeLimitActionDelaySeconds.max,
      limits.timeLimitActionDelaySeconds.default,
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
  })
}

function cancelEdit() {
  editSheetRef.value?.close()
}

// 保存场景。电脑确认成功后才关掉编辑面板，失败时保留已经填的内容。
async function handleSave() {
  if (saving.value) {
    return
  }
  if (!editForm.value.name?.trim()) {
    uni.showToast({ title: '请输入场景名称', icon: 'none' })
    return
  }

  // 输入框失焦时已经按范围修正过；这里再统一修正一次，防止填完直接点保存
  const form = editForm.value
  form.maxDailyMinutes = clampNumber(
    form.maxDailyMinutes,
    limits.maxDailyMinutes.min,
    limits.maxDailyMinutes.max,
    limits.maxDailyMinutes.default,
  )
  form.timeLimitWarningSeconds = clampNumber(
    form.timeLimitWarningSeconds,
    limits.timeLimitWarningSeconds.min,
    limits.timeLimitWarningSeconds.max,
    limits.timeLimitWarningSeconds.default,
  )
  form.timeLimitActionDelaySeconds = clampNumber(
    form.timeLimitActionDelaySeconds,
    limits.timeLimitActionDelaySeconds.min,
    limits.timeLimitActionDelaySeconds.max,
    limits.timeLimitActionDelaySeconds.default,
  )

  saving.value = true
  let saved = false
  try {
    saved = editMode.value === 'add'
      ? await addScenario(form as Partial<ScenarioTemplate>)
      : await updateScenario(form as unknown as ScenarioTemplate)
  }
  finally {
    saving.value = false
  }

  if (saved) {
    cancelEdit()
  }
}

// 确认删除
function confirmDelete(scenarioId: string) {
  uni.showModal({
    title: '删除场景',
    content: '删除后无法恢复，是否确认？',
    confirmColor: '#dc2626',
    success: (res) => {
      if (res.confirm) {
        deleteScenario(scenarioId)
      }
    },
  })
}

function onActionChange(value: number | string) {
  editForm.value.actionOnTimeLimit = Number(value)
}

const weekDays = ['日', '一', '二', '三', '四', '五', '六']

function formatDaysOfWeek(days: number[]) {
  if (!days || days.length === 7) {
    return '每天'
  }
  if (days.length === 0) {
    return '无'
  }
  return days.map(d => weekDays[d]).join('、')
}

// ============ 时段（场景允许时段 & 单个应用的禁用时段共用一个弹窗） ============
const timeSlotDialogRef = ref<InstanceType<typeof TimeSlotDialog>>()
const timeSlotIndex = ref(-1)
const timeSlotTarget = ref<'scenario' | 'blockedApp'>('scenario')

function openAddTimeSlot(target: 'scenario' | 'blockedApp' = 'scenario') {
  timeSlotTarget.value = target
  timeSlotIndex.value = -1
  timeSlotDialogRef.value?.open()
}

function openEditTimeSlot(index: number, target: 'scenario' | 'blockedApp' = 'scenario') {
  const sourceList = target === 'blockedApp'
    ? editingBlockedApp.value.blockTimeSlots
    : editForm.value.allowedTimeSlots
  const slot = sourceList?.[index]
  if (slot) {
    timeSlotTarget.value = target
    timeSlotIndex.value = index
    timeSlotDialogRef.value?.open(slot)
  }
}

// 时段弹窗保存后，放回原来编辑的那张列表
function onTimeSlotSave(slot: TimeSlot) {
  if (timeSlotTarget.value === 'blockedApp') {
    if (!editingBlockedApp.value.blockTimeSlots) {
      editingBlockedApp.value.blockTimeSlots = []
    }
    if (timeSlotIndex.value >= 0) {
      editingBlockedApp.value.blockTimeSlots[timeSlotIndex.value] = slot
    }
    else {
      editingBlockedApp.value.blockTimeSlots.push(slot)
    }
  }
  else {
    if (timeSlotIndex.value >= 0) {
      editForm.value.allowedTimeSlots[timeSlotIndex.value] = slot
    }
    else {
      editForm.value.allowedTimeSlots.push(slot)
    }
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

// ============ 应用禁用 ============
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
const blockedAppDialogRef = ref<InstanceType<typeof AppDialog>>()
const appUsagePickerRef = ref<InstanceType<typeof AppUsagePicker>>()

function fillBlockedApp(app: Partial<BlockedAppInScenario>) {
  editingBlockedApp.value = {
    name: '',
    executablePath: '',
    blockCount: 0,
    ...app,
    blockTimeSlots: app.blockTimeSlots || [],
  }
}

function openAddBlockedApp() {
  fillBlockedApp({
    name: '',
    processName: '',
    isEnabled: true,
    enableBlockTimeSlots: false,
  })
  editingBlockedAppIndex.value = -1
  blockedAppDialogRef.value?.open()
}

function selectAppFromUsage(usage: { appName: string, processName: string, executablePath?: string }) {
  const processName = normalizeProcessName(usage.processName)
  fillBlockedApp({
    name: usage.appName || processName,
    processName,
    executablePath: usage.executablePath || '',
    isEnabled: true,
    enableBlockTimeSlots: false,
  })
  editingBlockedAppIndex.value = -1
  blockedAppDialogRef.value?.open()
}

function openEditBlockedApp(index: number) {
  const app = editForm.value.blockedApps[index]
  if (app) {
    fillBlockedApp(JSON.parse(JSON.stringify(app)))
    editingBlockedAppIndex.value = index
    blockedAppDialogRef.value?.open()
  }
}

function deleteBlockedApp(index: number) {
  uni.showModal({
    title: '确认删除',
    content: '从禁用列表移除该应用？',
    confirmColor: '#dc2626',
    success: (res) => {
      if (res.confirm) {
        editForm.value.blockedApps.splice(index, 1)
      }
    },
  })
}

function saveBlockedApp() {
  const form = editingBlockedApp.value
  const processName = normalizeProcessName(form.processName)
  const name = form.name?.trim() || processName
  if (!processName) {
    uni.showToast({ title: '请填写进程名', icon: 'none' })
    return
  }

  const app: BlockedAppInScenario = {
    name,
    processName,
    executablePath: form.executablePath?.trim() || undefined,
    isEnabled: form.isEnabled ?? true,
    enableBlockTimeSlots: form.enableBlockTimeSlots ?? false,
    blockTimeSlots: form.blockTimeSlots || [],
    blockCount: form.blockCount ?? 0,
  }

  if (editingBlockedAppIndex.value >= 0) {
    editForm.value.blockedApps[editingBlockedAppIndex.value] = app
  }
  else {
    editForm.value.blockedApps.push(app)
  }
  blockedAppDialogRef.value?.close()
}

function deleteAppBlockTimeSlot(index: number) {
  editingBlockedApp.value.blockTimeSlots?.splice(index, 1)
}
</script>

<template>
  <view>
    <PageHeader
      title="场景"
      description="一套限制规则存成一个场景，比如“学习日”“周末”。点“启用”马上切换。"
    >
      <template #action>
        <AppButton kind="primary" :disabled="!supportsScenarios" @click="enterAddMode">
          添加场景
        </AppButton>
      </template>
    </PageHeader>

    <!-- 旧版电脑端不支持场景指令，对它发这类指令会重置电脑上的设置 -->
    <view v-if="!supportsScenarios" class="app-note mt-7">
      <AppIcon name="circle-alert" />
      <view>
        <view class="font-medium">
          这台电脑的客户端版本过低，不支持场景
        </view>
        <view>把电脑端升级到最新版本后，这里会出现场景管理。</view>
      </view>
    </view>

    <view
      v-else-if="scenarioTemplates.length === 0"
      class="app-panel mt-7 flex flex-col items-center gap-2 py-16 text-center"
    >
      <view class="ic-tile ic-tile--48 ic-tile--glyph mb-2" aria-hidden="true">
        <AppIcon name="sliders-horizontal" :size="24" />
      </view>
      <text class="t-body font-medium">还没有场景</text>
      <text class="t-small muted">点“添加场景”，把常用的几套规则存起来。</text>
    </view>

    <!-- 场景卡片：名字和状态、一天里能用的时段、几条规则、操作 -->
    <view v-else class="scenario-grid mt-7">
      <view
        v-for="scenario in scenarioTemplates"
        :key="scenario.id"
        class="scenario-card"
        :class="activeScenarioId === scenario.id ? 'scenario-card--on' : ''"
      >
        <view class="min-w-0">
          <NativeTag tag="h2" class="scenario-card__title">
            <text class="scenario-card__name">{{ scenario.name }}</text>
            <view v-if="activeScenarioId === scenario.id" class="pill">
              <view class="h-2 w-2 shrink-0 rounded-full bg-ink" />
              使用中
            </view>
            <view v-else-if="!scenario.isEnabled" class="pill">
              已停用
            </view>
          </NativeTag>
          <view v-if="scenario.description" class="t-small mt-1">
            {{ scenario.description }}
          </view>
        </view>

        <ScenarioTimeline :slots="scenario.allowedTimeSlots" :all-day="!scenario.enableTimeSlotLimit" />

        <view class="flex flex-wrap gap-1.5">
          <view v-if="scenario.enableDailyLimit" class="pill">
            每天 {{ scenario.maxDailyMinutes }} 分钟
          </view>
          <view v-if="scenario.blockedAppsCount > 0" class="pill">
            禁用 {{ scenario.blockedAppsCount }} 个程序
          </view>
          <view class="pill">
            超时后{{ scenario.actionOnTimeLimit === RemoteActionType.Shutdown ? '关机' : '锁屏' }}
          </view>
        </view>

        <view class="scenario-card__actions">
          <AppButton v-if="activeScenarioId === scenario.id" :disabled="isLoading" @click="closeScenario">
            停用
          </AppButton>
          <AppButton
            v-else
            :disabled="isLoading || !scenario.isEnabled"
            @click="activateScenario(scenario.id)"
          >
            启用
          </AppButton>
          <view class="flex gap-0.5">
            <NativeTag
              tag="button"
              type="button"
              class="icon-btn"
              aria-label="编辑"
              @click="enterEditMode(scenario as ScenarioTemplateInfo)"
            >
              <AppIcon name="pencil" :size="18" />
            </NativeTag>
            <NativeTag
              tag="button"
              type="button"
              class="icon-btn text-red-600"
              aria-label="删除"
              @click="confirmDelete(scenario.id)"
            >
              <AppIcon name="trash-2" :size="18" />
            </NativeTag>
          </view>
        </view>
      </view>
    </view>

    <!-- 添加 / 编辑场景的面板 -->
    <AppSheet
      ref="editSheetRef"
      :title="editMode === 'add' ? '添加场景' : '编辑场景'"
      description="改完点保存，电脑确认后生效。"
    >
      <AppSegmented
        class="mb-5"
        :model-value="currentEditTab"
        :options="editTabs"
        label="编辑哪一部分"
        @update:model-value="currentEditTab = $event as EditTab"
      />

      <!-- 基本信息 -->
      <view v-if="currentEditTab === 'basic'" class="space-y-5">
        <view class="field">
          <label for="scenario-name">场景名称</label>
          <NativeTag
            id="scenario-name"
            tag="input"
            type="text"
            :value="editForm.name"
            placeholder="例如：学习日、周末"
            @input="editForm.name = valueOf($event)"
          />
        </view>

        <view class="field">
          <label for="scenario-description">描述</label>
          <NativeTag
            id="scenario-description"
            tag="textarea"
            rows="2"
            class="h-20 min-h-20"
            :value="editForm.description"
            placeholder="可不填，写一句什么时候用这个场景"
            @input="editForm.description = valueOf($event)"
          />
        </view>

        <NativeTag tag="label" class="field-row">
          <text class="field-label">每天可用</text>
          <NumberField
            v-model="editForm.maxDailyMinutes"
            unit="分钟"
            :min="limits.maxDailyMinutes.min"
            :max="limits.maxDailyMinutes.max"
            :fallback="limits.maxDailyMinutes.default"
          />
        </NativeTag>

        <AppSwitchRow v-model="editForm.enableDailyLimit" label="限制每天的时长" hint="用满当天的时长后执行超时动作" />

        <AppSwitchRow v-model="editForm.enableTimeSlotLimit" label="限制使用的时段" hint="只在“时段”里设定的时间内可用" />

        <view class="field-row">
          <text class="field-label">超时动作</text>
          <AppSegmented :model-value="editForm.actionOnTimeLimit" :options="actionOptions" label="超时动作" @update:model-value="onActionChange" />
        </view>

        <NativeTag tag="label" class="field-row">
          <view class="min-w-0">
            <text class="field-label">超时前提醒</text>
            <text class="field-hint">提前这么多秒提醒，0 表示不提醒</text>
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

        <AppSwitchRow v-model="editForm.isEnabled" label="允许切换到这个场景" hint="关掉后保留设置，但“启用”不能点" />
      </view>

      <!-- 时段 -->
      <view v-if="currentEditTab === 'timeSlots'" class="space-y-3">
        <view class="flex items-center justify-between gap-3">
          <text class="t-small muted">{{ editForm.enableTimeSlotLimit ? '只能在这些时段内使用' : '没有开时段限制，下面的时段暂不生效' }}</text>
          <AppButton small @click="openAddTimeSlot('scenario')">
            <AppIcon name="plus" :size="16" />
            添加时段
          </AppButton>
        </view>

        <view v-if="!editForm.allowedTimeSlots.length" class="empty-box">
          还没有时段
        </view>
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
            <NativeTag tag="button" type="button" class="icon-btn" aria-label="编辑时段" @click="openEditTimeSlot(index, 'scenario')">
              <AppIcon name="pencil" :size="18" />
            </NativeTag>
            <NativeTag tag="button" type="button" class="icon-btn text-red-600" aria-label="删除时段" @click="deleteTimeSlot(index)">
              <AppIcon name="trash-2" :size="18" />
            </NativeTag>
          </view>
        </view>
      </view>

      <!-- 禁用的程序 -->
      <view v-if="currentEditTab === 'blockedApps'" class="space-y-3">
        <view class="flex flex-wrap items-center justify-between gap-3">
          <text class="t-small muted">{{ editForm.blockedApps.length }} 个程序被禁用</text>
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

        <view v-if="!editForm.blockedApps.length" class="empty-box">
          还没有禁用的程序
        </view>
        <view
          v-for="(app, index) in editForm.blockedApps"
          :key="`${app.processName}-${index}`"
          class="list-row"
          :class="!app.isEnabled ? 'opacity-60' : ''"
        >
          <AppLogoTile :name="app.name" :process-name="app.processName" />
          <view class="min-w-0 flex-1">
            <text class="t-body block font-medium">{{ app.name }}</text>
            <text class="t-small muted block truncate font-mono">{{ app.processName }}</text>
          </view>
          <view class="flex shrink-0 items-center gap-0.5">
            <text v-if="app.blockCount > 0" class="t-small mr-2 text-red-600">已阻止 {{ app.blockCount }} 次</text>
            <NativeTag tag="button" type="button" class="icon-btn" aria-label="编辑程序" @click="openEditBlockedApp(index)">
              <AppIcon name="pencil" :size="18" />
            </NativeTag>
            <NativeTag tag="button" type="button" class="icon-btn text-red-600" aria-label="删除程序" @click="deleteBlockedApp(index)">
              <AppIcon name="trash-2" :size="18" />
            </NativeTag>
          </view>
        </view>
      </view>

      <template #footer>
        <view class="flex w-full gap-3">
          <AppButton block @click="cancelEdit">
            取消
          </AppButton>
          <AppButton kind="primary" block :disabled="saving" @click="handleSave">
            {{ saving ? '正在保存…' : (editMode === 'add' ? '添加场景' : '保存修改') }}
          </AppButton>
        </view>
      </template>
    </AppSheet>

    <!-- 程序编辑弹窗 -->
    <AppDialog
      ref="blockedAppDialogRef"
      :title="editingBlockedAppIndex >= 0 ? '编辑程序' : '添加程序'"
      :confirm-text="editingBlockedAppIndex >= 0 ? '保存' : '添加'"
      @confirm="saveBlockedApp"
      @close="blockedAppDialogRef?.close()"
    >
      <view class="space-y-5">
        <view class="field">
          <label for="blocked-app-name">程序名称</label>
          <NativeTag
            id="blocked-app-name"
            tag="input"
            type="text"
            :value="editingBlockedApp.name"
            placeholder="显示用的名字，例如 微信"
            @input="editingBlockedApp.name = valueOf($event)"
          />
        </view>
        <view class="field">
          <label for="blocked-app-process">进程名</label>
          <NativeTag
            id="blocked-app-process"
            tag="input"
            type="text"
            class="font-mono"
            :value="editingBlockedApp.processName"
            placeholder="不带 .exe，例如 Weixin"
            @input="editingBlockedApp.processName = valueOf($event)"
          />
        </view>
        <view class="field">
          <label for="blocked-app-path">程序路径</label>
          <NativeTag
            id="blocked-app-path"
            tag="input"
            type="text"
            class="font-mono"
            :value="editingBlockedApp.executablePath"
            placeholder="可不填，用来精确匹配"
            @input="editingBlockedApp.executablePath = valueOf($event)"
          />
        </view>

        <AppSwitchRow v-model="editingBlockedApp.isEnabled" label="禁用这个程序" />
        <AppSwitchRow v-model="editingBlockedApp.enableBlockTimeSlots" label="只在指定时段禁用" hint="关掉表示全天禁用" />

        <!-- 这个程序的禁用时段 -->
        <view v-if="editingBlockedApp.enableBlockTimeSlots" class="space-y-2">
          <view class="flex items-center justify-between gap-2">
            <text class="field-label">禁用时段</text>
            <AppButton small @click="openAddTimeSlot('blockedApp')">
              <AppIcon name="plus" :size="16" />
              添加
            </AppButton>
          </view>
          <view
            v-if="!editingBlockedApp.blockTimeSlots?.length" class="
              t-small muted
            "
          >
            没有时段，表示全天禁用
          </view>
          <view
            v-for="(slot, sIdx) in editingBlockedApp.blockTimeSlots"
            :key="sIdx"
            class="list-row"
          >
            <text class="t-body font-mono">{{ slot.startTime }} – {{ slot.endTime }}</text>
            <view class="flex shrink-0 items-center gap-2">
              <text class="t-small muted">{{ formatDaysOfWeek(slot.daysOfWeek) }}</text>
              <NativeTag tag="button" type="button" class="icon-btn" aria-label="编辑这个时段" @click="openEditTimeSlot(sIdx, 'blockedApp')">
                <AppIcon name="pencil" :size="18" />
              </NativeTag>
              <NativeTag
                tag="button" type="button" class="icon-btn text-red-600" aria-label="删除这个时段" @click="deleteAppBlockTimeSlot(sIdx)"
              >
                <AppIcon name="trash-2" :size="18" />
              </NativeTag>
            </view>
          </view>
        </view>
      </view>
    </AppDialog>

    <!-- 从使用记录选择程序 -->
    <AppUsagePicker ref="appUsagePickerRef" @select="selectAppFromUsage" />

    <!-- 时段编辑弹窗（放在程序弹窗之后，保证叠在它上面） -->
    <TimeSlotDialog ref="timeSlotDialogRef" @save="onTimeSlotSave" />
  </view>
</template>
