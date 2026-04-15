<script setup lang="ts">
import { ref } from 'vue'
import { useDeviceControl } from '@/composables/useDeviceControl'
import { useAppStore } from '@/stores/app'
import type { TimeSlot, ScheduledShutdownTime } from '@/types'
import UniPopup from '@dcloudio/uni-ui/lib/uni-popup/uni-popup.vue'
import UniPopupDialog from '@dcloudio/uni-ui/lib/uni-popup-dialog/uni-popup-dialog.vue'

const appStore = useAppStore()
const { saveConfig } = useDeviceControl()

// 编辑表单数据（与 appStore 分离，避免实时刷新覆盖）
const editForm = ref({
  maxDailyMinutes: 120,
  enableDailyLimit: true,
  enableTimeSlotLimit: false,
  allowedTimeSlots: [] as TimeSlot[],
  monitorIntervalSeconds: 5,
  actionOnTimeLimit: 0,
  timeLimitActionDelaySeconds: 60,
  enableScheduledShutdown: false,
  scheduledShutdowns: [] as ScheduledShutdownTime[],
})

// 进入编辑模式
function enterEditMode() {
  // 从当前配置复制数据到编辑表单
  editForm.value = {
    maxDailyMinutes: appStore.appConfig.maxDailyMinutes,
    enableDailyLimit: appStore.appConfig.enableDailyLimit,
    enableTimeSlotLimit: appStore.appConfig.enableTimeSlotLimit,
    allowedTimeSlots: JSON.parse(JSON.stringify(appStore.appConfig.allowedTimeSlots || [])),
    monitorIntervalSeconds: appStore.appConfig.monitorIntervalSeconds,
    actionOnTimeLimit: appStore.appConfig.actionOnTimeLimit,
    timeLimitActionDelaySeconds: appStore.appConfig.timeLimitActionDelaySeconds,
    enableScheduledShutdown: appStore.appConfig.enableScheduledShutdown,
    scheduledShutdowns: JSON.parse(JSON.stringify(appStore.appConfig.scheduledShutdowns || [])),
  }
  // 设置编辑状态，阻止实时刷新覆盖
  appStore.isConfigEditing = true
}

// 取消编辑
function cancelEdit() {
  appStore.isConfigEditing = false
}

// 保存配置
function handleSave() {
  // 将编辑表单数据同步到 appStore
  appStore.updateConfig({
    maxDailyMinutes: editForm.value.maxDailyMinutes,
    enableDailyLimit: editForm.value.enableDailyLimit,
    enableTimeSlotLimit: editForm.value.enableTimeSlotLimit,
    allowedTimeSlots: editForm.value.allowedTimeSlots,
    monitorIntervalSeconds: editForm.value.monitorIntervalSeconds,
    actionOnTimeLimit: editForm.value.actionOnTimeLimit,
    timeLimitActionDelaySeconds: editForm.value.timeLimitActionDelaySeconds,
    enableScheduledShutdown: editForm.value.enableScheduledShutdown,
    scheduledShutdowns: editForm.value.scheduledShutdowns,
  })
  // 保存到服务器
  saveConfig()
  // 退出编辑模式
  appStore.isConfigEditing = false
}

// ============ 时段管理 ============
const weekDays = ['日', '一', '二', '三', '四', '五', '六']
const editingTimeSlot = ref<Partial<TimeSlot>>({
  startTime: '08:00',
  endTime: '22:00',
  daysOfWeek: [1, 2, 3, 4, 5],
  description: '',
})
const editingTimeSlotIndex = ref(-1)
const timeSlotPopupRef = ref<InstanceType<typeof UniPopup>>()

