<script setup lang="ts">
// 程序的图标：有真实标志的显示标志（放在一块浅色的小底板上），没有的显示名字的第一个字。
import { computed } from 'vue'
import { appIconPath, appInitial, appTone } from '@/utils/appIcons'
import NativeTag from './NativeTag'

const props = withDefaults(defineProps<{
  name: string
  processName?: string
  // 底板的边长（像素）：24、32、40、48
  size?: number
}>(), {
  processName: '',
  size: 32,
})

const icon = computed(() => appIconPath(props.name, props.processName))
const fallbackName = computed(() => props.name || props.processName || '?')
const initial = computed(() => appInitial(fallbackName.value))
const tone = computed(() => appTone(fallbackName.value))
const tileClass = computed(() => `ic-tile--${props.size}`)
</script>

<template>
  <view v-if="icon" class="ic-tile shrink-0" :class="tileClass">
    <NativeTag tag="img" class="ic" :src="icon" alt="" :width="size" :height="size" loading="lazy" />
  </view>
  <view
    v-else
    class="ui-avatar shrink-0"
    :class="{ 'ui-avatar--md': size >= 32 }"
    :data-tone="tone"
    aria-hidden="true"
  >
    {{ initial }}
  </view>
</template>
