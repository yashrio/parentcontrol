<script setup lang="ts">
// 开关：工具包的 .m-switch（一个真实的 button 元素）。
// 整行都可以点：行上的点击由调用方处理，开关自己点击时不再向上冒泡，避免切换两次。
import { computed } from 'vue'
import NativeTag from './NativeTag'

const props = defineProps<{
  modelValue: boolean
  // 读屏软件读出来的名字。外面那一行已经有名字时可以不写
  label?: string
  disabled?: boolean
}>()

const emit = defineEmits<{
  (e: 'update:modelValue', value: boolean): void
}>()

const checked = computed(() => (props.modelValue ? 'true' : 'false'))

function toggle() {
  if (props.disabled) {
    return
  }
  emit('update:modelValue', !props.modelValue)
}
</script>

<template>
  <NativeTag
    tag="button"
    type="button"
    class="m-switch shrink-0"
    :class="disabled ? 'opacity-50' : ''"
    role="switch"
    :aria-checked="checked"
    :aria-label="label || undefined"
    :disabled="disabled"
    @click.stop="toggle"
  />
</template>