const openAddTimeSlot = () => {
  editingTimeSlot.value = {
    startTime: '08:00',
    endTime: '22:00',
    daysOfWeek: [1, 2, 3, 4, 5],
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

const formatDaysOfWeek = (days: number[]) => {
  if (days.length === 7) return '每天'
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
  const num = Number.parseInt(value)
  if (!Number.isNaN(num) && num >= 0) {
    editForm.value.maxDailyMinutes = num
  }
}

function handleMaxDailyMinutesBlur() {
  if (editForm.value.maxDailyMinutes === '' || editForm.value.maxDailyMinutes === undefined || editForm.value.maxDailyMinutes === null) {
    editForm.value.maxDailyMinutes = 120
  }
}

function handleMonitorIntervalChange(e: any) {
  const value = e.detail.value
  if (value === '' || value === undefined || value === null) {
    editForm.value.monitorIntervalSeconds = '' as any
    return
  }
  const num = Number.parseInt(value)
  if (!Number.isNaN(num) && num >= 0) {
    editForm.value.monitorIntervalSeconds = num
  }
}

function handleMonitorIntervalBlur() {
  if (editForm.value.monitorIntervalSeconds === '' || editForm.value.monitorIntervalSeconds === undefined || editForm.value.monitorIntervalSeconds === null) {
    editForm.value.monitorIntervalSeconds = 5
  }
}

function handleActionOnLimitChange(e: any) {
  editForm.value.actionOnTimeLimit = Number.parseInt(e.detail.value) || 0
}

function handleEnableDailyLimitChange(e: any) {
  editForm.value.enableDailyLimit = e.detail.value
}

function handleEnableTimeSlotLimitChange(e: any) {
  editForm.value.enableTimeSlotLimit = e.detail.value
}

function handleActionDelayChange(e: any) {
  const value = e.detail.value
  if (value === '' || value === undefined || value === null) {
    editForm.value.timeLimitActionDelaySeconds = '' as any
    return
  }
  const num = Number.parseInt(value)
  if (!Number.isNaN(num) && num >= 0) {
    editForm.value.timeLimitActionDelaySeconds = num
  }
}

function handleActionDelayBlur() {
  if (editForm.value.timeLimitActionDelaySeconds === '' || editForm.value.timeLimitActionDelaySeconds === undefined || editForm.value.timeLimitActionDelaySeconds === null) {
    editForm.value.timeLimitActionDelaySeconds = 60
  }
}

// 超时动作文本
const actionText = computed(() => {
  const action = appStore.isConfigEditing ? editForm.value.actionOnTimeLimit : appStore.appConfig.actionOnTimeLimit
  return action === 0 ? '锁定屏幕' : '关闭电脑'
})

// ============ 定时关机管理 ============
const editingShutdown = ref<Partial<ScheduledShutdownTime>>({
  time: '00:00',
  daysOfWeek: [0, 1, 2, 3, 4, 5, 6],
  isEnabled: true,
  description: '',
})
const editingShutdownIndex = ref(-1)
const shutdownPopupRef = ref<InstanceType<typeof UniPopup>>()

const openAddShutdown = () => {
  editingShutdown.value = {
    time: '00:00',
    daysOfWeek: [0, 1, 2, 3, 4, 5, 6],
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
  const item = editingShutdown.value as ScheduledShutdownTime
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

const formatShutdownDays = (days: number[]) => {
  if (!days || days.length === 7) return '每天'
  if (days.length === 0) return '无'
  return days.map(d => weekDays[d]).join('、')
}

const handleShutdownTimeChange = (e: any) => editingShutdown.value.time = e.detail.value
const handleShutdownDescriptionChange = (e: any) => editingShutdown.value.description = e.detail.value

function handleEnableScheduledShutdownChange(e: any) {
  editForm.value.enableScheduledShutdown = e.detail.value
}
</script>

<template>
  <view class="rounded-2xl bg-white p-6 shadow-lg">
    <view class="mb-6 flex items-center justify-between">
      <text class="text-xl font-bold text-gray-800">配置管理</text>
      <!-- 编辑/取消按钮 -->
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

    <view class="space-y-5">
      <!-- 每日时长限制 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">每日时长限制</text>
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

      <!-- 时段列表（查看模式或编辑模式都显示） -->
      <view v-if="appStore.isConfigEditing ? editForm.enableTimeSlotLimit : appStore.appConfig.enableTimeSlotLimit" class="flex flex-col gap-2">
        <view class="flex items-center justify-between">
          <text class="text-sm font-medium text-gray-700">允许使用时段</text>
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
            </view>
            <view v-if="appStore.isConfigEditing" class="flex gap-2">
              <button class="text-xs text-orange-500" @tap="openEditTimeSlot(index)">编辑</button>
              <button class="text-xs text-red-500" @tap="deleteTimeSlot(index)">删除</button>
            </view>
          </view>
        </view>
      </view>

      <!-- 监控间隔 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">监控间隔</text>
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
          <view
            class="
              flex items-center justify-between rounded-lg border-2
              border-gray-200 bg-white px-4 py-3
            "
          >
            <text class="text-gray-800">{{ actionText }}</text>
            <text class="text-gray-400">▼</text>
          </view>
        </picker>
      </view>

      <!-- 执行倒计时 -->
      <view class="flex flex-col gap-2">
        <text class="text-sm font-medium text-gray-700">执行倒计时（秒）</text>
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

      <!-- 定时关机 -->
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

      <!-- 定时关机列表 -->
      <view v-if="appStore.isConfigEditing ? editForm.enableScheduledShutdown : appStore.appConfig.enableScheduledShutdown" class="flex flex-col gap-2">
        <view class="flex items-center justify-between">
          <text class="text-sm font-medium text-gray-700">关机时间</text>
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
          >
            <view class="flex-1">
              <text class="text-sm font-semibold text-gray-800">{{ item.time }}</text>
              <text class="ml-2 text-xs text-gray-500">{{ formatShutdownDays(item.daysOfWeek) }}</text>
              <text v-if="item.description" class="ml-2 text-xs text-gray-400">{{ item.description }}</text>
            </view>
            <view v-if="appStore.isConfigEditing" class="flex gap-2">
              <button class="text-xs text-orange-500" @tap="openEditShutdown(index)">编辑</button>
              <button class="text-xs text-red-500" @tap="deleteShutdown(index)">删除</button>
            </view>
          </view>
        </view>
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
