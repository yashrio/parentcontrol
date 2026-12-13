<script setup lang="ts">
import { ALL_WEEK_DAYS } from '@/utils/settingsLimits'
import NativeTag from './NativeTag'

// 选择一周里的哪几天：右边是“每天 / 工作日 / 周末”快捷键，下面是七个可点的圆。
const props = defineProps<{
  modelValue: number[]
}>()

const emit = defineEmits<{
  (e: 'update:modelValue', days: number[]): void
}>()

const weekDays = ['日', '一', '二', '三', '四', '五', '六']

const dayPresets = [
  { label: '每天', days: ALL_WEEK_DAYS },
  { label: '工作日', days: [1, 2, 3, 4, 5] },
  { label: '周末', days: [0, 6] },
]

function sameDays(left: number[], right: number[]) {
  return left.length === right.length && left.every((day, index) => day === right[index])
}

function setDays(days: number[]) {
  emit('update:modelValue', [...days].sort())
}

function toggleDay(day: number) {
  const days = props.modelValue.includes(day)
    ? props.modelValue.filter(item => item !== day)
    : [...props.modelValue, day]
  emit('update:modelValue', days.sort())
}
</script>

<template>
  <view>
    <view class="flex flex-wrap items-center justify-between gap-2">
      <text class="field-label">适用日期</text>
      <view class="tabs">
        <NativeTag
          v-for="preset in dayPresets"
          :key="preset.label"
          tag="button"
          type="button"
          class="tab"
          :aria-selected="sameDays(props.modelValue, preset.days)"
          @click="setDays(preset.days)"
        >
          {{ preset.label }}
        </NativeTag>
      </view>
    </view>
    <view class="mt-3 flex justify-between gap-1" role="group" aria-label="一周里的哪几天">
      <NativeTag
        v-for="(day, index) in weekDays"
        :key="index"
        tag="button"
        type="button"
        class="day-dot"
        :class="props.modelValue.includes(index) ? 'day-dot--on' : ''"
        :aria-pressed="props.modelValue.includes(index)"
        :aria-label="`周${day}`"
        @click="toggleDay(index)"
      >
        {{ day }}
      </NativeTag>
    </view>
  </view>
</template>
