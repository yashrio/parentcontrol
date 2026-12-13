<script setup lang="ts">
// 选择时间（时:分）。手机上点开滚轮选择；电脑上用浏览器自带的时间控件。
// 样式是工具包的输入框（.field）；外面这一层是一个 <label>，名字在上、输入框在下。
import { useResponsive } from '@/composables/useResponsive'
import AppIcon from './AppIcon.vue'
import NativeTag from './NativeTag'

withDefaults(defineProps<{
  modelValue: string
  // 输入框的名字，显示在输入框上面
  label?: string
}>(), {
  label: '时间',
})

const emit = defineEmits<{
  (e: 'update:modelValue', value: string): void
}>()

const { isDesktop } = useResponsive()

function onPicked(event: any) {
  emit('update:modelValue', event.detail.value)
}

function onInput(event: Event) {
  emit('update:modelValue', (event.target as HTMLInputElement).value)
}
</script>

<template>
  <NativeTag tag="label" class="field justify-items-start">
    <text>{{ label }}</text>
    <view v-if="isDesktop" class="w-32">
      <NativeTag tag="input" type="time" :value="modelValue" :aria-label="label" @input="onInput" />
    </view>
    <picker v-else mode="time" :value="modelValue" @change="onPicked">
      <NativeTag tag="button" type="button" class="pick-trigger" :aria-label="label">
        <text class="font-mono">{{ modelValue }}</text>
        <AppIcon name="chevron-down" :size="16" />
      </NativeTag>
    </picker>
  </NativeTag>
</template>
