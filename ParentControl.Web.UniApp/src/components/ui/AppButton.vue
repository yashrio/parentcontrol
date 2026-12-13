<script setup lang="ts">
// 按钮是真实的 <button> 元素，外观是工具包的 .btn（发牌得到的 arrow 样式）：
// primary 是实心的主按钮，标签后面带一个箭头，一块内容里只放一个；
// secondary 是带下划线和箭头的文字链（取消、去修改这类）。
// 手机上所有按钮都至少 44 像素高。
import NativeTag from './NativeTag'

withDefaults(defineProps<{
  kind?: 'primary' | 'secondary'
  small?: boolean
  disabled?: boolean
  block?: boolean
}>(), {
  kind: 'secondary',
  small: false,
  disabled: false,
  block: false,
})
</script>

<template>
  <NativeTag
    tag="button"
    type="button"
    class="btn app-button"
    :class="[
      kind === 'primary' ? 'btn--primary' : 'btn--secondary',
      { 'btn--sm': small, 'w-full': block },
    ]"
    :disabled="disabled"
  >
    <slot />
  </NativeTag>
</template>
