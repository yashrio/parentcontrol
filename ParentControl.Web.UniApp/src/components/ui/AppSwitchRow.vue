<script setup lang="ts">
import { computed } from 'vue'
import NativeTag from '@/components/ui/NativeTag'

// 带开关的一行：左边是名称和说明，右边是开关（工具包的 .m-switch 的样子）。
// 整行就是一个真正的开关按钮（role="switch"），所以整行都能点，手机上不用非得点中那个小开关，
// 读屏软件读出来的是这一行的名字。
const props = defineProps<{
  modelValue: boolean
  label: string
  hint?: string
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
    class="field-row switch-row"
    role="switch"
    :aria-checked="checked"
    :aria-label="label"
    :disabled="disabled"
    @click="toggle"
  >
    <view class="min-w-0">
      <view class="field-label">
        {{ label }}
      </view>
      <view v-if="hint" class="field-hint">
        {{ hint }}
      </view>
    </view>
    <!-- 滑块：样子是工具包的 .m-switch，它跟着 aria-checked 变色。对读屏软件来说它只是装饰 -->
    <view class="m-switch shrink-0" :aria-checked="checked" aria-hidden="true" />
  </NativeTag>
</template>

<style lang="scss">
// 这一行本身是按钮：宽度撑满，文字靠左，不能点时变淡
.switch-row {
  @apply w-full cursor-pointer text-left;
}

.switch-row[disabled] {
  cursor: default;
  opacity: 0.5;
}
</style>
