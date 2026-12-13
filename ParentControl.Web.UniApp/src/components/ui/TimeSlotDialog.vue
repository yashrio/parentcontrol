<script setup lang="ts">
import type { TimeSlot } from '@/types'
import { ref } from 'vue'
import AppDialog from '@/components/ui/AppDialog.vue'
import AppTimeField from '@/components/ui/AppTimeField.vue'
import AppWeekDayPicker from '@/components/ui/AppWeekDayPicker.vue'
import NativeTag from '@/components/ui/NativeTag'
import { ALL_WEEK_DAYS } from '@/utils/settingsLimits'

// 添加或编辑一个时段（开始、结束、适用日期）。设置页和场景页共用。
// 用法：ref.open() 新建，ref.open(slot) 编辑；保存时触发 save 事件。
const emit = defineEmits<{
  (e: 'save', slot: TimeSlot): void
}>()

const dialogRef = ref<InstanceType<typeof AppDialog>>()
const isEdit = ref(false)
const editing = ref<Partial<TimeSlot>>(emptySlot())

function emptySlot(): Partial<TimeSlot> {
  return {
    startTime: '08:00',
    endTime: '22:00',
    daysOfWeek: [...ALL_WEEK_DAYS],
    description: '',
  }
}

function open(slot?: TimeSlot) {
  editing.value = slot ? JSON.parse(JSON.stringify(slot)) : emptySlot()
  isEdit.value = Boolean(slot)
  dialogRef.value?.open()
}

function onDescriptionInput(event: Event) {
  editing.value.description = (event.target as HTMLInputElement).value
}

function confirm() {
  const slot = editing.value
  if (!slot.startTime || !slot.endTime) {
    uni.showToast({ title: '请填写完整时间', icon: 'none' })
    return
  }
  if (!slot.daysOfWeek || slot.daysOfWeek.length === 0) {
    uni.showToast({ title: '请至少选择一天', icon: 'none' })
    return
  }

  emit('save', {
    startTime: slot.startTime,
    endTime: slot.endTime,
    daysOfWeek: [...slot.daysOfWeek].sort(),
    description: slot.description?.trim() || '',
  })
  dialogRef.value?.close()
}

defineExpose({ open })
</script>

<template>
  <AppDialog
    ref="dialogRef"
    :title="isEdit ? '编辑时段' : '添加时段'"
    :confirm-text="isEdit ? '保存' : '添加'"
    @confirm="confirm"
    @close="dialogRef?.close()"
  >
    <view class="space-y-5">
      <view class="grid grid-cols-2 gap-4">
        <AppTimeField :model-value="editing.startTime || ''" label="开始时间" @update:model-value="editing.startTime = $event" />
        <AppTimeField :model-value="editing.endTime || ''" label="结束时间" @update:model-value="editing.endTime = $event" />
      </view>

      <AppWeekDayPicker
        :model-value="editing.daysOfWeek || []"
        @update:model-value="editing.daysOfWeek = $event"
      />

      <view class="field">
        <label for="time-slot-note">备注</label>
        <NativeTag
          id="time-slot-note"
          tag="input"
          type="text"
          :value="editing.description"
          placeholder="可不填，例如：放学后"
          @input="onDescriptionInput"
        />
      </view>
    </view>
  </AppDialog>
</template>
