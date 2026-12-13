<script setup lang="ts">
// 分段选择：选项不多时比下拉框更直接，鼠标和手指都好点。外观是工具包的 .tabs 和 .tab。
import NativeTag from './NativeTag'

interface SegmentOption {
  label: string
  value: number | string
}

const props = withDefaults(defineProps<{
  options: SegmentOption[]
  modelValue: number | string
  // 读屏软件读出来的名字，例如“超时动作”
  label?: string
  disabled?: boolean
}>(), {
  label: '',
  disabled: false,
})

const emit = defineEmits<{
  (e: 'update:modelValue', value: number | string): void
}>()

function select(option: SegmentOption) {
  if (props.disabled || option.value === props.modelValue) {
    return
  }
  emit('update:modelValue', option.value)
}
</script>

<template>
  <view class="tabs" :class="disabled ? 'opacity-50' : ''" role="radiogroup" :aria-label="label || undefined">
    <NativeTag
      v-for="option in options"
      :key="option.value"
      tag="button"
      type="button"
      class="tab"
      role="radio"
      :aria-checked="option.value === modelValue"
      :aria-selected="option.value === modelValue"
      :disabled="disabled"
      @click="select(option)"
    >
      <text>{{ option.label }}</text>
    </NativeTag>
  </view>
</template>
