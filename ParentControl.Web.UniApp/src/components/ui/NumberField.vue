<script setup lang="ts">
import { ref, watch } from 'vue'
import { clampNumber } from '@/utils/settingsLimits'
import NativeTag from './NativeTag'

// 带单位的数字输入框。输入过程中允许先空着，失焦时再按范围修正。
// 用的是浏览器原生的输入框，外面套一层工具包的 .field，样式由工具包决定。
// 它的名字来自外面的那一行：放它的那一行是一个 <label>（见 AppSwitchRow 旁边那些 field-row 的写法）。
const props = withDefaults(defineProps<{
  modelValue: number | ''
  unit?: string
  min?: number
  max?: number
  // 留空或填错时回到这个值
  fallback?: number
  disabled?: boolean
}>(), {
  unit: '',
  min: 0,
  max: 1440,
  fallback: 0,
  disabled: false,
})

const emit = defineEmits<{
  (e: 'update:modelValue', value: number | ''): void
}>()

// 输入框里显示的文字。原样显示用户敲的内容，失焦后再换成修正后的数字
const text = ref(props.modelValue === '' ? '' : String(props.modelValue))

watch(() => props.modelValue, (value) => {
  const next = value === '' ? '' : String(value)
  if (next !== text.value) {
    text.value = next
  }
})

function onInput(event: Event) {
  const value = (event.target as HTMLInputElement).value
  text.value = value
  if (value === '') {
    emit('update:modelValue', '')
    return
  }
  const num = Number.parseInt(value, 10)
  if (!Number.isNaN(num) && num >= 0) {
    emit('update:modelValue', Math.min(num, props.max))
  }
}

function onBlur() {
  const value = clampNumber(props.modelValue, props.min, props.max, props.fallback)
  emit('update:modelValue', value)
}
</script>

<template>
  <view class="flex shrink-0 items-center gap-2">
    <view class="field w-24">
      <NativeTag
        tag="input"
        type="number"
        inputmode="numeric"
        class="text-center tabular-nums"
        :value="text"
        :min="min"
        :max="max"
        :disabled="disabled"
        @input="onInput"
        @blur="onBlur"
      />
    </view>
    <text v-if="unit" class="t-small muted">{{ unit }}</text>
  </view>
</template>
