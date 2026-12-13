<script setup lang="ts">
import { computed } from 'vue'
import { useResponsive } from '@/composables/useResponsive'
import AppIcon from './AppIcon.vue'
import NativeTag from './NativeTag'

// 选择日期（年-月-日）。手机上点开系统样式的选择面板；电脑上用浏览器自带的日期控件。
// 样式是工具包的输入框（.field）；外面这一层是一个 <label>，名字在上、输入框在下。
const props = withDefaults(defineProps<{
  modelValue: string
  // 最晚可选的日期，为空表示不限
  max?: string
  // 输入框的名字，显示在输入框上面；不写就不显示名字
  label?: string
}>(), {
  max: '',
  label: '',
})

const emit = defineEmits<{
  (e: 'update:modelValue', value: string): void
}>()

const { isDesktop } = useResponsive()

const maxDate = computed(() => props.max || undefined)

function onPicked(event: any) {
  emit('update:modelValue', event.detail.value)
}

function onInput(event: Event) {
  emit('update:modelValue', (event.target as HTMLInputElement).value)
}
</script>

<template>
  <NativeTag tag="label" class="field justify-items-start">
    <text v-if="label">{{ label }}</text>
    <view v-if="isDesktop" class="w-40">
      <NativeTag tag="input" type="date" :value="modelValue" :max="maxDate" :aria-label="label || '日期'" @input="onInput" />
    </view>
    <picker v-else mode="date" :value="modelValue" :end="maxDate" @change="onPicked">
      <NativeTag tag="button" type="button" class="pick-trigger" aria-label="选择日期">
        <text class="font-mono">{{ modelValue }}</text>
        <AppIcon name="chevron-down" :size="16" />
      </NativeTag>
    </picker>
  </NativeTag>
</template>
